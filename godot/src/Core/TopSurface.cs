using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core;

/// <summary>
/// The glacier's top surface round the route (#407): the height of the highest ground or ice over
/// each cell, baked once from the level's meshes, as the wind and the sun meet it. The snow reads
/// it three ways: the drifting snow rides over it, the spindrift streams off its lips (where its
/// top drops away just downwind, as a tower's far edge or a crevasse's lip does), and the sun's
/// shade over it says which snow in the air the sun lights.
/// </summary>
public sealed class TopSurface : HeightGrid
{
    /// <summary>A lip the wind can blow snow off: its top's edge, and how far the ground drops
    /// away under it downwind, in metres.</summary>
    public readonly record struct Lip(double X, double Y, double Z, double Drop);

    public TopSurface(double minX, double minZ, double maxX, double maxZ, double cell = 0.5)
        : base(minX, minZ, maxX, maxZ, cell)
    {
    }

    /// <summary>Lays triangles on the surface: <paramref name="points"/> three numbers (x, y, z) a
    /// point, <paramref name="indices"/> three points a triangle. Each cell whose centre a
    /// triangle covers, seen from above, takes the triangle's height there if it's higher than
    /// what's there; an upright wall covers no centre and adds nothing.</summary>
    public void AddTriangles(float[] points, int[] indices)
    {
        for (var t = 0; t + 2 < indices.Length; t += 3)
        {
            var (a, b, c) = (indices[t] * 3, indices[t + 1] * 3, indices[t + 2] * 3);
            AddTriangle(points[a], points[a + 1], points[a + 2], points[b], points[b + 1], points[b + 2], points[c], points[c + 1], points[c + 2]);
        }
    }

    private void AddTriangle(double ax, double ay, double az, double bx, double by, double bz, double cx, double cy, double cz)
    {
        var area = (bx - ax) * (cz - az) - (cx - ax) * (bz - az);
        if (Math.Abs(area) < 1e-9)
        {
            return;
        }
        var (c0, r0) = CellOf(Math.Min(ax, Math.Min(bx, cx)), Math.Min(az, Math.Min(bz, cz)));
        var (c1, r1) = CellOf(Math.Max(ax, Math.Max(bx, cx)), Math.Max(az, Math.Max(bz, cz)));
        (c0, r0, c1, r1) = (Math.Max(c0, 0), Math.Max(r0, 0), Math.Min(c1, Columns - 1), Math.Min(r1, Rows - 1));
        for (var row = r0; row <= r1; row++)
        {
            for (var column = c0; column <= c1; column++)
            {
                var (x, z) = CentreOf(column, row);
                // The centre's share of each corner, by the triangles it makes with the other two.
                var u = ((bx - x) * (cz - z) - (cx - x) * (bz - z)) / area;
                var v = ((cx - x) * (az - z) - (ax - x) * (cz - z)) / area;
                var w = 1 - u - v;
                if (u < 0 || v < 0 || w < 0)
                {
                    continue;
                }
                var height = (float)(u * ay + v * by + w * cy);
                var index = row * Columns + column;
                if (height > Heights[index])
                {
                    Heights[index] = height;
                }
            }
        }
    }

    /// <summary>
    /// The lips a wind blowing towards (<paramref name="towardsX"/>, <paramref name="towardsZ"/>)
    /// blows snow off: cells whose surface drops away by more than <paramref name="drop"/> metres
    /// within <paramref name="within"/> metres downwind, starting at the very next cell, with no
    /// higher ground just upwind to shelter them; the deepest drops first, none nearer another than
    /// <paramref name="spacing"/> metres.
    /// </summary>
    public IReadOnlyList<Lip> Lips(double towardsX, double towardsZ, double drop, double within, double spacing)
    {
        var length = Math.Sqrt(towardsX * towardsX + towardsZ * towardsZ);
        var (dx, dz) = (towardsX / length, towardsZ / length);
        var steps = Math.Max(1, (int)Math.Round(within / Cell));
        var found = new List<Lip>();
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                var height = At(column, row);
                if (height <= Nothing)
                {
                    continue;
                }
                var (x, z) = CentreOf(column, row);
                var next = Below(x + dx * Cell, z + dz * Cell);
                var behind = Below(x - dx * Cell, z - dz * Cell);
                var under = Below(x + dx * Cell * steps, z + dz * Cell * steps);
                // Off the surface's edge there's no drop to know of, only the end of what was laid.
                if (next <= Nothing || under <= Nothing || next > height - 0.25 || behind > height + 0.25)
                {
                    continue;
                }
                var lowest = height - under;
                if (lowest > drop)
                {
                    found.Add(new Lip(x, height, z, lowest));
                }
            }
        }
        return Spread(found, spacing);
    }

    /// <summary>The <paramref name="count"/> highest tops of the surface, highest first, none nearer
    /// another than <paramref name="spacing"/> metres: the summits the jet stream blows plumes off.
    /// With <paramref name="seenFrom"/>, only those seen from there, with nothing higher in the way.</summary>
    public IReadOnlyList<Lip> Summits(int count, double spacing, (double X, double Y, double Z)? seenFrom = null)
    {
        var cells = new List<Lip>();
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                var height = At(column, row);
                if (height > Nothing)
                {
                    var (x, z) = CentreOf(column, row);
                    cells.Add(new Lip(x, height, z, height));
                }
            }
        }
        var kept = new List<Lip>();
        foreach (var cell in cells.OrderByDescending(cell => cell.Drop).ThenBy(cell => cell.X).ThenBy(cell => cell.Z))
        {
            if (kept.Count == count)
            {
                break;
            }
            if (kept.Any(other => Math.Sqrt((other.X - cell.X) * (other.X - cell.X) + (other.Z - cell.Z) * (other.Z - cell.Z)) < spacing))
            {
                continue;
            }
            if (seenFrom is { } eye && !Seen(eye, cell))
            {
                continue;
            }
            kept.Add(cell);
        }
        return kept;
    }

    /// <summary>Whether a top is seen from a point: no ground stands over the line to it, short of
    /// the top's own cell and the one before it.</summary>
    private bool Seen((double X, double Y, double Z) eye, Lip top)
    {
        var (dx, dy, dz) = (top.X - eye.X, top.Y - eye.Y, top.Z - eye.Z);
        var steps = (int)(Math.Sqrt(dx * dx + dz * dz) / Cell);
        for (var step = 1; step < steps - 1; step++)
        {
            var share = (double)step / steps;
            if (Below(eye.X + dx * share, eye.Z + dz * share) > eye.Y + dy * share + Cell / 2)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>The height of the cell a point lies in, without reading between cells.</summary>
    private float Below(double x, double z)
    {
        var (column, row) = CellOf(x, z);
        return At(column, row);
    }

    /// <summary>The deepest lips first, each kept only if no lip kept already lies within
    /// <paramref name="spacing"/> of it: found by a grid of cells as wide as the spacing.</summary>
    private static List<Lip> Spread(List<Lip> lips, double spacing)
    {
        var kept = new List<Lip>();
        var near = new Dictionary<(long, long), List<Lip>>();
        foreach (var lip in lips.OrderByDescending(lip => lip.Drop).ThenBy(lip => lip.X).ThenBy(lip => lip.Z))
        {
            var (cx, cz) = ((long)Math.Floor(lip.X / spacing), (long)Math.Floor(lip.Z / spacing));
            var crowded = false;
            for (var i = -1; i <= 1 && !crowded; i++)
            {
                for (var j = -1; j <= 1 && !crowded; j++)
                {
                    if (near.TryGetValue((cx + i, cz + j), out var others))
                    {
                        crowded = others.Any(other => Math.Sqrt((other.X - lip.X) * (other.X - lip.X) + (other.Z - lip.Z) * (other.Z - lip.Z)) < spacing);
                    }
                }
            }
            if (crowded)
            {
                continue;
            }
            kept.Add(lip);
            if (!near.TryGetValue((cx, cz), out var cell))
            {
                near[(cx, cz)] = cell = [];
            }
            cell.Add(lip);
        }
        return kept;
    }

    /// <summary>
    /// The shade the surface casts from a light shining from <paramref name="towards"/> (the way to
    /// it, from the scene): over each cell of a grid <paramref name="cell"/> metres square, the
    /// height under which the light is hidden, found by walking towards it up to
    /// <paramref name="reach"/> metres and keeping the highest ground over the line to it. A point
    /// lower than that is in shade. Where nothing stands in the way, it's just under the ground; with
    /// the light overhead or under the horizon, <see cref="HeightGrid.Nothing"/>.
    /// </summary>
    public HeightGrid Shade((double X, double Y, double Z) towards, double cell, double reach)
    {
        var shade = new HeightGrid(MinX, MinZ, MinX + Columns * Cell, MinZ + Rows * Cell, cell);
        var level = Math.Sqrt(towards.X * towards.X + towards.Z * towards.Z);
        if (level < 1e-6 || towards.Y <= 0)
        {
            return shade;
        }
        var (dx, dz) = (towards.X / level, towards.Z / level);
        var rise = towards.Y / level;
        var step = Math.Min(cell, Cell) * 1.5;
        var highest = Heights.Max();
        for (var row = 0; row < shade.Rows; row++)
        {
            for (var column = 0; column < shade.Columns; column++)
            {
                var (x, z) = shade.CentreOf(column, row);
                var here = HeightAt(x, z);
                var top = (double)Nothing;
                for (var s = step; s <= reach; s += step)
                {
                    var lifted = s * rise;
                    if (here > Nothing && highest - lifted < here - 1)
                    {
                        break;
                    }
                    var ground = Below(x + dx * s, z + dz * s);
                    if (ground > Nothing)
                    {
                        top = Math.Max(top, ground - lifted);
                    }
                }
                shade.Heights[row * shade.Columns + column] = (float)top;
            }
        }
        return shade;
    }
}
