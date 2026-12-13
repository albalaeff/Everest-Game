using System.Text.Json;
using Everest.Simulation;

namespace Everest.Simulation.Testing;

/// <summary>One climber on the test ridge, as the body sees them and more. A change makes a new
/// value.</summary>
/// <param name="Way">Up the ridge, 1, down it, −1, or nowhere, 0.</param>
/// <param name="Flow">The supplemental oxygen they breathe, in L/min.</param>
/// <param name="Stride">The share of the ridge's climbing speed they go at, as the body last set it.</param>
/// <param name="Ground">The share of their stride's power each of their steps on the ridge takes.</param>
/// <param name="Exertion">What their last step took of it: the ground's share on the move, nought still.</param>
/// <param name="Dead">Whether the cold has killed them (#272): they lie where they fell.</param>
public sealed record RidgeClimber(
    double Altitude,
    bool Moving,
    int Way,
    double Flow,
    double Stride,
    double Ground,
    double Exertion,
    bool? Dead = null);

/// <summary>A climber as a test puts them on the ridge: where, on how much oxygen, how much of
/// their stride's power each step takes (all of it unless it says otherwise, as up a slope), and
/// how their body starts, fresh unless it says otherwise.</summary>
public sealed record RidgeStart(
    string Id,
    double Altitude,
    double Flow = 0,
    double Exertion = 1,
    double? Mass = null,
    double? Load = null,
    double? Fitness = null,
    double? Fatigue = null,
    double? Awake = null,
    double? Water = null,
    double? Food = null)
{
    /// <summary>How their body starts: as they say, and fresh where they say nothing.</summary>
    public BodyStart Body()
    {
        var fresh = TestRidge.Fresh(Id);
        return new BodyStart(
            Id,
            Mass ?? fresh.Mass,
            Load ?? fresh.Load,
            Fitness ?? fresh.Fitness,
            Fatigue ?? fresh.Fatigue,
            Awake ?? fresh.Awake,
            Water ?? fresh.Water,
            Food ?? fresh.Food);
    }
}

/// <summary>
/// The body's test expedition: climbers on a ridge, standing in for the slope physics and the
/// oxygen system, which sit above the core, where its tests can't use them. A walking climber goes
/// on walking until told otherwise, at <c>climbing</c> metres of altitude a second of play times
/// the stride the body gives them, each step taking the share of its power the test gives them,
/// and breathes the oxygen the test gives them. Its numbers, and the body's of
/// <see cref="Numbers"/>, are made up, and it isn't game code: only tests use it.
/// </summary>
public sealed class TestRidge : IRule, ILegs, IBreathing
{
    public const string RuleName = "test-ridge";

    /// <summary>An hour of the mountain's time in each second of play, so a test lives through hours
    /// in a few steps.</summary>
    public const double Compression = 3600;

    public static readonly BodyNumbers Numbers = new(
        Saturation: [new(0, 98), new(5000, 80), new(8000, 60)],
        OxygenGain: new(Moving: 500, Resting: 4000),
        Capacity: new(Onset: 1000, Decline: 10),
        Paces: new Dictionary<Gait, PaceNumbers>
        {
            [Gait.RestStep] = new(Speed: 0.5, Effort: 0.5, Footing: 1.5),
            [Gait.Steady] = new(Speed: 1, Effort: 1, Footing: 1),
            [Gait.Faster] = new(Speed: 2, Effort: 4, Footing: 0.5),
        },
        Endurance: 10,
        Recovery: 5,
        DeathZone: 8000,
        Tired: 0.5,
        ProfoundlyTired: 0.8,
        Footing: new(Tired: 0.8, ProfoundlyTired: 0.6),
        Water: new(Loss: 2.4, Threshold: 2, Cost: 10),
        Food: new(Expenditure: 4800, HungryAfter: 0.5, Cost: 20),
        Sleep: new(SleepyAfter: 16, Cost: 1, Restores: 2));

    private static readonly IReadOnlyDictionary<Direction, int> Ways = new Dictionary<Direction, int>
    {
        [Direction.Up] = 1,
        [Direction.UpLeft] = 1,
        [Direction.UpRight] = 1,
        [Direction.Right] = 1,
        [Direction.Down] = -1,
        [Direction.DownLeft] = -1,
        [Direction.DownRight] = -1,
        [Direction.Left] = -1,
        [Direction.Stop] = 0,
    };

    private double _climbing;
    private readonly OrderedDictionary<string, RidgeClimber> _climbers = [];

    public string Name => RuleName;

    /// <summary>A climber as fit as the typical client, fresh, rested, fed and watered, with nothing
    /// on their back.</summary>
    public static BodyStart Fresh(string id) =>
        new(id, Mass: 70, Load: 0, Fitness: 1, Fatigue: 0, Awake: 0, Water: 0, Food: 0);

    /// <summary>A scenario on the ridge, which rises <paramref name="climbing"/> metres a second of
    /// play at a whole stride: the clock, each climber's body, and where they stand.</summary>
    public static Scenario Scenario(double seed, IReadOnlyList<RidgeStart> climbers, double climbing = 0)
    {
        var standing = new OrderedDictionary<string, RidgeClimber>();
        foreach (var climber in climbers)
        {
            standing[climber.Id] = new RidgeClimber(
                climber.Altitude,
                Moving: false,
                Way: 0,
                climber.Flow,
                Stride: 1,
                Ground: climber.Exertion,
                Exertion: 0);
        }
        return new Scenario(
            seed,
            [.. climbers.Select(climber => climber.Id)],
            new Dictionary<string, JsonElement>
            {
                [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-05-20", "00:00")),
                [Body.RuleName] = Body.StartState([.. climbers.Select(climber => climber.Body())]),
                [RuleName] = JsonState.From(new TestRidgeState(climbing, standing)),
            });
    }

    public RidgeClimber Climber(string id) =>
        _climbers.TryGetValue(id, out var climber) ? climber : throw new ArgumentException($"{id} isn't on the test ridge");

    Whereabouts ILegs.Climber(string id)
    {
        var climber = Climber(id);
        return new Whereabouts(climber.Altitude, climber.Moving, climber.Exertion, Dead: climber.Dead ?? false);
    }

    public void Stride(string id, double share) => _climbers[id] = Climber(id) with { Stride = share };

    /// <summary>The cold kills them (#272): they stop where they are, and never move again.</summary>
    public void Perish(string id, int step) => _climbers[id] = Climber(id) with { Dead = true, Way = 0, Moving = false };

    /// <summary>The ridge has no footing to lose: how sure-footed a climber is goes nowhere.</summary>
    public void Sureness(string id, double share) => Climber(id);

    public double Flow(string id) => Climber(id).Flow;

    public void Load(JsonElement state)
    {
        var (climbing, climbers) = JsonState.To<TestRidgeState>(state);
        _climbing = climbing;
        _climbers.Clear();
        foreach (var (id, climber) in climbers)
        {
            _climbers[id] = climber;
        }
    }

    public JsonElement Save() => JsonState.From(new TestRidgeState(_climbing, _climbers));

    public void Advance(Moment moment)
    {
        foreach (var action in moment.Actions)
        {
            if (action is Walk walk)
            {
                _climbers[walk.Climber] = Climber(walk.Climber) with { Way = Ways[walk.Direction] };
            }
        }
        foreach (var id in _climbers.Keys.ToList())
        {
            var climber = _climbers[id];
            var moving = climber.Way != 0 && climber.Stride > 0 && climber.Dead != true;
            var climbed = climber.Way * _climbing * climber.Stride * SimulationClock.StepSeconds;
            var exertion = moving ? climber.Ground : 0;
            _climbers[id] = climber with { Moving = moving, Exertion = exertion, Altitude = climber.Altitude + climbed };
        }
    }

    private sealed record TestRidgeState(double Climbing, IReadOnlyDictionary<string, RidgeClimber> Climbers);
}
