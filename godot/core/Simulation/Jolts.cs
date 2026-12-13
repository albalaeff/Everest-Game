using System.Globalization;
using System.Text.Json;

namespace Everest.Simulation;

/// <summary>
/// The jolts, as a rule of the core (#197): what a climber can't prevent but can read, so that
/// standing still isn't a sure refuge and a rope at every changeover is. Each step someone is in a
/// zone, a gust anywhere on it, a twist on its ladder, a jolt may come, at its rate raised by the
/// sun's warmth (<see cref="DayWarmth"/>: the morning's thermals, the anchors loosening as the ice
/// softens) and by snow and wind. Its first sign comes its <c>Warning</c> first, long enough to stop
/// and brace; then each climber it catches slips at its chance, as unsteady as they are where they
/// stand. A zone nobody is in draws nothing, so the quicker crossing is jolted less, and a section
/// with no zones draws as before.
/// </summary>
public sealed class Jolts : IRule
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "jolts";

    private const double Hour = 3600;

    private readonly JoltSettings _settings;
    private readonly MountainClock _clock;
    private readonly IJoltGround _ground;
    private readonly ISky? _sky;
    private readonly DayWarmth _warmth;
    private JoltSave? _state;

    /// <summary><paramref name="clock"/> is the expedition's, which runs before this in its rules,
    /// and <paramref name="sky"/> the weather of the hour, which runs before it too (#272): without
    /// one, the weather is the scenario's.</summary>
    public Jolts(JoltSettings settings, MountainClock clock, IJoltGround ground, ISky? sky = null)
    {
        _settings = settings;
        _clock = clock;
        _ground = ground;
        _sky = sky;
        _warmth = new DayWarmth(settings.Warmth, settings.Sun);
    }

    public string Name => RuleName;

    /// <summary>A scenario's start state: its weather and zones, with nothing on its way yet.</summary>
    public static JsonElement StartState(JoltStart start)
    {
        if (!Enum.IsDefined(start.Weather))
        {
            throw new ArgumentException($"The jolts don't know the weather {start.Weather}");
        }
        foreach (var (id, kind, from, to) in start.Zones)
        {
            if (!Enum.IsDefined(kind))
            {
                throw new ArgumentException($"The zone {id} is of a jolt the game doesn't know, {kind}");
            }
            if (!(from >= 0 && from < to))
            {
                throw new ArgumentException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"The zone {id} has to run forward along the ground, not {from}–{to} m"));
            }
        }
        return JsonState.From(new JoltSave(start.Weather, start.Zones, [], []));
    }

    public IReadOnlyList<JoltZone> Zones => Loaded.Zones;

    /// <summary>
    /// Brings a jolt of <paramref name="kind"/> on its way to <paramref name="climber"/> between
    /// steps, over the stretch of that kind they're on, a gust's or a lashed ladder's, as if the
    /// chance had on <paramref name="step"/>: it warns its <c>Warning</c> first, and comes on whoever
    /// it catches then. The god mode's (#245), never a rule's. None where no such stretch is under
    /// them, or one is on its way there already: whether it came.
    /// </summary>
    public bool Bring(JoltKind kind, string climber, int step)
    {
        var (zones, warnings) = (Loaded.Zones, Loaded.Warnings);
        var along = _ground.Along(climber);
        var zone = zones.FirstOrDefault(each => each.Kind == kind && along >= each.From && along <= each.To);
        if (zone is null || warnings.Any(coming => coming.Zone == zone.Id))
        {
            return false;
        }
        var steps = (int)Math.Ceiling(_settings.Kinds[kind].Warning / _clock.SecondsAStep);
        var coming = new JoltWarning(zone.Id, kind, step, step + steps);
        _state = Loaded with { Warnings = [.. warnings, coming] };
        return true;
    }

    /// <summary>Calms the mountain between steps, as a scenario with no stretch of theirs has it:
    /// the god mode's, for a long scenario that must run without a chance of its own (#241). No jolt
    /// comes from now on, the ones on their way included, and none can be brought.</summary>
    public void Calm() => _state = Loaded with { Zones = [], Warnings = [] };

    /// <summary>The weather the jolts feel: the weather of the hour, as <c>Weather</c> tells them
    /// (#272).</summary>
    public HazardWeather Weather => Loaded.Weather;

    /// <summary>Changes the weather the jolts feel: <c>Weather</c>'s, as the hour's changes (#272),
    /// and a scenario's.</summary>
    public void ChangeWeather(HazardWeather weather)
    {
        if (!Enum.IsDefined(weather))
        {
            throw new ArgumentException($"The jolts don't know the weather {weather}");
        }
        _state = Loaded with { Weather = weather };
    }

    /// <summary>The jolts on their way now, which haven't come yet.</summary>
    public IReadOnlyList<JoltWarning> Warnings => Loaded.Warnings;

    /// <summary>Every jolt that came, in order: TypeScript's <c>jolts</c>, which C# can't name a
    /// member of a class called <c>Jolts</c>. The save keeps them as <c>jolts</c>.</summary>
    public IReadOnlyList<Jolt> Came => Loaded.Jolts;

    /// <summary>The kind of jolt on its way to a climber, for the page to warn them: a gust coming
    /// over the stretch they're on, or a twist on the ladder they stand on; or none.</summary>
    public JoltKind? ComingTo(string climber)
    {
        var (zones, warnings) = (Loaded.Zones, Loaded.Warnings);
        var zone = zones.FirstOrDefault(each =>
            warnings.Any(warning => warning.Zone == each.Id) && Catches(each, climber));
        return zone?.Kind;
    }

    /// <summary>How many times an hour <paramref name="kind"/> comes on a stretch with someone on
    /// it, at <paramref name="timeOfDay"/> seconds after midnight, in <paramref name="weather"/>.</summary>
    public double PerHour(JoltKind kind, double timeOfDay, HazardWeather weather)
    {
        var odds = _settings.Kinds[kind];
        var warmed = 1 + (odds.Warmth - 1) * _warmth.At(timeOfDay, weather);
        var snow = HazardChance.Snows(weather) ? odds.Snow : 1;
        var wind = HazardChance.Blows(weather) ? odds.Wind : 1;
        return odds.Rate * warmed * snow * wind;
    }

    public void Load(JsonElement state) => _state = JsonState.To<JoltSave>(state);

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
        var (step, random) = (moment.Step, moment.Random);
        foreach (var zone in zones)
        {
            var warning = Loaded.Warnings.FirstOrDefault(coming => coming.Zone == zone.Id);
            if (warning is not null)
            {
                if (step >= warning.Comes)
                {
                    Come(zone, moment, timeOfDay);
                }
                continue;
            }
            if (Caught(zone).Count == 0)
            {
                continue;
            }
            var chance = PerHour(zone.Kind, timeOfDay, weather) * secondsAStep / Hour;
            if (random.Chance(chance))
            {
                var steps = (int)Math.Ceiling(_settings.Kinds[zone.Kind].Warning / secondsAStep);
                if (steps == 0)
                {
                    Come(zone, moment, timeOfDay);
                }
                else
                {
                    var coming = new JoltWarning(zone.Id, zone.Kind, step, step + steps);
                    _state = Loaded with { Warnings = [.. Loaded.Warnings, coming] };
                }
            }
        }
    }

    /// <summary>The jolt comes on whoever it catches now, and stops warning: each slips at its
    /// chance, as unsteady as they are, drawn only where that isn't nought.</summary>
    private void Come(JoltZone zone, Moment moment, double timeOfDay)
    {
        var (step, random) = (moment.Step, moment.Random);
        var caught = Caught(zone);
        var slipped = new List<string>();
        var slip = _settings.Kinds[zone.Kind].Slip;
        foreach (var climber in caught)
        {
            var chance = slip * _ground.Unsteadiness(climber);
            if (chance > 0 && random.Chance(Math.Min(1, chance)))
            {
                slipped.Add(climber);
                _ground.Upset(climber, step);
            }
        }
        var jolt = new Jolt(zone.Id, zone.Kind, step, timeOfDay, caught, slipped);
        var (warnings, jolts) = (Loaded.Warnings, Loaded.Jolts);
        _state = Loaded with
        {
            Warnings = [.. warnings.Where(coming => coming.Zone != zone.Id)],
            Jolts = [.. jolts, jolt],
        };
    }

    /// <summary>Who a zone's jolt catches now, in the scenario's order: anyone on a gust's stretch,
    /// and whoever stands on the ladder a twist is on.</summary>
    private List<string> Caught(JoltZone zone) => [.. _ground.Climbers.Where(climber => Catches(zone, climber))];

    private bool Catches(JoltZone zone, string climber)
    {
        var along = _ground.Along(climber);
        var on = along >= zone.From && along <= zone.To;
        return on && (zone.Kind == JoltKind.Gust || _ground.OnALadder(climber));
    }

    private JoltSave Loaded => _state ?? throw new ArgumentException("The jolts have no zones: load a state first");

    /// <summary>The jolts' whole state, as saves keep it.</summary>
    private sealed record JoltSave(
        HazardWeather Weather,
        IReadOnlyList<JoltZone> Zones,
        IReadOnlyList<JoltWarning> Warnings,
        IReadOnlyList<Jolt> Jolts);
}
