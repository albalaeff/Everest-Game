using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core;

/// <summary>
/// What a run of frames took, as `scripts/frame-times.js` reports today's game: the median and
/// the worst frame, the 95th and 99th percentiles, and how many frames missed a budget.
/// </summary>
public sealed class FrameStats
{
    /// <summary>A frame due at 60 frames a second.</summary>
    public const double SixtyFps = 1000.0 / 60.0;

    /// <summary>The Godot test's budget for a frame (#393): done within 13 ms, room to spare
    /// under 60 frames a second.</summary>
    public const double Budget = 13.0;

    public int Count { get; }
    public double Median { get; }
    public double P95 { get; }
    public double P99 { get; }
    public double Worst { get; }
    public double Mean { get; }

    /// <summary>Frames over <see cref="Budget"/>, and over a 60th of a second.</summary>
    public int OverBudget { get; }
    public int Late { get; }

    public FrameStats(IEnumerable<double> milliseconds)
    {
        var sorted = milliseconds.Where(double.IsFinite).OrderBy(m => m).ToArray();
        Count = sorted.Length;
        if (Count == 0)
        {
            return;
        }
        Median = Percentile(sorted, 0.5);
        P95 = Percentile(sorted, 0.95);
        P99 = Percentile(sorted, 0.99);
        Worst = sorted[^1];
        Mean = sorted.Average();
        OverBudget = sorted.Count(m => m > Budget);
        Late = sorted.Count(m => m > SixtyFps);
    }

    /// <summary>The value below which <paramref name="share"/> of the sorted values lie, read
    /// between the two nearest.</summary>
    public static double Percentile(IReadOnlyList<double> sorted, double share)
    {
        if (sorted.Count == 0)
        {
            return 0;
        }
        var at = Math.Clamp(share, 0, 1) * (sorted.Count - 1);
        var below = (int)Math.Floor(at);
        var above = Math.Min(below + 1, sorted.Count - 1);
        return sorted[below] + (sorted[above] - sorted[below]) * (at - below);
    }
}
