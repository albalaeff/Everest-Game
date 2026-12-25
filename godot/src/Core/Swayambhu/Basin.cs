using System;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Swayambhu;

/// <summary>The Kathmandu valley as one sees it from the hill, at its true size: heights from the city's grid of the Copernicus
/// GLO-30 surface model (terrain/kathmandu.bin; credits in KATHMANDU.md), in metres from the platform.</summary>
public sealed class Basin(byte[] grid)
{
    private const int Columns = 216, Rows = 192;
    /// <summary>One cell of the grid in metres, and the platform's own height above the sea.</summary>
    public const float CellX = 164.1f, CellZ = 184.7f, Platform = 1397;
    private const float Column = 84.24f, Row = 93.06f;
    /// <summary>How far the grid reaches in each direction.</summary>
    public const float West = -Column * CellX, East = (Columns - 1 - Column) * CellX, North = -Row * CellZ, South = (Rows - 1 - Row) * CellZ;

    private float At(int column, int row) =>
        BitConverter.ToInt16(grid, 2 * (Math.Clamp(row, 0, Rows - 1) * Columns + Math.Clamp(column, 0, Columns - 1)));

    /// <summary>The surface at a place, smoothed over neighbouring cells: roofs and trees make the raw one rough.</summary>
    public float Height(float x, float z)
    {
        float u = Column + x / CellX, v = Row + z / CellZ;
        int i = (int)Floor(u), j = (int)Floor(v);
        u -= i;
        v -= j;
        Span<float> a = [(1 - u) * (1 - u) * (1 - u) / 6, (3 * u * u * u - 6 * u * u + 4) / 6, (-3 * u * u * u + 3 * u * u + 3 * u + 1) / 6, u * u * u / 6];
        Span<float> b = [(1 - v) * (1 - v) * (1 - v) / 6, (3 * v * v * v - 6 * v * v + 4) / 6, (-3 * v * v * v + 3 * v * v + 3 * v + 1) / 6, v * v * v / 6];
        float y = 0;
        for (int n = 0; n < 4; n++)
            for (int m = 0; m < 4; m++) y += a[m] * b[n] * At(i + m - 1, j + n - 1);
        return y - Platform;
    }

    /// <summary>The same, joined to the hill's foot: level round it, and the valley's own from nine hundred metres on.</summary>
    public float Joined(Vector2 p, Vector2 middle, float reach)
    {
        float t = Math.Clamp((Vector2.Distance(p, middle) - reach) / (900 - reach), 0, 1);
        return float.Lerp(HillPlan.Foot - .4f, Height(p.X, p.Y), t * t * (3 - 2 * t));
    }
}
