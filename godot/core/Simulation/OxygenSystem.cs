using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Everest.Simulation;

/// <summary>The oxygen's numbers: a bottle's litres and full pressure, the bottles a climber
/// carries, and the regulator's highest flow, in L/min.</summary>
public sealed record OxygenNumbers(double BottleLitres, double BottlePressure, double Bottles, double MaximumFlow);

/// <summary>A climber's oxygen as they see it: the bottles they have with any oxygen in them, the
/// flow, and the pressure on the regulator's gauge.</summary>
public sealed record OxygenView(double Bottles, double Flow, double Pressure);

/// <summary>Bottled oxygen: one regulator per climber, with automatic swaps between carried bottles.</summary>
public sealed class OxygenSystem : IRule, IBottles, IBreathing
{
    public const string RuleName = "oxygen";
    public const double DefaultBottles = 5;

    private readonly OxygenNumbers _numbers;
    private readonly MountainClock _clock;
    private double _seen;
    private readonly OrderedDictionary<string, ClimberState> _climbers = [];

    public OxygenSystem(OxygenNumbers numbers, MountainClock clock)
    {
        _numbers = numbers;
        _clock = clock;
    }

    public string Name => RuleName;

    /// <summary>The state a scenario starts the oxygen in: each climber with
    /// <paramref name="bottles"/>, the first of them full on the regulator; none, and there's
    /// nothing to breathe.</summary>
    public static JsonElement StartState(IReadOnlyList<string> climbers, double bottles = DefaultBottles) =>
        StartState(climbers, _ => bottles);

    /// <summary>The state a scenario starts the oxygen in: each climber with as many bottles as
    /// <paramref name="bottles"/> says they carry, the first of them full on the regulator; none,
    /// and there's nothing to breathe.</summary>
    public static JsonElement StartState(IReadOnlyList<string> climbers, Func<string, double> bottles) =>
        JsonState.From(new OxygenSave(0, [.. climbers.Select(id =>
        {
            var carried = bottles(id);
            if (!(carried >= 0))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{id} can't carry {carried} bottles of oxygen"));
            }
            return new ClimberSave(id, Math.Max(0, carried - 1), carried > 0 ? null : 0, 0);
        })]));

    /// <summary>Sets how many bottles a climber carries from now on, as their pack changes at a camp
    /// (<c>Packs</c>): the one on the regulator stays as full as it is, a first one goes on full,
    /// and with none left there's nothing to breathe.</summary>
    public void Stock(string id, double bottles)
    {
        var climber = State(id);
        if (!(bottles >= 0))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{id} can't carry {bottles} bottles of oxygen"));
        }
        if (bottles == 0)
        {
            climber.Bottles = 0;
            climber.Remaining = 0;
            climber.Flow = 0;
            return;
        }
        if (climber.Remaining <= 0)
        {
            climber.Remaining = _numbers.BottleLitres;
        }
        climber.Bottles = bottles - 1;
    }

    public double Flow(string id) => State(id).Flow;

    public OxygenView Climber(string id)
    {
        var state = State(id);
        return new OxygenView(
            state.Bottles + (state.Remaining > 0 ? 1 : 0),
            state.Flow,
            Math.Max(0, JsMath.Round((state.Remaining / _numbers.BottleLitres) * _numbers.BottlePressure)));
    }

    BottlesClimber IBottles.Climber(string id) => new(Climber(id).Bottles);

    public void Load(JsonElement state)
    {
        var save = JsonState.To<OxygenSave>(state);
        _seen = save.Seen;
        _climbers.Clear();
        foreach (var climber in save.Climbers)
        {
            _climbers[climber.Id] = new ClimberState(climber.Id)
            {
                Bottles = climber.Bottles,
                Remaining = climber.Remaining ?? _numbers.BottleLitres,
                Flow = climber.Flow,
            };
        }
    }

    public JsonElement Save() =>
        JsonState.From(new OxygenSave(
            _seen,
            [.. _climbers.Values.Select(climber => new ClimberSave(climber.Id, climber.Bottles, climber.Remaining, climber.Flow))]));

    public void Advance(Moment moment)
    {
        foreach (var action in moment.Actions)
        {
            if (action is Oxygen oxygen)
            {
                Change(oxygen);
            }
        }
        var seconds = _clock.Elapsed - _seen;
        _seen = _clock.Elapsed;
        foreach (var climber in _climbers.Values)
        {
            Consume(climber, seconds);
        }
    }

    private void Change(Oxygen action)
    {
        var climber = State(action.Climber);
        var change = action.Change == FlowChange.Up ? 1 : -1;
        climber.Flow = Math.Max(0, Math.Min(_numbers.MaximumFlow, climber.Flow + change));
        if (climber.Remaining <= 0)
        {
            climber.Flow = 0;
        }
    }

    private void Consume(ClimberState climber, double seconds)
    {
        var litres = (climber.Flow * seconds) / 60;
        while (litres > 0 && climber.Flow > 0)
        {
            var used = Math.Min(litres, climber.Remaining);
            climber.Remaining -= used;
            litres -= used;
            if (climber.Remaining == 0 && climber.Bottles > 0)
            {
                climber.Bottles -= 1;
                climber.Remaining = _numbers.BottleLitres;
            }
            else if (climber.Remaining == 0)
            {
                climber.Flow = 0;
            }
        }
    }

    private ClimberState State(string id) =>
        _climbers.TryGetValue(id, out var state)
            ? state
            : throw new ArgumentException($"{id} has no oxygen on this expedition");

    /// <summary>A climber's regulator and bottles: the full bottles they carry besides the one on
    /// the regulator, the litres left in that one, and the flow.</summary>
    private sealed class ClimberState(string id)
    {
        public string Id { get; } = id;

        public double Bottles { get; set; }

        public double Remaining { get; set; }

        public double Flow { get; set; }
    }

    /// <summary>A climber's oxygen, as saves keep it: <paramref name="Remaining"/> is null in a
    /// scenario's start, where the first bottle goes on full.</summary>
    private sealed record ClimberSave(
        string Id,
        double Bottles,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? Remaining,
        double Flow);

    /// <summary>The oxygen's whole state, as saves keep it.</summary>
    private sealed record OxygenSave(double Seen, IReadOnlyList<ClimberSave> Climbers);
}
