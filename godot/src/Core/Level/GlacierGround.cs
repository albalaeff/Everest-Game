using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Everest.Core.Level;

/// <summary>A sheet of ground: points in rows and columns, as the meshes are cut from, each number as
/// the graphics card is handed it (a float). <see cref="Stones"/> is how much of each point is stone:
/// the moraine's rubble, and the walls' rock (<see cref="GlacierShape.Rubble"/>); <see cref="Sides"/>
/// how far to the side of the trail's middle each point is, in metres, the boots' tracks drawn by it,
/// far off away from the trail; <see cref="Sunk"/> how far each point is sunk under the ground it
/// stands for, in metres: the field's edges, tucked under the corridor and under the valley's far sides.</summary>
public sealed class Sheet
{
    public Sheet(int rows, int columns, float offTheTrail)
    {
        Rows = rows;
        Columns = columns;
        Positions = new float[rows * columns * 3];
        Depths = new float[rows * columns];
        Kinds = new float[rows * columns];
        Stones = new float[rows * columns];
        Sides = new float[rows * columns];
        Array.Fill(Sides, offTheTrail);
        Sunk = new float[rows * columns];
    }

    public int Rows { get; }

    public int Columns { get; }

    public float[] Positions { get; }

    public float[] Depths { get; }

    public float[] Kinds { get; }

    public float[] Stones { get; }

    public float[] Sides { get; }

    public float[] Sunk { get; }
}

/// <summary>A piece of a sheet the graphics card is handed as a mesh of its own: the band of its rows
/// from <see cref="From"/> to <see cref="To"/>, and its points' normals and share of the sky, worked
/// out over the whole sheet, so the pieces are lit as one surface.</summary>
public sealed record GroundPiece(Sheet Sheet, int From, int To, float[] Normals, float[] Open)
{
    /// <summary>How many triangles the piece has.</summary>
    public int Triangles => (To - From) * (Sheet.Columns - 1) * 2;

    /// <summary>The piece's triangles, by the sheet's own points, each square of four points as two,
    /// wound as three.js winds them (anticlockwise seen from their front).</summary>
    public int[] Indices()
    {
        var columns = Sheet.Columns;
        var indices = new int[(To - From) * (columns - 1) * 6];
        var next = 0;
        for (var r = From; r < To; r++)
        {
            for (var c = 0; c < columns - 1; c++)
            {
                var a = r * columns + c;
                var b = a + columns;
                indices[next++] = a;
                indices[next++] = a + 1;
                indices[next++] = b;
                indices[next++] = b;
                indices[next++] = a + 1;
                indices[next++] = b + 1;
            }
        }
        return indices;
    }
}

/// <summary>
/// The glacier's ground as meshes, built once when the level loads (`GlacierGround` in
/// src/rendering3d/glacier-ground.ts), without the engine: what Godot is handed. A corridor along the
/// trail, a row for every point of the route's line and finer the nearer the trail, so the walls and
/// the crevasses the climber meets are there to the centimetre; and a field to each side of it,
/// coarser with distance, out to the valley's walls. Each is cut into pieces up the valley, so the
/// graphics card is handed only those in view.
/// </summary>
public sealed class GlacierGround
{
    /// <summary>The corridor's columns: how far apart the first two are, and how much wider each next
    /// gap is, out to the shape's reach.</summary>
    private static readonly (double First, double Wider) Column = (0.3, 1.085);

    /// <summary>The field's: how far apart its rows are up the valley, its first columns, and how much
    /// wider each next gap is; and how far it starts inside the corridor's edge, and under it.</summary>
    private static readonly (double Rows, double First, double Wider, double Overlap, double Under) Field = (1, 1, 1.035, 2, 0.25);

    /// <summary>The flap the field ends in at its outer edge: how far out it goes on and how far under the
    /// ground it dips by there, in metres, so that no sky shows between the field and the far walls'
    /// coarser mesh, which is cut from the same ground and lies over the flap; and how far the field's
    /// two ends hang down.</summary>
    private static readonly (double Out, double Under, double Ends) Flap = (22, 16, 30);

    /// <summary>What a point away from the trail has for its distance to the side of it, in metres.</summary>
    public const float OffTheTrail = 99;

    /// <summary>How many rows a piece of the corridor has, and of the field.</summary>
    private static readonly (int Corridor, int Field) Piece = (64, 48);

    /// <param name="sky">What stands on the ground, which keeps the sky off it (<see cref="SkyShare"/>).</param>
    public GlacierGround(GlacierShape shape, SkyShare? sky = null)
    {
        sky ??= new SkyShare([]);
        Drawn = Cut(shape);
        var pieces = new List<GroundPiece>();
        var sizes = new[] { Piece.Corridor, Piece.Field, Piece.Field };
        // Each sheet's normals and share of the sky on a core of its own: the same numbers, sooner.
        var lit = new (float[] Normals, float[] Open)[Drawn.Sheets.Count];
        Parallel.For(0, lit.Length, at =>
        {
            var sheet = Drawn.Sheets[at];
            lit[at] = (Normals(sheet), sky.Over(sheet.Positions, sheet.Rows, sheet.Columns));
        });
        for (var at = 0; at < Drawn.Sheets.Count; at++)
        {
            var sheet = Drawn.Sheets[at];
            var (normals, open) = lit[at];
            for (var from = 0; from < sheet.Rows - 1; from += sizes[at])
            {
                pieces.Add(new GroundPiece(sheet, from, Math.Min(from + sizes[at], sheet.Rows - 1), normals, open));
            }
        }
        Pieces = pieces;
        var triangles = 0;
        foreach (var piece in pieces)
        {
            triangles += piece.Triangles;
        }
        Triangles = triangles;
    }

    /// <summary>The ground as its meshes draw it, for what stands on it and where the eyes go.</summary>
    public DrawnGround Drawn { get; }

    /// <summary>The meshes: the corridor's pieces, then the left field's and the right field's.</summary>
    public IReadOnlyList<GroundPiece> Pieces { get; }

    /// <summary>How many triangles the ground has in all.</summary>
    public int Triangles { get; }

    /// <summary>The ground cut into the sheets of points its meshes are made of, the corridor and the two
    /// fields, without the meshes: as it will be drawn, for whatever has to stand on it.</summary>
    public static DrawnGround Cut(GlacierShape shape)
    {
        // The three sheets at once, each row by row on the cores free: every point is worked out from
        // the shape alone, so the numbers are the same whichever core works them out.
        var sheets = new Sheet[3];
        Parallel.Invoke(
            () => sheets[0] = Corridor(shape),
            () => sheets[1] = FieldOf(shape, -1),
            () => sheets[2] = FieldOf(shape, 1));
        return new DrawnGround(sheets);
    }

    /// <summary>How far to the side each of the corridor's columns is, left to right.</summary>
    public static IReadOnlyList<double> Sides()
    {
        var right = new List<double>();
        var gap = Column.First;
        for (var side = Column.First; side < GlacierShape.Reach; side += gap)
        {
            right.Add(side);
            gap *= Column.Wider;
        }
        right.Add(GlacierShape.Reach);
        var sides = new List<double>(2 * right.Count + 1);
        for (var at = right.Count - 1; at >= 0; at--)
        {
            sides.Add(-right[at]);
        }
        sides.Add(0);
        sides.AddRange(right);
        return sides;
    }

    /// <summary>The corridor: the route's rows, carried out to each side. No point of a column lies
    /// further down the valley than the one before it, so no wall folds back through itself.</summary>
    private static Sheet Corridor(GlacierShape shape)
    {
        var sides = Sides();
        var columns = sides.Count;
        var sheet = new Sheet(shape.Rows.Count, columns, OffTheTrail);
        var points = new GroundPoint[shape.Rows.Count * columns];
        var kinds = new double[points.Length];
        var stones = new double[points.Length];
        Parallel.For(0, shape.Rows.Count, r =>
        {
            var row = shape.Rows[r];
            for (var c = 0; c < columns; c++)
            {
                var point = shape.Across(row, sides[c]);
                points[r * columns + c] = point;
                kinds[r * columns + c] = shape.Kind(row, sides[c]);
                stones[r * columns + c] = shape.Rubble(row.X, point.X);
            }
        });
        var furthest = new double[columns];
        Array.Fill(furthest, double.PositiveInfinity);
        for (var r = 0; r < shape.Rows.Count; r++)
        {
            for (var c = 0; c < columns; c++)
            {
                var point = points[r * columns + c];
                var z = Math.Min(point.Z, furthest[c]);
                furthest[c] = z;
                Put(sheet, r, c, point with { Z = z }, kinds[r * columns + c], stones[r * columns + c], sides[c]);
            }
        }
        return sheet;
    }

    /// <summary>The field on one side: a grid over the glacier's own ground, its columns further apart
    /// the further from the trail, from just inside the corridor's edge, and just under it there.</summary>
    private static Sheet FieldOf(GlacierShape shape, int way)
    {
        var sides = new List<double>();
        var gap = Field.First;
        for (var side = GlacierShape.Reach - Field.Overlap; side < GlacierShape.HalfWidth; side += gap)
        {
            sides.Add(side);
            gap *= Field.Wider;
        }
        var from = shape.Rows.Count > 0 ? shape.Rows[0].X : 0;
        var to = shape.Rows.Count > 0 ? shape.Rows[^1].X : 0;
        var count = (int)Math.Floor((to - from) / Field.Rows) + 1;
        sides.Add(GlacierShape.HalfWidth);
        sides.Add(GlacierShape.HalfWidth + Flap.Out);
        var sheet = new Sheet(count, sides.Count, OffTheTrail);
        Parallel.For(0, count, r =>
        {
            var upValley = from + r * Field.Rows;
            for (var c = 0; c < sides.Count; c++)
            {
                // The same winding as the corridor's, so the two lie on one another where they meet.
                var x = shape.AsideOf(upValley) + way * sides[c];
                var point = shape.Floor(x, -upValley);
                var flap = c == sides.Count - 1 ? Flap.Under : 0;
                var sunk = c == 0 ? Field.Under : r == 0 || r == count - 1 ? Flap.Ends : flap;
                var column = way > 0 ? c : sides.Count - 1 - c;
                Put(sheet, r, column, point with { Y = point.Y - sunk }, shape.Bare(upValley, x), shape.Rubble(upValley, x));
                sheet.Sunk[r * sheet.Columns + column] = (float)sunk;
            }
        });
        return sheet;
    }

    private static void Put(Sheet sheet, int row, int column, GroundPoint point, double kind, double stone, double side = OffTheTrail)
    {
        var index = row * sheet.Columns + column;
        sheet.Positions[3 * index] = (float)point.X;
        sheet.Positions[3 * index + 1] = (float)point.Y;
        sheet.Positions[3 * index + 2] = (float)point.Z;
        sheet.Depths[index] = (float)point.Depth;
        sheet.Kinds[index] = (float)kind;
        sheet.Stones[index] = (float)stone;
        sheet.Sides[index] = (float)side;
    }

    /// <summary>Each point's normal: the mean of its triangles', weighted by their size. Of the ground the
    /// points stand for, not of the edges sunk under their neighbours: an edge lit as the fold it is
    /// would draw a dark line along the valley's side.</summary>
    public static float[] Normals(Sheet sheet)
    {
        var (rows, columns, positions, sunk) = (sheet.Rows, sheet.Columns, sheet.Positions, sheet.Sunk);
        var normals = new float[positions.Length];
        double Height(int index) => (double)positions[3 * index + 1] + sunk[index];
        void Add(int a, int b, int c)
        {
            double ax = positions[3 * a];
            var ay = Height(a);
            double az = positions[3 * a + 2];
            var ux = positions[3 * b] - ax;
            var uy = Height(b) - ay;
            var uz = positions[3 * b + 2] - az;
            var vx = positions[3 * c] - ax;
            var vy = Height(c) - ay;
            var vz = positions[3 * c + 2] - az;
            var nx = uy * vz - uz * vy;
            var ny = uz * vx - ux * vz;
            var nz = ux * vy - uy * vx;
            foreach (var index in (ReadOnlySpan<int>)[a, b, c])
            {
                normals[3 * index] = (float)(normals[3 * index] + nx);
                normals[3 * index + 1] = (float)(normals[3 * index + 1] + ny);
                normals[3 * index + 2] = (float)(normals[3 * index + 2] + nz);
            }
        }
        for (var r = 0; r < rows - 1; r++)
        {
            for (var c = 0; c < columns - 1; c++)
            {
                var a = r * columns + c;
                var b = a + columns;
                Add(a, a + 1, b);
                Add(b, a + 1, b + 1);
            }
        }
        for (var index = 0; index < normals.Length; index += 3)
        {
            double x = normals[index];
            double y = normals[index + 1];
            double z = normals[index + 2];
            var length = V8.Hypot(x, y, z);
            if (length == 0)
            {
                length = 1;
            }
            normals[index] = (float)(x / length);
            normals[index + 1] = (float)(y / length);
            normals[index + 2] = (float)(z / length);
        }
        return normals;
    }
}
