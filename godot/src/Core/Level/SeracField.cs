using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Level;

/// <summary>A tower of ice standing on the glacier: where its foot is, how big it is each way, how it's
/// turned and how it leans, which of the shapes it is, and whether it's near enough to the trail to be
/// drawn in full.</summary>
public sealed record Serac(
    double X, double Y, double Z, double Width, double Height, double Depth, double Turn, double Lean, int Shape, bool Near)
    : IStanding
{
    /// <summary>The tower's place in the world as three.js composes it: its shape, a unit block, stretched
    /// by its size, turned by its lean about x (six tenths of it), its turn about y and its lean about z
    /// (Euler order YXZ), and moved to its foot. Column by column, x, y and z axes then the place:
    /// twelve numbers.</summary>
    public double[] Matrix()
    {
        // The turn as a quaternion, as three.js's Quaternion.setFromEuler takes "YXZ".
        var (c1, s1) = (Math.Cos(Lean * 0.6 / 2), Math.Sin(Lean * 0.6 / 2));
        var (c2, s2) = (Math.Cos(Turn / 2), Math.Sin(Turn / 2));
        var (c3, s3) = (Math.Cos(Lean / 2), Math.Sin(Lean / 2));
        var qx = s1 * c2 * c3 + c1 * s2 * s3;
        var qy = c1 * s2 * c3 - s1 * c2 * s3;
        var qz = c1 * c2 * s3 - s1 * s2 * c3;
        var qw = c1 * c2 * c3 + s1 * s2 * s3;
        // Matrix4.compose.
        var (x2, y2, z2) = (qx + qx, qy + qy, qz + qz);
        var (xx, xy, xz) = (qx * x2, qx * y2, qx * z2);
        var (yy, yz, zz) = (qy * y2, qy * z2, qz * z2);
        var (wx, wy, wz) = (qw * x2, qw * y2, qw * z2);
        return
        [
            (1 - (yy + zz)) * Width, (xy + wz) * Width, (xz - wy) * Width,
            (xy - wz) * Height, (1 - (xx + zz)) * Height, (yz + wx) * Height,
            (xz + wy) * Depth, (yz - wx) * Depth, (1 - (xx + yy)) * Depth,
            X, Y, Z,
        ];
    }
}

/// <summary>One of the towers' shapes: a block a unit wide, deep and tall, its foot at the origin, as the
/// graphics card is handed it: its points, their normals (sharp where it broke) and how much of the sky
/// each sees, and its triangles, wound as three.js winds them.</summary>
public sealed record SeracShape(float[] Positions, float[] Normals, float[] Open, int[] Indices)
{
    public int Points => Positions.Length / 3;

    public int Triangles => Indices.Length / 3;
}

/// <summary>
/// The seracs (`SeracField` in src/rendering3d/serac-field.ts): the towers and blocks of ice the glacier
/// breaks into as it falls, standing all over it. Small jumbled blocks in the Popcorn, towers as tall as
/// a house in the maze and the Upper Icefall, none on the moraine or the Cwm's snow. Where each stands is
/// the level's, by its seed, and never on the trail nor over a crevasse the trail crosses. A few shapes,
/// each cut from a block by fractures as ice cleaves, are drawn many times over, turned and stretched,
/// so hundreds of towers cost the graphics card a handful of meshes (#311). Without the engine: where
/// they stand, and the shapes.
/// </summary>
public static class SeracField
{
    /// <summary>How many shapes there are, and how finely each is cut near the trail and far from it.</summary>
    public const int ShapeCount = 12;
    public static readonly (int Across, int Up, int Deep) Fine = (6, 9, 6);
    public static readonly (int Across, int Up, int Deep) Coarse = (3, 4, 3);

    /// <summary>The grid the towers are scattered on, in metres, one at most to a square.</summary>
    private const double Grid = 6;

    /// <summary>How far from the trail a tower is still drawn in full, and how long a stretch of the valley
    /// shares a mesh, in metres.</summary>
    public const double NearReach = 70;
    public const double Band = 90;

    /// <summary>How far the trail's edge stays clear of a tower's side, in metres.</summary>
    private const double Clear = 2.4;

    /// <summary>The edges of a tower sharper than this, in radians, are drawn as edges: where it broke.</summary>
    private const double Crease = 0.62;

    /// <summary>A tower this tall has blocks fallen from it lying round its foot, in metres; and how big the
    /// biggest of them is beside it.</summary>
    private static readonly (double From, double Share) Sheds = (3.5, 0.3);

    /// <summary>How far inside the ice's edge the outermost towers stand, in metres; and how much of a
    /// tower's half-width stands clear of the glacier's own crevasses: the rest may overhang one.</summary>
    private const double Inside = 8;
    private const double Footing = 0.3;

    /// <summary>Where a tower whose own spot is over a crevasse may stand instead, up or down the valley,
    /// in half-widths of it, the nearest first.</summary>
    private static readonly double[] Shifts = [0, 0.8, 1.6];

    /// <summary>A tower stands among its like: where the part's tallest are no less than this share of its
    /// own square's.</summary>
    private const double Among = 0.8;

    /// <summary>The rows the towers stand in (#366): how tall a part's towers must be for some of them to
    /// stand in rows, and for all; how far up the flow from a slab's lower edge a row stands, and from
    /// where the slab's top is clear, in metres; how likely a tower is along a row and behind it, against
    /// anywhere in the Popcorn; and how far askew of its row a tower stands, in radians.</summary>
    private static readonly (double From, double All, double Lip, double Clear, double Along, double Behind, double Askew) Rows =
        (7, 12, 2.5, 7, 4.5, 0.12, 0.8);

    /// <summary>Where the towers stand: one square of the grid at a time, by the level's seed.</summary>
    public static IReadOnlyList<Serac> Stand(GlacierShape shape, double seed)
    {
        var noise = new FieldNoise(seed + 77);
        var from = (shape.Rows.Count > 0 ? shape.Rows[0].X : 0) + 20;
        var to = (shape.Rows.Count > 0 ? shape.Rows[^1].X : 0) - 20;
        var seracs = new List<Serac>();
        const double wide = GlacierShape.HalfWidth;
        for (var row = (int)Math.Floor(from / Grid); row * Grid < to; row++)
        {
            for (var column = (int)Math.Floor(-wide / Grid); column * Grid < wide; column++)
            {
                var square = (row + 0.15 + 0.7 * noise.Corner(column, row, 1)) * Grid;
                var x = (column + 0.15 + 0.7 * noise.Corner(column, row, 2)) * Grid;
                var tallest = shape.Towers(square);
                if (tallest < 0.5 || shape.Valley.Outside(x, square) > -Inside)
                {
                    continue;
                }
                // Where the ice breaks into slabs, its towers stand in rows along the slabs' lower edges,
                // where they break off, the treads behind them clear; the Popcorn's small blocks lie anywhere.
                var rows = FieldNoise.Smooth(Rows.From, Rows.All, tallest);
                var lip = 1 - FieldNoise.Smooth(Rows.Lip, Rows.Clear, shape.SlabAt(x, -square).Below);
                var patch = noise.Fractal(x / 60, square / 60, 2, 3);
                var chance = Math.Min(tallest / 9, 1)
                    * (0.1 + 1.2 * patch + 0.5 * rows)
                    * (1 - rows + rows * (Rows.Behind + Rows.Along * lip));
                if (noise.Corner(column, row, 4) > chance)
                {
                    continue;
                }
                var share = noise.Corner(column, row, 5);
                var height = tallest * (0.22 + 0.78 * Math.Pow(share, 2.2));
                var width = Math.Min(Math.Max(height * (0.45 + 0.5 * noise.Corner(column, row, 6)), 1.6), Grid * 1.7);
                var depth = width * (0.7 + 0.6 * noise.Corner(column, row, 7));
                var half = Math.Max(width, depth) * 0.6;
                // A tower stands at the lip of the glacier's own crevasse, not in it: where its square has a
                // crevasse under it, the tower stands a little up or down the valley, on the slab beside.
                bool Stands(double at) =>
                    shape.Towers(at) >= tallest * Among
                    && shape.Valley.Outside(x, at) <= -Inside
                    && Math.Abs(x - shape.AsideOf(at)) >= half + Clear
                    && !shape.Crossed(x, -at, half)
                    && !shape.Open(x, -at, half * Footing);
                double? found = null;
                foreach (var shift in Shifts)
                {
                    if (Stands(square + shift * half))
                    {
                        found = square + shift * half;
                        break;
                    }
                }
                if (found is not { } upValley)
                {
                    continue;
                }
                var reach = Math.Abs(x - shape.AsideOf(upValley));
                double Lowest(double dx, double dz)
                {
                    var ground = shape.Floor(x + dx, dz - upValley);
                    return ground.Y + ground.Depth;
                }
                var foot = Math.Min(
                    Math.Min(Math.Min(Lowest(0, 0), Lowest(half, 0)), Math.Min(Lowest(-half, 0), Lowest(0, half))),
                    Lowest(0, -half));
                seracs.Add(new Serac(
                    x,
                    foot - 0.12 * height,
                    -upValley,
                    width,
                    height * 1.12,
                    depth,
                    // A tower in a row stands along the break it came off, either face to the valley.
                    noise.Corner(column, row, 8) * Math.PI * 2 * (1 - rows)
                        + rows * ((noise.Corner(column, row, 8) - 0.5) * Rows.Askew
                            + Simulation.JsMath.Round(noise.Corner(column, row, 11)) * Math.PI),
                    (noise.Corner(column, row, 9) - 0.5) * 0.24,
                    (int)Math.Floor(noise.Corner(column, row, 10) * ShapeCount),
                    reach < NearReach));
                if (height < Sheds.From || reach > NearReach)
                {
                    continue;
                }
                // The blocks that have come off it, lying where they fell, tipped any way.
                for (var block = 0; block < 2; block++)
                {
                    var layer = 20 + block * 5;
                    var round = noise.Corner(column, row, layer) * Math.PI * 2;
                    var off = half + 0.4 + noise.Corner(column, row, layer + 1) * height * 0.5;
                    var blockX = x + Math.Cos(round) * off;
                    var blockUp = upValley + Math.Sin(round) * off;
                    var size = Math.Min(height * Sheds.Share * (0.35 + 0.65 * noise.Corner(column, row, layer + 2)), 2.6);
                    if (Math.Abs(blockX - shape.AsideOf(blockUp)) < size + Clear
                        || shape.Valley.Outside(blockX, blockUp) > -size
                        || shape.Crossed(blockX, -blockUp, size)
                        || shape.Open(blockX, -blockUp, 0))
                    {
                        continue;
                    }
                    seracs.Add(new Serac(
                        blockX,
                        shape.Floor(blockX, -blockUp).Y - 0.3 * size,
                        -blockUp,
                        size * (1 + 0.8 * noise.Corner(column, row, layer + 3)),
                        size,
                        size * (0.8 + 0.6 * noise.Corner(column, row, layer + 4)),
                        round * 3,
                        (noise.Corner(column, row, layer + 3) - 0.5) * 1.1,
                        (int)Math.Floor(noise.Corner(column, row, layer + 4) * ShapeCount),
                        false));
                }
            }
        }
        return seracs;
    }

    /// <summary>The shapes: each a block a unit wide, deep and tall, its foot at the origin, cut by
    /// fractures and worn.</summary>
    public static IReadOnlyList<SeracShape> Shapes(double seed, (int Across, int Up, int Deep) cuts) =>
        [.. Enumerable.Range(0, ShapeCount).AsParallel().AsOrdered().Select(index => ShapeOf(new FieldNoise(seed + 100 + index), cuts))];

    /// <summary>
    /// A block of ice: a box cut down by fracture planes, most of them near upright as ice cleaves, under
    /// a slanted top. One in three stands as a block, flat-topped; one as a spire; one as a fin, thin one
    /// way. Each is melted in at its foot on the side the sun works on, some are split down from the top,
    /// and all are a little lumpy. Where two fractures meet the edge is drawn sharp, as broken ice is.
    /// </summary>
    private static SeracShape ShapeOf(FieldNoise noise, (int Across, int Up, int Deep) cuts)
    {
        var (positions, indices) = Box(cuts.Across, cuts.Up, cuts.Deep);
        // Lifted to stand on the origin, as BoxGeometry.translate does: through a matrix, then kept as floats.
        for (var index = 0; index < positions.Length; index += 3)
        {
            positions[index + 1] = (float)(positions[index + 1] + 0.5);
        }
        (positions, indices) = Merged(positions, null, indices);
        // Two in five stand as blocks, two as fins, and one as a leaning tower.
        var kinds = new[] { 0, 2, 0, 2, 1 };
        var pick = (int)Math.Floor(noise.Corner(40, 0) * 5);
        var kind = pick < kinds.Length ? kinds[pick] : 0;
        var planes = new List<(double X, double Y, double Z, double Far)>();
        for (var cut = 0; cut < 11; cut++)
        {
            var round = noise.Corner(cut, 0) * Math.PI * 2;
            // A block's and a fin's fractures are all near upright; a tower's lean a few of them in.
            var tip = kind != 1 || noise.Corner(cut, 1) < 0.7
                ? (noise.Corner(cut, 2) - 0.5) * 0.3
                : (noise.Corner(cut, 2) - 0.15) * 1.1;
            var (nx, ny, nz) = (Math.Cos(round) * Math.Cos(tip), Math.Sin(tip), Math.Sin(round) * Math.Cos(tip));
            var whole = Math.Abs(nx) / 2 + Math.Abs(nz) / 2 + Math.Max(ny, 0);
            var least = Math.Max(ny, 0) * 0.5;
            planes.Add((nx, ny, nz, least + (whole - least) * (0.5 + 0.46 * noise.Corner(cut, 3))));
        }
        // A broken top: two slants that meet in a ridge, or one alone, lying back enough for the snow to
        // stay on it; a block's is nearly level.
        var slant = kind == 0 ? 0.3 : 0.75;
        foreach (var side in (ReadOnlySpan<int>)[0, 1])
        {
            var (tx, ty, tz) = ((noise.Corner(20 + side, 0) - 0.5) * slant, 1.0, (noise.Corner(20 + side, 1) - 0.5) * slant);
            // Vector3.normalize multiplies by one over the length.
            var inverse = 1 / Math.Sqrt(tx * tx + ty * ty + tz * tz);
            (tx, ty, tz) = (tx * inverse, ty * inverse, tz * inverse);
            planes.Add((tx, ty, tz, (0.72 + 0.26 * noise.Corner(20 + side, 2)) * ty));
        }
        // V8's pow squares as fdlibm's does: x × x.
        var taper = kind == 1 ? 0.3 + 0.2 * noise.Corner(30, 0) : 0.22 * (noise.Corner(30, 0) * noise.Corner(30, 0));
        var thin = kind == 2 ? 0.4 + 0.2 * noise.Corner(30, 3) : 1;
        var shearX = (noise.Corner(30, 1) - 0.5) * 0.36;
        var shearZ = (noise.Corner(30, 2) - 0.5) * 0.36;
        // The melt at the foot: which side, and how far in.
        var meltRound = noise.Corner(31, 0) * Math.PI * 2;
        var melt = 0.1 + 0.16 * noise.Corner(31, 1);
        // The split down from the top: where across it, how wide and how deep; half have none.
        var splitAt = (noise.Corner(32, 0) - 0.5) * 0.5;
        var splitWide = 0.07 + 0.08 * noise.Corner(32, 1);
        var splitDeep = noise.Corner(32, 2) < 0.5 ? 0 : 0.2 + 0.3 * noise.Corner(32, 3);
        var splitTurn = noise.Corner(32, 4) * Math.PI;
        for (var index = 0; index < positions.Length; index += 3)
        {
            double px = positions[index];
            double py = positions[index + 1];
            double pz = positions[index + 2];
            foreach (var (nx, ny, nz, far) in planes)
            {
                var over = nx * px + ny * py + nz * pz - far;
                if (over > 0)
                {
                    px += nx * -over;
                    py += ny * -over;
                    pz += nz * -over;
                }
            }
            var height = py;
            var acrossSplit = px * Math.Cos(splitTurn) + pz * Math.Sin(splitTurn);
            var splitShare = (acrossSplit - splitAt) / splitWide;
            var inSplit = Math.Exp(-(splitShare * splitShare));
            py -= splitDeep * inSplit * FieldNoise.Smooth(0.35, 0.8, height);
            var pinch = 1 - taper * height;
            px *= pinch;
            pz *= pinch * thin;
            var outward = V8.Hypot(px, pz);
            if (outward == 0)
            {
                outward = 1;
            }
            var facing = (px * Math.Cos(meltRound) + pz * Math.Sin(meltRound)) / outward;
            var notchShare = (height - 0.16) / 0.11;
            var footShare = (height - 0.1) / 0.1;
            var notch = melt * Math.Max(facing, 0) * Math.Exp(-(notchShare * notchShare))
                + 0.05 * Math.Exp(-(footShare * footShare));
            // Runnels down its walls, where the meltwater has run: the lumps are drawn out upright.
            var big = noise.Fractal(px * 2.6 + py * 0.35, pz * 2.6 - py * 0.25, 2, 30) - 0.5;
            var small = noise.Fractal(px * 4.5 + py * 2, pz * 4.5 + py * 3, 2, 32) - 0.5;
            var push = (big * 0.22 + small * 0.06) * Math.Min(height * 5, 1) - notch;
            px += px / outward * push + shearX * height;
            pz += pz / outward * push + shearZ * height;
            py += (noise.Fractal(px * 3, pz * 3, 2, 31) - 0.5) * 0.1 * height;
            positions[index] = (float)px;
            positions[index + 1] = (float)py;
            positions[index + 2] = (float)pz;
        }
        var (flat, normals) = Creased(positions, indices, Crease);
        var (points, creasedIndices) = Merged(flat, normals, Enumerable.Range(0, flat.Length / 3).ToArray(), out var merged);
        var open = new float[points.Length / 3];
        for (var index = 0; index < open.Length; index++)
        {
            // A tower's foot stands among its neighbours and in its own shade: less of the sky there.
            open[index] = (float)(0.5 + 0.5 * FieldNoise.Smooth(0, 0.45, points[3 * index + 1]));
        }
        return new SeracShape(points, merged!, open, creasedIndices);
    }

    /// <summary>three.js's <c>BoxGeometry(1, 1, 1, across, up, deep)</c>: its six faces' points, each a
    /// grid, as floats, and their triangles.</summary>
    private static (float[] Positions, int[] Indices) Box(int across, int up, int deep)
    {
        var vertices = new List<float>();
        var indices = new List<int>();
        var count = 0;
        void Plane(int u, int v, int w, double udir, double vdir, double width, double height, double depth, int gridX, int gridY)
        {
            var segmentWidth = width / gridX;
            var segmentHeight = height / gridY;
            var (widthHalf, heightHalf, depthHalf) = (width / 2, height / 2, depth / 2);
            var (gridX1, gridY1) = (gridX + 1, gridY + 1);
            var vector = new double[3];
            for (var iy = 0; iy < gridY1; iy++)
            {
                var y = iy * segmentHeight - heightHalf;
                for (var ix = 0; ix < gridX1; ix++)
                {
                    var x = ix * segmentWidth - widthHalf;
                    vector[u] = x * udir;
                    vector[v] = y * vdir;
                    vector[w] = depthHalf;
                    vertices.Add((float)vector[0]);
                    vertices.Add((float)vector[1]);
                    vertices.Add((float)vector[2]);
                }
            }
            for (var iy = 0; iy < gridY; iy++)
            {
                for (var ix = 0; ix < gridX; ix++)
                {
                    var a = count + ix + gridX1 * iy;
                    var b = count + ix + gridX1 * (iy + 1);
                    var c = count + ix + 1 + gridX1 * (iy + 1);
                    var d = count + ix + 1 + gridX1 * iy;
                    indices.AddRange([a, b, d, b, c, d]);
                }
            }
            count += gridX1 * gridY1;
        }
        const int X = 0, Y = 1, Z = 2;
        Plane(Z, Y, X, -1, -1, 1, 1, 1, deep, up);
        Plane(Z, Y, X, 1, -1, 1, 1, -1, deep, up);
        Plane(X, Z, Y, 1, 1, 1, 1, 1, across, deep);
        Plane(X, Z, Y, 1, -1, 1, 1, -1, across, deep);
        Plane(X, Y, Z, 1, -1, 1, 1, 1, across, up);
        Plane(X, Y, Z, -1, -1, 1, 1, -1, across, up);
        return ([.. vertices], [.. indices]);
    }

    private static (float[] Positions, int[] Indices) Merged(float[] positions, float[]? normals, int[] indices) =>
        Merged(positions, normals, indices, out _);

    /// <summary>three.js's <c>mergeVertices</c> at a tolerance of 1e-4: the points whose numbers round to
    /// the same ten-thousandths made one, the first of them kept, in the order the triangles meet them.</summary>
    private static (float[] Positions, int[] Indices) Merged(float[] positions, float[]? normals, int[] indices, out float[]? mergedNormals)
    {
        var seen = new Dictionary<(long, long, long, long, long, long), int>();
        var kept = new List<int>();
        var merged = new int[indices.Length];
        static long Key(float value) => (long)Math.Truncate(value * 10000.0 + 0.5);
        for (var at = 0; at < indices.Length; at++)
        {
            var index = indices[at];
            var key = (
                Key(positions[3 * index]), Key(positions[3 * index + 1]), Key(positions[3 * index + 2]),
                normals is null ? 0 : Key(normals[3 * index]),
                normals is null ? 0 : Key(normals[3 * index + 1]),
                normals is null ? 0 : Key(normals[3 * index + 2]));
            if (!seen.TryGetValue(key, out var known))
            {
                known = kept.Count;
                seen[key] = known;
                kept.Add(index);
            }
            merged[at] = known;
        }
        var points = new float[kept.Count * 3];
        float[]? pointNormals = normals is null ? null : new float[kept.Count * 3];
        for (var at = 0; at < kept.Count; at++)
        {
            Array.Copy(positions, 3 * kept[at], points, 3 * at, 3);
            if (normals is not null)
            {
                Array.Copy(normals, 3 * kept[at], pointNormals!, 3 * at, 3);
            }
        }
        mergedNormals = pointNormals;
        return (points, merged);
    }

    /// <summary>three.js's <c>toCreasedNormals</c>: each triangle's own three points, and each point's
    /// normal the mean of the triangles that meet at its place (to the centimetre) whose faces lie within
    /// <paramref name="creaseAngle"/> of its own triangle's.</summary>
    private static (float[] Positions, float[] Normals) Creased(float[] positions, int[] indices, double creaseAngle)
    {
        var vertexCount = indices.Length;
        var flat = new float[vertexCount * 3];
        for (var at = 0; at < vertexCount; at++)
        {
            Array.Copy(positions, 3 * indices[at], flat, 3 * at, 3);
        }
        var creaseDot = Math.Cos(creaseAngle);
        const double hashMultiplier = (1 + 1e-10) * 1e2;
        var faceCount = vertexCount / 3;
        var faceNormals = new double[faceCount * 3];
        for (var f = 0; f < faceCount; f++)
        {
            var f9 = 9 * f;
            double ax = flat[f9], ay = flat[f9 + 1], az = flat[f9 + 2];
            double bx = flat[f9 + 3], by = flat[f9 + 4], bz = flat[f9 + 5];
            double cx = flat[f9 + 6], cy = flat[f9 + 7], cz = flat[f9 + 8];
            var (v1x, v1y, v1z) = (cx - bx, cy - by, cz - bz);
            var (v2x, v2y, v2z) = (ax - bx, ay - by, az - bz);
            var nx = v1y * v2z - v1z * v2y;
            var ny = v1z * v2x - v1x * v2z;
            var nz = v1x * v2y - v1y * v2x;
            var length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            var invLength = 1 / (length == 0 ? 1 : length);
            faceNormals[3 * f] = nx * invLength;
            faceNormals[3 * f + 1] = ny * invLength;
            faceNormals[3 * f + 2] = nz * invLength;
        }
        var ids = new int[vertexCount];
        var places = new Dictionary<(long, long, long), int>();
        for (var i = 0; i < vertexCount; i++)
        {
            var key = (
                (long)Math.Truncate(flat[3 * i] * hashMultiplier),
                (long)Math.Truncate(flat[3 * i + 1] * hashMultiplier),
                (long)Math.Truncate(flat[3 * i + 2] * hashMultiplier));
            if (!places.TryGetValue(key, out var id))
            {
                id = places.Count;
                places[key] = id;
            }
            ids[i] = id;
        }
        var faces = new List<int>[places.Count];
        for (var at = 0; at < faces.Length; at++)
        {
            faces[at] = [];
        }
        for (var f = 0; f < faceCount; f++)
        {
            faces[ids[3 * f]].Add(f);
            faces[ids[3 * f + 1]].Add(f);
            faces[ids[3 * f + 2]].Add(f);
        }
        var normals = new float[vertexCount * 3];
        for (var f = 0; f < faceCount; f++)
        {
            var (nx, ny, nz) = (faceNormals[3 * f], faceNormals[3 * f + 1], faceNormals[3 * f + 2]);
            for (var n = 0; n < 3; n++)
            {
                var i = 3 * f + n;
                double sumX = 0, sumY = 0, sumZ = 0;
                foreach (var other in faces[ids[i]])
                {
                    var (ox, oy, oz) = (faceNormals[3 * other], faceNormals[3 * other + 1], faceNormals[3 * other + 2]);
                    if (nx * ox + ny * oy + nz * oz > creaseDot)
                    {
                        sumX += ox;
                        sumY += oy;
                        sumZ += oz;
                    }
                }
                var length = Math.Sqrt(sumX * sumX + sumY * sumY + sumZ * sumZ);
                var invLength = 1 / (length == 0 ? 1 : length);
                normals[3 * i] = (float)(sumX * invLength);
                normals[3 * i + 1] = (float)(sumY * invLength);
                normals[3 * i + 2] = (float)(sumZ * invLength);
            }
        }
        return (flat, normals);
    }
}
