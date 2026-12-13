using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>A thing's case as the hand closes round it (#342): a box with rounded edges, its middle
/// at the origin, <c>x</c> across its face, <c>y</c> up it, <c>z</c> out of it, in metres.</summary>
public record CaseShape(double Width, double Height, double Depth, double Round);

/// <summary>How the right hand holds a thing, in its frame, in metres: its case; where the index
/// finger's knuckle is behind it (across and up; how far behind, the palm finds), and which way the
/// knuckles run from it, down towards the little finger's; which way the forearm goes, to the
/// elbow; where the thumb's pad rests.</summary>
public sealed record Grip(double Width, double Height, double Depth, double Round, V3 Knuckle, V3 Knuckles, V3 Elbow, V3 ThumbRest)
    : CaseShape(Width, Height, Depth, Round);

/// <summary>
/// A hand holding a thing (#342, today's <c>HandGrip</c>), as a hand does: its palm laid on the
/// case's back, its knuckles where the grip says; then each finger closed as a hand closes on a
/// thing, its joints together, each bone stopping where it touches the case; the wrist turned so
/// the forearm goes off towards the elbow; the thumb's pad on its rest, reached for by turning the
/// thumb's joints in turn (cyclic coordinate descent), each within its range, going round the case
/// rather than through it. All against the hand's own skin, point by point (<see cref="HandRig"/>),
/// whose pose it sets.
/// </summary>
public sealed class HandGrip
{
    /// <summary>How near the glove comes to the case, metres: it touches it.</summary>
    public const double Touch = 0.0006;

    /// <summary>The thumb's bones, from its root.</summary>
    public static readonly string[] Thumb = ["thumb1", "thumb2", "thumb3"];

    /// <summary>How far the fingers are brought together from their spread as the hand rests.</summary>
    private const double Gather = 0.7;

    /// <summary>How far the wrist bends towards the elbow at most, radians.</summary>
    private const double Wrist = 0.95;

    /// <summary>How far a finger's knuckle closes a step, radians, and how much faster its other
    /// two joints do, as a hand's fingers curl.</summary>
    private const double Step = 0.025;
    private static readonly double[] Rates = [1, 1.25, 0.9];

    /// <summary>How far the thumb's root turns from the way it rests at most, radians.</summary>
    private const double ThumbCone = 1.3;

    /// <summary>How far inside the thumb, straight back from its pad, the point is that keeps the
    /// pad facing what it presses.</summary>
    private const double PadDepth = 0.008;

    /// <summary>The thumb's two outer joints and its tip: how far each keeps from a case it reaches
    /// round (the thumb's half-thickness there, in its glove), and the joints inside each that move
    /// it.</summary>
    private static readonly (string Joint, double Thick, string[] Inside)[] ThumbJoints =
    [
        ("thumb2", 0.0105, ["thumb1"]),
        ("thumb3", 0.0092, ["thumb2", "thumb1"]),
        ("thumb4", 0.0072, ["thumb3", "thumb2", "thumb1"]),
    ];

    private readonly HandRig _rig;
    private readonly Grip _grip;
    private readonly Affine _unplace;

    /// <summary>Poses <paramref name="rig"/> holding the thing <paramref name="grip"/> says.</summary>
    public HandGrip(HandRig rig, Grip grip)
    {
        _rig = rig;
        _grip = grip;
        Array.Fill(rig.Turns, Quat.Identity);
        rig.Update();
        Pad = PadAtRest();
        Open();
        rig.Update();
        Place = Lay();
        _unplace = Place.Inverse();
        AimWrist();
        rig.Update();
        foreach (var finger in HandRig.Fingers)
        {
            Close(finger);
        }
        Reach(_unplace.Point(grip.ThumbRest), 40, true);
    }

    /// <summary>Where the hand's frame is in the thing's.</summary>
    public Affine Place { get; }

    /// <summary>The thumb's pad as the hand rests (the rig's frame), carried by its last bone.</summary>
    public V3 Pad { get; }

    /// <summary>How far a point is from a case's surface: negative inside it.</summary>
    public static double Distance(CaseShape shape, V3 point)
    {
        var r = shape.Round;
        var qx = Math.Abs(point.X) - (shape.Width / 2 - r);
        var qy = Math.Abs(point.Y) - (shape.Height / 2 - r);
        var qz = Math.Abs(point.Z) - (shape.Depth / 2 - r);
        var outside = Hypot(Math.Max(qx, 0), Math.Max(qy, 0), Math.Max(qz, 0));
        return outside + Math.Min(Math.Max(Math.Max(qx, qy), qz), 0) - r;
    }

    /// <summary>The way out of a case's surface from a point: the way its distance grows fastest.</summary>
    public static V3 Outward(CaseShape shape, V3 point)
    {
        const double step = 1e-4;
        double Change(int axis)
        {
            var ahead = Distance(shape, point.With(axis, Component(point, axis) + step));
            return ahead - Distance(shape, point.With(axis, Component(point, axis) - step));
        }
        return new V3(Change(0), Change(1), Change(2)).Normalized();
    }

    /// <summary>The nearest the listed points of the hand's skin come to the case, as it's posed now.</summary>
    public double Nearest(IReadOnlyList<int> points)
    {
        var nearest = double.PositiveInfinity;
        foreach (var vertex in points)
        {
            nearest = Math.Min(nearest, Distance(_grip, Place.Point(_rig.Point(vertex))));
        }
        return nearest;
    }

    /// <summary>Where the thumb's pad is now, in the thing's frame.</summary>
    public V3 ThumbPad() => Place.Point(_rig.Matrices[_rig.Bone("thumb3")].Point(Pad));

    /// <summary>The thumb's pose with its pad on <paramref name="to"/>, a point in the thing's frame:
    /// its three bones' turns (today's <c>thumbPose</c>, for a device's button, #486). Reached for two
    /// ways, straight to it and round the case, and the one kept that ends nearer, the glove's depth
    /// in the case counted as far as the pad is off. The rig is left as it was.</summary>
    public Quat[] ThumbPose(V3 to)
    {
        var saved = (Quat[])_rig.Turns.Clone();
        var target = _unplace.Point(to);
        var thumb = _rig.Link("thumb2").Concat(_rig.Link("thumb3")).Distinct().ToArray();
        var tries = new List<(Quat[] Pose, double Cost)>();
        foreach (var round in new[] { false, true })
        {
            foreach (var name in Thumb)
            {
                var bone = _rig.Bone(name);
                _rig.Turns[bone] = saved[bone];
            }
            Reach(target, 30, false);
            if (round)
            {
                Reach(target, 40, true);
            }
            var off = ThumbPad().DistanceTo(to);
            tries.Add((Thumb.Select(name => _rig.Turns[_rig.Bone(name)]).ToArray(), off + Math.Max(-Nearest(thumb), 0)));
        }
        Array.Copy(saved, _rig.Turns, saved.Length);
        _rig.Update();
        // The first of the cheapest, as a stable sort keeps it.
        return tries.OrderBy(each => each.Cost).First().Pose;
    }

    /// <summary>The square root of the sum of squares, worked out as V8's <c>Math.hypot</c> works it
    /// out (each over the largest, summed with Kahan's compensation), so that a hand closes here
    /// step for step as it does in today's game.</summary>
    internal static double Hypot(double a, double b, double c)
    {
        var max = Math.Max(Math.Max(Math.Abs(a), Math.Abs(b)), Math.Abs(c));
        if (double.IsPositiveInfinity(max))
        {
            return double.PositiveInfinity;
        }
        if (double.IsNaN(a) || double.IsNaN(b) || double.IsNaN(c))
        {
            return double.NaN;
        }
        if (max == 0)
        {
            return 0;
        }
        var sum = 0.0;
        var compensation = 0.0;
        foreach (var value in (ReadOnlySpan<double>)[Math.Abs(a), Math.Abs(b), Math.Abs(c)])
        {
            var n = value / max;
            var summand = n * n - compensation;
            var preliminary = sum + summand;
            compensation = (preliminary - sum) - summand;
            sum = preliminary;
        }
        return Math.Sqrt(sum) * max;
    }

    private static double Component(V3 v, int axis) => axis switch
    {
        0 => v.X,
        1 => v.Y,
        _ => v.Z,
    };

    /// <summary>The fingers straight, as a hand opens to take something, and brought together.</summary>
    private void Open()
    {
        var middle = _rig.Splay("middle");
        foreach (var finger in HandRig.Fingers)
        {
            var spread = -(_rig.Splay(finger) - middle) * Gather;
            _rig.Bend($"{finger}1", 0.12 - _rig.RestBend($"{finger}1"), spread);
            _rig.Bend($"{finger}2", 0.1 - _rig.RestBend($"{finger}2"));
            _rig.Bend($"{finger}3", 0.05 - _rig.RestBend($"{finger}3"));
        }
    }

    /// <summary>Where the hand is: its palm facing the case's back, the index finger's knuckle
    /// where the grip puts it and the knuckles running the way it says, then brought up to the case
    /// until the glove touches it.</summary>
    private Affine Lay()
    {
        var index = _rig.Posed("index1");
        var knuckles = _rig.Posed("pinky1") - index;
        var handBasis = Basis(knuckles, _rig.Palmar);
        var caseBasis = Basis(_grip.Knuckles, new V3(0, 0, 1));
        var turn = caseBasis * handBasis.Transposed();
        var behind = -_grip.Depth / 2 - 0.06;
        var moved = turn.Point(index);
        var place = turn with { Origin = new V3(_grip.Knuckle.X - moved.X, _grip.Knuckle.Y - moved.Y, behind - moved.Z) };
        // Closer by how far the nearest point is, until it's touching: a point can only be further
        // from the case along z than it is from the case at all. The thumb out of it: it rests in
        // front of the palm, and goes to the case's side once the palm is on its back.
        var thumb = new HashSet<int>(_rig.PointsOf(["thumb1"]));
        var points = new List<V3>();
        for (var vertex = 0; vertex < _rig.Count; vertex++)
        {
            if (!thumb.Contains(vertex))
            {
                points.Add(_rig.Point(vertex));
            }
        }
        for (var step = 0; step < 60; step++)
        {
            var nearest = double.PositiveInfinity;
            foreach (var point in points)
            {
                nearest = Math.Min(nearest, Distance(_grip, place.Point(point)));
            }
            var gap = nearest - Touch;
            if (gap < 1e-5)
            {
                break;
            }
            place = place with { Origin = place.Origin with { Z = place.Origin.Z + gap } };
        }
        return place;
    }

    /// <summary>A turn's matrix from a pair of directions: the first along x, the second along y as
    /// near as it can be.</summary>
    private static Affine Basis(V3 first, V3 second)
    {
        var y = second.Normalized();
        var x = (first + y * -first.Dot(y)).Normalized();
        return Affine.Basis(x, y, x.Cross(y));
    }

    /// <summary>The wrist bent so the forearm goes off towards the elbow, as far as a wrist bends,
    /// the hand staying where it is: the arm turned about the wrist, the hand turned back.</summary>
    private void AimWrist()
    {
        var want = _unplace.TurnedWay(_grip.Elbow);
        var turn = Quat.FromUnitVectors(-_rig.Along, want);
        var angle = 2 * Math.Acos(Math.Clamp(turn.W, -1, 1));
        if (angle > Wrist)
        {
            turn = turn.Slerp(Quat.Identity, 1 - Wrist / angle);
        }
        _rig.Turns[_rig.Bone("arm")] = turn;
        _rig.Turns[_rig.Bone("hand")] = turn.Inverse();
    }

    /// <summary>A finger closed as a hand closes on a thing: its three joints together, the outer
    /// ones faster, until a bone touches the case; that bone's joint and those inside it stop there,
    /// and the joints beyond go on until their bones touch it too, or can close no further.</summary>
    private void Close(string finger)
    {
        var names = new[] { 1, 2, 3 }.Select(joint => $"{finger}{joint}").ToArray();
        var links = names.Select(_rig.Link).ToArray();
        var angles = names.Select(_rig.Bent).ToArray();
        var most = names.Select(name => _rig.Range(name).High).ToArray();
        var moving = names.Select(_ => true).ToArray();
        var near = links.Select(link => Nearest(link)).ToArray();
        void Set()
        {
            for (var joint = 0; joint < names.Length; joint++)
            {
                ReBend(names[joint], angles[joint]);
            }
            _rig.Update();
        }
        for (var step = 0; step < 200 && moving.Any(on => on); step++)
        {
            var before = (double[])angles.Clone();
            for (var joint = 0; joint < names.Length; joint++)
            {
                if (moving[joint])
                {
                    angles[joint] = Math.Min(angles[joint] + Step * Rates[joint], most[joint]);
                }
            }
            Set();
            // The outermost bone that has come up against the case: it and those inside it stop.
            var touched = -1;
            for (var joint = 0; joint < links.Length; joint++)
            {
                var now = Nearest(links[joint]);
                if (now < Touch && now < near[joint] - 1e-6)
                {
                    touched = joint;
                }
                near[joint] = now;
            }
            for (var joint = 0; joint <= touched; joint++)
            {
                if (moving[joint])
                {
                    angles[joint] = before[joint];
                    moving[joint] = false;
                }
            }
            for (var joint = 0; joint < names.Length; joint++)
            {
                if (moving[joint] && angles[joint] >= most[joint])
                {
                    moving[joint] = false;
                }
            }
            if (touched >= 0)
            {
                Set();
                for (var joint = 0; joint < links.Length; joint++)
                {
                    near[joint] = Nearest(links[joint]);
                }
            }
        }
    }

    /// <summary>A joint bent to <paramref name="angle"/>, keeping the spread its knuckle has.</summary>
    private void ReBend(string name, double angle)
    {
        var place = _rig.Bone(name);
        var bend = Quat.FromAxisAngle(_rig.BendAxis(name), _rig.Bent(name));
        var spread = _rig.Turns[place] * bend.Inverse();
        _rig.Bend(name, angle);
        _rig.Turns[place] = spread * _rig.Turns[place];
    }

    /// <summary>The thumb turned, joint by joint from its tip in, so its pad goes towards
    /// <paramref name="target"/>, in the hand's frame, facing the case where it presses it: passes
    /// of cyclic coordinate descent, each joint within its range, its root within a cone of the way
    /// it rests. Going <paramref name="round"/> the case, after each pass a joint that's come nearer
    /// it than the thumb is thick there is moved back out by the joints inside it, so the thumb goes
    /// round the case to the target, not through it.</summary>
    private void Reach(V3 target, int passes, bool round)
    {
        // The way the pad presses, into the case where its target is on it; a point inside the
        // thumb straight back from its pad, and where it goes, straight back out from the target.
        var into = -_unplace.TurnedWay(Outward(_grip, Place.Point(target)));
        var pressing = _rig.BendAxis("thumb3").Cross(_rig.Direction(_rig.Bone("thumb3")));
        var behind = Pad + pressing * -PadDepth;
        // Straight to it, the pad alone; round the case, the pad facing the surface too.
        (V3 End, V3 Target, double Weight)[] aims = round
            ? [(Pad, target, 1), (behind, target + into * -PadDepth, 0.6)]
            : [(Pad, target, 1)];
        for (var pass = 0; pass < passes; pass++)
        {
            TurnTowards(["thumb3", "thumb2", "thumb1"], "thumb3", aims);
            if (!round)
            {
                continue;
            }
            foreach (var (joint, thick, inside) in ThumbJoints)
            {
                _rig.Update();
                var at = Place.Point(_rig.Posed(joint));
                var gap = Distance(_grip, at);
                if (gap >= thick)
                {
                    continue;
                }
                var outward = Outward(_grip, at);
                at = _unplace.Point(at + outward * (thick - gap));
                var carrier = _rig.Bones[_rig.Bone(joint)].Parent;
                var carrierName = carrier >= 0 ? _rig.Bones[carrier].Name : "hand";
                TurnTowards(inside, carrierName, [(_rig.Joint(joint), at, 1)]);
            }
        }
        _rig.Update();
    }

    /// <summary>One pass of cyclic coordinate descent: each joint named, the outermost first, turned
    /// so the points given (carried by the bone <paramref name="carrier"/>) go towards their
    /// targets, the more the more each counts; a bend about its axis for the thumb's outer joints,
    /// any turn for its root.</summary>
    private void TurnTowards(string[] joints, string carrier, (V3 End, V3 Target, double Weight)[] aims)
    {
        foreach (var name in joints)
        {
            _rig.Update();
            var bone = _rig.Bone(name);
            var carried = _rig.Matrices[_rig.Bone(carrier)];
            var pivot = _rig.Posed(name);
            var pairs = aims.Select(aim => (From: carried.Point(aim.End) - pivot, To: aim.Target - pivot, aim.Weight)).ToArray();
            var parent = _rig.Bones[bone].Parent;
            var parentTurn = Quat.FromRotation(parent >= 0 ? _rig.Matrices[parent] : Affine.Identity);
            if (name == "thumb1")
            {
                TurnRoot(bone, parentTurn, pairs);
                continue;
            }
            var axis = _rig.BendAxis(name).Rotated(parentTurn);
            var sin = 0.0;
            var cos = 0.0;
            foreach (var (from, to, weight) in pairs)
            {
                var across = from + axis * -from.Dot(axis);
                var goal = to + axis * -to.Dot(axis);
                sin += weight * across.Cross(goal).Dot(axis);
                cos += weight * across.Dot(goal);
            }
            if (sin != 0 || cos != 0)
            {
                _rig.Bend(name, _rig.Bent(name) + Math.Atan2(sin, cos));
            }
        }
    }

    /// <summary>The thumb's root turned: the first point brought round to its target, then turned
    /// about that line to bring the others nearest; no further from the way it rests than its cone.</summary>
    private void TurnRoot(int bone, Quat parentTurn, (V3 From, V3 To, double Weight)[] pairs)
    {
        var first = pairs[0];
        if (first.From.LengthSquared < 1e-10 || first.To.LengthSquared < 1e-10)
        {
            return;
        }
        var turn = Quat.FromUnitVectors(first.From.Normalized(), first.To.Normalized());
        var line = first.To.Normalized();
        var sin = 0.0;
        var cos = 0.0;
        foreach (var (from, to, weight) in pairs.Skip(1))
        {
            var moved = from.Rotated(turn);
            moved += line * -moved.Dot(line);
            var goal = to + line * -to.Dot(line);
            sin += weight * moved.Cross(goal).Dot(line);
            cos += weight * moved.Dot(goal);
        }
        if (pairs.Length > 1)
        {
            turn = Quat.FromAxisAngle(line, Math.Atan2(sin, cos)) * turn;
        }
        var own = parentTurn.Inverse() * turn * parentTurn * _rig.Turns[bone];
        var angle = 2 * Math.Acos(Math.Clamp(Math.Abs(own.W), -1, 1));
        if (angle > ThumbCone)
        {
            own = own.Slerp(Quat.Identity, 1 - ThumbCone / angle);
        }
        _rig.Turns[bone] = own;
    }

    /// <summary>The thumb's pad as the hand rests: the point of its glove, carried by its last bone,
    /// that presses a thing, the furthest out towards the side the thumb closes to, two thirds of
    /// the way from its last joint to its tip. The rig is resting.</summary>
    private V3 PadAtRest()
    {
        var joint = _rig.Joint("thumb3");
        var way = _rig.Direction(_rig.Bone("thumb3"));
        var length = _rig.Joint("thumb4").DistanceTo(joint);
        var towards = _rig.BendAxis("thumb3").Cross(way).Normalized();
        var middle = joint + way * (length * 0.62);
        var best = middle;
        var furthest = double.NegativeInfinity;
        foreach (var vertex in _rig.Link("thumb3"))
        {
            var at = _rig.Point(vertex);
            var off = at - middle;
            // Out towards the pad, near the middle of the bone's length.
            var score = off.Dot(towards) - Math.Abs(off.Dot(way)) * 1.5;
            if (score > furthest)
            {
                furthest = score;
                best = at;
            }
        }
        return best;
    }
}
