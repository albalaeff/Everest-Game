using System.Globalization;

namespace Everest.Simulation;

/// <summary>The day's warmth, in hours of the day: it starts to warm the ice <c>From</c>, is
/// warmest at <c>Peak</c>, and is over <c>Until</c>.</summary>
public sealed record WarmthHours(double From, double Peak, double Until);

/// <summary>How much of the sun's warmth reaches the ice under cloud, and while snow falls, in a
/// storm too (#272): a share.</summary>
public sealed record SunShares(double Cloud, double Snow);

/// <summary>
/// The sun's warmth on the ice at an hour and in a weather, 0 in the night to 1 at the warmest
/// hour of a clear day: what makes the seracs fall more often (<see cref="HazardChance"/>), the
/// thermals blow and the ladders' anchors loosen (<c>Jolts</c>, #197). It rises in a line from
/// <c>From</c> to <c>Peak</c> and falls in one to <c>Until</c>, so it needs nothing but the four
/// operations (docs/conventions/simulation-core.md → The same result).
/// </summary>
public sealed class DayWarmth
{
    private const double Hour = 3600;

    private readonly WarmthHours _hours;
    private readonly SunShares _sun;

    public DayWarmth(WarmthHours hours, SunShares sun)
    {
        var (from, peak, until) = (hours.From, hours.Peak, hours.Until);
        if (!(from < peak && peak < until))
        {
            throw new ArgumentException(string.Create(
                CultureInfo.InvariantCulture,
                $"The day's warmth can't rise from {from} h to {peak} h and end at {until} h"));
        }
        _hours = hours;
        _sun = sun;
    }

    /// <summary>The warmth on the ice at <paramref name="timeOfDay"/> seconds after midnight, in
    /// <paramref name="weather"/>.</summary>
    public double At(double timeOfDay, HazardWeather weather) => OfTheDay(timeOfDay) * SunIn(weather);

    /// <summary>The day's warmth at a time of day: 0 in the night, 1 at its peak.</summary>
    private double OfTheDay(double timeOfDay)
    {
        var hour = timeOfDay / Hour;
        var (from, peak, until) = (_hours.From, _hours.Peak, _hours.Until);
        if (hour <= from || hour >= until)
        {
            return 0;
        }
        return hour < peak ? (hour - from) / (peak - from) : (until - hour) / (until - peak);
    }

    /// <summary>How much of the sun's warmth reaches the ice in a weather.</summary>
    private double SunIn(HazardWeather weather) => weather switch
    {
        HazardWeather.Cloud => _sun.Cloud,
        HazardWeather.Snow or HazardWeather.Storm => _sun.Snow,
        _ => 1,
    };
}
