using System.Text.Json;

namespace Everest.Simulation;

/// <summary>
/// The climbers' bodies, as a rule of the core (docs/conventions/body.md): each step, it lives
/// through the mountain's time since the last, tiring each climber on the move by what their steps
/// take of their power and resting them still, and sets the stride the slope physics walks them at
/// in the same step, so it runs between the mountain's clock and the physics. Their blood oxygen
/// comes from the altitude and the oxygen they breathe. Its numbers are handed to it; each
/// climber's condition is its state, which a scenario starts and a save keeps. The player sees no
/// number of it but the oximeter's.
/// </summary>
public sealed class Body : IRule, IShoulders, ISleeper
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "body";

    /// <summary>Nobody breathes from a bottle, until the oxygen system (#23).</summary>
    public static readonly IBreathing Air = new OnTheAir();

    private const double SecondsAnHour = 60 * 60;

    private readonly BodyNumbers _numbers;
    private readonly MountainClock _clock;
    private readonly ILegs _legs;
    private readonly IBreathing _breathing;
    private readonly ColdSense? _cold;
    private readonly BloodOxygen _oxygen;
    private readonly PaceEffort _effort;
    private double _seen;
    private readonly OrderedDictionary<string, Condition> _climbers = [];
    /// <summary>Each climber's cold (#272): none where the body feels no cold, as on the tests' ridge.</summary>
    private readonly Dictionary<string, Cold> _colds = [];
    /// <summary>Who sleeps through the time this step lives: said by the tents, before the body runs.</summary>
    private readonly HashSet<string> _asleep = [];

    /// <summary><paramref name="breathing"/>, the oxygen they breathe: the air alone without it.
    /// <paramref name="cold"/>, what the body feels the cold by (#272): without it, nobody gets cold.</summary>
    public Body(BodyNumbers numbers, MountainClock clock, ILegs legs, IBreathing? breathing = null, ColdSense? cold = null)
    {
        _numbers = numbers;
        _clock = clock;
        _legs = legs;
        _breathing = breathing ?? Air;
        _cold = cold;
        _oxygen = new BloodOxygen(numbers);
        _effort = new PaceEffort(numbers.Paces);
    }

    public string Name => RuleName;

    /// <summary>A scenario's start state: each climber as it starts them, at a steady pace.</summary>
    public static JsonElement StartState(IReadOnlyList<BodyStart> climbers) =>
        JsonState.From(new BodySave(0, [.. climbers.Select(climber => Condition.Start(climber).Save())]));

    /// <summary>How a climber feels, in words, the cold's among them (#272), and what a pulse
    /// oximeter on their finger reads.</summary>
    public BodyView Climber(string id)
    {
        var where = _legs.Climber(id);
        var (altitude, moving) = (where.Altitude, where.Moving);
        var felt = _oxygen.Felt(altitude, _breathing.Flow(id), moving);
        var view = ConditionOf(id).View(_numbers, moving, _oxygen.Spo2(felt));
        if (_cold is not { } cold)
        {
            return view;
        }
        var chilled = ColdOf(id);
        var losing = chilled.Losing(Exposure(where), moving, cold.Numbers, cold.Chill);
        return view with
        {
            Symptoms = [.. view.Symptoms, .. chilled.Symptoms(cold.Numbers, losing).Select(symptom => (Symptom)symptom)],
        };
    }

    /// <summary>A climber's cold, for the debrief (#272): none where the body feels no cold.</summary>
    public ColdView? Chilled(string id)
    {
        ConditionOf(id);
        if (_cold is not { } cold)
        {
            return null;
        }
        var chilled = ColdOf(id);
        return new ColdView(chilled.Temperature, chilled.Frostbitten, chilled.Dead(cold.Numbers));
    }

    public void Load(JsonElement state)
    {
        var save = JsonState.To<BodySave>(state);
        _seen = save.Seen;
        _climbers.Clear();
        _colds.Clear();
        foreach (var climber in save.Climbers)
        {
            _climbers[climber.Id] = Condition.Load(climber);
        }
        foreach (var (id, cold) in save.Colds ?? new Dictionary<string, ColdSave>())
        {
            _colds[id] = Cold.Load(cold);
        }
    }

    public JsonElement Save()
    {
        OrderedDictionary<string, ColdSave>? colds = null;
        if (_cold is not null)
        {
            colds = [];
            foreach (var id in _climbers.Keys)
            {
                colds[id] = ColdOf(id).Save();
            }
        }
        return JsonState.From(new BodySave(_seen, [.. _climbers.Values.Select(condition => condition.Save())], colds));
    }

    public void Advance(Moment moment)
    {
        foreach (var action in moment.Actions)
        {
            if (action is Pace pace)
            {
                ConditionOf(pace.Climber).Choose(pace.Gait);
            }
        }
        var elapsed = _clock.Elapsed;
        var hours = (elapsed - _seen) / SecondsAnHour;
        _seen = elapsed;
        foreach (var (id, condition) in _climbers)
        {
            var where = _legs.Climber(id);
            var (altitude, moving, exertion) = (where.Altitude, where.Moving, where.Exertion);
            var flow = _breathing.Flow(id);
            var recovers = _oxygen.Felt(altitude, flow, false) <= _numbers.DeathZone;
            var asleep = _asleep.Contains(id);
            condition.Live(hours, moving, exertion, recovers, _numbers, _effort, asleep);
            var capacity = _oxygen.Capacity(_oxygen.Felt(altitude, flow, true));
            var (stride, footing) = FeelTheCold(id, hours, where, moment.Step);
            _legs.Stride(id, condition.Stride(_numbers, capacity) * stride);
            _legs.Sureness(id, condition.Sureness(_numbers) * footing);
        }
        _asleep.Clear();
    }

    /// <summary>What a climber carries from now on, in kilograms: their pack's (<c>Packs</c>),
    /// which runs before the body.</summary>
    public void Carry(string id, double kilograms) => ConditionOf(id).Carry(kilograms);

    /// <summary>A drink of their water: their pack's.</summary>
    public void Drink(string id, double litres) => ConditionOf(id).Drink(litres);

    /// <summary>A bar of their food, from their pack, or a meal in a tent.</summary>
    public void Eat(string id, double kcal) => ConditionOf(id).Eat(kcal);

    /// <summary>A climber sleeps through the mountain's time this step lives, a step's or the night
    /// the camp skips (#258): the tents', which run before the body.</summary>
    public void Sleep(string id)
    {
        ConditionOf(id);
        _asleep.Add(id);
    }

    /// <summary>A climber lives <paramref name="hours"/> of the cold where they are (#272): what it
    /// leaves of their stride and their footing, as shares. Dead of it, they fall on
    /// <paramref name="step"/>. Nobody's cold without the cold's sense, or once dead.</summary>
    private (double Stride, double Footing) FeelTheCold(string id, double hours, Whereabouts where, int step)
    {
        if (_cold is not { } cold || where.Dead)
        {
            return (1, 1);
        }
        var chilled = ColdOf(id);
        var alive = !chilled.Dead(cold.Numbers);
        chilled.Live(hours, Exposure(where), where.Moving, cold.Numbers, cold.Chill);
        if (alive && chilled.Dead(cold.Numbers))
        {
            _legs.Perish(id, step);
        }
        return (chilled.Stride(cold.Numbers), chilled.Footing(cold.Numbers));
    }

    /// <summary>The cold where a climber is: the air at their altitude, and the wind, but in a tent,
    /// or hanging in a crevasse or under a lip, which are out of it.</summary>
    private Exposure Exposure(Whereabouts where)
    {
        if (_cold is not { } cold)
        {
            return new Exposure(0, 0, false);
        }
        var sheltered = where.Sheltered;
        var calm = sheltered || where.Hanging;
        var outdoors = cold.Outdoors;
        return new Exposure(outdoors.AirNow(where.Altitude), calm ? 0 : outdoors.WindNow(), sheltered);
    }

    private Cold ColdOf(string id)
    {
        if (_cold is not { } cold)
        {
            throw new ArgumentException("The body feels no cold");
        }
        if (!_colds.TryGetValue(id, out var chilled))
        {
            chilled = Cold.Warm(cold.Numbers);
            _colds[id] = chilled;
        }
        return chilled;
    }

    private Condition ConditionOf(string id) =>
        _climbers.TryGetValue(id, out var condition)
            ? condition
            : throw new ArgumentException($"{id} has no body on this expedition");

    /// <summary>The air alone: nobody's on a bottle.</summary>
    private sealed class OnTheAir : IBreathing
    {
        public double Flow(string id) => 0;
    }

    /// <summary>The body's whole state, as saves keep it: the cold is missing from the saves of
    /// builds before it (#272), whose climbers go on warm.</summary>
    /// <param name="Seen">The mountain's seconds, on its clock, that the body has lived through.</param>
    private sealed record BodySave(
        double Seen,
        IReadOnlyList<ConditionSave> Climbers,
        IReadOnlyDictionary<string, ColdSave>? Colds = null);
}
