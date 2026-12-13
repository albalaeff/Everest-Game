using System.Globalization;
using System.Text.Json;

namespace Everest.Simulation;

/// <summary>
/// The objective hazards, as a rule of the core (spec.md → Simulation systems): seracs, avalanches,
/// crevasses and cornices, which can't be beaten, only avoided by spending less time under them.
/// Each step someone is in a zone, it may go, at the <see cref="HazardChance"/> of the mountain's
/// hour and the weather. A serac or an avalanche warns first, a crack or a roar, for its kind's
/// <c>Warning</c>; then it comes down and knocks everyone still in it off their feet, so whoever
/// gets clear is spared, and kills some outright, at its kind's odds for those on a rope and those
/// off it. A snow bridge or a cornice gives way at once. A zone nobody is in draws nothing, so a
/// quick crossing is a safer one, and a section with no zones draws as before. A training event
/// (#209) draws nothing to go: it cracks as the first climber comes near, for the training's crack,
/// and comes down on its stretch as a zone does, once.
/// </summary>
public sealed class ObjectiveHazards : IRule
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "objective-hazards";

    private readonly HazardChance _chance;
    private readonly MountainClock _clock;
    private readonly IHazardGround _ground;
    private readonly ISky? _sky;
    private HazardSave? _state;

    /// <summary><paramref name="clock"/> is the expedition's, which runs before this in its rules,
    /// and <paramref name="sky"/> the weather of the hour, which runs before it too (#272): without
    /// one, the weather is the scenario's.</summary>
    public ObjectiveHazards(HazardSettings settings, MountainClock clock, IHazardGround ground, ISky? sky = null)
    {
        _chance = new HazardChance(settings);
        _clock = clock;
        _ground = ground;
        _sky = sky;
    }

    public string Name => RuleName;

    /// <summary>A scenario's start state: its weather and zones, with nothing struck yet.</summary>
    public static JsonElement StartState(HazardStart start)
    {
        if (!Enum.IsDefined(start.Weather))
        {
            throw new ArgumentException($"The hazards don't know the weather {start.Weather}");
        }
        foreach (var (id, kind, from, to) in start.Zones)
        {
            if (!Enum.IsDefined(kind))
            {
                throw new ArgumentException($"The zone {id} is of a hazard the game doesn't know, {kind}");
            }
            if (!(from >= 0 && from < to))
            {
                throw new ArgumentException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"The zone {id} has to run forward along the ground, not {from}–{to} m"));
            }
        }
        foreach (var staged in start.Events ?? [])
        {
            Check(staged);
        }
        return JsonState.From(new HazardSave(start.Weather, start.Zones, start.Events, [], []));
    }

    public HazardWeather Weather => Loaded.Weather;

    /// <summary>How warm the sun has made the ice now, in the hazards' weather: 0 in the cold of
    /// the night to 1 at the warmest hour of a clear day. What brings the seracs down softens the
    /// snow underfoot, as the picture shows it (#352).</summary>
    public double Warmth => _chance.WarmthAt(_clock.TimeOfDay, Weather);

    /// <summary>Stages a training event (#209) between steps, as a scenario stages one, beside those
    /// staged already: the god mode's (#245), never a rule's. One with the same id goes from its
    /// place.</summary>
    public void StageEvent(HazardEvent staged)
    {
        Check(staged);
        var events = Loaded.Events ?? [];
        var others = events.Where(each => each.Id != staged.Id).ToList();
        IReadOnlyList<HazardEvent> kept = others.Count == events.Count ? [.. events, staged] : events;
        _state = Loaded with { Events = [.. kept.Select(each => each.Id == staged.Id ? staged : each)] };
    }

    /// <summary>Changes the weather the hazards feel: <c>Weather</c>'s, as the hour's changes
    /// (#272), and a scenario's.</summary>
    public void ChangeWeather(HazardWeather weather)
    {
        if (!Enum.IsDefined(weather))
        {
            throw new ArgumentException($"The hazards don't know the weather {weather}");
        }
        _state = Loaded with { Weather = weather };
    }

    public IReadOnlyList<HazardZone> Zones => Loaded.Zones;

    /// <summary>The training events staged on the section (#209), gone or not.</summary>
    public IReadOnlyList<HazardEvent> Events => Loaded.Events ?? [];

    /// <summary>The zones going now, which haven't come down yet.</summary>
    public IReadOnlyList<Warning> Warnings => Loaded.Warnings;

    /// <summary>Every zone that came down, in order: for the debrief (#46).</summary>
    public IReadOnlyList<Strike> Strikes => Loaded.Strikes;

    /// <summary>The kind of hazard going over a point <paramref name="along"/> the ground, for the
    /// page to warn whoever is there, or none.</summary>
    public HazardKind? WarningAt(double along)
    {
        var (zones, warnings) = (Loaded.Zones, Loaded.Warnings);
        bool Goes(string id) => warnings.Any(warning => warning.Zone == id);
        var going = zones.FirstOrDefault(zone => Holds(zone, along) && Goes(zone.Id));
        var staged = Events.FirstOrDefault(each => Nears(each, along) && Goes(each.Id));
        return going?.Kind ?? staged?.Kind;
    }

    public void Load(JsonElement state) => _state = JsonState.To<HazardSave>(state);

    public JsonElement Save() => JsonState.From(Loaded);

    public void Advance(Moment moment)
    {
        var weather = _sky?.Now ?? Loaded.Weather;
        if (weather != Loaded.Weather)
        {
            _state = Loaded with { Weather = weather };
        }
        var zones = Loaded.Zones;
        var (timeOfDay, secondsAStep) = (_clock.TimeOfDay, _clock.SecondsAStep);
        var step = moment.Step;
        foreach (var zone in zones)
        {
            var warning = Loaded.Warnings.FirstOrDefault(going => going.Zone == zone.Id);
            if (warning is not null)
            {
                if (step >= warning.Comes)
                {
                    ComeDown(zone, moment, timeOfDay);
                }
                continue;
            }
            if (Under(zone).Count == 0)
            {
                continue;
            }
            if (moment.Random.Chance(_chance.Within(secondsAStep, zone.Kind, timeOfDay, weather)))
            {
                var sign = _chance.WarningSteps(zone.Kind, secondsAStep);
                var fall = _chance.FallSteps(zone.Kind);
                if (sign + fall == 0)
                {
                    ComeDown(zone, moment, timeOfDay);
                }
                else
                {
                    var going = new Warning(zone.Id, zone.Kind, step, fall > 0 ? step + sign : null, step + sign + fall);
                    _state = Loaded with { Warnings = [.. Loaded.Warnings, going] };
                }
            }
        }
        Stage(moment, timeOfDay);
    }

    /// <summary>The training events: each cracks once one of its trainees comes near it, and comes
    /// down when its crack runs out, once. They draw nothing to go, so the zones draw as they would
    /// without them.</summary>
    private void Stage(Moment moment, double timeOfDay)
    {
        var step = moment.Step;
        foreach (var staged in Events)
        {
            var (warnings, strikes) = (Loaded.Warnings, Loaded.Strikes);
            var warning = warnings.FirstOrDefault(going => going.Zone == staged.Id);
            if (warning is not null)
            {
                if (step >= warning.Comes)
                {
                    ComeDown(staged, moment, timeOfDay, training: true);
                }
                continue;
            }
            var trainees = staged.Trainees;
            var near = _ground.Climbers.Any(climber =>
                (trainees is null || trainees.Contains(climber)) && Nears(staged, _ground.Along(climber)));
            if (near && !strikes.Any(strike => strike.Zone == staged.Id))
            {
                var crack = _chance.CrackSteps(_clock.SecondsAStep);
                var fall = _chance.FallSteps(staged.Kind);
                var cracking = new Warning(staged.Id, staged.Kind, step, fall > 0 ? step + crack : null, step + crack + fall);
                _state = Loaded with { Warnings = [.. warnings, cracking] };
            }
        }
    }

    /// <summary>A training event that's a stretch a known hazard comes down on, or none at all.</summary>
    private static void Check(HazardEvent staged)
    {
        var (from, to, lead) = (staged.From, staged.To, staged.Lead);
        if (!Enum.IsDefined(staged.Kind) || !(from >= 0 && from < to && lead >= 0))
        {
            throw new ArgumentException($"The training event {staged.Id} is no stretch a hazard comes down on");
        }
    }

    /// <summary>Whether <paramref name="along"/> is within a training event's lead of its stretch,
    /// or on it.</summary>
    private static bool Nears(HazardEvent staged, double along) =>
        along >= staged.From - staged.Lead && along <= staged.To + staged.Lead;

    private static bool Holds(HazardZone zone, double along) => along >= zone.From && along <= zone.To;

    /// <summary>Who's in a zone now, in the scenario's order.</summary>
    private List<string> Under(HazardZone zone) =>
        [.. _ground.Climbers.Where(climber => Holds(zone, _ground.Along(climber)))];

    /// <summary>The zone comes down on whoever is in it now, and stops warning. Each it catches is
    /// killed at its odds, drawn only where they aren't nought, or knocked off their feet. A training
    /// event's strike says so.</summary>
    private void ComeDown(HazardZone zone, Moment moment, double timeOfDay, bool training = false)
    {
        var (step, random) = (moment.Step, moment.Random);
        var under = Under(zone);
        var killed = new List<string>();
        foreach (var climber in under)
        {
            var deadly = _chance.Deadly(zone.Kind, _ground.Clipped(climber));
            if (deadly > 0 && random.Chance(deadly))
            {
                killed.Add(climber);
                _ground.Kill(climber, step);
            }
            else
            {
                _ground.Knock(climber, step);
            }
        }
        var strike = new Strike(zone.Id, zone.Kind, step, timeOfDay, under, killed, training ? true : null);
        var (warnings, strikes) = (Loaded.Warnings, Loaded.Strikes);
        _state = Loaded with
        {
            Warnings = [.. warnings.Where(going => going.Zone != zone.Id)],
            Strikes = [.. strikes, strike],
        };
    }

    private HazardSave Loaded => _state ?? throw new ArgumentException("The hazards have no zones: load a state first");

    /// <summary>The hazards' whole state, as saves keep it: the training events are missing from
    /// the saves of builds before them (#209).</summary>
    private sealed record HazardSave(
        HazardWeather Weather,
        IReadOnlyList<HazardZone> Zones,
        IReadOnlyList<HazardEvent>? Events,
        IReadOnlyList<Warning> Warnings,
        IReadOnlyList<Strike> Strikes);
}
