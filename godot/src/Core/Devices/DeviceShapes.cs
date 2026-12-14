using System;
using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.Devices;

/// <summary>
/// The shapes the devices are made of that the solids' simple pieces aren't (#486): a box with
/// rounded edges, a radio's case or a key, its points shared between its faces so it shades round
/// its edges; and the weather meter's case, an outline round at its top with the impeller's hole
/// through it, its edges eased. Made in metres, in three.js's frame (x right, y up, z out of the
/// face), their triangles' fronts turning anticlockwise, as the solids' pieces are.
/// </summary>
public static class DeviceShapes
{
    /// <summary>A box <paramref name="width"/> by <paramref name="height"/> by <paramref name="depth"/>,
    /// its middle at the origin, its edges and corners rounded <paramref name="radius"/>, in
    /// <paramref name="segments"/> steps round each edge.</summary>
    public static Geometry RoundedBox(double width, double height, double depth, double radius, int segments = 4)
    {
        var half = new V3(width / 2, height / 2, depth / 2);
        radius = Math.Max(1e-6, Math.Min(radius, Math.Min(half.X, Math.Min(half.Y, half.Z))));
        var inner = new V3(half.X - radius, half.Y - radius, half.Z - radius);
        var positions = new List<float>();
        var normals = new List<float>();
        var indices = new List<int>();
        var shared = new Dictionary<(long, long, long), int>();
        // Each face's normal and its two ways across, their cross product the normal.
        (V3 Normal, V3 U, V3 V)[] faces =
        [
            (new V3(1, 0, 0), new V3(0, 0, -1), new V3(0, 1, 0)),
            (new V3(-1, 0, 0), new V3(0, 0, 1), new V3(0, 1, 0)),
            (new V3(0, 1, 0), new V3(1, 0, 0), new V3(0, 0, -1)),
            (new V3(0, -1, 0), new V3(1, 0, 0), new V3(0, 0, 1)),
            (new V3(0, 0, 1), new V3(1, 0, 0), new V3(0, 1, 0)),
            (new V3(0, 0, -1), new V3(-1, 0, 0), new V3(0, 1, 0)),
        ];
        foreach (var (normal, u, v) in faces)
        {
            var across = Steps(Extent(half, u), radius, segments);
            var down = Steps(Extent(half, v), radius, segments);
            var grid = new int[across.Length, down.Length];
            for (var i = 0; i < across.Length; i++)
            {
                for (var j = 0; j < down.Length; j++)
                {
                    var flat = normal.Times(half) + u * across[i] + v * down[j];
                    var core = new V3(Math.Clamp(flat.X, -inner.X, inner.X), Math.Clamp(flat.Y, -inner.Y, inner.Y), Math.Clamp(flat.Z, -inner.Z, inner.Z));
                    var off = flat - core;
                    var way = off.Length > 1e-12 ? off.Normalized() : normal;
                    var point = core + way * radius;
                    var key = (Key(point.X), Key(point.Y), Key(point.Z));
                    if (!shared.TryGetValue(key, out var index))
                    {
                        index = positions.Count / 3;
                        shared[key] = index;
                        Push(positions, point);
                        Push(normals, way);
                    }
                    grid[i, j] = index;
                }
            }
            for (var i = 0; i + 1 < across.Length; i++)
            {
                for (var j = 0; j + 1 < down.Length; j++)
                {
                    var (a, b, c, d) = (grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]);
                    Triangle(indices, a, b, c);
                    Triangle(indices, a, c, d);
                }
            }
        }
        return Made(positions, normals, indices);
    }

    /// <summary>
    /// A flat case cut from an outline that is convex, with a round hole through it, its middle plane
    /// at z = 0, <paramref name="depth"/> deep, its edges, the hole's too, eased by a quarter round of
    /// <paramref name="bevel"/> so it keeps the outline's size at its middle, as three.js's
    /// <c>ExtrudeGeometry</c> eases them with a bevel offset in. The outline's points go anticlockwise
    /// round the hole's middle, which is inside it.
    /// </summary>
    public static Geometry Holed(IReadOnlyList<(double X, double Y)> outline, (double X, double Y) hole, double holeRadius, double depth, double bevel, int bevelSteps = 3)
    {
        var count = outline.Count;
        var positions = new List<float>();
        var normals = new List<float>();
        var indices = new List<int>();
        // The way out of the outline at each of its points: the average of its two sides' ways out.
        var outward = new V3[count];
        for (var k = 0; k < count; k++)
        {
            var before = outline[(k + count - 1) % count];
            var after = outline[(k + 1) % count];
            var along = new V3(after.X - before.X, after.Y - before.Y, 0).Normalized();
            outward[k] = new V3(along.Y, -along.X, 0);
        }
        var holeWays = new V3[count];
        for (var k = 0; k < count; k++)
        {
            holeWays[k] = new V3(outline[k].X - hole.X, outline[k].Y - hole.Y, 0).Normalized();
        }
        var half = depth / 2;
        int Ring(Func<int, (V3 Point, V3 Normal)> make)
        {
            var first = positions.Count / 3;
            for (var k = 0; k < count; k++)
            {
                var (point, normal) = make(k);
                Push(positions, point);
                Push(normals, normal);
            }
            return first;
        }
        void Join(int from, int to)
        {
            for (var k = 0; k < count; k++)
            {
                var next = (k + 1) % count;
                Triangle(indices, from + k, from + next, to + next);
                Triangle(indices, from + k, to + next, to + k);
            }
        }
        V3 Out(int k) => new(outline[k].X, outline[k].Y, 0);
        V3 Hole(int k, double radius) => new V3(hole.X, hole.Y, 0) + holeWays[k] * radius;
        // The outside, from the front's edge round its eased edge, down the side, and round the
        // back's eased edge to the back's edge.
        var front = new V3(0, 0, 1);
        var outside = new List<int>();
        for (var step = 0; step <= bevelSteps; step++)
        {
            var phi = Math.PI / 2 * step / bevelSteps;
            var inset = bevel * (1 - Math.Sin(phi));
            var z = half - bevel + bevel * Math.Cos(phi);
            outside.Add(Ring(k => (Out(k) - outward[k] * inset + front * z, (outward[k] * Math.Sin(phi) + front * Math.Cos(phi)).Normalized())));
        }
        for (var step = bevelSteps; step >= 0; step--)
        {
            var phi = Math.PI / 2 * step / bevelSteps;
            var inset = bevel * (1 - Math.Sin(phi));
            var z = -(half - bevel + bevel * Math.Cos(phi));
            outside.Add(Ring(k => (Out(k) - outward[k] * inset + front * z, (outward[k] * Math.Sin(phi) - front * Math.Cos(phi)).Normalized())));
        }
        for (var ring = 0; ring + 1 < outside.Count; ring++)
        {
            Join(outside[ring + 1], outside[ring]);
        }
        // The hole's wall, its normals in towards the hole's middle, eased at both faces.
        var inside = new List<int>();
        for (var step = 0; step <= bevelSteps; step++)
        {
            var phi = Math.PI / 2 * step / bevelSteps;
            var widen = bevel * (1 - Math.Sin(phi));
            var z = half - bevel + bevel * Math.Cos(phi);
            inside.Add(Ring(k => (Hole(k, holeRadius + widen) + front * z, (-holeWays[k] * Math.Sin(phi) + front * Math.Cos(phi)).Normalized())));
        }
        for (var step = bevelSteps; step >= 0; step--)
        {
            var phi = Math.PI / 2 * step / bevelSteps;
            var widen = bevel * (1 - Math.Sin(phi));
            var z = -(half - bevel + bevel * Math.Cos(phi));
            inside.Add(Ring(k => (Hole(k, holeRadius + widen) + front * z, (-holeWays[k] * Math.Sin(phi) - front * Math.Cos(phi)).Normalized())));
        }
        for (var ring = 0; ring + 1 < inside.Count; ring++)
        {
            Join(inside[ring], inside[ring + 1]);
        }
        // The front and the back: the flat between the eased outline and the eased hole.
        var frontOuter = Ring(k => (Out(k) - outward[k] * bevel + front * half, front));
        var frontHole = Ring(k => (Hole(k, holeRadius + bevel) + front * half, front));
        Join(frontOuter, frontHole);
        var backOuter = Ring(k => (Out(k) - outward[k] * bevel - front * half, -front));
        var backHole = Ring(k => (Hole(k, holeRadius + bevel) - front * half, -front));
        Join(backHole, backOuter);
        return Made(positions, normals, indices);
    }

    /// <summary>Where a box's grid stands along one way: a quarter round's steps at each end, then
    /// one stretch between, from −half to half.</summary>
    private static double[] Steps(double half, double radius, int segments)
    {
        var steps = new List<double>();
        for (var k = 0; k <= segments; k++)
        {
            steps.Add(-half + radius * (1 - Math.Cos(Math.PI / 2 * k / segments)));
        }
        for (var k = segments; k >= 0; k--)
        {
            steps.Add(half - radius * (1 - Math.Cos(Math.PI / 2 * k / segments)));
        }
        return [.. steps];
    }

    private static double Extent(V3 half, V3 way) => Math.Abs(way.X) * half.X + Math.Abs(way.Y) * half.Y + Math.Abs(way.Z) * half.Z;

    private static long Key(double value) => (long)Math.Round(value * 1e7);

    private static void Push(List<float> list, V3 v)
    {
        list.Add((float)v.X);
        list.Add((float)v.Y);
        list.Add((float)v.Z);
    }

    private static void Triangle(List<int> indices, int a, int b, int c)
    {
        if (a == b || b == c || a == c)
        {
            return;
        }
        indices.Add(a);
        indices.Add(b);
        indices.Add(c);
    }

    private static Geometry Made(List<float> positions, List<float> normals, List<int> indices)
    {
        var geometry = new Geometry();
        geometry.Set(Geometry.Position, [.. positions], 3);
        geometry.Set(Geometry.Normal, [.. normals], 3);
        geometry.Index = [.. indices];
        return geometry;
    }
}
