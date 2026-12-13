using System.Text.Json;
using Everest.Simulation;

namespace Everest.Simulation.Testing;

/// <summary>One climber on the test slope. A change makes a new value.</summary>
/// <param name="Slips">The steps they slipped on.</param>
public sealed record TestClimber(double Metres, Direction Walking, bool Clipped, bool Fallen, IReadOnlyList<int> Slips);

/// <summary>What a scenario sets in advance on the test slope.</summary>
public sealed record TestConditions(double Top, double MetresPerSecond, double SlipChancePerSecond);

/// <summary>
/// The small test expedition: climbers on one straight slope, standing in for the game's rules
/// (the slope physics, and those to come), which sit above the core, so the core's tests play
/// something in real time. A walking climber goes on walking until told otherwise, and may slip;
/// a slip is nothing on the rope, and a fall off it. Its numbers are made up, and it isn't game
/// code: only tests use it.
/// </summary>
public sealed class TestSlope : IRule
{
    public static readonly TestConditions Mild = new(100, 1, 0.2);
    public static readonly TestConditions Calm = Mild with { SlipChancePerSecond = 0 };
    public static readonly TestConditions Harsh = Mild with { SlipChancePerSecond = 1 };

    private static readonly HashSet<Direction> Uphill = [Direction.Up, Direction.UpLeft, Direction.UpRight, Direction.Right];
    private static readonly TestClimber AtTheBottom = new(0, Direction.Stop, false, false, []);

    private TestConditions _conditions = Mild;
    private readonly OrderedDictionary<string, TestClimber> _climbers = [];

    public string Name => "test-slope";

    /// <summary>A scenario on this slope: the seed, who climbs, and the conditions set in advance.</summary>
    public static Scenario Scenario(double seed, IReadOnlyList<string> climbers, TestConditions? conditions = null)
    {
        var (top, metresPerSecond, slipChance) = conditions ?? Mild;
        var state = new TestSlopeState(top, metresPerSecond, slipChance, climbers.ToDictionary(climber => climber, _ => AtTheBottom));
        return new Scenario(seed, climbers, new Dictionary<string, JsonElement> { ["test-slope"] = JsonState.From(state) });
    }

    public TestClimber Climber(string id) =>
        _climbers.TryGetValue(id, out var climber) ? climber : throw new ArgumentException($"{id} isn't on the test slope");

    /// <summary>Whether every climber has reached the top or fallen.</summary>
    public bool EveryoneDone => _climbers.Values.All(climber => climber.Fallen || climber.Metres >= _conditions.Top);

    public void Load(JsonElement state)
    {
        var save = JsonState.To<TestSlopeState>(state);
        _conditions = new TestConditions(save.Top, save.MetresPerSecond, save.SlipChancePerSecond);
        _climbers.Clear();
        foreach (var (id, climber) in save.Climbers)
        {
            _climbers[id] = climber;
        }
    }

    public JsonElement Save()
    {
        var (top, metresPerSecond, slipChance) = _conditions;
        return JsonState.From(new TestSlopeState(top, metresPerSecond, slipChance, _climbers));
    }

    public void Advance(Moment moment)
    {
        foreach (var action in moment.Actions)
        {
            Hear(action);
        }
        foreach (var id in _climbers.Keys.ToList())
        {
            Move(id, moment);
        }
    }

    private void Hear(GameAction action)
    {
        var climber = Climber(action.Climber);
        if (climber.Fallen)
        {
            return;
        }
        switch (action)
        {
            case Walk walk:
                _climbers[action.Climber] = climber with { Walking = walk.Direction };
                break;
            case Clip:
                _climbers[action.Climber] = climber with { Clipped = true };
                break;
            case Unclip:
                _climbers[action.Climber] = climber with { Clipped = false };
                break;
        }
    }

    private void Move(string id, Moment moment)
    {
        var climber = Climber(id);
        if (climber.Fallen || climber.Walking == Direction.Stop)
        {
            return;
        }
        var (top, metresPerSecond, slipChance) = _conditions;
        var way = Uphill.Contains(climber.Walking) ? 1 : -1;
        var walked = climber.Metres + way * metresPerSecond * SimulationClock.StepSeconds;
        var metres = Math.Min(Math.Max(walked, 0), top);
        var slipped = moment.Random.Chance(slipChance * SimulationClock.StepSeconds);
        _climbers[id] = climber with
        {
            Metres = metres,
            Walking = metres == 0 || metres == top ? Direction.Stop : climber.Walking,
            Fallen = slipped && !climber.Clipped,
            Slips = slipped ? [.. climber.Slips, moment.Step] : climber.Slips,
        };
    }

    private sealed record TestSlopeState(double Top, double MetresPerSecond, double SlipChancePerSecond, IReadOnlyDictionary<string, TestClimber> Climbers);
}
