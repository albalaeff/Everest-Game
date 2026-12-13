using System;

namespace Everest.Core;

/// <summary>
/// How the trail winds across the glacier, as today's game winds it (`Trail` in
/// src/rendering3d/trail.ts): its centre is <see cref="Aside"/> metres to the right of the valley's
/// axis, <c>x</c> metres up it. The snow's prints are kept on a map that follows the trail
/// (<see cref="PrintMap"/>): a point of it is <c>u</c> metres to the right of the trail's centre
/// and <c>v</c> metres up the valley, so the map is as narrow as the trail however it winds.
/// </summary>
public sealed class TrailShape
{
    /// <summary>The bends: how long each is along the valley, how far it swings, where it starts.</summary>
    private static readonly (double Length, double Swing, double Start)[] Bends = [(210, 10, 3.1), (47, 1.1, 2.3)];

    /// <summary>How far from a camp's end the bends reach their full swing.</summary>
    private const double EaseIn = 40;

    public TrailShape(double span)
    {
        Span = span;
    }

    /// <summary>How far across the physics' plane the route runs, in metres.</summary>
    public double Span { get; }

    /// <summary>How far to the right of the valley's axis the trail's centre is, <paramref name="x"/> metres up it.</summary>
    public double Aside(double x)
    {
        var aside = 0.0;
        foreach (var (length, swing, start) in Bends)
        {
            aside += swing * Math.Sin(2 * Math.PI * x / length + start);
        }
        return aside * Eased(x);
    }

    /// <summary>How much the trail goes to the right for each metre up the valley.</summary>
    public double Drift(double x)
    {
        const double step = 0.25;
        return (Aside(x + step) - Aside(x - step)) / (2 * step);
    }

    /// <summary>Where a point of the world (<paramref name="x"/>, <paramref name="z"/>) is on the trail's map.</summary>
    public (double U, double V) ToMap(double x, double z) => (x - Aside(-z), -z);

    /// <summary>Where a point of the trail's map is in the world.</summary>
    public (double X, double Z) FromMap(double u, double v) => (u + Aside(v), -v);

    private double Eased(double x)
    {
        var fromEnd = Math.Min(x, Span - x);
        var share = Math.Clamp(fromEnd / EaseIn, 0, 1);
        return share * share * (3 - 2 * share);
    }
}
