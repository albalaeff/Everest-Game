using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Level;

namespace Everest.Core.Hazards;

/// <summary>
/// A piece of ice as the hazards break it (#315): a closed mesh, its triangles wound anticlockwise
/// seen from outside, as three.js winds them; each point's place and normal, how much of the sky it
/// sees, and how fresh a break it is (0 the old weathered surface, 1 ice just broken open). A tower
/// is one, made from its shape as the level makes it (<see cref="Of"/>); <see cref="Cut"/> breaks
/// one in two along a plane and closes both halves over the break, as ice that cleaves.
/// </summary>
public sealed class IceMesh
{
    public List<V3> Points { get; } = [];

    public List<V3> Normals { get; } = [];

    public List<double> Open { get; } = [];

    public List<double> Fresh { get; } = [];

    public List<int> Indices { get; } = [];

    public int Triangles => Indices.Count / 3;

    /// <summary>A tower of ice where the level stands it: its shape put in the world by
    /// <paramref name="matrix"/> (twelve numbers, column by column, as <see cref="Serac.Matrix"/>
    /// gives them), its normals carried by the matrix's inverse transposed.</summary>
    public static IceMesh Of(SeracShape shape, double[] matrix)
    {
        var mesh = new IceMesh();
        var m = matrix;
        // A normal is carried by the inverse transposed: the rows of the inverse of the 3×3.
        var a = new V3(m[0], m[1], m[2]);
        var b = new V3(m[3], m[4], m[5]);
        var c = new V3(m[6], m[7], m[8]);
        var cofactors = (X: b.Cross(c), Y: c.Cross(a), Z: a.Cross(b));
        for (var point = 0; point < shape.Points; point++)
        {
            double x = shape.Positions[3 * point];
            double y = shape.Positions[3 * point + 1];
            double z = shape.Positions[3 * point + 2];
            mesh.Points.Add(new V3(
                m[0] * x + m[3] * y + m[6] * z + m[9],
                m[1] * x + m[4] * y + m[7] * z + m[10],
                m[2] * x + m[5] * y + m[8] * z + m[11]));
            var n = new V3(shape.Normals[3 * point], shape.Normals[3 * point + 1], shape.Normals[3 * point + 2]);
            var turned = cofactors.X * n.X + cofactors.Y * n.Y + cofactors.Z * n.Z;
            mesh.Normals.Add(turned.LengthSquared > 0 ? turned.Normalized() : V3.Up);
            mesh.Open.Add(shape.Open[point]);
            mesh.Fresh.Add(0);
        }
        mesh.Indices.AddRange(shape.Indices);
        return mesh;
    }

    /// <summary>A box of ice <paramref name="half"/> each way from its middle at the origin, freshly
    /// broken all over.</summary>
    public static IceMesh Box(V3 half)
    {
        var mesh = new IceMesh();
        // Each face its own four corners, so its normal is its own: +x, -x, +y, -y, +z, -z.
        var faces = new (V3 Normal, V3 U, V3 V)[]
        {
            (new V3(1, 0, 0), new V3(0, 0, -1), new V3(0, 1, 0)),
            (new V3(-1, 0, 0), new V3(0, 0, 1), new V3(0, 1, 0)),
            (new V3(0, 1, 0), new V3(1, 0, 0), new V3(0, 0, -1)),
            (new V3(0, -1, 0), new V3(1, 0, 0), new V3(0, 0, 1)),
            (new V3(0, 0, 1), new V3(1, 0, 0), new V3(0, 1, 0)),
            (new V3(0, 0, -1), new V3(-1, 0, 0), new V3(0, 1, 0)),
        };
        foreach (var (normal, u, v) in faces)
        {
            var start = mesh.Points.Count;
            foreach (var (su, sv) in new[] { (-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0) })
            {
                mesh.Points.Add((normal + u * su + v * sv).Times(half));
                mesh.Normals.Add(normal);
                mesh.Open.Add(0.8);
                mesh.Fresh.Add(1);
            }
            mesh.Indices.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);
        }
        return mesh;
    }

    /// <summary>A chip of ice about <paramref name="size"/> metres across, its middle at the origin:
    /// a box drawn out and cut off at a slant twice, as the seed picks.</summary>
    public static IceMesh Chip(double size, Simulation.SeededRandom random)
    {
        var half = new V3(0.5 + 0.5 * random.Fraction(), 0.3 + 0.4 * random.Fraction(), 0.4 + 0.5 * random.Fraction()) * (size / 2);
        var chip = Box(half);
        for (var cut = 0; cut < 2; cut++)
        {
            var round = random.Fraction() * Math.PI * 2;
            var tip = (random.Fraction() - 0.5) * 2;
            var way = new V3(Math.Cos(round), tip, Math.Sin(round)).Normalized();
            var (under, _) = chip.Cut(way, size * 0.15 * random.Fraction());
            if (under.Triangles > 0)
            {
                chip = under;
            }
        }
        var middle = chip.Middle;
        return chip.Moved(Affine.Translation(-middle.X, -middle.Y, -middle.Z));
    }

    /// <summary>Its points' middle, weighted by volume: where it balances.</summary>
    public V3 Middle
    {
        get
        {
            var (volume, sum) = (0.0, V3.Zero);
            var origin = Points.Count > 0 ? Points[0] : V3.Zero;
            for (var at = 0; at + 2 < Indices.Count; at += 3)
            {
                var (p, q, r) = (Points[Indices[at]] - origin, Points[Indices[at + 1]] - origin, Points[Indices[at + 2]] - origin);
                var six = p.Dot(q.Cross(r));
                volume += six;
                sum += (p + q + r) * six;
            }
            return Math.Abs(volume) < 1e-12 ? Bounds().Middle : origin + sum / (4 * volume);
        }
    }

    /// <summary>How much ice it holds, in cubic metres: the signed sum of its triangles' tetrahedra,
    /// positive for a closed mesh wound outward.</summary>
    public double Volume
    {
        get
        {
            var volume = 0.0;
            for (var at = 0; at + 2 < Indices.Count; at += 3)
            {
                volume += Points[Indices[at]].Dot(Points[Indices[at + 1]].Cross(Points[Indices[at + 2]]));
            }
            return volume / 6;
        }
    }

    /// <summary>The way it's thinnest, a unit vector: the way its surface spreads least about its
    /// middle (the smallest axis of its spread, by area), which a slab lying at rest has upright.</summary>
    public V3 Thinnest()
    {
        var middle = Middle;
        // Its surface's spread: each triangle's corners and middle, weighted by its area.
        double xx = 0, yy = 0, zz = 0, xy = 0, xz = 0, yz = 0;
        for (var at = 0; at + 2 < Indices.Count; at += 3)
        {
            var (p, q, r) = (Points[Indices[at]], Points[Indices[at + 1]], Points[Indices[at + 2]]);
            var area = (q - p).Cross(r - p).Length / 2;
            foreach (var (point, weight) in new[] { (p, 1.0), (q, 1.0), (r, 1.0), ((p + q + r) / 3, 3.0) })
            {
                var d = point - middle;
                var w = area * weight;
                xx += w * d.X * d.X;
                yy += w * d.Y * d.Y;
                zz += w * d.Z * d.Z;
                xy += w * d.X * d.Y;
                xz += w * d.X * d.Z;
                yz += w * d.Y * d.Z;
            }
        }
        var (values, vectors) = Symmetric(new[,] { { xx, xy, xz }, { xy, yy, yz }, { xz, yz, zz } });
        var least = values[0] <= values[1] && values[0] <= values[2] ? 0 : values[1] <= values[2] ? 1 : 2;
        var way = new V3(vectors[0, least], vectors[1, least], vectors[2, least]);
        return way.LengthSquared > 1e-12 ? way.Normalized() : V3.Up;
    }

    /// <summary>The eigenvalues of a symmetric 3×3 matrix and its eigenvectors, as columns: Jacobi's
    /// turns, each zeroing the largest number off the diagonal.</summary>
    private static (double[] Values, double[,] Vectors) Symmetric(double[,] matrix)
    {
        var a = (double[,])matrix.Clone();
        var v = new double[,] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
        for (var sweep = 0; sweep < 32; sweep++)
        {
            var (p, q) = (0, 1);
            if (Math.Abs(a[0, 2]) > Math.Abs(a[p, q]))
            {
                (p, q) = (0, 2);
            }
            if (Math.Abs(a[1, 2]) > Math.Abs(a[p, q]))
            {
                (p, q) = (1, 2);
            }
            if (Math.Abs(a[p, q]) < 1e-15 * (Math.Abs(a[0, 0]) + Math.Abs(a[1, 1]) + Math.Abs(a[2, 2]) + 1e-300))
            {
                break;
            }
            var theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
            var t = Math.Sign(theta == 0 ? 1 : theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
            var c = 1 / Math.Sqrt(t * t + 1);
            var s = t * c;
            for (var k = 0; k < 3; k++)
            {
                var (akp, akq) = (a[k, p], a[k, q]);
                a[k, p] = c * akp - s * akq;
                a[k, q] = s * akp + c * akq;
            }
            for (var k = 0; k < 3; k++)
            {
                var (apk, aqk) = (a[p, k], a[q, k]);
                a[p, k] = c * apk - s * aqk;
                a[q, k] = s * apk + c * aqk;
            }
            for (var k = 0; k < 3; k++)
            {
                var (vkp, vkq) = (v[k, p], v[k, q]);
                v[k, p] = c * vkp - s * vkq;
                v[k, q] = s * vkp + c * vkq;
            }
        }
        return ([a[0, 0], a[1, 1], a[2, 2]], v);
    }

    /// <summary>The box round its points.</summary>
    public (V3 Low, V3 High, V3 Middle) Bounds()
    {
        if (Points.Count == 0)
        {
            return (V3.Zero, V3.Zero, V3.Zero);
        }
        var (low, high) = (Points[0], Points[0]);
        foreach (var point in Points)
        {
            low = low.Min(point);
            high = high.Max(point);
        }
        return (low, high, (low + high) / 2);
    }

    /// <summary>A copy moved by <paramref name="place"/>, which only turns and moves it.</summary>
    public IceMesh Moved(Affine place)
    {
        var moved = new IceMesh();
        moved.Points.AddRange(Points.Select(place.Point));
        moved.Normals.AddRange(Normals.Select(place.TurnedWay));
        moved.Open.AddRange(Open);
        moved.Fresh.AddRange(Fresh);
        moved.Indices.AddRange(Indices);
        return moved;
    }

    /// <summary>
    /// The mesh broken in two by the plane of points <c>p</c> with <c>normal·p = offset</c>: what lies
    /// under it (against the normal) and what over it, each closed over the break by a face of fresh
    /// ice. A triangle across the plane is split where its edges cross it, each crossing worked out
    /// the same way from both triangles that share the edge, so the break's edges meet point for
    /// point; they're joined into loops, and each loop, with the loops inside it as holes, is cut into
    /// triangles. Either half is empty where none of the mesh lies on its side.
    /// </summary>
    public (IceMesh Under, IceMesh Over) Cut(V3 normal, double offset, double fresh = 1)
    {
        var n = normal.Normalized();
        var under = new IceMesh();
        var over = new IceMesh();
        var side = new double[Points.Count];
        for (var at = 0; at < Points.Count; at++)
        {
            var s = n.Dot(Points[at]) - offset;
            // A point on the plane counts as over it: every triangle then lies on one side or crosses.
            side[at] = Math.Abs(s) < 1e-9 ? 1e-9 : s;
        }
        var underMap = new Dictionary<int, int>();
        var overMap = new Dictionary<int, int>();
        var crossings = new Dictionary<(int, int), (V3 Point, V3 Normal, double Open, double Fresh)>();
        // The break's edges, as the half under the plane winds them: its face over the break runs
        // them backwards.
        var edges = new List<(V3 From, V3 To)>();
        int Keep(IceMesh into, Dictionary<int, int> map, int index)
        {
            if (!map.TryGetValue(index, out var kept))
            {
                kept = into.Points.Count;
                into.Points.Add(Points[index]);
                into.Normals.Add(Normals[index]);
                into.Open.Add(Open[index]);
                into.Fresh.Add(Fresh[index]);
                map[index] = kept;
            }
            return kept;
        }
        (V3 Point, V3 Normal, double Open, double Fresh) Crossing(int i, int j)
        {
            var key = i < j ? (i, j) : (j, i);
            if (crossings.TryGetValue(key, out var known))
            {
                return known;
            }
            // From the point first in order of place, so the same edge of a neighbour, whose points
            // are other indices at the same places, crosses at the very same point.
            var (lo, hi) = Before(Points[i], Points[j]) ? (i, j) : (j, i);
            var t = side[lo] / (side[lo] - side[hi]);
            var crossing = (
                Points[lo] + (Points[hi] - Points[lo]) * t,
                Normals[lo].Lerp(Normals[hi], t).Normalized(),
                Open[lo] + (Open[hi] - Open[lo]) * t,
                Fresh[lo] + (Fresh[hi] - Fresh[lo]) * t);
            crossings[key] = crossing;
            return crossing;
        }
        int Add(IceMesh into, (V3 Point, V3 Normal, double Open, double Fresh) point)
        {
            into.Points.Add(point.Point);
            into.Normals.Add(point.Normal);
            into.Open.Add(point.Open);
            into.Fresh.Add(point.Fresh);
            return into.Points.Count - 1;
        }
        for (var at = 0; at + 2 < Indices.Count; at += 3)
        {
            var corners = new[] { Indices[at], Indices[at + 1], Indices[at + 2] };
            var below = corners.Count(corner => side[corner] < 0);
            if (below == 0 || below == 3)
            {
                var (into, map) = below == 3 ? (under, underMap) : (over, overMap);
                foreach (var corner in corners)
                {
                    into.Indices.Add(Keep(into, map, corner));
                }
                continue;
            }
            // Turned so the corner alone on its side comes first, keeping the winding.
            var alone = Enumerable.Range(0, 3).First(k => (side[corners[k]] < 0) == (below == 1));
            var (a, b, c) = (corners[alone], corners[(alone + 1) % 3], corners[(alone + 2) % 3]);
            var ab = Crossing(a, b);
            var ca = Crossing(c, a);
            var (lone, pair) = below == 1 ? ((under, underMap), (over, overMap)) : ((over, overMap), (under, underMap));
            {
                var into = lone.Item1;
                var ia = Keep(into, lone.Item2, a);
                var iab = Add(into, ab);
                var ica = Add(into, ca);
                into.Indices.AddRange([ia, iab, ica]);
            }
            {
                var into = pair.Item1;
                var iab = Add(into, ab);
                var ib = Keep(into, pair.Item2, b);
                var ic = Keep(into, pair.Item2, c);
                var ica = Add(into, ca);
                into.Indices.AddRange([iab, ib, ic, iab, ic, ica]);
            }
            // The lone corner's part runs a → ab → ca → a: its edge along the break goes ab → ca. The
            // part under the plane winds it so; over it, the other way.
            if (ab.Point.DistanceTo(ca.Point) > 1e-9)
            {
                edges.Add(below == 1 ? (ab.Point, ca.Point) : (ca.Point, ab.Point));
            }
        }
        Close(under, over, edges, n, fresh);
        return (under, over);
    }

    /// <summary>Closes both halves over the break: the loops its edges make, each with the loops in
    /// it as holes, cut into triangles in the plane, facing along the normal on the half under it and
    /// against it on the half over it.</summary>
    private static void Close(IceMesh under, IceMesh over, List<(V3 From, V3 To)> edges, V3 n, double fresh)
    {
        if (edges.Count < 3)
        {
            return;
        }
        // The plane's own axes, u × v = n.
        var helper = Math.Abs(n.Y) < 0.9 ? V3.Up : new V3(1, 0, 0);
        var u = helper.Cross(n).Normalized();
        var v = n.Cross(u);
        // The face under the plane faces along n, so its loops run backwards: from each edge's end.
        // The ends are snapped together where they're a hair apart: a face an earlier cut closed
        // leaves out the points of its edge that lie on a line (Earcut does), so its edge and its
        // neighbours' cross the plane at points the sums put a rounding apart.
        var snap = new Snap();
        var next = new Dictionary<V3, List<V3>>();
        foreach (var (rawFrom, rawTo) in edges)
        {
            var (from, to) = (snap.Of(rawFrom), snap.Of(rawTo));
            if (from == to)
            {
                continue;
            }
            if (!next.TryGetValue(to, out var list))
            {
                next[to] = list = [];
            }
            list.Add(from);
        }
        // Walked from the end of each run that's open first (a hair's gap where the ice folds
        // through itself, which a cut before left), so each is walked whole; then round each loop.
        var froms = new HashSet<V3>(next.Values.SelectMany(list => list));
        var ends = next.Keys.Where(point => !froms.Contains(point)).ToList();
        var loops = new List<List<V3>>();
        var open = new List<List<V3>>();
        while (next.Count > 0)
        {
            var fromEnd = ends.Count > 0;
            var start = fromEnd ? ends[^1] : next.Keys.First();
            if (fromEnd)
            {
                ends.RemoveAt(ends.Count - 1);
                if (!next.ContainsKey(start))
                {
                    continue;
                }
            }
            var loop = new List<V3> { start };
            var at = start;
            var closed = false;
            while (loop.Count <= 100000)
            {
                if (!next.TryGetValue(at, out var onward) || onward.Count == 0)
                {
                    break;
                }
                var step = onward[^1];
                onward.RemoveAt(onward.Count - 1);
                if (onward.Count == 0)
                {
                    next.Remove(at);
                }
                if (step == start)
                {
                    closed = true;
                    break;
                }
                loop.Add(step);
                at = step;
            }
            (closed ? loops : open).Add(loop);
        }
        // The open runs joined end to start across their gaps, the nearest first, and closed.
        while (open.Count > 0)
        {
            var run = open[^1];
            open.RemoveAt(open.Count - 1);
            while (open.Count > 0)
            {
                var last = run[^1];
                var nearest = open.MinBy(other => other[0].DistanceTo(last))!;
                if (nearest[0].DistanceTo(last) > run[0].DistanceTo(last))
                {
                    break;
                }
                run.AddRange(nearest);
                open.Remove(nearest);
            }
            loops.Add(run);
        }
        loops.RemoveAll(loop => loop.Count < 3);
        (double U, double V) Flat(V3 p) => (p.Dot(u), p.Dot(v));
        double Area(List<V3> loop)
        {
            var sum = 0.0;
            for (var k = 0; k < loop.Count; k++)
            {
                var (x0, y0) = Flat(loop[k]);
                var (x1, y1) = Flat(loop[(k + 1) % loop.Count]);
                sum += x0 * y1 - x1 * y0;
            }
            return sum / 2;
        }
        bool Inside(List<V3> loop, V3 point)
        {
            var (px, py) = Flat(point);
            var inside = false;
            for (int k = 0, j = loop.Count - 1; k < loop.Count; j = k++)
            {
                var (xi, yi) = Flat(loop[k]);
                var (xj, yj) = Flat(loop[j]);
                if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi)
                {
                    inside = !inside;
                }
            }
            return inside;
        }
        foreach (var loop in loops)
        {
            var before = Area(loop);
            Untangle(loop, Flat);
            if (Math.Sign(Area(loop)) != Math.Sign(before))
            {
                loop.Reverse();
            }
        }
        var areas = loops.Select(Area).ToList();
        var outers = Enumerable.Range(0, loops.Count).Where(k => areas[k] > 1e-10).ToList();
        var holes = Enumerable.Range(0, loops.Count).Where(k => areas[k] < -1e-10).ToList();
        var holeOf = new Dictionary<int, List<int>>();
        foreach (var hole in holes)
        {
            // The smallest outer loop round it holds it.
            var holder = outers
                .Where(outer => Inside(loops[outer], loops[hole][0]))
                .OrderBy(outer => areas[outer])
                .Cast<int?>()
                .FirstOrDefault();
            if (holder is { } held)
            {
                if (!holeOf.TryGetValue(held, out var list))
                {
                    holeOf[held] = list = [];
                }
                list.Add(hole);
            }
        }
        foreach (var outer in outers)
        {
            var ring = new List<V3>(loops[outer]);
            var holeStarts = new List<int>();
            foreach (var hole in holeOf.GetValueOrDefault(outer, []))
            {
                holeStarts.Add(ring.Count);
                ring.AddRange(loops[hole]);
            }
            var data = new double[ring.Count * 2];
            for (var k = 0; k < ring.Count; k++)
            {
                (data[2 * k], data[2 * k + 1]) = Flat(ring[k]);
            }
            var triangles = Earcut.Triangulate(data, [.. holeStarts]);
            var underStart = under.Points.Count;
            var overStart = over.Points.Count;
            foreach (var point in ring)
            {
                foreach (var (into, facing) in new[] { (under, n), (over, -n) })
                {
                    into.Points.Add(point);
                    into.Normals.Add(facing);
                    into.Open.Add(0.6);
                    into.Fresh.Add(fresh);
                }
            }
            // Anticlockwise seen from along n, for the face under the plane: Earcut winds them all
            // one way, which its triangles' areas, summed, say. A sliver it winds the other way, where
            // the loop nearly crosses itself, is kept so: turned, it would cover what others do.
            var turning = 0.0;
            for (var k = 0; k + 2 < triangles.Count; k += 3)
            {
                var (i, j, l) = (triangles[k], triangles[k + 1], triangles[k + 2]);
                turning += (data[2 * j] - data[2 * i]) * (data[2 * l + 1] - data[2 * i + 1]) - (data[2 * l] - data[2 * i]) * (data[2 * j + 1] - data[2 * i + 1]);
            }
            for (var k = 0; k + 2 < triangles.Count; k += 3)
            {
                var (i, j, l) = (triangles[k], triangles[k + 1], triangles[k + 2]);
                if (turning < 0)
                {
                    (j, l) = (l, j);
                }
                under.Indices.AddRange([underStart + i, underStart + j, underStart + l]);
                over.Indices.AddRange([overStart + i, overStart + l, overStart + j]);
            }
        }
    }

    /// <summary>Takes out the twists of a loop that crosses itself, in the plane: where the ice's
    /// surface folds through itself (the towers' shapes do, here and there, by a few centimetres), the
    /// break's loop does too, and Earcut would lay triangles over one another there. Each crossing of
    /// two of its edges is undone by turning round the run of points between them, until none crosses.</summary>
    private static void Untangle(List<V3> loop, Func<V3, (double U, double V)> flat)
    {
        var count = loop.Count;
        var points = loop.Select(flat).ToArray();
        static double Turn((double U, double V) a, (double U, double V) b, (double U, double V) c) =>
            (b.U - a.U) * (c.V - a.V) - (b.V - a.V) * (c.U - a.U);
        for (var pass = 0; pass < 4 * count; pass++)
        {
            var undone = false;
            for (var i = 0; i < count && !undone; i++)
            {
                var (p, q) = (points[i], points[(i + 1) % count]);
                for (var j = i + 2; j < count && !undone; j++)
                {
                    if (i == 0 && j == count - 1)
                    {
                        continue;
                    }
                    var (r, t) = (points[j], points[(j + 1) % count]);
                    if (Turn(r, t, p) * Turn(r, t, q) < 0 && Turn(p, q, r) * Turn(p, q, t) < 0)
                    {
                        loop.Reverse(i + 1, j - i);
                        Array.Reverse(points, i + 1, j - i);
                        undone = true;
                    }
                }
            }
            if (!undone)
            {
                return;
            }
        }
    }

    /// <summary>Points snapped together where they're within <see cref="Within"/> of one another: the
    /// first of them stands for all.</summary>
    private sealed class Snap
    {
        private const double Within = 1e-7;
        private readonly Dictionary<(long, long, long), List<V3>> _cells = [];

        public V3 Of(V3 point)
        {
            var (x, y, z) = ((long)Math.Floor(point.X / Within), (long)Math.Floor(point.Y / Within), (long)Math.Floor(point.Z / Within));
            for (var dx = -1L; dx <= 1; dx++)
            {
                for (var dy = -1L; dy <= 1; dy++)
                {
                    for (var dz = -1L; dz <= 1; dz++)
                    {
                        if (_cells.TryGetValue((x + dx, y + dy, z + dz), out var near))
                        {
                            foreach (var known in near)
                            {
                                if (known.DistanceTo(point) <= Within)
                                {
                                    return known;
                                }
                            }
                        }
                    }
                }
            }
            if (!_cells.TryGetValue((x, y, z), out var cell))
            {
                _cells[(x, y, z)] = cell = [];
            }
            cell.Add(point);
            return point;
        }
    }

    /// <summary>Whether <paramref name="a"/> comes before <paramref name="b"/> in order of place: x,
    /// then y, then z.</summary>
    private static bool Before(V3 a, V3 b) =>
        a.X != b.X ? a.X < b.X : a.Y != b.Y ? a.Y < b.Y : a.Z < b.Z;
}
