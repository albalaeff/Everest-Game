using System;

namespace Everest.Core;

/// <summary>
/// A height over each cell of a square grid laid on the world's (x, z) (#407): row by row up the
/// z axis, each cell's height at its centre, read between the four nearest centres. A cell with no
/// height holds <see cref="Nothing"/>, far below everything, and the grid is that outside itself.
/// </summary>
public class HeightGrid
{
    /// <summary>The height of a cell nothing covers: far under the glacier's lowest ice.</summary>
    public const float Nothing = -1e4f;

    public HeightGrid(double minX, double minZ, double maxX, double maxZ, double cell)
    {
        if (!(cell > 0 && maxX > minX && maxZ > minZ))
        {
            throw new ArgumentException("A height grid needs some ground under it, in cells of some size");
        }
        MinX = minX;
        MinZ = minZ;
        Cell = cell;
        Columns = (int)Math.Ceiling((maxX - minX) / cell);
        Rows = (int)Math.Ceiling((maxZ - minZ) / cell);
        Heights = new float[Columns * Rows];
        Array.Fill(Heights, Nothing);
    }

    public double MinX { get; }
    public double MinZ { get; }
    public double Cell { get; }
    public int Columns { get; }
    public int Rows { get; }

    /// <summary>Each cell's height, a row of <see cref="Columns"/> for each step up the z axis.</summary>
    public float[] Heights { get; }

    /// <summary>The height at a point of the world, between the four nearest cells' centres; where
    /// one of them holds nothing, the nearest cell's own.</summary>
    public double HeightAt(double x, double z)
    {
        var column = (x - MinX) / Cell - 0.5;
        var row = (z - MinZ) / Cell - 0.5;
        var c0 = (int)Math.Floor(column);
        var r0 = (int)Math.Floor(row);
        var (fc, fr) = (column - c0, row - r0);
        var (a, b, c, d) = (At(c0, r0), At(c0 + 1, r0), At(c0, r0 + 1), At(c0 + 1, r0 + 1));
        if (a <= Nothing || b <= Nothing || c <= Nothing || d <= Nothing)
        {
            return At((int)Math.Round(column), (int)Math.Round(row));
        }
        var near = a + (b - a) * fc;
        var far = c + (d - c) * fc;
        return near + (far - near) * fr;
    }

    /// <summary>A cell's height by its column and row; <see cref="Nothing"/> off the grid.</summary>
    public float At(int column, int row) =>
        column < 0 || row < 0 || column >= Columns || row >= Rows ? Nothing : Heights[row * Columns + column];

    /// <summary>The column and the row of the cell a point of the world lies in, maybe off the grid.</summary>
    public (int Column, int Row) CellOf(double x, double z) =>
        ((int)Math.Floor((x - MinX) / Cell), (int)Math.Floor((z - MinZ) / Cell));

    /// <summary>Where a cell's centre is in the world.</summary>
    public (double X, double Z) CentreOf(int column, int row) => (MinX + (column + 0.5) * Cell, MinZ + (row + 0.5) * Cell);
}
