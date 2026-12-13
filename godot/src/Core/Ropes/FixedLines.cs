using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Level;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Ropes;

/// <summary>What the fixed lines read of the slope: the ropes, where each lies and how long it is,
/// the ground's line and where it's bare ice. The physics is one (<see cref="PhysicsSlope"/>).</summary>
public interface ILinedSlope : IAnchoredSlope
{
    double RopeLength(string id);

    /// <summary>The ground's line, as the physics' terrain has it.</summary>
    IReadOnlyList<Pair> Ground { get; }
}

/// <summary>A fixed line in the picture: the physics' rope and its rope in the ropes' world, and
/// the strand it's drawn as.</summary>
public sealed class FixedLine
{
    internal FixedLine(string id, SoftRope rope, RopeStrand strand, double length, V3 from, V3 to)
    {
        Id = id;
        Rope = rope;
        Strand = strand;
        Length = length;
        Along = new double[rope.Count];
        From = from;
        To = to;
        Upper = to.Y > from.Y ? 1 : 0;
        Bent = rope.BentAt;
    }

    public string Id { get; }

    public SoftRope Rope { get; }

    public RopeStrand Strand { get; }

    /// <summary>How long the physics' rope is.</summary>
    public double Length { get; }

    /// <summary>How far along the physics' chain each of the rope's points lay as it came to rest,
    /// in its links from its first point, never less than the point's before: where a point of the
    /// chain is along the rope, and back.</summary>
    internal double[] Along { get; set; }

    /// <summary>Its anchors, in the world, and which is the higher.</summary>
    public V3 From { get; }

    public V3 To { get; }

    public int Upper { get; }

    /// <summary>Whether it's near enough the eye to be drawn, and how many times its strand has
    /// been laid again: the picture sends it to the graphics card when that changes.</summary>
    public bool Visible { get; internal set; } = true;

    public int Version { get; internal set; }

    /// <summary>How finely it was last drawn (<see cref="FixedLines"/>' steps), or not at all (−1),
    /// and whether it lay still as it was.</summary>
    internal int Fineness { get; set; } = -1;

    internal bool DrawnAsleep { get; set; }

    internal Func<int, List<V3>, int> Bent { get; }
}

/// <summary>
/// The route's fixed lines in 3D (#329; today's <c>FixedLines</c>, #453): each the physics' rope,
/// anchor to anchor beside the trail, a hand's reach to its right, as a rope of its own in the
/// ropes' world (<see cref="SoftRope"/>), as long as the physics' rope is and laid where it lies.
/// Each lies on the snow and the ice under it (the ground beside the trail is the physics' line
/// there), sags across a crevasse and down a face, and moves as the climbers' gear holds it, near
/// the player; far off it lies still where it was last. Its ends are tied into its anchors
/// (<see cref="RopeAnchors"/>). Each is drawn as a 9 mm static rope (<see cref="RopeStrand"/>),
/// smooth through its points.
/// </summary>
public sealed class FixedLines
{
    /// <summary>How far to the right of the trail's centre the fixed line runs, in metres: where
    /// the physics has it, a cowstail's reach from those clipped to it (#338).</summary>
    public const double Side = Slope.RopeSide;

    /// <summary>A fixed line: 9 mm static rope, 65 g a metre; its points, how far apart, in metres:
    /// as far as a jumar is long, which holds the rope straight through it, and few enough that a
    /// rope's touches on the snow are cheap to work out.</summary>
    public const double Radius = 0.0045;
    private const double Kilos = 0.065;
    private const double Spacing = 0.24;

    /// <summary>How fast a bend springs back, in hertz: not at all, but by its weight, as a static
    /// line's stiffness is little next to a metre of it, and it goes over an edge as it lies; and
    /// how fast the air slows it, a second.</summary>
    private const double Bend = 0;
    private const double Damping = 1;

    /// <summary>How near the player a rope must be for its physics to run, in metres.</summary>
    private const double LiveWithin = 30;

    /// <summary>How long the ropes are let fall and lie still before the climb's first frame, in seconds.</summary>
    private const double Settling = 2.5;

    /// <summary>How far a device on a rope looks along it for the rope nearest where the physics
    /// has it, each frame, in metres.</summary>
    private const double Look = 0.35;

    /// <summary>How far apart the points of a line are, in metres, as it's laid.</summary>
    private const double Laying = 0.05;

    /// <summary>How many times a line going into the ground is lifted out of it, each time nearer it.</summary>
    private const int Lifts = 8;

    /// <summary>How much longer than the line it's laid along a rope is, at the least: a line pulled
    /// tight still gives this much, and goes over a lip without being stretched across it.</summary>
    private const double Taut = 1.02;

    /// <summary>How far aside of its line a rope's slack is laid in waves on the snow, about; how
    /// deep it sags across a crevasse, as a share of the span, for as much slack again; how far over
    /// the ground a rope is in the air, in metres; how steep the ground it lies on may be, as its
    /// way out's upward share; and over how much of it the waves give way to a sag.</summary>
    private const double Aside = 0.4;
    private const double Sag = 0.2;
    private const double Free = 0.3;
    private const double Lying = 0.5;
    private const double Easing = 0.3;

    /// <summary>How finely a rope is drawn, by how far it is from the eye, in metres: near, smooth
    /// through its points, three drawn points to the piece between two; further, a drawn point to
    /// each of its own; far, every other one; and past the last, where a 9 mm rope is nothing, not
    /// at all.</summary>
    private static readonly (double Within, double Pieces)[] Drawn = [(25, 3), (70, 1), (120, 0.5)];

    /// <summary>The ropes' colours, in turn: the Icefall's lines are of every colour, the orange most.</summary>
    private static readonly int[] Colours = [KitColours.Rope, KitColours.Rope, 0xd2362b, 0xe2bd2f, KitColours.Rope, 0x3f7fd4];

    private readonly ILinedSlope _slope;
    private readonly Trail _trail;
    private readonly Dictionary<string, FixedLine> _lines = [];
    private readonly List<FixedLine> _order = [];
    private readonly List<V3> _drawn = [];

    /// <summary>The fixed lines of <paramref name="slope"/>, along <paramref name="trail"/>, as
    /// ropes in <paramref name="world"/>, laid and let come to rest.</summary>
    public FixedLines(ILinedSlope slope, Trail trail, RopeWorld world)
    {
        _slope = slope;
        _trail = trail;
        var ropes = slope.Ropes.ToList();
        int Colour(string id) => Colours[ropes.IndexOf(id) % Colours.Length];
        Anchors = new RopeAnchors(slope, trail, Side, Colour);
        // The ropes lie on the route's own line, carried across the trail, as the ground beside it is.
        var ground = new RopeGround(slope.Ground);
        world.Ground(ground);
        foreach (var id in ropes)
        {
            var shape = slope.Rope(id);
            var length = slope.RopeLength(id);
            var placed = shape.Select(Placed).ToList();
            if (placed.Count == 0)
            {
                continue;
            }
            var first = Anchors.Knot(id, 0) ?? placed[0];
            var last = Anchors.Knot(id, 1) ?? placed[^1];
            // Laid along the physics' line, but over the ground where its chain cuts through it, as
            // over a lip: so the rope's as long as the way it really goes.
            var line = new List<V3> { first };
            line.AddRange(placed.Skip(1).Take(Math.Max(placed.Count - 2, 0)));
            line.Add(last);
            var laid = OverGround(line, ground);
            // As much longer than the line it's laid along as the physics' rope is than its chain:
            // the physics' chain runs straight from anchor to anchor, its slack in its links; the
            // picture's lies slack, laid in waves on the snow (Waved).
            var scale = Measure(placed) / Math.Max(Flat(shape), 1e-6);
            var along = Math.Max(length * scale, Measure(laid) * Taut);
            var rope = world.Rope(new RopeMake(
                Waved(laid, along, ropes.IndexOf(id), ground),
                along,
                Spacing,
                Kilos,
                Radius + 0.0005,
                Bend,
                Damping,
                true,
                true,
                true));
            var strand = new RopeStrand((rope.Count - 1) * (int)Drawn[0].Pieces + 1, Radius, Colour(id));
            var made = new FixedLine(id, rope, strand, length, first, last);
            _lines[id] = made;
            _order.Add(made);
        }
        // The ropes fall from where they were laid and lie on the snow, sag across the crevasses
        // and hang down the faces, still, before the climb's first frame.
        world.Rest(Settling);
        foreach (var line in _order)
        {
            line.Along = Mapped(line.Rope, slope.Rope(line.Id));
        }
    }

    /// <summary>The anchors the lines are tied into.</summary>
    public RopeAnchors Anchors { get; }

    /// <summary>The lines, in the order of the physics' ropes.</summary>
    public IReadOnlyList<FixedLine> Lines => _order;

    /// <summary>The rope <paramref name="id"/> in the ropes' world, or none.</summary>
    public SoftRope? Rope(string id) => _lines.TryGetValue(id, out var line) ? line.Rope : null;

    /// <summary>Which end of the rope <paramref name="id"/> is the higher: 0 its first, 1 its last.</summary>
    public int Upper(string id) => _lines.TryGetValue(id, out var line) ? line.Upper : 1;

    /// <summary>
    /// Where a device the physics has at <paramref name="point"/> on the rope <paramref name="id"/>
    /// is along the picture's rope, in metres from its first end: where the rope lies nearest it,
    /// looking a little either side of <paramref name="near"/> (where it was last), or along the
    /// whole rope for a device just clipped to it. The picture's rope lies slack where the physics'
    /// runs straight, so the device rides it where it actually lies, beside the climber.
    /// </summary>
    public double Along(string id, Point point, double? near)
    {
        if (!_lines.TryGetValue(id, out var line))
        {
            return 0;
        }
        var spot = Placed(point);
        return near is double was ? line.Rope.Nearest(spot, was - Look, was + Look) : line.Rope.Nearest(spot);
    }

    /// <summary>Where a point of the rope <paramref name="id"/> in the physics' plane is along the
    /// picture's rope, in metres from its first end: where the picture's rope lay as far along the
    /// physics' chain, as it came to rest. It goes along the picture's rope as smoothly as the
    /// point goes along the chain.</summary>
    public double Param(string id, Point point)
    {
        if (!_lines.TryGetValue(id, out var line))
        {
            return 0;
        }
        var found = OnChain(_slope.Rope(id), point.X, point.Y);
        var along = line.Along;
        var low = 0;
        var high = along.Length - 1;
        if (found <= along[0])
        {
            return 0;
        }
        if (found >= along[high])
        {
            return line.Rope.Length;
        }
        while (high - low > 1)
        {
            var middle = (low + high) >> 1;
            if (along[middle] < found)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        var from = along[low];
        var span = along[high] - from;
        var share = span > 1e-9 ? (found - from) / span : 0;
        return (low + share) * line.Rope.Spacing;
    }

    /// <summary>Where the physics has the rope <paramref name="id"/> <paramref name="param"/>
    /// metres along the picture's, in the world: the line it lies along on its own, or taut to a
    /// climber it holds.</summary>
    public V3 Reference(string id, double param)
    {
        var shape = _slope.Rope(id);
        if (!_lines.TryGetValue(id, out var line) || shape.Count < 2)
        {
            return V3.Zero;
        }
        var links = shape.Count - 1;
        var along = line.Along;
        var rope = line.Rope;
        var on = Math.Min(Math.Max(param / rope.Spacing, 0), rope.Count - 1);
        var point = Math.Min((int)Math.Floor(on), rope.Count - 2);
        var lying = along[point] + (along[point + 1] - along[point]) * (on - point);
        var at = Math.Min(Math.Max(lying, 0), links);
        var index = Math.Min((int)Math.Floor(at), links - 1);
        var share = at - index;
        var a = shape[index];
        var b = shape[index + 1];
        return Placed(new Point(a.X + (b.X - a.X) * share, a.Y + (b.Y - a.Y) * share));
    }

    /// <summary>The anchor at an end of the rope <paramref name="id"/>, in the world.</summary>
    public V3? Anchor(string id, int end) => _lines.TryGetValue(id, out var line) ? (end == 0 ? line.From : line.To) : null;

    /// <summary>A frame, after the climbers have held the ropes: which ropes' physics runs, those
    /// near the player at <paramref name="player"/>.</summary>
    public void Live(V3 player)
    {
        foreach (var line in _order)
        {
            line.Rope.Live = Distance(player, line.From, line.To) < LiveWithin;
        }
    }

    /// <summary>After the ropes' steps: each rope where it is, as finely as it's near the eye at
    /// <paramref name="eye"/>; one lying still as it was drawn, not again. The anchors near enough
    /// to be seen with them.</summary>
    public void Draw(V3 eye)
    {
        foreach (var line in _order)
        {
            var rope = line.Rope;
            var far = Distance(eye, line.From, line.To);
            var fineness = Array.FindIndex(Drawn, drawn => far < drawn.Within);
            line.Visible = fineness >= 0;
            var asleep = rope.Asleep;
            if (fineness < 0 || (asleep && line.DrawnAsleep && fineness == line.Fineness))
            {
                continue;
            }
            var pieces = Drawn[fineness].Pieces;
            var count = pieces >= 1
                ? RopeStrand.Smoothed(rope.Points, rope.Count, (int)pieces, _drawn, line.Bent)
                : RopeStrand.Thinned(rope.Points, rope.Count, (int)JsMath.Round(1 / pieces), _drawn);
            line.Strand.Along(_drawn, count);
            line.Version += 1;
            line.Fineness = fineness;
            line.DrawnAsleep = asleep;
        }
        Anchors.Show(eye);
    }

    /// <summary>How many triangles the ropes and their anchors draw now.</summary>
    public int Triangles
    {
        get
        {
            var sum = Anchors.Triangles;
            foreach (var line in _order)
            {
                sum += line.Visible ? line.Strand.Triangles : 0;
            }
            return sum;
        }
    }

    /// <summary>How far along the physics' chain <paramref name="shape"/> its point nearest
    /// (<paramref name="x"/>, <paramref name="y"/>) of the physics' plane is, in its links from its
    /// first point.</summary>
    private static double OnChain(IReadOnlyList<Point> shape, double x, double y)
    {
        var links = Math.Max(shape.Count - 1, 1);
        var best = double.PositiveInfinity;
        var found = 0.0;
        for (var index = 0; index < links && index + 1 < shape.Count; index += 1)
        {
            var a = shape[index];
            var b = shape[index + 1];
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var length = dx * dx + dy * dy;
            var share = length < 1e-12 ? 0 : Math.Min(Math.Max(((x - a.X) * dx + (y - a.Y) * dy) / length, 0), 1);
            var offX = a.X + dx * share - x;
            var offY = a.Y + dy * share - y;
            var far = offX * offX + offY * offY;
            if (far < best)
            {
                best = far;
                found = index + share;
            }
        }
        return found;
    }

    /// <summary>How far along the physics' chain <paramref name="shape"/> each point of
    /// <paramref name="rope"/> lies, in its links, as the physics' plane has it (a point <c>z</c> of
    /// the world is <c>−z</c> up the route), never less than the point's before.</summary>
    private static double[] Mapped(SoftRope rope, IReadOnlyList<Point> shape)
    {
        var along = new double[rope.Count];
        var most = 0.0;
        for (var point = 0; point < rope.Count; point += 1)
        {
            var found = OnChain(shape, -(double)rope.Points[3 * point + 2], rope.Points[3 * point + 1]);
            most = Math.Max(most, found);
            along[point] = most;
        }
        return along;
    }

    /// <summary>A point of the physics' plane where a rope lies on the snow, in the world.</summary>
    private V3 Placed(Point point)
    {
        var at = _trail.Place(point, Side);
        return new V3(at.X, at.Y + Radius, at.Z);
    }

    /// <summary>
    /// A rope's line to lay it along, <paramref name="length"/> long, before it settles: along
    /// <paramref name="laid"/>, the physics' line from knot to knot, with its slack where a slack
    /// rope's lies. Where the line lies on snow or ice no steeper than a ramp, swung from side to
    /// side in waves, as a slack rope lies on the snow, each wave no further aside than
    /// <see cref="Aside"/>, no two alike, as the <paramref name="seed"/>th rope was laid; over a
    /// crevasse, sagging into it, the deeper the wider it is; up a face, straight, as it hangs.
    /// Laid so, its points are as far apart as the rope's, so none of its length is pushed
    /// together to wrinkle it, and it's laid near where it comes to rest.
    /// </summary>
    private static List<V3> Waved(List<V3> laid, double length, int seed, RopeGround ground)
    {
        var points = Dense(laid, Laying);
        var flat = Measure(points);
        if (length <= flat * 1.0005)
        {
            return points;
        }
        var along = new double[points.Count];
        for (var index = 1; index < points.Count; index += 1)
        {
            var a = points[index - 1];
            var b = points[index];
            along[index] = along[index - 1] + Js.Hypot(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
        }
        // Which of it lies on the ground, gentle enough to lie on, and which is in the air: each
        // point's own, then eased over a few of them either side, so the waves and the sags meet
        // smoothly.
        var on = new double[points.Count];
        var free = new double[points.Count];
        for (var index = 0; index < points.Count; index += 1)
        {
            var above = ground.Above(points[index].Y, points[index].Z, out var outY, out _);
            on[index] = above < Free && outY > Lying ? 1 : 0;
            free[index] = above < Free ? 0 : 1;
        }
        var reach = (int)JsMath.Round(Easing / Laying);
        double[] Eased(double[] marks)
        {
            var eased = new double[marks.Length];
            for (var index = 0; index < marks.Length; index += 1)
            {
                var sum = 0.0;
                var count = 0;
                for (var other = Math.Max(index - reach, 0); other <= Math.Min(index + reach, marks.Length - 1); other += 1)
                {
                    sum += marks[other];
                    count += 1;
                }
                eased[index] = count > 0 ? sum / count : 0;
            }
            return eased;
        }
        var lying = Eased(on);
        var hanging = Eased(free);
        // Each run in the air: where it starts and ends along the line.
        var runs = new List<(double From, double To)>();
        for (var index = 0; index < free.Length; index += 1)
        {
            var at = along[index];
            if (free[index] == 1 && runs.Count > 0 && index > 0 && free[index - 1] == 1)
            {
                runs[^1] = (runs[^1].From, at);
            }
            else if (free[index] == 1)
            {
                runs.Add((at, at));
            }
        }
        var lain = lying.Sum() * Laying;
        // As many half waves as keep each within Aside of the line: a half wave of height h over a
        // length l is about π²h²/4l longer than it.
        var waves = Math.Max(Math.Ceiling(2 / Math.PI * Math.Sqrt(Math.Max(lain, 1) * (length - flat)) / Aside), 1);
        // Waves of uneven length and height: the share along the rope warped, and the height
        // swelling and falling along it, each the same at its ends.
        var turn = seed * 2.39996;
        List<V3> Slack(double height)
        {
            var made = new List<V3>(points.Count);
            for (var index = 0; index < points.Count; index += 1)
            {
                var point = points[index];
                var at = along[index];
                var share = at / flat;
                var warped = share + 0.04 * JsTrig.Sin(2 * Math.PI * share) * JsTrig.Cos(turn);
                var swell = 0.7 + 0.3 * JsTrig.Sin(3 * Math.PI * share + turn);
                var aside = height * Aside * swell * JsTrig.Sin(Math.PI * waves * warped) * lying[index];
                var run = runs.FindIndex(run => at >= run.From && at <= run.To);
                var span = run < 0 ? 0 : runs[run].To - runs[run].From;
                var sag = run < 0 || span <= 0 ? 0 : height * Sag * span * JsTrig.Sin(Math.PI * (at - runs[run].From) / span);
                made.Add(new V3(point.X + aside, point.Y - sag * hanging[index], point.Z));
            }
            return made;
        }
        // How much slack in each, found by halving: the line through it all as long as the rope.
        var low = 0.0;
        var high = 1.0;
        while (Measure(Slack(high)) < length && high < 64)
        {
            high *= 2;
        }
        for (var pass = 0; pass < 40; pass += 1)
        {
            var middle = (low + high) / 2;
            if (Measure(Slack(middle)) < length)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        return Slack((low + high) / 2);
    }

    /// <summary>A line of the world laid over the ground where it goes into it, as a rope laid on it
    /// lies: each of its points in the ground lifted out onto it, the way out nearest it, and again
    /// for the points between them, a few times over, so where it went through a lip it now goes
    /// over it. Its ends stay where they are, tied to their anchors.</summary>
    private static List<V3> OverGround(List<V3> line, RopeGround ground)
    {
        var laid = Dense(line, Laying);
        for (var pass = 0; pass < Lifts; pass += 1)
        {
            var last = laid.Count - 1;
            for (var index = 0; index < laid.Count; index += 1)
            {
                var point = laid[index];
                var above = ground.Above(point.Y, point.Z, out var outY, out var outZ);
                if (index == 0 || index == last || above >= Radius)
                {
                    continue;
                }
                var lift = Radius - above;
                laid[index] = new V3(point.X, point.Y + outY * lift, point.Z + outZ * lift);
            }
            laid = Dense(laid, Laying);
        }
        return laid;
    }

    /// <summary>A line of the world with points added between its own, none more than
    /// <paramref name="step"/> apart.</summary>
    private static List<V3> Dense(List<V3> line, double step)
    {
        var points = new List<V3>();
        for (var index = 1; index < line.Count; index += 1)
        {
            var a = line[index - 1];
            var b = line[index];
            var pieces = Math.Max((int)Math.Ceiling(Js.Hypot(b.X - a.X, b.Y - a.Y, b.Z - a.Z) / step), 1);
            for (var piece = 0; piece < pieces; piece += 1)
            {
                var share = (double)piece / pieces;
                points.Add(new V3(a.X + (b.X - a.X) * share, a.Y + (b.Y - a.Y) * share, a.Z + (b.Z - a.Z) * share));
            }
        }
        if (line.Count > 0)
        {
            points.Add(line[^1]);
        }
        return points;
    }

    /// <summary>How long a line of the world is.</summary>
    private static double Measure(List<V3> points)
    {
        var sum = 0.0;
        for (var index = 1; index < points.Count; index += 1)
        {
            var a = points[index - 1];
            var b = points[index];
            sum += Js.Hypot(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
        }
        return sum;
    }

    /// <summary>How long a line of the physics' plane is.</summary>
    private static double Flat(IReadOnlyList<Point> points)
    {
        var sum = 0.0;
        for (var index = 1; index < points.Count; index += 1)
        {
            sum += Js.Hypot(points[index].X - points[index - 1].X, points[index].Y - points[index - 1].Y);
        }
        return sum;
    }

    /// <summary>How far a point is from the straight line between two others.</summary>
    private static double Distance(V3 point, V3 from, V3 to)
    {
        var way = to - from;
        var length = way.LengthSquared;
        var share = length < 1e-12 ? 0 : Math.Min(Math.Max(way.Dot(point - from) / length, 0), 1);
        return (way * share + from).DistanceTo(point);
    }
}
