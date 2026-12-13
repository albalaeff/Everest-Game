using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Core.Level;
using Everest.Core.Ropes;
using Everest.Physics;

namespace Everest.Core.Kit;

/// <summary>What the anchors read of the slope: the ropes and where each lies, where the route
/// is bare ice, and how far along the ground's line a point of the physics' plane is and back.
/// The physics is one (<see cref="PhysicsSlope"/>).</summary>
public interface IAnchoredSlope
{
    IReadOnlyList<string> Ropes { get; }

    IReadOnlyList<Point> Rope(string id);

    IReadOnlyList<Stretch> Ice { get; }

    /// <summary>How far along the ground's line the point of it nearest <paramref name="point"/> is.</summary>
    double Along(Point point);

    /// <summary>The point of the ground's line <paramref name="along"/> metres along it.</summary>
    Point At(double along);
}

/// <summary>The anchors of a stretch of the route, drawn together: their hardware in one mesh,
/// their knots in another, each shown near enough to be seen.</summary>
public sealed class AnchorStretch(Geometry hardware, Geometry? knots, V3 centre, double radius)
{
    public Geometry Hardware { get; } = hardware;

    public Geometry? Knots { get; } = knots;

    public V3 Centre { get; } = centre;

    public double Radius { get; } = radius;

    /// <summary>Whether its hardware, and its knots, are near enough the eye to be seen now.</summary>
    public bool HardwareShown { get; internal set; } = true;

    public bool KnotsShown { get; internal set; } = true;
}

/// <summary>
/// The fixed ropes' anchors (#329; today's <c>RopeAnchors</c>, #453), as the Icefall Doctors set
/// them: on snow an aluminium picket driven in at a slant, leaning back from the rope's pull, a
/// third of it out of the snow; on ice, or up a face, an ice screw, only its hanger out. A sling
/// from it holds a screwgate carabiner for each rope tied in there, and each rope is tied in with
/// a figure-8 knot on a bight, its tail out of it: where one rope ends and the next begins, both
/// are tied to the same anchor. They stand still, built once; each rope's end is held at its knot
/// (<see cref="Knot"/>).
/// </summary>
public sealed class RopeAnchors
{
    /// <summary>How near two ropes' ends are to share an anchor, in metres.</summary>
    private const double Same = 0.05;

    /// <summary>How steep the ground is, as the sine of its angle, where an anchor is an ice screw
    /// however much snow there is.</summary>
    private const double Steep = 0.7;

    /// <summary>How thick a fixed line is: 9 mm static rope; the knot's is doubled, a little thicker.</summary>
    private const double Radius = 0.0045;

    /// <summary>How long a stretch of the route whose anchors are drawn together is, in metres
    /// along the ground; and how near the eye a stretch must come to be drawn: further off, a
    /// picket is a pixel or two, lost in the snow, and a knot further than a few strides a speck.</summary>
    private const double StretchLength = 40;
    private const double Seen = 60;
    private const double KnotsSeen = 25;

    /// <summary>The hardware, made once: each anchor's is the same, stood where it goes.</summary>
    private static readonly Lazy<Solid> Screw = new(RopeHardware.IceScrew);
    private static readonly Lazy<Solid> Stake = new(RopeHardware.Picket);
    private static readonly Lazy<Solid> Clip = new(() => RopeHardware.Carabiner(false));

    private readonly Dictionary<string, V3> _knots = [];
    private readonly List<AnchorStretch> _stretches = [];

    /// <summary>The anchors of every rope of <paramref name="slope"/>, <paramref name="side"/>
    /// metres aside of the trail, each rope's knot its own colour (<paramref name="colours"/>).</summary>
    public RopeAnchors(IAnchoredSlope slope, Trail trail, double side, Func<string, int> colours)
    {
        var anchors = new List<(Point At, List<End> Ends)>();
        foreach (var id in slope.Ropes)
        {
            var shape = slope.Rope(id);
            if (shape.Count < 2)
            {
                continue;
            }
            foreach (var (end, tip, next) in new[] { (0, shape[0], shape[1]), (1, shape[^1], shape[^2]) })
            {
                var from = trail.Place(tip, side);
                var to = trail.Place(next, side);
                var way = new V3(to.X - from.X, to.Y - from.Y, to.Z - from.Z).Normalized();
                var tied = new End(id, colours(id), end, way);
                var shared = anchors.FindIndex(anchor => Js.Hypot(anchor.At.X - tip.X, anchor.At.Y - tip.Y) < Same);
                if (shared < 0)
                {
                    anchors.Add((tip, [tied]));
                }
                else
                {
                    anchors[shared].Ends.Add(tied);
                }
            }
        }
        var order = new List<int>();
        var stretches = new Dictionary<int, (Solid Solid, List<RopeStrand> Knots, List<V3> Spots)>();
        foreach (var (at, ends) in anchors)
        {
            var key = (int)Math.Floor(slope.Along(at) / StretchLength);
            if (!stretches.TryGetValue(key, out var stretch))
            {
                stretch = (new Solid(), [], []);
                stretches[key] = stretch;
                order.Add(key);
            }
            var (solid, knots, spots) = stretch;
            var place = trail.Place(at, side);
            var ground = new V3(place.X, place.Y, place.Z);
            var (ice, up) = Iced(slope, at);
            // The ropes' pull, along the ground away from the anchor: it leans back from it.
            var pull = V3.Zero;
            foreach (var tied in ends)
            {
                pull += tied.Way;
            }
            pull = pull with { Y = 0 };
            if (pull.LengthSquared < 1e-6)
            {
                pull = new V3(0, 0, -1);
            }
            pull = pull.Normalized();
            var head = ground + pull * -0.07 + up * 0.1;
            spots.Add(head);
            if (ice)
            {
                // The screw goes in square to the ice, tipped a little down against the pull.
                var into = (-up + pull * -0.2).Normalized();
                solid.Merged(Screw.Value, RopeHardware.Framed(head + up * -0.09, -into, pull));
            }
            else
            {
                var lean = (new V3(0, 1, 0) + pull * -0.75).Normalized();
                solid.Merged(Stake.Value, RopeHardware.Framed(head, lean, pull));
            }
            for (var index = 0; index < ends.Count; index += 1)
            {
                var (id, colour, end, way) = ends[index];
                // A carabiner for each rope, side by side on the sling, its knot hanging in it.
                var across = new V3(-way.Z, 0, way.X).Normalized();
                var offset = (index - (ends.Count - 1) / 2.0) * 0.035;
                var clip = head + across * (offset * 0.6) + up * 0.012;
                var hang = (way + up * -0.3).Normalized();
                var knot = clip + hang * 0.085;
                solid.Piece(RopeHardware.Sling(head, clip), KitColours.AnchorSling);
                solid.Merged(Clip.Value, RopeHardware.Framed(clip, -hang, way));
                knots.Add(Knotted(knot, hang, colour));
                // The rope leaves the knot along the way it goes.
                _knots[$"{id}:{end}"] = knot + hang * 0.035;
            }
        }
        foreach (var key in order)
        {
            var (solid, knots, spots) = stretches[key];
            var centre = V3.Zero;
            foreach (var spot in spots)
            {
                centre += spot;
            }
            centre *= 1.0 / Math.Max(spots.Count, 1);
            var radius = Math.Max(spots.Count == 0 ? 0 : spots.Max(spot => spot.DistanceTo(centre)), 0) + 0.5;
            var merged = knots.Count == 0 ? null : Geometry.Merge([.. knots.Select(knot => knot.Whole())]);
            _stretches.Add(new AnchorStretch(solid.Build(), merged, centre, radius));
        }
    }

    /// <summary>The anchors' stretches, as they're drawn.</summary>
    public IReadOnlyList<AnchorStretch> Stretches => _stretches;

    /// <summary>Where each rope's end is tied, by <c>rope:end</c>, in the order they were tied.</summary>
    public IReadOnlyDictionary<string, V3> Knots => _knots;

    /// <summary>The anchors near enough the eye at <paramref name="eye"/> shown, and their knots if
    /// nearer still.</summary>
    public void Show(V3 eye)
    {
        foreach (var stretch in _stretches)
        {
            var far = eye.DistanceTo(stretch.Centre) - stretch.Radius;
            stretch.HardwareShown = far < Seen;
            stretch.KnotsShown = far < KnotsSeen;
        }
    }

    /// <summary>How many triangles the anchors shown draw.</summary>
    public int Triangles
    {
        get
        {
            var sum = 0;
            foreach (var stretch in _stretches)
            {
                sum += stretch.HardwareShown ? stretch.Hardware.Triangles : 0;
                sum += stretch.Knots is not null && stretch.KnotsShown ? stretch.Knots.Triangles : 0;
            }
            return sum;
        }
    }

    /// <summary>Where the end <paramref name="end"/> of the rope <paramref name="id"/> is tied, in
    /// the world: where it leaves its knot.</summary>
    public V3? Knot(string id, int end) => _knots.TryGetValue($"{id}:{end}", out var at) ? at : null;

    /// <summary>Whether the ground under an anchor is ice, as the route's bare ice and its faces
    /// are, and the way out of the ground there.</summary>
    private static (bool Ice, V3 Normal) Iced(IAnchoredSlope slope, Point at)
    {
        var along = slope.Along(at);
        var before = slope.At(along - 0.25);
        var after = slope.At(along + 0.25);
        var dx = after.X - before.X;
        var dy = after.Y - before.Y;
        var length = Js.Hypot(dx, dy);
        if (length == 0 || double.IsNaN(length))
        {
            length = 1;
        }
        // Up the valley is −z in the world: the ground's normal in the plane, turned into it.
        var normal = new V3(0, dx / length, dy / length).Normalized();
        var bare = slope.Ice.Any(ice => along >= ice.From && along <= ice.To);
        return (bare || Math.Abs(dy / length) > Steep, normal);
    }

    /// <summary>A rope's end tied into its carabiner at <paramref name="at"/>: a figure-8 on a
    /// bight hanging along <paramref name="hang"/>, its tail out of the other side.</summary>
    private static RopeStrand Knotted(V3 at, V3 hang, int colour)
    {
        var line = RopeHardware.EightKnot(0.05, 30);
        var turn = Quat.FromUnitVectors(new V3(0, 1, 0), -hang);
        var points = line.Select(point => point.Rotated(turn) + at).ToList();
        // The tail, out of the knot and down onto the ground.
        var last = points[^1];
        points.Add(last + hang * -0.04);
        points.Add((last + hang * -0.08) with { Y = last.Y - 0.03 });
        var strand = new RopeStrand(points.Count, Radius * 1.25, colour);
        strand.Along(points);
        return strand;
    }

    /// <summary>A rope's end at an anchor: the rope, its colour, which end, and the way the rope
    /// leaves it, in the world.</summary>
    private readonly record struct End(string Rope, int Colour, int Which, V3 Way);
}
