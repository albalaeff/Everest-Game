using System;

namespace Everest.Core;

/// <summary>
/// Whether the mountain's clock moved in a jump to another hour (the benchmark's places, the menu,
/// the walk's and god mode's keys) rather than running on as the climb runs it, even at god mode's
/// fastest: Daylight has the sky's light made anew at once after a jump (#450).
/// </summary>
public static class HourJump
{
    /// <summary>The least move that's a jump, in hours: a minute of the mountain's time.</summary>
    public const double Least = 1.0 / 60;

    /// <summary>True when the clock went from <paramref name="from"/> to <paramref name="to"/>, both
    /// hours of the day, by more than <see cref="Least"/> the short way round.</summary>
    public static bool Between(double from, double to) => Math.Abs(Math.IEEERemainder(to - from, 24)) > Least;
}
