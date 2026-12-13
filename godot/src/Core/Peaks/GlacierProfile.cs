using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Peaks;

/// <summary>
/// The game's glacier's own surface up the valley, which the walls near the ice count their heights
/// from (<see cref="PeakFit"/>): the route's heights smoothed over a few tens of metres, so the
/// ladders' walls and the crevasses' drops leave no step in the walls beside them, falling away down
/// the valley past Base Camp's end of the ground and climbing on up the Cwm past Camp 1's, as the
/// ground's own surface does (GlacierShape's base). Until the ground is cut by the game itself.
/// </summary>
public sealed class GlacierProfile
{
    /// <summary>How far each side the route's heights are smoothed over, in metres up the valley.</summary>
    private const double Width = 12;

    private const double Step = 1;
    private readonly double _from;
    private readonly double[] _heights;

    /// <param name="points">The route's points: how far up the valley and how high, in metres.</param>
    /// <param name="before">How far the ground runs on below the route's start.</param>
    /// <param name="after">How far it runs on past its end.</param>
    public GlacierProfile(IReadOnlyList<(double Up, double Height)> points, double before, double after)
    {
        var sorted = points.OrderBy(point => point.Up).ToArray();
        var start = sorted[0].Up;
        var end = sorted[^1].Up;
        Start = start - before;
        End = end + after;
        _from = Start - 4 * Width;
        var count = (int)Math.Ceiling((End + 4 * Width - _from) / Step) + 1;
        var raw = new double[count];
        var at = 0;
        for (var i = 0; i < count; i++)
        {
            var up = Math.Clamp(_from + i * Step, start, end);
            while (at < sorted.Length - 2 && sorted[at + 1].Up < up)
            {
                at++;
            }
            var (a, b) = (sorted[at], sorted[Math.Min(at + 1, sorted.Length - 1)]);
            raw[i] = b.Up > a.Up ? a.Height + (b.Height - a.Height) * Math.Clamp((up - a.Up) / (b.Up - a.Up), 0, 1) : a.Height;
        }
        var reach = (int)(3 * Width / Step);
        var weights = Enumerable.Range(-reach, 2 * reach + 1).Select(k => Math.Exp(-0.5 * Math.Pow(k * Step / Width, 2))).ToArray();
        _heights = new double[count];
        for (var i = 0; i < count; i++)
        {
            double sum = 0, total = 0;
            for (var k = -reach; k <= reach; k++)
            {
                var j = Math.Clamp(i + k, 0, count - 1);
                sum += raw[j] * weights[k + reach];
                total += weights[k + reach];
            }
            _heights[i] = sum / total;
        }
    }

    /// <summary>Where the ground starts and ends up the valley, in metres.</summary>
    public double Start { get; }

    public double End { get; }

    /// <summary>The glacier's surface <paramref name="upValley"/> metres up the valley.</summary>
    public double At(double upValley)
    {
        var held = Math.Clamp(upValley, Start, End);
        var index = (held - _from) / Step;
        var low = Math.Clamp((int)index, 0, _heights.Length - 2);
        var share = Math.Clamp(index - low, 0, 1);
        var surface = _heights[low] + (_heights[low + 1] - _heights[low]) * share;
        return surface + Math.Min(upValley - Start, 0) * 0.05 + Math.Max(upValley - End, 0) * 0.07;
    }
}
