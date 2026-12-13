using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Core.Ropes;

namespace Everest.Core.Kit;

/// <summary>
/// A smooth line through points, centripetal Catmull-Rom, closed or open: three.js's
/// <c>CatmullRomCurve3</c> with its <c>Curve</c>'s measuring and its frames, point for point, for
/// the tubes of a carabiner's loop and a sling (#453).
/// </summary>
public sealed class CatmullRom(IReadOnlyList<V3> points, bool closed)
{
    /// <summary>How finely the curve is measured, as three.js does.</summary>
    private const int Divisions = 200;

    /// <summary>JavaScript's <c>Number.EPSILON</c>.</summary>
    private const double Epsilon = 2.220446049250313e-16;

    private double[]? _lengths;

    public IReadOnlyList<V3> Points { get; } = points;

    public bool Closed { get; } = closed;

    /// <summary>The point <paramref name="t"/> of the way along, by the curve's own measure.</summary>
    public V3 Point(double t)
    {
        var points = Points;
        var l = points.Count;
        var p = (l - (Closed ? 0 : 1)) * t;
        var intPoint = (int)Math.Floor(p);
        var weight = p - intPoint;
        if (Closed)
        {
            intPoint += intPoint > 0 ? 0 : ((int)Math.Floor((double)Math.Abs(intPoint) / l) + 1) * l;
        }
        else if (weight == 0 && intPoint == l - 1)
        {
            intPoint = l - 2;
            weight = 1;
        }
        V3 p0;
        if (Closed || intPoint > 0)
        {
            p0 = points[(intPoint - 1) % l];
        }
        else
        {
            p0 = points[0] - points[1] + points[0];
        }
        var p1 = points[intPoint % l];
        var p2 = points[(intPoint + 1) % l];
        var p3 = Closed || intPoint + 2 < l ? points[(intPoint + 2) % l] : points[l - 1] - points[l - 2] + points[l - 1];
        var dt0 = JsTrig.Pow(Squared(p0, p1), 0.25);
        var dt1 = JsTrig.Pow(Squared(p1, p2), 0.25);
        var dt2 = JsTrig.Pow(Squared(p2, p3), 0.25);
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

    /// <summary>The point <paramref name="u"/> of the way along by length.</summary>
    public V3 PointAt(double u) => Point(UtoT(u));

    /// <summary>The curve's length to each of its <see cref="Divisions"/> steps, as three.js
    /// measures it.</summary>
    public double[] Lengths()
    {
        if (_lengths is not null)
        {
            return _lengths;
        }
        var cache = new double[Divisions + 1];
        var last = Point(0);
        var sum = 0.0;
        for (var p = 1; p <= Divisions; p += 1)
        {
            var current = Point((double)p / Divisions);
            sum += Math.Sqrt(Squared(current, last));
            cache[p] = sum;
            last = current;
        }
        _lengths = cache;
        return cache;
    }

    /// <summary>The way along at <paramref name="u"/> of the way along by length.</summary>
    public V3 TangentAt(double u) => Tangent(UtoT(u));

    /// <summary>The frames three.js's tubes are swept along: each step's way along, and the
    /// ways out from it, turned as little as the curve turns.</summary>
    public (V3[] Tangents, V3[] Normals, V3[] Binormals) Frames(int segments, bool closed)
    {
        var tangents = new V3[segments + 1];
        var normals = new V3[segments + 1];
        var binormals = new V3[segments + 1];
        for (var i = 0; i <= segments; i += 1)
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
        for (var i = 1; i <= segments; i += 1)
        {
            normals[i] = normals[i - 1];
            binormals[i] = binormals[i - 1];
            vec = tangents[i - 1].Cross(tangents[i]);
            if (vec.Length > Epsilon)
            {
                vec = vec.Normalized();
                var theta = Math.Acos(Clamp(tangents[i - 1].Dot(tangents[i]), -1, 1));
                normals[i] = Turned(normals[i], vec, theta);
            }
            binormals[i] = tangents[i].Cross(normals[i]);
        }
        if (closed)
        {
            var theta = Math.Acos(Clamp(normals[0].Dot(normals[segments]), -1, 1));
            theta /= segments;
            vec = normals[0].Cross(normals[segments]);
            if (tangents[0].Dot(vec) > 0)
            {
                theta = -theta;
            }
            for (var i = 1; i <= segments; i += 1)
            {
                normals[i] = Turned(normals[i], tangents[i], theta * i);
                binormals[i] = tangents[i].Cross(normals[i]);
            }
        }
        return (tangents, normals, binormals);
    }

    private V3 Tangent(double t)
    {
        const double delta = 0.0001;
        var t1 = t - delta;
        var t2 = t + delta;
        if (t1 < 0)
        {
            t1 = 0;
        }
        if (t2 > 1)
        {
            t2 = 1;
        }
        return (Point(t2) - Point(t1)).Normalized();
    }

    private double UtoT(double u)
    {
        var arcLengths = Lengths();
        var il = arcLengths.Length;
        var target = u * arcLengths[il - 1];
        var low = 0;
        var high = il - 1;
        while (low <= high)
        {
            var i = (int)Math.Floor(low + (high - low) / 2.0);
            var comparison = arcLengths[i] - target;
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
        if (arcLengths[at] == target)
        {
            return (double)at / (il - 1);
        }
        var before = arcLengths[at];
        var after = arcLengths[at + 1];
        return (at + (target - before) / (after - before)) / (il - 1);
    }

    /// <summary>A way turned <paramref name="angle"/> about <paramref name="axis"/>, as three.js's
    /// <c>makeRotationAxis</c> and <c>applyMatrix4</c> turn it.</summary>
    internal static V3 Turned(V3 way, V3 axis, double angle)
    {
        var c = JsTrig.Cos(angle);
        var s = JsTrig.Sin(angle);
        var t = 1 - c;
        var (x, y, z) = (axis.X, axis.Y, axis.Z);
        var tx = t * x;
        var ty = t * y;
        return new V3(
            (tx * x + c) * way.X + (tx * y - s * z) * way.Y + (tx * z + s * y) * way.Z + 0,
            (tx * y + s * z) * way.X + (ty * y + c) * way.Y + (ty * z - s * x) * way.Z + 0,
            (tx * z - s * y) * way.X + (ty * z + s * x) * way.Y + (t * z * z + c) * way.Z + 0);
    }

    private static double Squared(V3 a, V3 b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        var dz = a.Z - b.Z;
        return dx * dx + dy * dy + dz * dz;
    }

    private static double Clamp(double value, double min, double max) => Math.Max(min, Math.Min(max, value));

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
        var ttt = tt * t;
        return c0 + c1 * t + c2 * tt + c3 * ttt;
    }
}

/// <summary>three.js's <c>TubeGeometry</c> and <c>CylinderGeometry</c> as the rope's hardware uses
/// them, point for point.</summary>
public static class Tubes
{
    /// <summary>A tube <paramref name="radius"/> round along <paramref name="path"/>, sampled evenly
    /// by length <paramref name="tubular"/> times, <paramref name="radial"/> sides.</summary>
    public static Geometry Tube(CatmullRom path, int tubular, double radius, int radial, bool closed)
    {
        var (_, frameNormals, frameBinormals) = path.Frames(tubular, closed);
        var vertices = new List<float>();
        var normals = new List<float>();
        var uvs = new List<float>();
        var indices = new List<int>();
        void Segment(int i)
        {
            var p = path.PointAt((double)i / tubular);
            var n = frameNormals[i];
            var b = frameBinormals[i];
            for (var j = 0; j <= radial; j += 1)
            {
                var v = (double)j / radial * Math.PI * 2;
                var sin = JsTrig.Sin(v);
                var cos = -JsTrig.Cos(v);
                var normal = new V3(cos * n.X + sin * b.X, cos * n.Y + sin * b.Y, cos * n.Z + sin * b.Z).Normalized();
                normals.AddRange([(float)normal.X, (float)normal.Y, (float)normal.Z]);
                vertices.AddRange([(float)(p.X + radius * normal.X), (float)(p.Y + radius * normal.Y), (float)(p.Z + radius * normal.Z)]);
            }
        }
        for (var i = 0; i < tubular; i += 1)
        {
            Segment(i);
        }
        Segment(closed ? 0 : tubular);
        for (var i = 0; i <= tubular; i += 1)
        {
            for (var j = 0; j <= radial; j += 1)
            {
                uvs.Add((float)((double)i / tubular));
                uvs.Add((float)((double)j / radial));
            }
        }
        for (var j = 1; j <= tubular; j += 1)
        {
            for (var i = 1; i <= radial; i += 1)
            {
                var a = (radial + 1) * (j - 1) + (i - 1);
                var b = (radial + 1) * j + (i - 1);
                var c = (radial + 1) * j + i;
                var d = (radial + 1) * (j - 1) + i;
                indices.AddRange([a, b, d, b, c, d]);
            }
        }
        var geometry = new Geometry()
            .Set(Geometry.Position, [.. vertices], 3)
            .Set(Geometry.Normal, [.. normals], 3)
            .Set(Geometry.Uv, [.. uvs], 2);
        geometry.Index = [.. indices];
        return geometry;
    }

    /// <summary>The open side of a cylinder from <paramref name="thetaStart"/> round
    /// <paramref name="thetaLength"/>, no caps: three.js's <c>CylinderGeometry</c> with
    /// <c>openEnded</c>.</summary>
    public static Geometry OpenCylinder(double radiusTop, double radiusBottom, double height, int radialSegments, int heightSegments, double thetaStart, double thetaLength)
    {
        var vertices = new List<float>();
        var normals = new List<float>();
        var uvs = new List<float>();
        var indices = new List<int>();
        var index = 0;
        var halfHeight = height / 2;
        var rows = new List<int[]>();
        var slope = (radiusBottom - radiusTop) / height;
        for (var y = 0; y <= heightSegments; y += 1)
        {
            var row = new int[radialSegments + 1];
            var v = (double)y / heightSegments;
            var radius = v * (radiusBottom - radiusTop) + radiusTop;
            for (var x = 0; x <= radialSegments; x += 1)
            {
                var u = (double)x / radialSegments;
                var theta = u * thetaLength + thetaStart;
                var sin = JsTrig.Sin(theta);
                var cos = JsTrig.Cos(theta);
                vertices.AddRange([(float)(radius * sin), (float)(-v * height + halfHeight), (float)(radius * cos)]);
                var normal = new V3(sin, slope, cos).Normalized();
                normals.AddRange([(float)normal.X, (float)normal.Y, (float)normal.Z]);
                uvs.AddRange([(float)u, (float)(1 - v)]);
                row[x] = index++;
            }
            rows.Add(row);
        }
        for (var x = 0; x < radialSegments; x += 1)
        {
            for (var y = 0; y < heightSegments; y += 1)
            {
                var a = rows[y][x];
                var b = rows[y + 1][x];
                var c = rows[y + 1][x + 1];
                var d = rows[y][x + 1];
                if (radiusTop > 0 || y != 0)
                {
                    indices.AddRange([a, b, d]);
                }
                if (radiusBottom > 0 || y != heightSegments - 1)
                {
                    indices.AddRange([b, c, d]);
                }
            }
        }
        var geometry = new Geometry()
            .Set(Geometry.Position, [.. vertices], 3)
            .Set(Geometry.Normal, [.. normals], 3)
            .Set(Geometry.Uv, [.. uvs], 2);
        geometry.Index = [.. indices];
        return geometry;
    }
}
