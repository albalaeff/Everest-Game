using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Kathmandu;

/// <summary>A house's footprint: its middle, half its size, and the turn of its front about the vertical.
/// Houses of one block may stand wall to wall.</summary>
internal readonly record struct Lot(float X, float Z, float HalfWidth, float HalfDepth, float Yaw, int Block);

/// <summary>The ground already built on, so that new rows leave their alleys open.</summary>
internal sealed class Lots
{
    // Wider than two half diagonals and an alley, so neighbouring cells hold everything in reach.
    private const float Cell = 26;
    private readonly Dictionary<(int, int), List<Lot>> _cells = [];
    internal int Count { get; private set; }
    internal IEnumerable<Lot> All => _cells.Values.SelectMany(c => c);

    private static (int, int) Key(float x, float z) => ((int)MathF.Floor(x / Cell), (int)MathF.Floor(z / Cell));

    internal void Add(Lot lot)
    {
        var key = Key(lot.X, lot.Z);
        if (!_cells.TryGetValue(key, out var cell)) _cells.Add(key, cell = []);
        cell.Add(lot);
        Count++;
    }

    /// <summary>Whether a house fits: an alley's width from every other block, and off its own block's houses.</summary>
    internal bool Free(Lot lot, float alley)
    {
        var (i, j) = Key(lot.X, lot.Z);
        for (int a = i - 1; a <= i + 1; a++)
            for (int b = j - 1; b <= j + 1; b++)
                if (_cells.TryGetValue((a, b), out var cell))
                    foreach (var other in cell)
                        if (Gap(lot, other) < (other.Block == lot.Block ? -.02f : alley)) return false;
        return true;
    }

    /// <summary>How far a point lies outside a footprint. Nought within it.</summary>
    internal static float Outside(Lot lot, float x, float z)
    {
        var (sin, cos) = MathF.SinCos(lot.Yaw);
        float dx = x - lot.X, dz = z - lot.Z;
        float u = MathF.Max(0, MathF.Abs(dx * cos - dz * sin) - lot.HalfWidth), v = MathF.Max(0, MathF.Abs(dx * sin + dz * cos) - lot.HalfDepth);
        return MathF.Sqrt(u * u + v * v);
    }

    /// <summary>The widest straight gap between two footprints along any of their sides. Negative where they overlap.</summary>
    internal static float Gap(Lot a, Lot b)
    {
        float best = float.NegativeInfinity, dx = b.X - a.X, dz = b.Z - a.Z;
        foreach (float yaw in (ReadOnlySpan<float>)[a.Yaw, a.Yaw + MathF.PI / 2, b.Yaw, b.Yaw + MathF.PI / 2])
        {
            var (sin, cos) = MathF.SinCos(yaw);
            float Reach(Lot lot)
            {
                var (s, c) = MathF.SinCos(lot.Yaw - yaw);
                return MathF.Abs(s) * lot.HalfDepth + MathF.Abs(c) * lot.HalfWidth;
            }
            // Along a side: x turns with the yaw, as the houses' own fronts do.
            best = MathF.Max(best, MathF.Abs(dx * cos - dz * sin) - Reach(a) - Reach(b));
        }
        return best;
    }
}
