using System;
using Everest.Core.Climbers;

namespace Everest.Core.Ropes;

/// <summary>
/// What today's game's numbers do that C#'s don't by themselves (#453), so the ropes hang here as
/// they hang there, to the last digits: JavaScript's <c>Math.hypot</c>, which V8 works out scaled by
/// the largest and summed with Kahan's compensation, not as the plain root of the squares; and
/// three.js's way of making a vector a metre long, which multiplies by one over the length rather
/// than dividing by it.
/// </summary>
public static class Js
{
    /// <summary>V8's <c>Math.hypot(x, y)</c>.</summary>
    public static double Hypot(double x, double y)
    {
        var ax = Math.Abs(x);
        var ay = Math.Abs(y);
        if (double.IsNaN(x) || double.IsNaN(y))
        {
            return double.IsInfinity(ax) || double.IsInfinity(ay) ? double.PositiveInfinity : double.NaN;
        }
        var max = Math.Max(ax, ay);
        if (double.IsPositiveInfinity(max))
        {
            return double.PositiveInfinity;
        }
        if (max == 0)
        {
            return 0;
        }
        var sum = 0.0;
        var compensation = 0.0;
        Add(ax / max, ref sum, ref compensation);
        Add(ay / max, ref sum, ref compensation);
        return Math.Sqrt(sum) * max;
    }

    /// <summary>V8's <c>Math.hypot(x, y, z)</c>.</summary>
    public static double Hypot(double x, double y, double z)
    {
        var ax = Math.Abs(x);
        var ay = Math.Abs(y);
        var az = Math.Abs(z);
        if (double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(z))
        {
            return double.IsInfinity(ax) || double.IsInfinity(ay) || double.IsInfinity(az) ? double.PositiveInfinity : double.NaN;
        }
        var max = Math.Max(ax, Math.Max(ay, az));
        if (double.IsPositiveInfinity(max))
        {
            return double.PositiveInfinity;
        }
        if (max == 0)
        {
            return 0;
        }
        var sum = 0.0;
        var compensation = 0.0;
        Add(ax / max, ref sum, ref compensation);
        Add(ay / max, ref sum, ref compensation);
        Add(az / max, ref sum, ref compensation);
        return Math.Sqrt(sum) * max;
    }

    /// <summary>three.js's <c>normalize()</c>: times one over the length, a nought vector left nought.</summary>
    public static V3 Normalize(V3 way)
    {
        var length = way.Length;
        return way * (1 / (length == 0 ? 1 : length));
    }

    /// <summary>three.js's <c>divideScalar</c>: times one over the number.</summary>
    public static V3 Divide(V3 way, double by) => way * (1 / by);

    /// <summary>three.js's <c>Math.round</c>-free <c>clamp</c>: <c>Math.min(Math.max(x, low), high)</c>.</summary>
    public static double Clamp(double x, double low, double high) => Math.Min(Math.Max(x, low), high);

    private static void Add(double n, ref double sum, ref double compensation)
    {
        var summand = n * n - compensation;
        var preliminary = sum + summand;
        compensation = preliminary - sum - summand;
        sum = preliminary;
    }
}
