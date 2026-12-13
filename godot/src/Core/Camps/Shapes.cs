using System;
using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.Camps;

/// <summary>
/// The three.js shapes the camps are built of beyond <see cref="Primitives"/>, point for point as
/// three.js makes them (#454): a turned outline (<c>LatheGeometry</c>), a tube along a centripetal
/// Catmull-Rom curve (<c>TubeGeometry</c> on <c>CatmullRomCurve3</c>), and a mesh's normals
/// worked out from its triangles (<c>computeVertexNormals</c>).
/// </summary>
public static class Shapes
{
    /// <summary>An outline turned about the vertical, as <c>LatheGeometry</c>: each point an
    /// (x out, y up) of the outline, <paramref name="segments"/> steps round.</summary>
    public static Geometry Lathe(IReadOnlyList<(double X, double Y)> points, int segments, double phiStart = 0, double phiLength = Math.PI * 2)
    {
        phiLength = Math.Clamp(phiLength, 0, Math.PI * 2);
        var initNormals = new double[points.Count * 3];
        var prev = V3.Zero;
        for (var j = 0; j < points.Count; j++)
        {
            if (j == 0)
            {
                var dx = points[j + 1].X - points[j].X;
                var dy = points[j + 1].Y - points[j].Y;
                var normal = new V3(dy * 1.0, -dx, dy * 0.0);
                prev = normal;
                Put(initNormals, j, normal.Normalized());
            }
            else if (j == points.Count - 1)
            {
                Put(initNormals, j, prev.Normalized());
            }
            else
            {
                var dx = points[j + 1].X - points[j].X;
                var dy = points[j + 1].Y - points[j].Y;
                var current = new V3(dy * 1.0, -dx, dy * 0.0);
                Put(initNormals, j, (current + prev).Normalized());
                prev = current;
            }
        }
        var vertices = new List<float>();
        var uvs = new List<float>();
        var normals = new List<float>();
        var inverse = 1.0 / segments;
        for (var i = 0; i <= segments; i++)
        {
            var phi = phiStart + i * inverse * phiLength;
            var sin = Math.Sin(phi);
            var cos = Math.Cos(phi);
            for (var j = 0; j < points.Count; j++)
            {
                vertices.Add((float)(points[j].X * sin));
                vertices.Add((float)points[j].Y);
                vertices.Add((float)(points[j].X * cos));
                uvs.Add((float)((double)i / segments));
                uvs.Add((float)((double)j / (points.Count - 1)));
                normals.Add((float)(initNormals[3 * j] * sin));
                normals.Add((float)initNormals[3 * j + 1]);
                normals.Add((float)(initNormals[3 * j] * cos));
            }
        }
        var indices = new List<int>();
        for (var i = 0; i < segments; i++)
        {
            for (var j = 0; j < points.Count - 1; j++)
            {
                var a = j + i * points.Count;
                var b = a + points.Count;
                var c = a + points.Count + 1;
                var d = a + 1;
                indices.AddRange([a, b, d, c, d, b]);
            }
        }
        var geometry = new Geometry()
            .Set(Geometry.Position, [.. vertices], 3)
            .Set(Geometry.Uv, [.. uvs], 2)
            .Set(Geometry.Normal, [.. normals], 3);
        geometry.Index = [.. indices];
        return geometry;
    }

    /// <summary>A tube along points, as <c>TubeGeometry</c> on a centripetal, open
    /// <c>CatmullRomCurve3</c> through them: <paramref name="tubularSegments"/> rings along it,
    /// spaced evenly by length, each of <paramref name="radialSegments"/> sides.</summary>
    public static Geometry Tube(IReadOnlyList<V3> points, double radius, int tubularSegments, int radialSegments)
    {
        var curve = new CatmullRom(points);
        var (_, frameNormals, binormals) = curve.FrenetFrames(tubularSegments);
        var vertices = new List<float>();
        var normals = new List<float>();
        var uvs = new List<float>();
        var indices = new List<int>();
        for (var i = 0; i <= tubularSegments; i++)
        {
            var p = curve.PointAt((double)i / tubularSegments);
            var n = frameNormals[i];
            var b = binormals[i];
            for (var j = 0; j <= radialSegments; j++)
            {
                var v = (double)j / radialSegments * Math.PI * 2;
                var sin = Math.Sin(v);
                var cos = -Math.Cos(v);
                var normal = new V3(cos * n.X + sin * b.X, cos * n.Y + sin * b.Y, cos * n.Z + sin * b.Z).Normalized();
                normals.Add((float)normal.X);
                normals.Add((float)normal.Y);
                normals.Add((float)normal.Z);
                vertices.Add((float)(p.X + radius * normal.X));
                vertices.Add((float)(p.Y + radius * normal.Y));
                vertices.Add((float)(p.Z + radius * normal.Z));
            }
        }
        for (var i = 0; i <= tubularSegments; i++)
        {
            for (var j = 0; j <= radialSegments; j++)
            {
                uvs.Add((float)((double)i / tubularSegments));
                uvs.Add((float)((double)j / radialSegments));
            }
        }
        for (var j = 1; j <= tubularSegments; j++)
        {
            for (var i = 1; i <= radialSegments; i++)
            {
                var a = (radialSegments + 1) * (j - 1) + (i - 1);
                var bb = (radialSegments + 1) * j + (i - 1);
                var c = (radialSegments + 1) * j + i;
                var d = (radialSegments + 1) * (j - 1) + i;
                indices.AddRange([a, bb, d, bb, c, d]);
            }
        }
        var geometry = new Geometry()
            .Set(Geometry.Position, [.. vertices], 3)
            .Set(Geometry.Normal, [.. normals], 3)
            .Set(Geometry.Uv, [.. uvs], 2);
        geometry.Index = [.. indices];
        return geometry;
    }

    /// <summary>Each point's normal from the triangles round it, each weighted by its area, as
    /// <c>computeVertexNormals</c>: summed and kept in single precision as three.js keeps them.</summary>
    public static void ComputeNormals(Geometry geometry)
    {
        var position = geometry[Geometry.Position];
        var count = position.Count;
        var normal = geometry.Has(Geometry.Normal) && geometry[Geometry.Normal].Count == count
            ? geometry[Geometry.Normal]
            : null;
        if (normal is null)
        {
            normal = new Channel(new float[count * 3], 3);
            geometry.Set(Geometry.Normal, normal);
        }
        else
        {
            Array.Clear(normal.Data);
        }
        void Add(int point, V3 by) => normal.Set(point, normal.Vector(point) + by);
        if (geometry.Index is { } index)
        {
            for (var i = 0; i < index.Length; i += 3)
            {
                int vA = index[i], vB = index[i + 1], vC = index[i + 2];
                var pB = position.Vector(vB);
                var cb = (position.Vector(vC) - pB).Cross(position.Vector(vA) - pB);
                Add(vA, cb);
                Add(vB, cb);
                Add(vC, cb);
            }
        }
        else
        {
            for (var i = 0; i < count; i += 3)
            {
                var pB = position.Vector(i + 1);
                var cb = (position.Vector(i + 2) - pB).Cross(position.Vector(i) - pB);
                normal.Set(i, cb);
                normal.Set(i + 1, cb);
                normal.Set(i + 2, cb);
            }
        }
        for (var point = 0; point < count; point++)
        {
            normal.Set(point, normal.Vector(point).Normalized());
        }
    }

    private static void Put(double[] into, int at, V3 value)
    {
        into[3 * at] = value.X;
        into[3 * at + 1] = value.Y;
        into[3 * at + 2] = value.Z;
    }
}

/// <summary>
/// A centripetal Catmull-Rom curve through points, open at its ends, as three.js's
/// <c>CatmullRomCurve3</c> and its <c>Curve</c> work it: its points by the curve's own measure,
/// by length (from 200 chords, <c>arcLengthDivisions</c>), its tangents and its Frenet frames.
/// </summary>
public sealed class CatmullRom(IReadOnlyList<V3> points)
{
    private const int Divisions = 200;
    /// <summary>JavaScript's <c>Number.EPSILON</c>.</summary>
    private const double JsEpsilon = 2.220446049250313e-16;
    private double[]? _lengths;

    /// <summary>The point <paramref name="t"/> of the way along the curve by its own measure.</summary>
    public V3 Point(double t)
    {
        var l = points.Count;
        var p = (l - 1) * t;
        var intPoint = (int)Math.Floor(p);
        var weight = p - intPoint;
        if (weight == 0 && intPoint == l - 1)
        {
            intPoint = l - 2;
            weight = 1;
        }
        var p0 = intPoint > 0 ? points[(intPoint - 1) % l] : points[0] - points[1] + points[0];
        var p1 = points[intPoint % l];
        var p2 = points[(intPoint + 1) % l];
        var p3 = intPoint + 2 < l ? points[(intPoint + 2) % l] : points[l - 1] - points[l - 2] + points[l - 1];
        var dt0 = Math.Pow((p1 - p0).LengthSquared, 0.25);
        var dt1 = Math.Pow((p2 - p1).LengthSquared, 0.25);
        var dt2 = Math.Pow((p3 - p2).LengthSquared, 0.25);
        if (dt1 < 1e-4)
        {
            dt1 = 1.0;
        }
        if (dt0 < 1e-4)
        {
            dt0 = dt1;
        }
        if (dt2 < 1e-4)
        {
            dt2 = dt1;
        }
        return new V3(
            Cubic(p0.X, p1.X, p2.X, p3.X, dt0, dt1, dt2, weight),
            Cubic(p0.Y, p1.Y, p2.Y, p3.Y, dt0, dt1, dt2, weight),
            Cubic(p0.Z, p1.Z, p2.Z, p3.Z, dt0, dt1, dt2, weight));
    }

    /// <summary>The point <paramref name="u"/> of the way along the curve by length.</summary>
    public V3 PointAt(double u) => Point(ByLength(u));

    /// <summary>The unit way along the curve at <paramref name="t"/>, from a step either side.</summary>
    public V3 Tangent(double t)
    {
        const double delta = 0.0001;
        var t1 = Math.Max(t - delta, 0);
        var t2 = Math.Min(t + delta, 1);
        return (Point(t2) - Point(t1)).Normalized();
    }

    public V3 TangentAt(double u) => Tangent(ByLength(u));

    /// <summary>The curve's Frenet frames at <paramref name="segments"/> + 1 steps along it by
    /// length, as <c>computeFrenetFrames</c> turns each from the last.</summary>
    public (V3[] Tangents, V3[] Normals, V3[] Binormals) FrenetFrames(int segments)
    {
        var tangents = new V3[segments + 1];
        var normals = new V3[segments + 1];
        var binormals = new V3[segments + 1];
        for (var i = 0; i <= segments; i++)
        {
            tangents[i] = TangentAt((double)i / segments);
        }
        var min = double.MaxValue;
        var tx = Math.Abs(tangents[0].X);
        var ty = Math.Abs(tangents[0].Y);
        var tz = Math.Abs(tangents[0].Z);
        var normal = V3.Zero;
        if (tx <= min)
        {
            min = tx;
            normal = new V3(1, 0, 0);
        }
        if (ty <= min)
        {
            min = ty;
            normal = new V3(0, 1, 0);
        }
        if (tz <= min)
        {
            normal = new V3(0, 0, 1);
        }
        var vec = tangents[0].Cross(normal).Normalized();
        normals[0] = tangents[0].Cross(vec);
        binormals[0] = tangents[0].Cross(normals[0]);
        for (var i = 1; i <= segments; i++)
        {
            normals[i] = normals[i - 1];
            binormals[i] = binormals[i - 1];
            vec = tangents[i - 1].Cross(tangents[i]);
            if (vec.Length > JsEpsilon)
            {
                vec = vec.Normalized();
                var theta = Math.Acos(Math.Clamp(tangents[i - 1].Dot(tangents[i]), -1, 1));
                normals[i] = RotateAbout(normals[i], vec, theta);
            }
            binormals[i] = tangents[i].Cross(normals[i]);
        }
        return (tangents, normals, binormals);
    }

    /// <summary>The share of the curve's own measure at <paramref name="u"/> of its length, as
    /// <c>getUtoTmapping</c> finds it among its chords' lengths.</summary>
    public double ByLength(double u)
    {
        var lengths = _lengths ??= Lengths();
        var il = lengths.Length;
        var target = u * lengths[il - 1];
        int low = 0, high = il - 1;
        while (low <= high)
        {
            var i = (int)Math.Floor(low + (high - low) / 2.0);
            var comparison = lengths[i] - target;
            if (comparison < 0)
            {
                low = i + 1;
            }
            else if (comparison > 0)
            {
                high = i - 1;
            }
            else
            {
                high = i;
                break;
            }
        }
        var at = high;
        if (lengths[at] == target)
        {
            return (double)at / (il - 1);
        }
        var before = lengths[at];
        var after = lengths[at + 1];
        return (at + (target - before) / (after - before)) / (il - 1);
    }

    private double[] Lengths()
    {
        var cache = new double[Divisions + 1];
        var last = Point(0);
        var sum = 0.0;
        for (var p = 1; p <= Divisions; p++)
        {
            var current = Point((double)p / Divisions);
            sum += current.DistanceTo(last);
            cache[p] = sum;
            last = current;
        }
        return cache;
    }

    /// <summary>A way turned about a unit axis, as a vector by three.js's <c>makeRotationAxis</c>.</summary>
    private static V3 RotateAbout(V3 v, V3 axis, double angle)
    {
        var c = Math.Cos(angle);
        var s = Math.Sin(angle);
        var t = 1 - c;
        double x = axis.X, y = axis.Y, z = axis.Z;
        double tx = t * x, ty = t * y;
        // Row by row, as three.js sets the matrix; applied as a point with w = 1.
        var r0 = new V3(tx * x + c, tx * y - s * z, tx * z + s * y);
        var r1 = new V3(tx * y + s * z, ty * y + c, ty * z - s * x);
        var r2 = new V3(tx * z - s * y, ty * z + s * x, t * z * z + c);
        return new V3(r0.Dot(v), r1.Dot(v), r2.Dot(v));
    }

    /// <summary>One coordinate of the non-uniform Catmull-Rom cubic between p1 and p2.</summary>
    private static double Cubic(double x0, double x1, double x2, double x3, double dt0, double dt1, double dt2, double t)
    {
        var t1 = (x1 - x0) / dt0 - (x2 - x0) / (dt0 + dt1) + (x2 - x1) / dt1;
        var t2 = (x2 - x1) / dt1 - (x3 - x1) / (dt1 + dt2) + (x3 - x2) / dt2;
        t1 *= dt1;
        t2 *= dt1;
        var c0 = x1;
        var c1 = t1;
        var c2 = -3 * x1 + 3 * x2 - 2 * t1 - t2;
        var c3 = 2 * x1 - 2 * x2 + t1 + t2;
        var tt = t * t;
        return c0 + c1 * t + c2 * tt + c3 * tt * t;
    }
}
