using System;

namespace Everest.Core.Sound;

/// <summary>
/// The clear day the Godot test climbs in (#404), as today's game has one, for what the player hears
/// until the core's weather and snow come (#409): the sun's warmth on the ice by the hour
/// (`DayWarmth`: from 6 h, warmest at 14 h, over at 20 h, `content/facts/hazards.json`), the snow as
/// soft as the sun has warmed it (`SnowSoftness`), how far a boot sinks into the trail's packed snow
/// by it (`Snowpack`: 1 cm frozen to 5 cm at its softest, `technique.trail-sink`), and the wind as
/// it gusts on a clear day (`Gust`).
/// </summary>
public static class ClearDay
{
    /// <summary>The hours the day's warmth starts, peaks and is over.</summary>
    public const double WarmFrom = 6;
    public const double WarmPeak = 14;
    public const double WarmUntil = 20;

    /// <summary>How far a boot sinks into the trail's packed snow, frozen hard and at its softest,
    /// in metres.</summary>
    public const double TrailSinkHard = 0.01;
    public const double TrailSinkSoft = 0.05;

    /// <summary>The wind around which a clear day gusts, and how far the gusts swing.</summary>
    private const double GustMean = 0.12;
    private const double GustSwing = 0.08;

    /// <summary>The sun's warmth on the ice at <paramref name="hour"/>, 0 in the night to 1 at the
    /// warmest hour.</summary>
    public static double Warmth(double hour)
    {
        if (hour <= WarmFrom || hour >= WarmUntil)
        {
            return 0;
        }
        return hour < WarmPeak ? (hour - WarmFrom) / (WarmPeak - WarmFrom) : (WarmUntil - hour) / (WarmUntil - WarmPeak);
    }

    /// <summary>How soft the snow is at <paramref name="hour"/>, 0 frozen hard to 1 at its softest:
    /// as the sun has warmed it.</summary>
    public static double Softness(double hour) => Warmth(hour);

    /// <summary>How far a boot sinks into the trail's packed snow, <paramref name="softness"/> soft,
    /// in metres.</summary>
    public static double TrailSink(double softness) =>
        TrailSinkHard + (TrailSinkSoft - TrailSinkHard) * Math.Clamp(softness, 0, 1);

    /// <summary>The wind's strength <paramref name="elapsed"/> seconds into the picture, 0 to 1: a
    /// few slow waves around a clear day's breeze.</summary>
    public static double Gust(double elapsed)
    {
        var wave =
            0.5 * Math.Sin(0.23 * elapsed) +
            0.33 * Math.Sin(0.61 * elapsed + 1.3) +
            0.17 * Math.Sin(1.7 * elapsed + 0.4);
        return Math.Clamp(GustMean + GustSwing * wave, 0, 1);
    }
}
