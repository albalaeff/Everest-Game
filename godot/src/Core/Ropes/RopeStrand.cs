using System;
using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.Ropes;

/// <summary>
/// A rope as a tube along a line of points (#329; today's <c>RopeStrand</c>, #453): a fixed line,
/// a cowstail, a knot. Each ring of the tube is the rope's centre with the way out to each of its
/// sides, the way along, how far along and how far round, for the rope's shader to put the radius
/// and the braid on. The way out is carried from ring to ring, turned only as much as the rope
/// turns, so the braid never spins round a rope as it swings. It holds up to <see cref="Capacity"/>
/// points and draws as many as it's given (<see cref="Count"/>); the game hands its arrays to the
/// graphics card as they are.
/// </summary>
public sealed class RopeStrand
{
    /// <summary>How many sides a ring has.</summary>
    public const int Sides = 6;

    /// <summary>How many points a ring has: its sides', the first twice, so the braid wraps.</summary>
    public const int Ring = Sides + 1;

    /// <summary>Where the bends a piece goes through are, as <see cref="Smoothed"/> asks for them.</summary>
    [ThreadStatic]
    private static List<V3>? _bends;

    private V3 _out;

    /// <summary><paramref name="radius"/> in metres, <paramref name="colour"/> the rope's own (sRGB
    /// hex); <paramref name="capacity"/> the most points it's drawn along.</summary>
    public RopeStrand(int capacity, double radius, int colour)
    {
        Capacity = capacity;
        Radius = radius;
        Colour = colour;
        var points = capacity * Ring;
        Centres = new float[points * 3];
        Acrosses = new float[points * 3];
        Aheads = new float[points * 3];
        Alongs = new float[points];
        Rounds = new float[points];
        for (var point = 0; point < points; point += 1)
        {
            Rounds[point] = (float)(point % Ring) / Sides;
        }
        var indices = new List<int>();
        for (var at = 0; at < capacity - 1; at += 1)
        {
            for (var side = 0; side < Sides; side += 1)
            {
                var a = at * Ring + side;
                var c = a + Ring;
                indices.AddRange([a, a + 1, c, a + 1, c + 1, c]);
            }
        }
        Index = [.. indices];
    }

    public int Capacity { get; }

    public double Radius { get; }

    public int Colour { get; }

    /// <summary>Each point's centre of the rope, way out from it and way along it, x, y and z each;
    /// how far along the rope it is and how far round, a share of the way.</summary>
    public float[] Centres { get; }
    public float[] Acrosses { get; }
    public float[] Aheads { get; }
    public float[] Alongs { get; }
    public float[] Rounds { get; }

    /// <summary>The triangles, three points each, of the whole capacity.</summary>
    public int[] Index { get; }

    /// <summary>How many points it's drawn along now.</summary>
    public int Count { get; private set; }

    /// <summary>How many of <see cref="Index"/> it draws now.</summary>
    public int Drawn => Math.Max(Count - 1, 0) * Sides * 6;

    /// <summary>How many triangles it draws now.</summary>
    public int Triangles => Math.Max(Count - 1, 0) * Sides * 2;

    /// <summary>The tube along <paramref name="count"/> of <paramref name="points"/> (all of them,
    /// if not said), as far along the rope as <paramref name="start"/> metres at the first.</summary>
    public void Along(IReadOnlyList<V3> points, int? count = null, double start = 0)
    {
        var used = Math.Min(Math.Min(count ?? points.Count, points.Count), Capacity);
        var along = start;
        for (var at = 0; at < used; at += 1)
        {
            var here = points[at];
            var before = points[Math.Max(at - 1, 0)];
            var after = points[Math.Min(at + 1, used - 1)];
            var ahead = new V3(after.X - before.X, after.Y - before.Y, after.Z - before.Z);
            if (ahead.LengthSquared < 1e-12)
            {
                ahead = new V3(0, 0, -1);
            }
            ahead = ahead.Normalized();
            if (at == 0)
            {
                // The first ring's sides start from the horizontal across the rope.
                _out = new V3(-ahead.Z, 0, ahead.X);
                if (_out.LengthSquared < 1e-8)
                {
                    _out = new V3(1, 0, 0);
                }
            }
            else
            {
                along += Js.Hypot(here.X - before.X, here.Y - before.Y, here.Z - before.Z);
            }
            // Carried on: the last ring's way out, less what lies along the rope now.
            _out += ahead * -_out.Dot(ahead);
            if (_out.LengthSquared < 1e-10)
            {
                _out = new V3(-ahead.Z, 0, ahead.X);
            }
            _out = _out.Normalized();
            var over = ahead.Cross(_out);
            for (var side = 0; side < Ring; side += 1)
            {
                var angle = (double)side / Sides * 2 * Math.PI;
                var turned = _out * JsTrig.Cos(angle) + over * JsTrig.Sin(angle);
                var index = at * Ring + side;
                var three = 3 * index;
                Centres[three] = (float)here.X;
                Centres[three + 1] = (float)here.Y;
                Centres[three + 2] = (float)here.Z;
                Acrosses[three] = (float)turned.X;
                Acrosses[three + 1] = (float)turned.Y;
                Acrosses[three + 2] = (float)turned.Z;
                Aheads[three] = (float)ahead.X;
                Aheads[three + 1] = (float)ahead.Y;
                Aheads[three + 2] = (float)ahead.Z;
                Alongs[index] = (float)along;
            }
        }
        Count = used;
    }

    /// <summary>The whole tube as one geometry, every point of its capacity, as three.js keeps a
    /// strand's: its centres (<c>position</c>), ways out and along, how far along and round, its
    /// radius and its colour (linear) each point; for a strand that stays as it was made, a knot,
    /// merged with others.</summary>
    public Geometry Whole()
    {
        var points = Capacity * Ring;
        var linear = Colours.Linear(Colour);
        var geometry = new Geometry()
            .Set(Geometry.Position, (float[])Centres.Clone(), 3)
            .Set("aAcross", (float[])Acrosses.Clone(), 3)
            .Set("aAhead", (float[])Aheads.Clone(), 3)
            .Set("aAlong", (float[])Alongs.Clone(), 1)
            .Set("aRound", (float[])Rounds.Clone(), 1)
            .Set("aRadius", Channel.Filled(points, (float)Radius))
            .Set("aColor", Channel.Filled(points, (float)linear.X, (float)linear.Y, (float)linear.Z));
        geometry.Index = (int[])Index.Clone();
        return geometry;
    }

    /// <summary>A smooth line through <paramref name="count"/> points of a rope, x, y and z each,
    /// <paramref name="pieces"/> to the piece between two, into <paramref name="into"/>, which grows
    /// to hold it: a Catmull-Rom spline, as the points are evenly apart along the rope; but a piece
    /// <paramref name="bent"/> (where, in order along it; how many bends), over an edge or through a
    /// carabiner, straight to each bend and on from it, as a rope goes over an edge or through a
    /// ring. How many points it is.</summary>
    public static int Smoothed(float[] points, int count, int pieces, List<V3> into, Func<int, List<V3>, int>? bent = null)
    {
        var total = (count - 1) * pieces + 1;
        while (into.Count < total)
        {
            into.Add(V3.Zero);
        }
        double At(int index, int axis) => points[3 * Math.Min(Math.Max(index, 0), count - 1) + axis];
        var bends = _bends ??= [];
        var made = 0;
        for (var index = 0; index < count - 1; index += 1)
        {
            var over = bent?.Invoke(index, bends) ?? 0;
            for (var piece = 0; piece < pieces; piece += 1)
            {
                var t = (double)piece / pieces;
                if (over > 0)
                {
                    into[made] = Through(points, index, bends, over, t);
                }
                else
                {
                    var t2 = t * t;
                    var t3 = t2 * t;
                    double Axis(int which)
                    {
                        var p0 = At(index - 1, which);
                        var p1 = At(index, which);
                        var p2 = At(index + 1, which);
                        var p3 = At(index + 2, which);
                        return 0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (3 * p1 - p0 - 3 * p2 + p3) * t3);
                    }
                    into[made] = new V3(Axis(0), Axis(1), Axis(2));
                }
                made += 1;
            }
        }
        into[made] = new V3(At(count - 1, 0), At(count - 1, 1), At(count - 1, 2));
        return made + 1;
    }

    /// <summary>Every <paramref name="stride"/>th of <paramref name="count"/> points of a rope, x, y
    /// and z each, and its last, into <paramref name="into"/>, which grows to hold them: a rope
    /// drawn coarsely, far off. How many points it is.</summary>
    public static int Thinned(float[] points, int count, int stride, List<V3> into)
    {
        var step = Math.Max(stride, 1);
        var made = 0;
        for (var index = 0; index < count; index += step)
        {
            Put(into, made, new V3(points[3 * index], points[3 * index + 1], points[3 * index + 2]));
            made += 1;
        }
        if ((count - 1) % step != 0)
        {
            var last = 3 * (count - 1);
            Put(into, made, new V3(points[last], points[last + 1], points[last + 2]));
            made += 1;
        }
        return made;
    }

    /// <summary>The point <paramref name="t"/> of the way along the piece <paramref name="index"/>
    /// of a rope, from its first point through its <paramref name="count"/> bends, and on to its
    /// second: a share of the way, all told, so a bend near a point takes as little of it as it should.</summary>
    private static V3 Through(float[] points, int index, List<V3> bends, int count, double t)
    {
        var a = 3 * index;
        double startX = points[a];
        double startY = points[a + 1];
        double startZ = points[a + 2];
        double endX = points[a + 3];
        double endY = points[a + 4];
        double endZ = points[a + 5];
        var total = 0.0;
        var lastX = startX;
        var lastY = startY;
        var lastZ = startZ;
        for (var bend = 0; bend <= count; bend += 1)
        {
            var (x, y, z) = bend < count ? (bends[bend].X, bends[bend].Y, bends[bend].Z) : (endX, endY, endZ);
            total += Js.Hypot(x - lastX, y - lastY, z - lastZ);
            lastX = x;
            lastY = y;
            lastZ = z;
        }
        var left = t * total;
        lastX = startX;
        lastY = startY;
        lastZ = startZ;
        for (var bend = 0; bend <= count; bend += 1)
        {
            var (x, y, z) = bend < count ? (bends[bend].X, bends[bend].Y, bends[bend].Z) : (endX, endY, endZ);
            var length = Js.Hypot(x - lastX, y - lastY, z - lastZ);
            if (left <= length || bend == count)
            {
                var share = length > 1e-9 ? Math.Min(left / length, 1) : 0;
                return new V3(lastX + (x - lastX) * share, lastY + (y - lastY) * share, lastZ + (z - lastZ) * share);
            }
            left -= length;
            lastX = x;
            lastY = y;
            lastZ = z;
        }
        return new V3(endX, endY, endZ);
    }

    private static void Put(List<V3> into, int at, V3 value)
    {
        if (at < into.Count)
        {
            into[at] = value;
        }
        else
        {
            into.Add(value);
        }
    }
}
