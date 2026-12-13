using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Content;
using Everest.Core.Climbers;
using Everest.Core.Level;

namespace Everest.Core.Camps;

/// <summary>A point of a tent's surface by where it is on it: <c>Along</c> metres in from the
/// door's end, and <c>Share</c> of the way out from the middle line to the ground on its right, −1
/// on its left.</summary>
public readonly record struct OnFly(double Along, double Share);

/// <summary>
/// An expedition dome's shape in its own frame (#454, today's <c>TentForm</c>, #314), the 2D
/// picture's tent in three dimensions: <c>x</c> across to the right as one looks in at its door,
/// <c>y</c> up from the ground, and <c>z</c> out of the door, so a point <c>along</c> metres in from
/// the door's end is at <c>z = −along</c>. Along its middle line the fly is the 2D side view's own
/// profile (<see cref="Profile"/>), from the stake at the vestibule's point over the room to the
/// stake behind the tail; across, it comes down to the ground as a dome's walls do, round at the
/// top and steep at the foot. The floor is the knowledge base's, 2.64 m by 2.16 m, and the fly
/// stands a little out past it; the front vestibule narrows to its stake as its ground, 1 m², has
/// it, and the one behind to its own. The inner tent is a dome of its own over the room's floor,
/// as high inside as the knowledge base says, under the fly.
/// </summary>
public sealed class TentForm : ITentFloor
{
    /// <summary>How far out past the inner tent's walls the fly comes to the ground, in metres.</summary>
    private const double Overhang = 0.06;
    /// <summary>How much higher than the room inside the fly stands, over its poles (the 2D
    /// picture's <c>FLY_METRES</c>).</summary>
    private const double FlyMetres = 0.06;
    /// <summary>How many points smooth each stretch of the profile between two of its corners.</summary>
    private const int Smoothing = 5;
    /// <summary>How a dome's walls come down across it: round at the top and steep at the foot.</summary>
    private static readonly (double Power, double Round) Wall = (1.9, 0.7);
    /// <summary>How much of the room's corners its plan cuts off, a geodesic dome's six sides, as
    /// a share of its half-width, and from how far out along its length.</summary>
    private static readonly (double Cut, double From) Corners = (0.2, 0.55);
    /// <summary>How the vestibules widen from their stakes to the room: a little fuller than straight.</summary>
    private const double Apse = 0.8;
    /// <summary>How the inner tent's ends come down to its floor: steep, so there's room to sit in
    /// front of the door.</summary>
    private static readonly (double Power, double Round) Ends = (4, 0.35);

    private readonly (double Along, double Up)[] _profile;

    public TentForm(TentSizes sizes)
    {
        Length = sizes.Length;
        Width = sizes.Width;
        Vestibule = sizes.Vestibule;
        Tail = sizes.Tail;
        Height = sizes.Height;
        _profile = Profile(sizes);
        Tall = _profile.Max(point => point.Up);
        Span = sizes.Vestibule + sizes.Length + sizes.Tail;
    }

    public double Length { get; }
    public double Width { get; }
    public double Vestibule { get; }
    public double Tail { get; }

    /// <summary>How high the inner tent is at its peak, and the fly over it.</summary>
    public double Height { get; }
    public double Tall { get; }

    /// <summary>From the vestibule's stake to the tail's, along the ground.</summary>
    public double Span { get; }

    /// <summary>Where the room's floor begins and ends along the tent.</summary>
    public (double From, double To) Room => (Vestibule, Vestibule + Length);

    /// <summary>
    /// The fly's outline along its middle line, as the 2D side view draws it (today's
    /// <c>CampSigns.profile</c>): from the ground at the door's end over the vestibule's hoop and
    /// the room's top to the ground behind, a smooth curve through its corners, in (metres along,
    /// metres up).
    /// </summary>
    public static (double Along, double Up)[] Profile(TentSizes sizes)
    {
        var (length, vestibule, tail, height) = (sizes.Length, sizes.Vestibule, sizes.Tail, sizes.Height);
        var tall = height + FlyMetres;
        var end = vestibule + length;
        (double, double)[] corners =
        [
            (0, 0),
            (0.06, 0.3 * tall),
            (0.27, 0.6 * tall),
            (0.72 * vestibule, 0.79 * tall),
            (vestibule + 0.1 * length, 0.91 * tall),
            (vestibule + 0.3 * length, 0.985 * tall),
            (vestibule + 0.5 * length, tall),
            (vestibule + 0.7 * length, 0.975 * tall),
            (vestibule + 0.9 * length, 0.865 * tall),
            (end + 0.28 * tail, 0.62 * tall),
            (end + 0.72 * tail, 0.28 * tall),
            (end + tail, 0),
        ];
        return Smooth(corners, Smoothing);
    }

    /// <summary>How high the fly's crest is over the tent's middle line, <paramref name="along"/> metres in.</summary>
    public double Crest(double along)
    {
        for (var index = 1; index < _profile.Length; index++)
        {
            var (fromAlong, fromUp) = _profile[index - 1];
            var (toAlong, toUp) = _profile[index];
            if (along <= toAlong)
            {
                var share = toAlong == fromAlong ? 0 : (along - fromAlong) / (toAlong - fromAlong);
                return Math.Max(fromUp + (toUp - fromUp) * Math.Min(Math.Max(share, 0), 1), 0);
            }
        }
        return 0;
    }

    /// <summary>How far out to each side of the middle line the fly comes to the ground,
    /// <paramref name="along"/> in: the room's half-width, its corners cut, and the vestibules
    /// narrowing to their stakes.</summary>
    public double Reach(double along)
    {
        var (from, to) = Room;
        if (along <= 0 || along >= Span)
        {
            return 0;
        }
        var corner = Half(from) + Overhang;
        if (along < from)
        {
            return corner * Math.Pow(along / Vestibule, Apse);
        }
        if (along > to)
        {
            return corner * Math.Pow(1 - (along - to) / Tail, Apse);
        }
        return Half(along) + Overhang;
    }

    /// <summary>Half the room's floor's width <paramref name="along"/> in: all of it in the middle,
    /// less toward its ends, where its corners are cut.</summary>
    public double Half(double along)
    {
        var (from, to) = Room;
        var middle = (from + to) / 2;
        var off = Math.Min(Math.Abs(along - middle) / ((to - from) / 2), 1);
        var share = Math.Max(off - Corners.From, 0) / (1 - Corners.From);
        return Width / 2 * (1 - Corners.Cut * share * share);
    }

    /// <summary>A point of the fly.</summary>
    public V3 Fly(OnFly at)
    {
        var out_ = Math.Min(Math.Abs(at.Share), 1);
        return new V3(Math.Sign(at.Share) * out_ * Reach(at.Along), Crest(at.Along) * WallAt(out_, Wall), -at.Along);
    }

    /// <summary>The way out of the fly at a point, a unit long: worked out from its neighbours,
    /// and turned away from the tent's middle.</summary>
    public V3 FlyNormal(OnFly at)
    {
        const double step = 0.004;
        var ahead = Fly(new OnFly(at.Along + step, at.Share));
        var behind = Fly(new OnFly(at.Along - step, at.Share));
        var right = Fly(new OnFly(at.Along, Math.Min(at.Share + step, 1)));
        var left = Fly(new OnFly(at.Along, Math.Max(at.Share - step, -1)));
        var middle = new V3(0, Tall * 0.3, -Span / 2);
        return Outward(Fly(at), middle, ahead, behind, right, left);
    }

    /// <summary>How high the fly is over a point of the ground in its frame: nought outside it.</summary>
    public double FlyOver(double x, double z)
    {
        var along = -z;
        var reach = Reach(along);
        if (reach <= 0 || Math.Abs(x) >= reach)
        {
            return 0;
        }
        return Crest(along) * WallAt(Math.Abs(x) / reach, Wall);
    }

    /// <summary>A point of the inner tent: a dome over the room's floor, <see cref="Height"/> at its
    /// peak, its ends coming down to the floor at the room's ends and its sides to the floor's edges.</summary>
    public V3 Inner(OnFly at)
    {
        var out_ = Math.Min(Math.Abs(at.Share), 1);
        return new V3(Math.Sign(at.Share) * out_ * Half(at.Along), InnerCrest(at.Along) * WallAt(out_, Wall), -at.Along);
    }

    /// <summary>How high the inner tent is over its middle line, <paramref name="along"/> in:
    /// nought past the room.</summary>
    public double InnerCrest(double along)
    {
        var (from, to) = Room;
        if (along <= from || along >= to)
        {
            return 0;
        }
        var middle = (from + to) / 2;
        var off = Math.Abs(along - middle) / ((to - from) / 2);
        return Height * WallAt(off, Ends);
    }

    /// <summary>How high the inner tent's roof is over a point of its floor: nought outside the room.</summary>
    public double InnerOver(double x, double z)
    {
        var half = Half(-z);
        if (Math.Abs(x) >= half)
        {
            return 0;
        }
        return InnerCrest(-z) * WallAt(Math.Abs(x) / half, Wall);
    }

    /// <summary>The ground the fly covers, in square metres, worked out from its reach.</summary>
    public double Covered
    {
        get
        {
            const int steps = 400;
            var area = 0.0;
            for (var step = 0; step < steps; step++)
            {
                var along = (step + 0.5) / steps * Span;
                area += 2 * Reach(along) * Span / steps;
            }
            return area;
        }
    }

    /// <summary>How high a dome's wall stands <paramref name="share"/> of the way out from its
    /// middle, as a share of its crest.</summary>
    private static double WallAt(double share, (double Power, double Round) shape) =>
        Math.Pow(Math.Max(1 - Math.Pow(Math.Min(share, 1), shape.Power), 0), shape.Round);

    /// <summary>The unit way out of a surface at <paramref name="point"/>, from four points round
    /// it, turned away from <paramref name="middle"/>.</summary>
    private static V3 Outward(V3 point, V3 middle, V3 ahead, V3 behind, V3 right, V3 left)
    {
        var a = ahead - behind;
        var b = right - left;
        var cross = new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        var size = Hypot(cross.X, cross.Y, cross.Z);
        if (size < 1e-9)
        {
            return new V3(0, 1, 0);
        }
        var away = cross.Dot(point - middle);
        var sign = away < 0 ? -1 : 1;
        return new V3(sign * cross.X / size, sign * cross.Y / size, sign * cross.Z / size);
    }

    /// <summary>A Catmull-Rom curve through the corners, <paramref name="between"/> points each
    /// stretch, never under the ground (today's <c>CampSigns.smooth</c>).</summary>
    private static (double, double)[] Smooth(IReadOnlyList<(double Along, double Up)> corners, int between)
    {
        var points = new List<(double, double)>();
        (double Along, double Up) Corner(int index) => corners[Math.Min(Math.Max(index, 0), corners.Count - 1)];
        static double Blend(double a, double b, double c, double d, double t) =>
            0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
        for (var index = 0; index < corners.Count - 1; index++)
        {
            var before = Corner(index - 1);
            var from = Corner(index);
            var to = Corner(index + 1);
            var after = Corner(index + 2);
            for (var step = 0; step < between; step++)
            {
                var t = (double)step / between;
                points.Add((Blend(before.Along, from.Along, to.Along, after.Along, t), Math.Max(0, Blend(before.Up, from.Up, to.Up, after.Up, t))));
            }
        }
        points.Add(Corner(corners.Count - 1));
        return [.. points];
    }

    /// <summary>JavaScript's <c>Math.hypot</c> as V8 works it: scaled by the largest, summed with
    /// compensation, so the digits match today's game's.</summary>
    internal static double Hypot(params double[] values)
    {
        var max = 0.0;
        foreach (var value in values)
        {
            var abs = Math.Abs(value);
            if (double.IsInfinity(abs))
            {
                return double.PositiveInfinity;
            }
            max = Math.Max(max, abs);
        }
        if (max == 0)
        {
            return 0;
        }
        var sum = 0.0;
        var compensation = 0.0;
        foreach (var value in values)
        {
            var scaled = value / max;
            var summand = scaled * scaled - compensation;
            var preliminary = sum + summand;
            compensation = preliminary - sum - summand;
            sum = preliminary;
        }
        return Math.Sqrt(sum) * max;
    }
}
