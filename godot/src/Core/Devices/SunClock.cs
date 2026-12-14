using System;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>Where the sun is on the ice: not yet on it, on it and warming it, or on it and the day's
/// warmest past.</summary>
public enum SunState
{
    Cold,
    Warming,
    Cooling,
}

/// <summary>Where the sun is on the ice at an hour: before it, how long until it comes, in whole hours
/// and the minutes over; on it, how warm the ice is, from 0 as it starts to 1 at the day's warmest.</summary>
public readonly record struct SunReading(SunState State, int Hours, int Minutes, double Warmth);

/// <summary>
/// The sun clock (#486, today's <c>SunClock</c>, #194): when the sun comes onto the ice, what a climber
/// leaving at 3 a.m. races, since the warming ice brings the seracs down (route.icefall-lessons).
/// Before the sun, how long until it comes; while it's on the ice, how warm it's grown. Read off the
/// mountain's clock and the hazards' own hours, so the devices say what the hazards do.
/// </summary>
public sealed class SunClock
{
    private const double Hour = 3600;
    private const double Day = 24;

    private readonly WarmthHours _warmth;

    public SunClock(WarmthHours warmth)
    {
        if (!(warmth.From < warmth.Peak && warmth.Peak < warmth.Until))
        {
            throw new ArgumentException($"The day's warmth can't rise from {warmth.From} h to {warmth.Peak} h and end at {warmth.Until} h", nameof(warmth));
        }
        _warmth = warmth;
    }

    /// <summary>When the sun comes onto the ice, in seconds after midnight.</summary>
    public double Sunrise => _warmth.From * Hour;

    /// <summary>Where the sun is on the ice at <paramref name="timeOfDay"/> seconds after midnight.</summary>
    public SunReading At(double timeOfDay)
    {
        var hour = timeOfDay / Hour;
        var (from, peak, until) = (_warmth.From, _warmth.Peak, _warmth.Until);
        if (hour >= from && hour < peak)
        {
            return new SunReading(SunState.Warming, 0, 0, (hour - from) / (peak - from));
        }
        if (hour >= peak && hour < until)
        {
            return new SunReading(SunState.Cooling, 0, 0, (until - hour) / (until - peak));
        }
        var left = (hour < from ? from - hour : Day - hour + from) * 60;
        var whole = (int)Math.Floor(left + 1e-9);
        return new SunReading(SunState.Cold, whole / 60, whole % 60, 0);
    }
}
