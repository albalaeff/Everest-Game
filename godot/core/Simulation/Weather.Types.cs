namespace Everest.Simulation;

// The weather's types that other parts of the core read it by, ported ahead of the rule (#399):
// the sky turning, and the weather of the hour. The piece that ports `weather.ts` adds the rest
// here (its days, spells and numbers), and the rule in Weather.cs, which is an ISky, an
// ITurningSky (SnowSoftness.cs) and an IOutdoors (Body/Body.Types.cs).

/// <summary>The sky turning from one weather to the next: how far it has turned, 0 to 1. Steady,
/// it's the weather of the hour both ways, all the way turned.</summary>
public sealed record SkyTurn(HazardWeather From, HazardWeather To, double Share);

/// <summary>The weather of the hour, as the hazards and the jolts read it each step:
/// <c>Weather</c>'s.</summary>
public interface ISky
{
    HazardWeather Now { get; }
}

/// <summary>What kind of day the mountain has (#272): fine, with cloud in the afternoon at most;
/// windy; unsettled, snowing from the afternoon; or stormy, snow in a gale. Fine and windy days are
/// good ones, unsettled and stormy days bad ones, and bad days come in spells.</summary>
public enum DayKind
{
    Fine,
    Windy,
    Unsettled,
    Stormy,
}

/// <summary>The hours, after midnight, a part of a day begins between: drawn from the seed each
/// day.</summary>
public sealed record HourRange(double Min, double Max);

/// <summary>The chance the day after a good day is a bad one, and the day after a bad one.</summary>
public sealed record BadDayChances(double AfterGood, double AfterBad);

/// <summary>When each part of a day begins: the cloud building on an unsettled day, its snow (and a
/// fine day's afternoon cloud), the snow easing to cloud (and a fine day clearing), the wind getting
/// up on a windy day and dropping, a storm breaking and easing to snow.</summary>
public sealed record WeatherHours(
    HourRange Cloud,
    HourRange Snow,
    HourRange Clearing,
    HourRange Wind,
    HourRange Calm,
    HourRange Storm,
    HourRange Easing);

/// <summary>The weather's numbers, from the knowledge base (weather.day-*, weather.*-hour,
/// weather.turn-minutes).</summary>
/// <param name="Bad">The chance the day after a good day is a bad one, and the day after a bad
/// one.</param>
/// <param name="Windy">The share of the good days that are windy.</param>
/// <param name="Stormy">The share of the bad days that are stormy.</param>
/// <param name="Hours">When each part of a day begins.</param>
/// <param name="Turn">How many of the mountain's seconds the sky takes to turn from one weather to
/// the next.</param>
public sealed record WeatherNumbers(BadDayChances Bad, double Windy, double Stormy, WeatherHours Hours, double Turn);

/// <summary>One weather from an hour on: the mountain's seconds since the first day's
/// midnight.</summary>
public sealed record Spell(double From, HazardWeather Weather);

/// <summary>A day as the seed draws it: its kind, and its weathers from midnight, in
/// order.</summary>
public sealed record DrawnDay(DayKind Kind, IReadOnlyList<Spell> Spells);

/// <summary>The weather at any time, past or ahead, as it truly is: what a forecast tries to
/// tell.</summary>
public interface IWeatherTruth
{
    /// <summary>The weather of the hour at <paramref name="seconds"/> since the first day's
    /// midnight.</summary>
    HazardWeather At(double seconds);

    /// <summary>The air, in °C, <paramref name="altitude"/> metres up then, as the sky has
    /// turned.</summary>
    double Air(double seconds, double altitude);

    /// <summary>The wind, in km/h, then, as the sky has turned.</summary>
    double Wind(double seconds);
}

/// <summary>What a scenario sets: the climb's seed, and the weather to hold all climb long, if
/// any.</summary>
public sealed record WeatherStart(double Seed, HazardWeather? Held = null);
