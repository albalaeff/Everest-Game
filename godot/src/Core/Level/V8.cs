using System;

namespace Everest.Core.Level;

/// <summary>
/// What V8 works out its own way that the level's generator leans on, so the Godot game builds
/// today's glacier to the last digit wherever it can: <c>Math.hypot</c>, which V8 sums with Kahan's
/// compensation over the numbers scaled by the largest, where C#'s <see cref="Math.Sqrt"/> of the
/// squares rounds otherwise.
/// </summary>
public static class V8
{
    /// <summary>V8's <c>Math.hypot(a, b)</c>.</summary>
    public static double Hypot(double a, double b)
    {
        var (x, y) = (Math.Abs(a), Math.Abs(b));
        if (double.IsInfinity(x) || double.IsInfinity(y))
        {
            return double.PositiveInfinity;
        }
        if (double.IsNaN(x) || double.IsNaN(y))
        {
            return double.NaN;
        }
        var max = Math.Max(x, y);
        if (max == 0)
        {
            return 0;
        }
        var sum = 0.0;
        var compensation = 0.0;
        foreach (var value in (ReadOnlySpan<double>)[x, y])
        {
            var n = value / max;
            var summand = n * n - compensation;
            var preliminary = sum + summand;
            compensation = preliminary - sum - summand;
            sum = preliminary;
        }
        return Math.Sqrt(sum) * max;
    }

    /// <summary>V8's <c>Math.hypot(a, b, c)</c>.</summary>
    public static double Hypot(double a, double b, double c)
    {
        var (x, y, z) = (Math.Abs(a), Math.Abs(b), Math.Abs(c));
        if (double.IsInfinity(x) || double.IsInfinity(y) || double.IsInfinity(z))
        {
            return double.PositiveInfinity;
        }
        if (double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(z))
        {
            return double.NaN;
        }
        var max = Math.Max(x, Math.Max(y, z));
        if (max == 0)
        {
            return 0;
        }
        var sum = 0.0;
        var compensation = 0.0;
        foreach (var value in (ReadOnlySpan<double>)[x, y, z])
        {
            var n = value / max;
            var summand = n * n - compensation;
            var preliminary = sum + summand;
            compensation = preliminary - sum - summand;
            sum = preliminary;
        }
        return Math.Sqrt(sum) * max;
    }
}
