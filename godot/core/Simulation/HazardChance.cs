namespace Everest.Simulation;

/// <summary>
/// How often each kind of hazard goes on a climber under it, by the hour and the weather: its rate
/// in the cold of the night, raised by the sun's warmth as the day goes (<see cref="DayWarmth"/>),
/// and by snow and wind.
/// </summary>
public sealed class HazardChance
{
    private const double Hour = 3600;

    /// <summary>The weathers the hazards know, by the names saves keep them under.</summary>
    private static readonly HashSet<string> Weathers = new(StringComparer.Ordinal)
    {
        "clear",
        "cloud",
        "snow",
        "wind",
        "storm",
    };

    private readonly HazardSettings _settings;
    private readonly DayWarmth _warmth;

    public HazardChance(HazardSettings settings)
    {
        _settings = settings;
        _warmth = new DayWarmth(settings.Warmth, settings.Sun);
    }

    /// <summary>Whether the hazards know a weather, by its name in a scenario or a save: a
    /// <see cref="HazardWeather"/> read from JSON knows only these already.</summary>
    public static bool Knows(string weather) => Weathers.Contains(weather);

    /// <summary>Whether snow falls in a weather: in snow, and in a storm (#272).</summary>
    public static bool Snows(HazardWeather weather) => weather is HazardWeather.Snow or HazardWeather.Storm;

    /// <summary>Whether a strong wind blows in a weather: in a wind, and in a storm (#272).</summary>
    public static bool Blows(HazardWeather weather) => weather is HazardWeather.Wind or HazardWeather.Storm;

    /// <summary>How many times an hour <paramref name="kind"/> goes on a climber under it, at
    /// <paramref name="timeOfDay"/> seconds after midnight, in <paramref name="weather"/>.</summary>
    public double PerHour(HazardKind kind, double timeOfDay, HazardWeather weather)
    {
        var odds = _settings.Kinds[kind];
        var warmed = 1 + (odds.Warmth - 1) * _warmth.At(timeOfDay, weather);
        var snow = Snows(weather) ? odds.Snow : 1;
        var wind = Blows(weather) ? odds.Wind : 1;
        return odds.Rate * warmed * snow * wind;
    }

    /// <summary>How warm the sun has made the ice at <paramref name="timeOfDay"/> seconds after
    /// midnight, in <paramref name="weather"/>: 0 in the cold of the night to 1 at the warmest hour
    /// of a clear day (<see cref="DayWarmth"/>).</summary>
    public double WarmthAt(double timeOfDay, HazardWeather weather) => _warmth.At(timeOfDay, weather);

    /// <summary>The chance <paramref name="kind"/> goes on a climber under it within
    /// <paramref name="seconds"/> of the mountain's time, at that hour and in that weather.</summary>
    public double Within(double seconds, HazardKind kind, double timeOfDay, HazardWeather weather) =>
        PerHour(kind, timeOfDay, weather) * seconds / Hour;

    /// <summary>The chance <paramref name="kind"/> kills a climber it catches, clipped to a rope or
    /// not.</summary>
    public double Deadly(HazardKind kind, bool clipped)
    {
        var odds = _settings.Kinds[kind];
        return clipped ? odds.DeadlyClipped : odds.Deadly;
    }

    /// <summary>How many steps of <paramref name="seconds"/> each <paramref name="kind"/> warns for
    /// before it comes down: 0 for none.</summary>
    public int WarningSteps(HazardKind kind, double seconds) => (int)Math.Ceiling(_settings.Kinds[kind].Warning / seconds);

    /// <summary>How many steps of <paramref name="seconds"/> a training event cracks for before it
    /// comes down.</summary>
    public int CrackSteps(double seconds) => (int)Math.Ceiling(_settings.Training.Crack / seconds);

    /// <summary>How many steps what <paramref name="kind"/> brings down takes to fall once it breaks
    /// off (#229): its fall's seconds of play, life size.</summary>
    public int FallSteps(HazardKind kind) =>
        (int)Math.Ceiling(_settings.Kinds[kind].Fall * SimulationClock.StepsPerSecond - 1e-9);
}
