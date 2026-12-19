using System;
using System.Collections.Generic;

namespace Everest.Core.Level;

/// <summary>Interpolated attributes of the top triangle, in the same units as ground.gdshader.
/// A missing sheet has no upward face. Depth here is a crevasse, not loose snow.</summary>
public readonly record struct GroundSkin(double Kind, double Stones, double Depth, double Up)
{
    public double Cover => Up <= 0.5 || Depth >= 0.3 ? 0
        : 1 - FieldNoise.Smooth(0, 0.5, Math.Max(Kind, Stones));
}

/// <summary>
/// The glacier's ground as the graphics card draws it (`DrawnGround` in
/// src/rendering3d/glacier-ground.ts): the sheets' points, and between each four of them the two
/// triangles its meshes have there (<see cref="GlacierGround"/>). A body stands on that, and the eyes
/// must never go under it. The shape's own height (<see cref="GlacierShape.HeightAt"/>) is only near
/// it: beside the route's walls and crevasses the corridor's rows are carried up and down the valley (a
/// face's facets, the flow's bow, a crevasse closing), and a slab's riser is drawn as a slope from one
/// point to the next, so the two are metres apart in places.
/// </summary>
/// <param name="sheets">The corridor along the trail, then the field to its left and the field to its right.</param>
public sealed class DrawnGround(IReadOnlyList<Sheet> sheets)
{
    /// <summary>How many columns to each side of the one a point is found in are looked in: a row carried
    /// along the valley stands its points a little across from the row's own, as the trail winds.</summary>
    private const int Around = 2;

    /// <summary>How many times the row and the column a point is in are found again, each from the other.</summary>
    private const int Settling = 3;

    public IReadOnlyList<Sheet> Sheets { get; } = sheets;

    /// <summary>How high the ground is drawn at a point of the world: the top of the triangles over it, of
    /// every sheet; −∞ off them all.</summary>
    public double HeightAt(double x, double z) => Top(x, z, false, out _);

    public GroundSkin SurfaceAt(double x, double z)
    {
        Top(x, z, true, out var surface);
        return surface;
    }

    private double Top(double x, double z, bool sample, out GroundSkin surface)
    {
        surface = default;
        var top = double.NegativeInfinity;
        foreach (var sheet in Sheets)
        {
            Over(sheet, x, z, sample, ref top, ref surface);
        }
        return top;
    }

    /// <summary>
    /// The top of a sheet's triangles over a point, −∞ if none is. A sheet's points go up the valley row
    /// by row, and no point of a column lies further down it than the one before (−z), and across it
    /// column by column within a row (+x): the point's row is found by halving a column, its column by
    /// halving that row, each again from the other, and the triangles looked through in the squares
    /// round there, as far as the rows are carried along the valley.
    /// </summary>
    private static void Over(Sheet sheet, double x, double z, bool sample, ref double top, ref GroundSkin surface)
    {
        var (rows, columns, positions) = (sheet.Rows, sheet.Columns, sheet.Positions);
        if (rows < 2 || columns < 2)
        {
            return;
        }
        // The last row of a column whose point lies no further up the valley than `z`: −1 if every one does.
        int RowIn(int column)
        {
            var low = -1;
            var high = rows;
            while (high - low > 1)
            {
                var middle = (low + high) >> 1;
                if (positions[3 * (middle * columns + column) + 2] >= z)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }
            return low;
        }
        // The last column of a row whose point lies no further right than `x`: −1 if every one does.
        int ColumnIn(int row)
        {
            var low = -1;
            var high = columns;
            while (high - low > 1)
            {
                var middle = (low + high) >> 1;
                if (positions[3 * (row * columns + middle)] <= x)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }
            return low;
        }
        var lastRow = rows - 2;
        var lastColumn = columns - 2;
        static int Clamp(int value, int most) => Math.Min(Math.Max(value, 0), most);
        var column = columns >> 1;
        for (var settling = 0; settling < Settling; settling++)
        {
            column = Clamp(ColumnIn(Clamp(RowIn(column), lastRow)), lastColumn);
        }
        for (var c = Math.Max(column - Around, 0); c <= Math.Min(column + Around, lastColumn); c++)
        {
            var left = RowIn(c);
            var right = RowIn(c + 1);
            var from = Math.Max(Math.Min(left, right) - 1, 0);
            var to = Math.Min(Math.Max(left, right) + 1, lastRow);
            for (var r = from; r <= to; r++)
            {
                var a = r * columns + c;
                var b = a + columns;
                // The square's two triangles, as the meshes cut it.
                Within(sheet, a, a + 1, b, x, z, sample, ref top, ref surface);
                Within(sheet, b, a + 1, b + 1, x, z, sample, ref top, ref surface);
            }
        }
    }

    private static void Within(Sheet sheet, int a, int b, int c, double x, double z,
        bool sample, ref double top, ref GroundSkin surface)
    {
        var positions = sheet.Positions;
        double ax = positions[3 * a];
        double az = positions[3 * a + 2];
        double bx = positions[3 * b];
        double bz = positions[3 * b + 2];
        double cx = positions[3 * c];
        double cz = positions[3 * c + 2];
        var area = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
        if (Math.Abs(area) < 1e-9)
        {
            return;
        }
        var u = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / area;
        var v = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / area;
        var w = 1 - u - v;
        const double edge = -1e-7;
        if (u < edge || v < edge || w < edge)
        {
            return;
        }
        double ay = positions[3 * a + 1];
        double by = positions[3 * b + 1];
        double cy = positions[3 * c + 1];
        var height = u * ay + v * by + w * cy;
        if (height <= top)
        {
            return;
        }
        top = height;
        if (sample)
        {
            double At(float[] values) => u * values[a] + v * values[b] + w * values[c];
            var nx = (by - ay) * (cz - az) - (bz - az) * (cy - ay);
            var nz = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
            var up = Math.Abs(area) / Math.Sqrt(nx * nx + area * area + nz * nz);
            surface = new GroundSkin(At(sheet.Kinds), At(sheet.Stones), At(sheet.Depths), up);
        }
    }
}
