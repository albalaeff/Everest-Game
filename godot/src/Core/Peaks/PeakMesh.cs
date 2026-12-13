using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Level;

namespace Everest.Core.Peaks;

/// <summary>
/// The walls' and the peaks' mesh round the game's ground (#319): the real ground as
/// <see cref="PeakFit"/> lays it, on a grid in the game's world every <see cref="Fine"/> metres near
/// the ice, as fine as the map, growing to every <see cref="Coarse"/> metres far off, out to the
/// map's edge, where it falls away below the horizon. Under the game's own ground over the ice,
/// whose meshes are drawn there, it sinks out of the way; over the walls it lies just over it. It comes in square chunks of
/// <see cref="ChunkQuads"/> quads, each with its own coarser levels of detail, and a skirt round
/// each chunk hides the cracks where two chunks drawn at different levels meet.
/// </summary>
public static class PeakMesh
{
    /// <summary>The finest step, in metres, near the ice: the map's 25 m a seventh the size.</summary>
    public const double Fine = 4;

    /// <summary>The coarsest step, far off, where the map's own step is 120 m.</summary>
    public const double Coarse = 100;

    /// <summary>How much longer each step out from the fine part is than the last.</summary>
    public const double Growth = 1.05;

    /// <summary>The fine part: across the valley and up it from below Base Camp to past Camp 1.</summary>
    public static readonly (double From, double To) FineAcross = (-650, 650);
    public static readonly (double From, double To) FineUp = (-450, 1400);

    /// <summary>The whole mesh, as far as the map reaches, in the game's metres.</summary>
    public static readonly (double From, double To) Across = (-3600, 4900);
    public static readonly (double From, double To) Up = (-5100, 2500);

    /// <summary>Quads to a chunk's side, and how many levels of detail each has: every point, every
    /// second, fourth and eighth.</summary>
    public const int ChunkQuads = 64;
    public const int Levels = 4;

    /// <summary>The peaks' bias on Godot's choice of their levels of detail (below 1 coarser).</summary>
    public const double LodBias = 0.35;

    /// <summary>How deep the mesh sinks under the game's own ground over the ice, in metres, and how
    /// far in from the ground's edge it's that deep.</summary>
    private const double Under = 40;
    private static readonly (double From, double To) Sinking = (4, 26);

    /// <summary>Over the walls the game's ground is cut from these same heights, and this mesh lies
    /// just over it there, so the walls are drawn as the mountains are, not as the glacier: from
    /// this far outside the ice's edge, in metres, where the moat is behind, by this much, more
    /// than the ground's own coarser levels of detail stray.</summary>
    private static readonly (double From, double To) Covering = (1, 9);
    private const double Over = 2;

    /// <summary>A hair under the ground's own meshes where the two overlap at its edge, so the
    /// ground's are drawn there.</summary>
    private const double Below = 0.2;

    /// <summary>How far the ground falls at the map's edge, in the game's metres, and over how much
    /// of the map before it, in the map's.</summary>
    private const double Fall = 300;
    private const double Falling = 3000;

    /// <summary>One chunk: its points (x, y, z, in the world: z is minus up the valley), their
    /// normals, the real height each stands for (metres over the sea), how much of the eye's lift
    /// each takes (<see cref="PeakFit.FarShare"/>), and its triangles at each level of detail,
    /// finest first, with how far, in metres, each level strays from the finest. The skirt's points
    /// come last, from <see cref="Skirt"/> on.</summary>
    public sealed record Chunk(float[] Points, float[] Normals, float[] Altitudes, float[] FarShares, int[][] Triangles, float[] Errors, int Skirt)
    {
        public int Count => Points.Length / 3;
    }

    /// <summary>The coordinates of the grid's points along one axis: every <see cref="Fine"/> metres
    /// over the fine part, longer and longer steps out to each end.</summary>
    public static double[] Steps((double From, double To) fine, (double From, double To) whole)
    {
        var points = new List<double>();
        var count = (int)Math.Round((fine.To - fine.From) / Fine);
        for (var i = 0; i <= count; i++)
        {
            points.Add(fine.From + (fine.To - fine.From) * i / count);
        }
        var below = new List<double>();
        var step = Fine;
        for (var at = fine.From; at > whole.From;)
        {
            step = Math.Min(step * Growth, Coarse);
            at -= step;
            below.Add(Math.Max(at, whole.From));
        }
        step = Fine;
        for (var at = fine.To; at < whole.To;)
        {
            step = Math.Min(step * Growth, Coarse);
            at += step;
            points.Add(Math.Min(at, whole.To));
        }
        below.Reverse();
        return [.. below, .. points];
    }

    /// <summary>The mesh, chunk by chunk, of the walls <paramref name="fit"/> lays round the ground
    /// cut from <paramref name="ground"/>.</summary>
    public static IReadOnlyList<Chunk> Build(PeakFit fit, Valley ground)
    {
        var xs = Steps(FineAcross, Across);
        var us = Steps(FineUp, Up);
        var (columns, rows) = (xs.Length, us.Length);
        var heights = new double[rows, columns];
        var altitudes = new float[rows, columns];
        var farShares = new float[rows, columns];
        var kept = new bool[rows, columns];
        var drawn = new bool[rows, columns];
        Parallel.For(0, rows, j =>
        {
            var u = us[j];
            for (var i = 0; i < columns; i++)
            {
                var x = xs[i];
                var (altitude, inside) = fit.Altitude(x, u);
                var beyond = fit.OutsideGround(x, u);
                var height = fit.Drawn(x, u, ground);
                height -= Fall * (1 - FieldNoise.Smooth(0, Falling, inside));
                var covering = FieldNoise.Smooth(Covering.From, Covering.To, fit.OutsideIce(x, u));
                var sunk = beyond < 0
                    ? Below + Under * FieldNoise.Smooth(Sinking.From, Sinking.To, -beyond)
                    : Below * (1 - FieldNoise.Smooth(0, Sinking.From, beyond));
                height += beyond < 0 ? Over * covering - sunk * (1 - covering) : -sunk * (1 - covering);
                heights[j, i] = height;
                altitudes[j, i] = (float)altitude;
                farShares[j, i] = (float)fit.FarShare(x, u);
                kept[j, i] = inside > 0;
                drawn[j, i] = beyond > -Sinking.To - 4 || covering > 0;
            }
        });

        var chunks = new List<Chunk>();
        for (var row = 0; row < rows - 1; row += ChunkQuads)
        {
            for (var column = 0; column < columns - 1; column += ChunkQuads)
            {
                var chunk = Cut(xs, us, heights, altitudes, farShares, kept, drawn, column, row, Math.Min(column + ChunkQuads, columns - 1), Math.Min(row + ChunkQuads, rows - 1));
                if (chunk is not null)
                {
                    chunks.Add(chunk);
                }
            }
        }
        return chunks;
    }

    /// <summary>One chunk, from grid column <paramref name="left"/> to <paramref name="right"/> and row
    /// <paramref name="low"/> to <paramref name="high"/>, their last included: none if nothing in it
    /// is drawn.</summary>
    private static Chunk? Cut(double[] xs, double[] us, double[,] heights, float[,] altitudes, float[,] farShares, bool[,] kept, bool[,] drawn, int left, int low, int right, int high)
    {
        var (width, depth) = (right - left + 1, high - low + 1);
        int At(int i, int j) => (j - low) * width + (i - left);

        // The rows and columns each level keeps: every 2^level-th and the chunk's last, so that
        // neighbouring chunks share their edges' points at every level.
        int[] Kept(int from, int to, int step)
        {
            var list = new List<int>();
            for (var k = from; k < to; k += step)
            {
                list.Add(k);
            }
            list.Add(to);
            return [.. list];
        }

        bool Shown(int i0, int j0, int i1, int j1) =>
            kept[j0, i0] && kept[j0, i1] && kept[j1, i0] && kept[j1, i1]
            && (drawn[j0, i0] || drawn[j0, i1] || drawn[j1, i0] || drawn[j1, i1]);

        var levels = new List<int>[Levels];
        var errors = new float[Levels];
        for (var level = 0; level < Levels; level++)
        {
            var step = 1 << level;
            var columns = Kept(left, right, step);
            var rows = Kept(low, high, step);
            var triangles = new List<int>();
            var strays = new List<double>();
            for (var b = 0; b < rows.Length - 1; b++)
            {
                for (var a = 0; a < columns.Length - 1; a++)
                {
                    var (i0, i1, j0, j1) = (columns[a], columns[a + 1], rows[b], rows[b + 1]);
                    if (!Shown(i0, j0, i1, j1))
                    {
                        continue;
                    }
                    // Seen from above, clockwise: Godot's front faces.
                    triangles.AddRange([At(i0, j0), At(i0, j1), At(i1, j1), At(i0, j0), At(i1, j1), At(i1, j0)]);
                    if (level > 0)
                    {
                        strays.Add(Strays(xs, us, heights, i0, j0, i1, j1));
                    }
                }
            }
            levels[level] = triangles;
            errors[level] = (float)Typical(strays);
        }
        if (levels[0].Count == 0)
        {
            return null;
        }
        for (var level = 1; level < Levels; level++)
        {
            errors[level] = Math.Max(errors[level], errors[level - 1] * 1.05f + 0.01f);
        }

        // The points, then the skirt's: the edge's points again, hung below them.
        var ring = Ring(left, low, right, high);
        var count = width * depth + ring.Count;
        var points = new float[count * 3];
        var normals = new float[count * 3];
        var heightsAbove = new float[count];
        var shares = new float[count];
        for (var j = low; j <= high; j++)
        {
            for (var i = left; i <= right; i++)
            {
                Put(At(i, j), i, j, 0);
            }
        }
        // Two chunks share an edge's points, so the most a crack between two levels can open is
        // twice as far as any level's edge strays from the finest's: hung that far, and a little more.
        var skirt = 2 * (float)EdgeStrays(xs, us, heights, left, low, right, high) + 1;
        var skirtOf = new Dictionary<int, int>();
        for (var k = 0; k < ring.Count; k++)
        {
            var (i, j) = ring[k];
            var index = width * depth + k;
            Put(index, i, j, skirt);
            skirtOf[At(i, j)] = index;
        }

        void Put(int index, int i, int j, float hang)
        {
            points[index * 3] = (float)xs[i];
            points[index * 3 + 1] = (float)heights[j, i] - hang;
            points[index * 3 + 2] = (float)-us[j];
            var (nx, ny, nz) = Normal(xs, us, heights, i, j);
            (normals[index * 3], normals[index * 3 + 1], normals[index * 3 + 2]) = ((float)nx, (float)ny, (float)nz);
            heightsAbove[index] = altitudes[j, i];
            shares[index] = farShares[j, i];
        }

        // Each level's skirt, along the edge's points that level keeps, facing out of the chunk.
        for (var level = 0; level < Levels; level++)
        {
            var step = 1 << level;
            var columns = Kept(left, right, step);
            var rows = Kept(low, high, step);
            var triangles = levels[level];
            void Hang(int i0, int j0, int i1, int j1, int ia, int ja, int ib, int jb)
            {
                if (!Shown(i0, j0, i1, j1))
                {
                    return;
                }
                var (a, b) = (At(ia, ja), At(ib, jb));
                var (sa, sb) = (skirtOf[a], skirtOf[b]);
                triangles.AddRange([a, b, sb, a, sb, sa]);
            }
            for (var a = 0; a < columns.Length - 1; a++)
            {
                var (i0, i1) = (columns[a], columns[a + 1]);
                // The low edge (towards Base Camp, z larger): seen from outside, from below the
                // chunk, left to right is i0 to i1.
                Hang(i0, low, i1, rows[1], i0, low, i1, low);
                // The high edge, seen from beyond it, runs the other way.
                Hang(i0, rows[^2], i1, high, i1, high, i0, high);
            }
            for (var b = 0; b < rows.Length - 1; b++)
            {
                var (j0, j1) = (rows[b], rows[b + 1]);
                Hang(left, j0, columns[1], j1, left, j1, left, j0);
                Hang(columns[^2], j0, right, j1, right, j0, right, j1);
            }
        }
        return new Chunk(points, normals, heightsAbove, shares, [.. levels.Select(list => list.ToArray())], errors, width * depth);
    }

    /// <summary>The points round a chunk's edge, each once.</summary>
    private static List<(int I, int J)> Ring(int left, int low, int right, int high)
    {
        var ring = new HashSet<(int, int)>();
        for (var i = left; i <= right; i++)
        {
            ring.Add((i, low));
            ring.Add((i, high));
        }
        for (var j = low; j <= high; j++)
        {
            ring.Add((left, j));
            ring.Add((right, j));
        }
        return [.. ring];
    }

    /// <summary>How far a level strays from the finest, in metres, for Godot to choose it by: as far
    /// as nine cells in ten of the chunk stray at most. The very most, set by a cliff or two, kept
    /// whole chunks at their finest kilometres off (#319's laptop timings).</summary>
    private static double Typical(List<double> strays)
    {
        if (strays.Count == 0)
        {
            return 0;
        }
        strays.Sort();
        return strays[(int)Math.Floor((strays.Count - 1) * TypicalShare)];
    }

    /// <summary>The share of a chunk's cells whose straying sets its level's error.</summary>
    private const double TypicalShare = 0.9;

    /// <summary>How far any level's edge strays from the finest's along the chunk's four edges, in
    /// metres.</summary>
    private static double EdgeStrays(double[] xs, double[] us, double[,] heights, int left, int low, int right, int high)
    {
        var step = 1;
        var most = 0.0;
        void Along(int count, Func<int, double> at, Func<int, double> height)
        {
            for (var k0 = 0; k0 < count - 1; k0 += step)
            {
                var k1 = Math.Min(k0 + step, count - 1);
                for (var k = k0; k <= k1; k++)
                {
                    var t = (at(k) - at(k0)) / (at(k1) - at(k0));
                    most = Math.Max(most, Math.Abs(height(k) - (height(k0) + (height(k1) - height(k0)) * t)));
                }
            }
        }
        var (width, depth) = (right - left + 1, high - low + 1);
        for (var level = 1; level < Levels; level++)
        {
            step = 1 << level;
            Along(width, k => xs[left + k], k => heights[low, left + k]);
            Along(width, k => xs[left + k], k => heights[high, left + k]);
            Along(depth, k => us[low + k], k => heights[low + k, left]);
            Along(depth, k => us[low + k], k => heights[low + k, right]);
        }
        return most;
    }

    /// <summary>How far the finest points of a coarse quad stray from the coarse quad, in metres.</summary>
    private static double Strays(double[] xs, double[] us, double[,] heights, int i0, int j0, int i1, int j1)
    {
        var most = 0.0;
        for (var j = j0; j <= j1; j++)
        {
            var t = (us[j] - us[j0]) / (us[j1] - us[j0]);
            for (var i = i0; i <= i1; i++)
            {
                var s = (xs[i] - xs[i0]) / (xs[i1] - xs[i0]);
                var near = heights[j0, i0] + (heights[j0, i1] - heights[j0, i0]) * s;
                var far = heights[j1, i0] + (heights[j1, i1] - heights[j1, i0]) * s;
                most = Math.Max(most, Math.Abs(heights[j, i] - (near + (far - near) * t)));
            }
        }
        return most;
    }

    /// <summary>The ground's normal at a grid point, in the world (y up, z minus up the valley).</summary>
    private static (double X, double Y, double Z) Normal(double[] xs, double[] us, double[,] heights, int i, int j)
    {
        var (i0, i1) = (Math.Max(i - 1, 0), Math.Min(i + 1, xs.Length - 1));
        var (j0, j1) = (Math.Max(j - 1, 0), Math.Min(j + 1, us.Length - 1));
        var alongX = (heights[j, i1] - heights[j, i0]) / (xs[i1] - xs[i0]);
        var alongU = (heights[j1, i] - heights[j0, i]) / (us[j1] - us[j0]);
        var (x, y, z) = (-alongX, 1.0, alongU);
        var length = Math.Sqrt(x * x + y * y + z * z);
        return (x / length, y / length, z / length);
    }
}
