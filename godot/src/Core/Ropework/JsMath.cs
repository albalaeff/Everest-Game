using System;

namespace Everest.Core.Ropework;

/// <summary>What today's game reads off V8's <c>Math</c> that .NET's works out a little otherwise, for a
/// fall to go here as it does there step for step (#455).</summary>
internal static class JsMath
{
    /// <summary>The square root of the sum of two squares, as V8's <c>Math.hypot</c> works it out: each
    /// over the larger, summed with Kahan's compensation.</summary>
    public static double Hypot(double a, double b)
    {
        var (x, y) = (Math.Abs(a), Math.Abs(b));
        var max = Math.Max(x, y);
        if (double.IsPositiveInfinity(max))
        {
            return double.PositiveInfinity;
        }
        if (double.IsNaN(a) || double.IsNaN(b))
        {
            return double.NaN;
        }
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
            compensation = (preliminary - sum) - summand;
            sum = preliminary;
        }
        return Math.Sqrt(sum) * max;
    }
}
