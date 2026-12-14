using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Ropes;

namespace Everest.Core.Ropework;

/// <summary>What a falling body comes down on: the ground of the world, and how it grips.</summary>
public interface IFallGround
{
    /// <summary>How far <paramref name="at"/>, a point of the world, is out of the ground, in metres,
    /// below nought in it; and the way out of the ground at its surface's nearest point.</summary>
    double Depth(V3 at, out V3 outward);

    /// <summary>How hard the ground grips a body sliding on it at <paramref name="at"/>, its surface
    /// turned to <paramref name="outward"/>: its friction, sliding.</summary>
    double Grip(V3 at, V3 outward);

    /// <summary>Before a frame of a body's fall, its middle at <paramref name="middle"/> in the world:
    /// what the ground is like round there. Nothing, for ground the same everywhere.</summary>
    void Around(V3 middle)
    {
    }
}

/// <summary>Where the physics has the climber, which the body keeps near: its middle no further than
/// <paramref name="Reach"/> from <paramref name="At"/>, in the world.</summary>
public readonly record struct FallLeash(V3 At, double Reach);

/// <summary>What a falling body does for itself: throws its arms out and draws its legs up, falling;
/// sits in its harness, hanging on the rope; or lets go, lying where it came to rest.</summary>
public enum FallEffort { Flail, Hang, Limp }

/// <summary>A frame of a fall: how long it was, what the body falls onto and against (a ladder's
/// rails and rungs), what holds it, how hard its muscles pull, 0 to 1, and how far its hands have
/// gone to the cowstails' devices, holding on to them, 0 to 1: the left to the first, the right to the
/// last, the jumar's.</summary>
public sealed record FallFrame(
    double Seconds,
    IFallGround Ground,
    IReadOnlyList<KitBar> Bars,
    IReadOnlyList<FallAnchor> Anchors,
    FallLeash? Leash,
    FallEffort Effort,
    double Strength,
    double Grip = 0);

/// <summary>How a fall starts: the body's speed, and a kick more at its feet and its head, so it
/// topples as a body whose feet went from under it does.</summary>
public readonly record struct FallStart(V3 Speed, V3 Feet, V3 Head);

/// <summary>A body as the skeleton is posed from it: the stance, and where the head looks, in the
/// climber's own frame, its root at <paramref name="Root"/> in the world.</summary>
public sealed record FallPose(Affine Root, Stance Stance, Gaze Look);

/// <summary>
/// A climber's body as it falls (#375, today's <c>FallingBody</c>, #455): its own physics in the
/// picture, so a body that comes off a ladder falls past its rungs and not through them, tumbles with
/// its weight, is caught by its cowstail at the harness and hangs from it, and comes to rest lying on
/// the ice where it landed. The pelvis and the chest are rigid, joined at the waist; the head, the
/// elbows and wrists, the knees and ankles are points on links of the skeleton's lengths, each joint
/// kept within a body's range, the knee bending only forward (Müller's small-step XPBD: a few hundred
/// sub-steps a second, each link put back to its length once in each). Each point is a ball of the
/// body's thickness there, and each limb a capsule, that the ground pushes out and grips by its
/// friction and a ladder's rails and rungs stop. Muscles pull the limbs towards a pose, as hard as the
/// body still tries: arms thrown out falling, sat in the harness hanging, let go lying. The climber
/// stays where the physics has them: a leash keeps the body's middle near that point, never felt
/// while they agree. The skeleton is posed from the body each frame (<see cref="Place"/>): the root
/// turned as the pelvis is, the spine bent as the chest is against it, the limbs reaching for the
/// points. Pure: no scene, the same frames give the same fall; worked out as today's game works it,
/// so the two fall alike.
/// </summary>
public sealed class FallingBody
{
    /// <summary>A point of the body as the skeleton has it: in a bone's frame, so far from its joint;
    /// how heavy the body is round it, in kilograms; and how far its surface is from it, in metres.</summary>
    public readonly record struct BodyPoint(int Bone, V3 At, double Kilos, double Radius);

    /// <summary>The body's points, as the skeleton has them: the hips, the seat, the belay loop, the
    /// waist; the shoulders, the neck, the pack; the head; the elbows, the wrists, the knees, the
    /// ankles. About 96 kg with the pack.</summary>
    public static readonly BodyPoint[] Points =
    [
        new(ClimberRig.Pelvis, new V3(-0.1, -0.04, 0), 7, 0.1),
        new(ClimberRig.Pelvis, new V3(0.1, -0.04, 0), 7, 0.1),
        new(ClimberRig.Pelvis, new V3(0, 0.03, 0.1), 5, 0.1),
        new(ClimberRig.Pelvis, new V3(0, -0.085, -0.17), 5, 0.07),
        new(ClimberRig.Spine, new V3(0, 0.1, 0.005), 6, 0.12),
        new(ClimberRig.ClavicleL, new V3(-0.16, -0.01, 0.02), 6, 0.09),
        new(ClimberRig.ClavicleR, new V3(0.16, -0.01, 0.02), 6, 0.09),
        new(ClimberRig.Neck, new V3(0, 0, 0), 4, 0.07),
        new(ClimberRig.Chest, new V3(0, 0.04, 0.29), 16, 0.15),
        new(ClimberRig.Head, new V3(0, 0.1, -0.01), 5, 0.12),
        new(ClimberRig.ForearmL, new V3(0, 0, 0), 2, 0.05),
        new(ClimberRig.ForearmR, new V3(0, 0, 0), 2, 0.05),
        new(ClimberRig.HandL, new V3(0, 0, 0), 1.5, 0.045),
        new(ClimberRig.HandR, new V3(0, 0, 0), 1.5, 0.045),
        new(ClimberRig.ShinL, new V3(0, 0, 0), 7, 0.07),
        new(ClimberRig.ShinR, new V3(0, 0, 0), 7, 0.07),
        new(ClimberRig.FootL, new V3(0, 0, 0), 4, 0.07),
        new(ClimberRig.FootR, new V3(0, 0, 0), 4, 0.07),
    ];

    /// <summary>Which point is which (<see cref="Points"/>).</summary>
    public static class At
    {
        public static readonly Pair<int> Hips = new(0, 1);
        public const int Seat = 2;
        public const int Belay = 3;
        public const int Waist = 4;
        public static readonly Pair<int> Shoulders = new(5, 6);
        public const int Neck = 7;
        public const int Pack = 8;
        public const int Head = 9;
        public static readonly Pair<int> Elbows = new(10, 11);
        public static readonly Pair<int> Wrists = new(12, 13);
        public static readonly Pair<int> Knees = new(14, 15);
        public static readonly Pair<int> Ankles = new(16, 17);
    }

    /// <summary>A rigid group of the body's points, and those its frame is read from: its right from
    /// its left side to its right, its up from its low points' middle to its high's.</summary>
    private sealed record Group(int[] Members, int Left, int Right, int[] Low, int[] High);

    /// <summary>The pelvis's points and the chest's, each rigid, the waist in both.</summary>
    private static readonly Group PelvisGroup = new([0, 1, 2, 3, 4], 0, 1, [0, 1], [4]);
    private static readonly Group ChestGroup = new([4, 5, 6, 7, 8], 5, 6, [4], [7]);

    /// <summary>The limbs' links: thigh and shin, upper arm and forearm, left then right; and the neck.</summary>
    private static readonly (int A, int B)[] Limbs =
    [
        (0, 14), (14, 16), (1, 15), (15, 17), (5, 10), (10, 12), (6, 11), (11, 13), (7, 9),
    ];

    /// <summary>The joints' ranges, as the distances between points across them: the spine bending and
    /// turning, the head nodding, a thigh swinging at its hip.</summary>
    private static readonly (int A, int B)[] SpineRange = [(3, 7), (2, 8), (0, 5), (1, 6), (0, 6), (1, 5)];
    private static readonly (int A, int B)[] Nodding = [(9, 5), (9, 6), (9, 8)];
    private static readonly (int A, int B)[] Thighs = [(14, 3), (14, 2), (14, 1), (15, 3), (15, 2), (15, 0)];

    /// <summary>How far a hip goes to its ankle, the knee bent and straight; a shoulder to its wrist.</summary>
    private const double KneeLeast = 0.22;
    private const double KneeMost = 0.858;
    private const double ElbowLeast = 0.13;
    private const double ElbowMost = 0.555;

    /// <summary>How far a body bends at the waist, forward to back, and turns there, in the skeleton's
    /// lean and twist; how far a thigh swings forward from hanging straight and back, and out and in;
    /// how far the head nods forward and back, and tips to a side, in radians.</summary>
    private static readonly (double Least, double Most) LeanRange = (-0.4, 1.25);
    private static readonly (double Least, double Most) TwistRange = (-0.5, 0.5);
    private static readonly (double Least, double Most) FlexRange = (-0.35, 2.1);
    private static readonly (double Least, double Most) SpreadRange = (-0.3, 0.85);
    private static readonly (double Least, double Most) NodRange = (-0.85, 0.5);
    private static readonly (double Least, double Most) TipRange = (-0.45, 0.45);

    /// <summary>The muscles: the pairs of points whose distance each pose sets. A leg's knee, its
    /// thigh's way from the hips and its shin's; an arm's elbow, its upper arm's way and its
    /// forearm's; the spine; the head.</summary>
    private static readonly (int A, int B)[] Muscles =
    [
        (0, 16), (3, 14), (2, 14), (1, 14), (3, 16), (2, 16),
        (1, 17), (3, 15), (2, 15), (0, 15), (3, 17), (2, 17),
        (5, 12), (0, 10), (7, 10), (8, 10), (0, 12), (7, 12),
        (6, 13), (1, 11), (7, 11), (8, 11), (1, 13), (7, 13),
        .. SpineRange,
        .. Nodding,
    ];

    /// <summary>The poses the muscles pull towards, in the climber's own frame. Falling, the arms
    /// thrown out and up and the legs drawn up; hanging, sat in the harness, the hands up at the
    /// rope; lying, let go, a little bent.</summary>
    public static Stance PoseOf(FallEffort effort) => effort switch
    {
        FallEffort.Flail => new Stance(
            new V3(0, ClimberGait.Hips, 0),
            0.3,
            0,
            new Pair<V3>(new V3(-0.16, 0.32, -0.18), new V3(0.17, 0.24, -0.06)),
            new Pair<double>(0.4, 0.4),
            new Pair<Hold>(new V3(-0.52, 1.48, -0.22), new V3(0.52, 1.4, -0.16)),
            0,
            0),
        FallEffort.Hang => new Stance(
            new V3(0, ClimberGait.Hips, 0),
            -0.05,
            0,
            new Pair<V3>(new V3(-0.14, 0.22, -0.26), new V3(0.14, 0.18, -0.32)),
            new Pair<double>(0.5, 0.5),
            new Pair<Hold>(new V3(-0.1, 1.62, -0.24), new V3(0.1, 1.55, -0.26)),
            0,
            0),
        _ => new Stance(
            new V3(0, ClimberGait.Hips, 0),
            0.12,
            0,
            new Pair<V3>(new V3(-0.15, 0.13, -0.08), new V3(0.15, 0.14, -0.02)),
            new Pair<double>(0.6, 0.6),
            new Pair<Hold>(new V3(-0.42, 1.0, -0.16), new V3(0.42, 0.98, -0.12)),
            0,
            0),
    };

    /// <summary>The pieces of the body a ladder's bars stop, and that the ground stops along their
    /// middles: the pelvis, the spine, the shoulders, the pack, the head, the thighs, the shins, the
    /// upper arms and the forearms.</summary>
    private static readonly (int A, int B, double Radius)[] CapsulesOf =
    [
        (0, 1, 0.11), (4, 7, 0.13), (5, 6, 0.09), (8, 8, 0.15), (9, 9, 0.12), (0, 14, 0.08), (1, 15, 0.08),
        (14, 16, 0.06), (15, 17, 0.06), (5, 10, 0.05), (6, 11, 0.05), (10, 12, 0.045), (11, 13, 0.045),
    ];

    /// <summary>The trunk, which the limbs and the head don't go into: the pelvis, the spine, the pack.</summary>
    private static readonly (int A, int B, double Radius)[] TrunkOf = [(0, 1, 0.1), (4, 7, 0.11), (8, 8, 0.15)];
    private static readonly int[] OutOfTheTrunk = [10, 11, 12, 13, 14, 15, 16, 17];

    /// <summary>Gravity, in m/s²; how fast the air slows the body, a second; how long a sub-step is at
    /// the most, in seconds, and how many a frame at the most; how long a frame is followed at the
    /// most: one longer leaves the body behind, and the leash brings it on.</summary>
    private const double Gravity = 9.81;
    private const double Air = 0.05;
    private const double Substep = 1.0 / 480;
    private const int MostSubsteps = 72;
    private const double Longest = 0.15;

    /// <summary>How stiff the muscles are, at their hardest, in newtons a metre, and how fast they damp
    /// a swing, a second; how far the cowstail stretches, in metres a newton; how hard a ladder's
    /// aluminium grips a body sliding on it, and the ground's grip still against its grip sliding.</summary>
    private const double Muscle = 3000;
    private const double MuscleDamping = 22;
    private const double RopeGive = 2e-5;
    private const double BarGrip = 0.4;
    private const double StillGrip = 1.3;

    /// <summary>How fast a body swinging on its rope slows, a second.</summary>
    private const double Swing = 1.5;

    /// <summary>Hands holding on to the cowstails' devices: how far an arm gives, in metres a newton;
    /// and how far from its device a hand is let be, letting go and holding on, in metres.</summary>
    private const double GripGive = 1e-4;
    private const double GripFree = 1.2;
    private const double GripHeld = 0.06;

    /// <summary>How long the leash takes to bring a body that strayed most of the way back, in seconds.</summary>
    private const double LeashSeconds = 0.3;

    /// <summary>A body slower than this, in m/s, for this long, in seconds, and touching something,
    /// comes to rest, until something moves it.</summary>
    private const double RestSpeed = 0.04;
    private const double RestAfter = 0.6;

    /// <summary>How far what holds a body at rest moves before it stirs it, in metres.</summary>
    private const double Stir = 0.02;

    /// <summary>How far a knee goes back past straight, in metres off its hip-to-ankle plane.</summary>
    private const double Hyperextended = 0.02;

    /// <summary>How far the head's way from the neck tips a boot, beyond square to the shin.</summary>
    private const double ToeDown = 0.35;

    /// <summary>How much the spine's bend at the skeleton's two joints adds up to: its lean and its
    /// twist (<see cref="ClimberRig.Pose"/>).</summary>
    private const double BendLean = 0.7;
    private const double BendTwist = 1.5;

    private static readonly Lazy<Shape> Shaped = new(Measure);

    private readonly Mass[] _masses;
    private readonly Link[] _links;
    private readonly Limit[] _limits;
    private readonly Pulled[] _muscles;
    private readonly Capsule[] _capsules;
    private readonly Capsule[] _trunk;
    private readonly Mass[] _outOfTrunk;
    private readonly double _total;
    private bool _started;
    private bool _resting;
    /// <summary>How long the body has gone slower than the rest speed, touching something, in seconds.</summary>
    private double _slow;
    private double _hardest;
    /// <summary>Whether anything held the body in the last frame: the ground, a ladder or a rope.</summary>
    private bool _touched;
    /// <summary>Whether the ground or a ladder held it, not only a rope.</summary>
    private bool _grounded;
    /// <summary>What held the body as it came to rest: the leash's point, and each anchor's.</summary>
    private V3 _restedAt;
    private bool _restedLeashed;
    private readonly List<V3> _restedAnchors = [];
    private FallEffort _restedEffort = FallEffort.Limp;
    private readonly List<KitBar> _near = [];

    public FallingBody()
    {
        _masses = new Mass[Points.Length];
        _total = 0;
        for (var index = 0; index < Points.Length; index++)
        {
            _masses[index] = new Mass(1 / Points[index].Kilos, Points[index].Radius);
            _total += Points[index].Kilos;
        }
        var shape = Shaped.Value;
        _links = Array.ConvertAll(shape.Links, link => new Link(_masses[link.A], _masses[link.B], link.Length));
        _limits = Array.ConvertAll(shape.Limits, limit => new Limit(_masses[limit.A], _masses[limit.B], limit.Least, limit.Most));
        _muscles = new Pulled[Muscles.Length];
        for (var index = 0; index < Muscles.Length; index++)
        {
            _muscles[index] = new Pulled(_masses[Muscles[index].A], _masses[Muscles[index].B], index);
        }
        _capsules = Array.ConvertAll(CapsulesOf, piece => new Capsule(_masses[piece.A], _masses[piece.B], piece.Radius));
        _trunk = Array.ConvertAll(TrunkOf, piece => new Capsule(_masses[piece.A], _masses[piece.B], piece.Radius));
        _outOfTrunk = Array.ConvertAll(OutOfTheTrunk, index => _masses[index]);
    }

    /// <summary>Whether the body has fallen: started, and not yet over.</summary>
    public bool Falling => _started;

    /// <summary>Whether it lies, or hangs, still: nothing has moved it for a while.</summary>
    public bool AtRest => _resting;

    /// <summary>Whether it lies on something, the ground or a ladder, rather than only hangs on a rope
    /// or flies.</summary>
    public bool Lying => _started && _grounded;

    /// <summary>The hardest the body hit anything in the last frame, in m/s into it.</summary>
    public double Impact => _hardest;

    /// <summary>Where a point of the body is, in the world (<see cref="At"/>).</summary>
    public V3 Point(int index)
    {
        var mass = _masses[index];
        return new V3(mass.X, mass.Y, mass.Z);
    }

    /// <summary>The body's middle, its weight's, in the world.</summary>
    public V3 Middle()
    {
        double x = 0, y = 0, z = 0;
        foreach (var mass in _masses)
        {
            x += mass.X / mass.W;
            y += mass.Y / mass.W;
            z += mass.Z / mass.W;
        }
        return Div(new V3(x, y, z), _total);
    }

    /// <summary>How fast its fastest point goes, in m/s.</summary>
    public double Speed
    {
        get
        {
            var fastest = 0.0;
            foreach (var mass in _masses)
            {
                fastest = Math.Max(fastest, mass.Vx * mass.Vx + mass.Vy * mass.Vy + mass.Vz * mass.Vz);
            }
            return Math.Sqrt(fastest);
        }
    }

    /// <summary>The fall begins: the body where the skeleton had it, <paramref name="points"/> in the
    /// world as <see cref="Points"/> are, going as <paramref name="start"/> has it, its feet and its
    /// head each kicked a way more. Its points are put to the body's shape first, without moving it.</summary>
    public void Start(IReadOnlyList<V3> points, FallStart start)
    {
        for (var index = 0; index < _masses.Length && index < points.Count; index++)
        {
            var mass = _masses[index];
            (mass.X, mass.Y, mass.Z) = (points[index].X, points[index].Y, points[index].Z);
        }
        for (var pass = 0; pass < 12; pass++)
        {
            KeepShape(1);
        }
        // How far up the body each point is, from the ankles' 0 to the head's 1: so much of the head's
        // kick, and the rest of the feet's.
        var feet = (_masses[At.Ankles.Left].Y + _masses[At.Ankles.Right].Y) / 2;
        var tall = Math.Max(_masses[At.Head].Y - feet, 0.3);
        foreach (var mass in _masses)
        {
            var up = Math.Min(Math.Max((mass.Y - feet) / tall, 0), 1);
            mass.Vx = start.Speed.X + start.Feet.X * (1 - up) + start.Head.X * up;
            mass.Vy = start.Speed.Y + start.Feet.Y * (1 - up) + start.Head.Y * up;
            mass.Vz = start.Speed.Z + start.Feet.Z * (1 - up) + start.Head.Z * up;
            (mass.Px, mass.Py, mass.Pz) = (mass.X, mass.Y, mass.Z);
        }
        _started = true;
        _resting = false;
        _slow = 0;
        _touched = false;
        _grounded = false;
    }

    /// <summary>The fall is over: the climber is on their feet again.</summary>
    public void Stop()
    {
        _started = false;
        _resting = false;
    }

    /// <summary>A frame of the fall.</summary>
    public void Step(FallFrame frame)
    {
        _hardest = 0;
        if (!_started)
        {
            return;
        }
        var seconds = Math.Min(Math.Max(frame.Seconds, 0), Longest);
        if (seconds <= 0 || (_resting && !Stirred(frame)))
        {
            return;
        }
        _resting = false;
        var count = Math.Min(Math.Max((int)Math.Ceiling(seconds / Substep), 1), MostSubsteps);
        var each = seconds / count;
        NearBars(frame.Bars, seconds);
        _touched = false;
        _grounded = false;
        var lengths = Shaped.Value.Poses[(int)frame.Effort];
        var strength = Math.Min(Math.Max(frame.Strength, 0), 1);
        for (var substep = 0; substep < count; substep++)
        {
            Sub(each, frame, lengths, strength);
        }
        Rest(seconds, frame);
    }

    /// <summary>The skeleton posed from the body: its root placed and turned as the pelvis is, the
    /// stance its bones reach for from there, and where the head looks. Call after <see cref="Step"/>.</summary>
    public FallPose Place()
    {
        var shape = Shaped.Value;
        var pelvis = FrameOf(PelvisGroup, shape.Pelvis, shape.PelvisUndone);
        var chest = FrameOf(ChestGroup, shape.Chest, shape.ChestUndone);
        var pelvisTurn = Quat.FromRotation(pelvis);
        var chestTurn = Quat.FromRotation(chest);
        // The chest's turn against the pelvis: its lean and its twist, as the skeleton bends them.
        var (bentX, bentY, bentZ) = EulerYxz(pelvisTurn.Inverse() * chestTurn);
        var lean = Math.Min(Math.Max(-bentX / BendLean, LeanRange.Least), LeanRange.Most);
        var twist = Math.Min(Math.Max(-bentY / BendTwist, TwistRange.Least), TwistRange.Most);
        var aside = bentZ;
        // The root turned so the skeleton's pelvis, leant and twisted, is turned as the body's, and put
        // so its pelvis is where the body's is.
        var turn = pelvisTurn * Quat.FromEuler(-0.3 * lean, twist, 0, EulerOrder.Yxz).Inverse();
        var at = pelvis.Origin - new V3(0, ClimberGait.Hips, 0).Rotated(turn);
        var undo = turn.Inverse();
        V3 Local(int index) => (Point(index) - at).Rotated(undo);
        var ankles = new Pair<V3>(Local(At.Ankles.Left), Local(At.Ankles.Right));
        var knees = new Pair<V3>(Local(At.Knees.Left), Local(At.Knees.Right));
        var hips = new Pair<V3>(Local(At.Hips.Left), Local(At.Hips.Right));
        // A knee bends to the side of its hip-to-ankle line it's on; an elbow likewise.
        V3 Knee(int side) => knees[side] - (hips[side] + ankles[side]) * 0.5;
        Hold Wrist(int side)
        {
            var wrist = Local(At.Wrists[side]);
            var elbow = Local(At.Elbows[side]);
            var shoulder = Local(At.Shoulders[side]);
            return new Hold(wrist, (elbow - (shoulder + wrist) * 0.5) * 6);
        }
        // A boot square to its shin, its toe let fall a little.
        double Toe(int side)
        {
            var up = (knees[side] - ankles[side]).Normalized();
            return Math.Min(Math.Max(Math.Atan2(-up.Z, up.Y) + ToeDown, -1.6), 1.6);
        }
        // The head nods as it hangs from the neck, against the chest; turned no way of its own.
        var nod = (Point(At.Head) - Point(At.Neck)).Rotated(chestTurn.Inverse());
        var pitch = -lean + Math.Atan2(nod.Z, nod.Y) - Math.Atan2(shape.Nod.Z, shape.Nod.Y);
        // Tipped to a side as far as it hangs that way, and as the chest leans to that side.
        var roll = aside + Math.Atan2(-nod.X, JsMath.Hypot(nod.Y, nod.Z));
        var stance = new Stance(
            new V3(0, ClimberGait.Hips, 0),
            lean,
            twist,
            ankles,
            new Pair<double>(Toe(0), Toe(1)),
            new Pair<Hold>(Wrist(0), Wrist(1)),
            0,
            // Enough of a walk that a body standing doesn't shift its weight from foot to foot.
            0.3,
            new Pair<V3>(Knee(0), Knee(1)));
        return new FallPose(Affine.Compose(at, turn, V3.One), stance, new Gaze(0, pitch, roll));
    }

    /// <summary>One sub-step of <paramref name="seconds"/>: each point moved on as it went and pulled
    /// down; the body's shape kept, its muscles pulling, its cowstails holding it; then the trunk kept
    /// clear of its limbs, the ground and the bars clear of it, and the leash.</summary>
    private void Sub(double seconds, FallFrame frame, double[] lengths, double strength)
    {
        var air = JsTrig.Exp(-Air * seconds);
        foreach (var mass in _masses)
        {
            mass.Vy -= Gravity * seconds;
            mass.Vx *= air;
            mass.Vy *= air;
            mass.Vz *= air;
            (mass.Px, mass.Py, mass.Pz) = (mass.X, mass.Y, mass.Z);
            mass.X += mass.Vx * seconds;
            mass.Y += mass.Vy * seconds;
            mass.Z += mass.Vz * seconds;
        }
        KeepShape(seconds);
        if (strength > 0)
        {
            var give = 1 / (strength * Muscle);
            foreach (var muscle in _muscles)
            {
                Pull(muscle.A, muscle.B, lengths[muscle.Index], give, seconds, 0);
            }
        }
        var belay = _masses[At.Belay];
        var held = false;
        foreach (var anchor in frame.Anchors)
        {
            held = Tie(belay, anchor.At, anchor.Reach, RopeGive, seconds) || held;
        }
        HoldOn(frame, seconds);
        ClearOfTrunk();
        OnGround(frame.Ground, seconds);
        OnBars(seconds);
        Leash(frame.Leash, seconds);
        foreach (var mass in _masses)
        {
            mass.Vx = (mass.X - mass.Px) / seconds;
            mass.Vy = (mass.Y - mass.Py) / seconds;
            mass.Vz = (mass.Z - mass.Pz) / seconds;
        }
        if (strength > 0)
        {
            Damp(Math.Min((MuscleDamping * strength + 2) * seconds, 1));
        }
        if (held)
        {
            // Swinging on the rope, it slows: the rope's stretch, the air on a body, the body itself.
            var swing = JsTrig.Exp(-Swing * seconds);
            foreach (var mass in _masses)
            {
                mass.Vx *= swing;
                mass.Vy *= swing;
                mass.Vz *= swing;
            }
        }
    }

    /// <summary>The body's own shape: its rigid pelvis and chest, its limbs' lengths, and its joints'
    /// ranges, the knees bending only forward.</summary>
    private void KeepShape(double seconds)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            foreach (var link in _links)
            {
                Pull(link.A, link.B, link.Length, 0, seconds, 0);
            }
        }
        foreach (var limit in _limits)
        {
            Pull(limit.A, limit.B, limit.Most, 0, seconds, 1);
            Pull(limit.A, limit.B, limit.Least, 0, seconds, -1);
        }
        for (var side = 0; side < 2; side++)
        {
            Knee(At.Hips[side], At.Knees[side], At.Ankles[side]);
        }
    }

    /// <summary>Two points pulled towards <paramref name="length"/> apart, as stiff as
    /// <paramref name="give"/> lets them, in metres a newton: both ways, or only when further apart
    /// (<paramref name="way"/> 1), or only when nearer (−1).</summary>
    private static void Pull(Mass a, Mass b, double length, double give, double seconds, int way)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        var dz = a.Z - b.Z;
        var apart = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (apart < 1e-9)
        {
            return;
        }
        var off = apart - length;
        if ((way > 0 && off <= 0) || (way < 0 && off >= 0))
        {
            return;
        }
        var share = -off / (a.W + b.W + give / (seconds * seconds)) / apart;
        a.X += a.W * share * dx;
        a.Y += a.W * share * dy;
        a.Z += a.W * share * dz;
        b.X -= b.W * share * dx;
        b.Y -= b.W * share * dy;
        b.Z -= b.W * share * dz;
    }

    /// <summary>A knee kept in front of the plane through its hip and ankle that the hips' line lies
    /// in: a knee bends only forward, the way the pelvis faces, however the hip swings the leg, give or
    /// take <see cref="Hyperextended"/>. Its hinge's way, <c>(knee − hip) × (ankle − knee)</c>, then
    /// never points to the body's right.</summary>
    private void Knee(int hip, int knee, int ankle)
    {
        var h = _masses[hip];
        var k = _masses[knee];
        var f = _masses[ankle];
        var left = _masses[At.Hips.Left];
        var right = _masses[At.Hips.Right];
        var across = new V3(right.X - left.X, right.Y - left.Y, right.Z - left.Z).Normalized();
        var leg = new V3(f.X - h.X, f.Y - h.Y, f.Z - h.Z);
        var thigh = new V3(k.X - h.X, k.Y - h.Y, k.Z - h.Z);
        // How far behind that plane the knee is: the triple product (knee − hip) · (leg × across).
        var back = leg.Cross(across);
        var length = back.Length;
        if (length < 1e-4)
        {
            return;
        }
        var behind = thigh.Dot(back) / length - Hyperextended;
        if (behind <= 0)
        {
            return;
        }
        // Each point's way out of it: the knee's along the plane's normal; the ankle's turning the
        // plane; the hip's against both.
        var toKnee = Div(back, length);
        var toAnkle = Div(across.Cross(thigh), length);
        var toHip = -(toKnee + toAnkle);
        var weights = k.W * toKnee.LengthSquared + f.W * toAnkle.LengthSquared + h.W * toHip.LengthSquared;
        if (weights < 1e-12)
        {
            return;
        }
        var share = -behind / weights;
        Move(k, toKnee, share);
        Move(f, toAnkle, share);
        Move(h, toHip, share);
    }

    private static void Move(Mass mass, V3 way, double share)
    {
        mass.X += mass.W * share * way.X;
        mass.Y += mass.W * share * way.Y;
        mass.Z += mass.W * share * way.Z;
    }

    /// <summary>A point of the body held within <paramref name="reach"/> of <paramref name="at"/>, a
    /// cowstail's device, giving <paramref name="give"/> metres a newton: whether it held it.</summary>
    private bool Tie(Mass mass, V3 at, double reach, double give, double seconds)
    {
        var dx = mass.X - at.X;
        var dy = mass.Y - at.Y;
        var dz = mass.Z - at.Z;
        var apart = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        var off = apart - reach;
        if (off <= 0 || apart < 1e-9)
        {
            return false;
        }
        _touched = true;
        var share = -off / (mass.W + give / (seconds * seconds)) / apart;
        mass.X += mass.W * share * dx;
        mass.Y += mass.W * share * dy;
        mass.Z += mass.W * share * dz;
        return true;
    }

    /// <summary>The hands, as far as the frame's grip has them, holding on to the cowstails' devices:
    /// the left to the first, the right to the last.</summary>
    private void HoldOn(FallFrame frame, double seconds)
    {
        var grip = Math.Min(Math.Max(frame.Grip, 0), 1);
        var anchors = frame.Anchors;
        if (grip <= 0 || anchors.Count == 0)
        {
            return;
        }
        // The hands close in on the devices fast at first, as a hand goes for what it grabs.
        var reach = GripFree + (GripHeld - GripFree) * Math.Sqrt(grip);
        Tie(_masses[At.Wrists.Left], anchors[0].At, reach, GripGive, seconds);
        Tie(_masses[At.Wrists.Right], anchors[^1].At, reach, GripGive, seconds);
    }

    /// <summary>The limbs pushed out of the trunk, and the trunk back from them.</summary>
    private void ClearOfTrunk()
    {
        foreach (var limb in _outOfTrunk)
        {
            foreach (var piece in _trunk)
            {
                Apart(limb, piece);
            }
        }
    }

    /// <summary>A point of a limb kept a body's thickness out of a piece of the trunk.</summary>
    private static void Apart(Mass limb, Capsule piece)
    {
        var (a, b, radius) = (piece.A, piece.B, piece.Radius);
        var ex = b.X - a.X;
        var ey = b.Y - a.Y;
        var ez = b.Z - a.Z;
        var length = ex * ex + ey * ey + ez * ez;
        var t = length < 1e-12
            ? 0
            : Math.Min(Math.Max(((limb.X - a.X) * ex + (limb.Y - a.Y) * ey + (limb.Z - a.Z) * ez) / length, 0), 1);
        var dx = limb.X - (a.X + ex * t);
        var dy = limb.Y - (a.Y + ey * t);
        var dz = limb.Z - (a.Z + ez * t);
        var apart = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        var off = radius + limb.Radius - apart;
        if (off <= 0 || apart < 1e-9)
        {
            return;
        }
        var weights = limb.W + a.W * (1 - t) * (1 - t) + b.W * t * t;
        var share = off / weights / apart;
        limb.X += limb.W * share * dx;
        limb.Y += limb.W * share * dy;
        limb.Z += limb.W * share * dz;
        a.X -= a.W * (1 - t) * share * dx;
        a.Y -= a.W * (1 - t) * share * dy;
        a.Z -= a.W * (1 - t) * share * dz;
        b.X -= b.W * t * share * dx;
        b.Y -= b.W * t * share * dy;
        b.Z -= b.W * t * share * dz;
    }

    /// <summary>Each point of the body out of the ground, and each limb's middle; gripped by the ground
    /// as hard as it was pushed into it.</summary>
    private void OnGround(IFallGround ground, double seconds)
    {
        foreach (var mass in _masses)
        {
            TouchGround(ground, seconds, mass.Radius, mass, null, 1);
        }
        foreach (var capsule in _capsules)
        {
            if (capsule.A != capsule.B)
            {
                TouchGround(ground, seconds, capsule.Radius, capsule.A, capsule.B, 0.5);
            }
        }
    }

    /// <summary>A point of the body, <paramref name="share"/> of the way from each of its masses (one,
    /// or a limb's two ends at its middle), pushed out of the ground to <paramref name="radius"/> from
    /// it, and held by its grip.</summary>
    private void TouchGround(IFallGround ground, double seconds, double radius, Mass first, Mass? second, double share)
    {
        // Summed from nought as today's sums them.
        double ax = 0 + first.X * share, ay = 0 + first.Y * share, az = 0 + first.Z * share;
        double wx = 0 + first.Px * share, wy = 0 + first.Py * share, wz = 0 + first.Pz * share;
        if (second is not null)
        {
            ax += second.X * share;
            ay += second.Y * share;
            az += second.Z * share;
            wx += second.Px * share;
            wy += second.Py * share;
            wz += second.Pz * share;
        }
        var at = new V3(ax, ay, az);
        var depth = ground.Depth(at, out var outward);
        if (depth >= radius)
        {
            return;
        }
        var into = radius - depth;
        // How fast it came into the ground, before it was pushed out.
        var coming = -((ax - wx) * outward.X + (ay - wy) * outward.Y + (az - wz) * outward.Z);
        _hardest = Math.Max(_hardest, coming / seconds);
        _touched = true;
        _grounded = true;
        // Where it slid along the ground in the sub-step, out of it: held back as far as its grip.
        var moved = new V3(ax + outward.X * into - wx, ay + outward.Y * into - wy, az + outward.Z * into - wz);
        moved += outward * -moved.Dot(outward);
        var slid = moved.Length;
        var grip = ground.Grip(at, outward);
        var back = slid < 1e-12 ? 0 : slid <= grip * StillGrip * into ? 1 : Math.Min(grip * into / slid, 1);
        Shift(first, outward, into, moved, back);
        if (second is not null)
        {
            Shift(second, outward, into, moved, back);
        }
    }

    private static void Shift(Mass mass, V3 outward, double into, V3 moved, double back)
    {
        mass.X += outward.X * into - moved.X * back;
        mass.Y += outward.Y * into - moved.Y * back;
        mass.Z += outward.Z * into - moved.Z * back;
    }

    /// <summary>The bars near the body this frame: those its pieces could reach, moving as it moves.</summary>
    private void NearBars(IReadOnlyList<KitBar> bars, double seconds)
    {
        _near.Clear();
        if (bars.Count == 0)
        {
            return;
        }
        var middle = Middle();
        var reach = 1.3 + Speed * seconds + 0.2;
        foreach (var bar in bars)
        {
            if (ToSegment(middle, bar.From, bar.To) < reach + bar.Radius)
            {
                _near.Add(bar);
            }
        }
    }

    /// <summary>Each piece of the body kept clear of each bar near it, as hard as it was pressed into
    /// it the bar's aluminium gripping it.</summary>
    private void OnBars(double seconds)
    {
        if (_near.Count == 0)
        {
            return;
        }
        foreach (var capsule in _capsules)
        {
            var (a, b, radius) = (capsule.A, capsule.B, capsule.Radius);
            foreach (var bar in _near)
            {
                var pa = new V3(a.X, a.Y, a.Z);
                var pb = new V3(b.X, b.Y, b.Z);
                var (s, t) = Nearest(pa, pb, bar.From, bar.To);
                var onBody = pa.Lerp(pb, s);
                var onBar = bar.From.Lerp(bar.To, t);
                var outward = onBody - onBar;
                var apart = outward.Length;
                var into = radius + bar.Radius - apart;
                if (into <= 0)
                {
                    continue;
                }
                outward = apart < 1e-9 ? new V3(0, 1, 0) : Div(outward, apart);
                var ends = a == b;
                var ua = ends ? 1 : 1 - s;
                var ub = ends ? 0 : s;
                var weights = a.W * ua * ua + b.W * ub * ub;
                if (weights < 1e-12)
                {
                    continue;
                }
                // Its move in the sub-step along the bar's surface, held back as far as the grip.
                var was = new V3(a.Px * ua + b.Px * ub, a.Py * ua + b.Py * ub, a.Pz * ua + b.Pz * ub);
                var coming = -(onBody - was).Dot(outward);
                _hardest = Math.Max(_hardest, coming / seconds);
                _touched = true;
                _grounded = true;
                var moved = onBody - was + outward * into;
                moved += outward * -moved.Dot(outward);
                var slid = moved.Length;
                var back = slid < 1e-12 ? 0 : slid <= BarGrip * StillGrip * into ? 1 : Math.Min(BarGrip * into / slid, 1);
                var push = 1 / weights;
                // As today's: a single point's piece (the pack's, the head's), a == b, is passed over
                // both times, and goes through a bar.
                if (ends)
                {
                    continue;
                }
                if (ua != 0)
                {
                    Pushed(a, a.W * ua * push, outward, into, moved, back);
                }
                if (ub != 0)
                {
                    Pushed(b, b.W * ub * push, outward, into, moved, back);
                }
            }
        }
    }

    private static void Pushed(Mass mass, double k, V3 outward, double into, V3 moved, double back)
    {
        mass.X += k * (outward.X * into - moved.X * back);
        mass.Y += k * (outward.Y * into - moved.Y * back);
        mass.Z += k * (outward.Z * into - moved.Z * back);
    }

    /// <summary>The body's middle kept within the leash's reach of where the physics has the climber:
    /// moved there, its speed kept, over a moment.</summary>
    private void Leash(FallLeash? leash, double seconds)
    {
        if (leash is not { } held)
        {
            return;
        }
        var off = Middle() - held.At;
        var away = off.Length;
        if (away <= held.Reach)
        {
            return;
        }
        var share = (away - held.Reach) * (1 - JsTrig.Exp(-seconds / LeashSeconds)) / away;
        foreach (var mass in _masses)
        {
            mass.X -= off.X * share;
            mass.Y -= off.Y * share;
            mass.Z -= off.Z * share;
            mass.Px -= off.X * share;
            mass.Py -= off.Y * share;
            mass.Pz -= off.Z * share;
        }
    }

    /// <summary>The muscles' swings damped: each pair's speed towards each other slowed by
    /// <paramref name="share"/>.</summary>
    private void Damp(double share)
    {
        foreach (var muscle in _muscles)
        {
            var (a, b) = (muscle.A, muscle.B);
            var dx = a.X - b.X;
            var dy = a.Y - b.Y;
            var dz = a.Z - b.Z;
            var apart = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (apart < 1e-9)
            {
                continue;
            }
            var closing = ((a.Vx - b.Vx) * dx + (a.Vy - b.Vy) * dy + (a.Vz - b.Vz) * dz) / apart;
            var k = -share * closing / (a.W + b.W) / apart;
            a.Vx += a.W * k * dx;
            a.Vy += a.W * k * dy;
            a.Vz += a.W * k * dz;
            b.Vx -= b.W * k * dx;
            b.Vy -= b.W * k * dy;
            b.Vz -= b.W * k * dz;
        }
    }

    /// <summary>After a frame: a body that has gone slower than the rest speed for long enough,
    /// touching something, comes to rest, and what held it is kept, to see if it moves.</summary>
    private void Rest(double seconds, FallFrame frame)
    {
        _slow = Speed < RestSpeed && _touched ? _slow + seconds : 0;
        if (_slow < RestAfter)
        {
            return;
        }
        _resting = true;
        foreach (var mass in _masses)
        {
            (mass.Vx, mass.Vy, mass.Vz) = (0, 0, 0);
        }
        _restedLeashed = frame.Leash is not null;
        if (frame.Leash is { } leash)
        {
            _restedAt = leash.At;
        }
        _restedAnchors.Clear();
        foreach (var anchor in frame.Anchors)
        {
            _restedAnchors.Add(anchor.At);
        }
        _restedEffort = frame.Effort;
    }

    /// <summary>Whether something has moved a body at rest: its leash, its anchors, or what it does.</summary>
    private bool Stirred(FallFrame frame)
    {
        if (frame.Effort != _restedEffort || (frame.Leash is not null) != _restedLeashed)
        {
            return true;
        }
        // Only a leash that would pull it: moved, and come to pull.
        if (frame.Leash is { } leash && leash.At.DistanceTo(_restedAt) > Stir && Middle().DistanceTo(leash.At) > leash.Reach)
        {
            return true;
        }
        if (frame.Anchors.Count != _restedAnchors.Count)
        {
            return true;
        }
        for (var index = 0; index < frame.Anchors.Count; index++)
        {
            if (frame.Anchors[index].At.DistanceTo(_restedAnchors[index]) > Stir)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The turn and the joint of a rigid group's bone in the world, from its points now and
    /// as the skeleton has them in the bone's frame (<paramref name="canon"/>), the group's frame at
    /// rest undone by <paramref name="undone"/>.</summary>
    private Affine FrameOf(Group group, V3[] canon, Affine undone)
    {
        var into = Frame(group, Point) * undone;
        // Its joint: the points' middle now, less their middle at rest turned as they are now.
        var now = V3.Zero;
        var before = V3.Zero;
        foreach (var index in group.Members)
        {
            now += Point(index);
            before += canon[index];
        }
        now = Div(now, group.Members.Length);
        before = into.Point(Div(before, group.Members.Length));
        return into with { Origin = now - before };
    }

    /// <summary>A rigid group's frame, from where <paramref name="at"/> has its points: <c>x</c> its
    /// right, <c>y</c> its up made square to that, no move.</summary>
    private static Affine Frame(Group group, Func<int, V3> at)
    {
        V3 Middle(int[] members)
        {
            var sum = V3.Zero;
            foreach (var index in members)
            {
                sum += at(index);
            }
            return Div(sum, members.Length);
        }
        var x = (at(group.Right) - at(group.Left)).Normalized();
        var up = Middle(group.High) - Middle(group.Low);
        var y = (up + x * -up.Dot(x)).Normalized();
        var z = x.Cross(y);
        return Affine.Basis(x, y, z);
    }

    /// <summary>The body's shape, worked out once from the skeleton: each link's length, each joint's
    /// range, each pose's muscle lengths, and the pelvis's and the chest's points in their bones'
    /// frames.</summary>
    internal sealed record Shape(
        (int A, int B, double Length)[] Links,
        (int A, int B, double Least, double Most)[] Limits,
        double[][] Poses,
        V3[] Pelvis,
        V3[] Chest,
        Affine PelvisUndone,
        Affine ChestUndone,
        V3 Nod);

    /// <summary>The body's shape as it's worked out (for the twin check).</summary>
    internal static Shape Measured => Shaped.Value;

    /// <summary>The body's shape from the skeleton: the rest pose's points, each link's length, each
    /// joint's range sampled over its angles, and each pose's muscle lengths.</summary>
    private static Shape Measure()
    {
        var rig = ClimberRig.Rest();
        V3[] PointsOf(ClimberRig posed) => Array.ConvertAll(Points, point => posed.From(point.Bone, point.At.X, point.At.Y, point.At.Z));
        var rest = PointsOf(rig);
        static double Between(V3[] from, int a, int b) => from[a].DistanceTo(from[b]);
        var links = new List<(int, int, double)>();
        foreach (var group in new[] { PelvisGroup, ChestGroup })
        {
            for (var index = 0; index < group.Members.Length; index++)
            {
                for (var other = index + 1; other < group.Members.Length; other++)
                {
                    links.Add((group.Members[index], group.Members[other], Between(rest, group.Members[index], group.Members[other])));
                }
            }
        }
        foreach (var (a, b) in Limbs)
        {
            links.Add((a, b, Between(rest, a, b)));
        }
        var limits = new List<(int, int, double, double)>();
        void Ranged((int A, int B)[] pairs, List<V3[]> samples)
        {
            foreach (var (a, b) in pairs)
            {
                var least = double.PositiveInfinity;
                var most = 0.0;
                foreach (var sample in samples)
                {
                    var length = Between(sample, a, b);
                    least = Math.Min(least, length);
                    most = Math.Max(most, length);
                }
                limits.Add((a, b, least - 0.005, most + 0.005));
            }
        }
        // The spine, bent and turned as far as the skeleton bends it each way.
        var spines = new List<V3[]>();
        for (var i = 0; i <= 6; i++)
        {
            for (var j = 0; j <= 4; j++)
            {
                var lean = LeanRange.Least + (LeanRange.Most - LeanRange.Least) * i / 6;
                var twist = TwistRange.Least + (TwistRange.Most - TwistRange.Least) * j / 4;
                var posed = new ClimberRig();
                posed.Pose(ClimberRig.RestStance with { Lean = lean, Twist = twist });
                spines.Add(PointsOf(posed));
            }
        }
        Ranged(SpineRange, spines);
        // The head on its neck, nodded and tipped as far as a neck goes, against the chest.
        var neck = rest[At.Neck];
        var head = rest[At.Head];
        var heads = new List<V3[]>();
        for (var i = 0; i <= 6; i++)
        {
            for (var j = 0; j <= 4; j++)
            {
                var turn = FromEulerXzy(NodRange.Least + (NodRange.Most - NodRange.Least) * i / 6, 0, TipRange.Least + (TipRange.Most - TipRange.Least) * j / 4);
                var sample = (V3[])rest.Clone();
                sample[At.Head] = (head - neck).Rotated(turn) + neck;
                heads.Add(sample);
            }
        }
        Ranged(Nodding, heads);
        // Each thigh swung forward and back, out and in, from its hip.
        var thighs = new List<V3[]>();
        for (var i = 0; i <= 10; i++)
        {
            for (var j = 0; j <= 6; j++)
            {
                var flex = FlexRange.Least + (FlexRange.Most - FlexRange.Least) * i / 10;
                var spread = SpreadRange.Least + (SpreadRange.Most - SpreadRange.Least) * j / 6;
                var sample = (V3[])rest.Clone();
                for (var side = 0; side < 2; side++)
                {
                    var outward = side == 0 ? -1 : 1;
                    var way = (new V3(0, -JsTrig.Cos(flex), -JsTrig.Sin(flex)) * JsTrig.Cos(spread) + new V3(outward * JsTrig.Sin(spread), 0, 0)).Normalized();
                    sample[At.Knees[side]] = rest[At.Hips[side]] + way * ClimberRig.Thigh;
                }
                thighs.Add(sample);
            }
        }
        Ranged(Thighs, thighs);
        for (var side = 0; side < 2; side++)
        {
            limits.Add((At.Hips[side], At.Ankles[side], KneeLeast, KneeMost));
            limits.Add((At.Shoulders[side], At.Wrists[side], ElbowLeast, ElbowMost));
        }
        double[] LengthsIn(FallEffort effort)
        {
            var posed = new ClimberRig();
            posed.Pose(PoseOf(effort));
            var at = PointsOf(posed);
            return Array.ConvertAll(Muscles, muscle => Between(at, muscle.A, muscle.B));
        }
        // Each point in the pelvis's frame and in the chest's: those bones are not turned at rest.
        var places = rig.Places;
        var pelvisAt = places[ClimberRig.Pelvis];
        var chestAt = places[ClimberRig.Chest];
        var pelvis = Array.ConvertAll(rest, at => at - pelvisAt);
        var chest = Array.ConvertAll(rest, at => at - chestAt);
        return new Shape(
            [.. links],
            [.. limits],
            [LengthsIn(FallEffort.Flail), LengthsIn(FallEffort.Hang), LengthsIn(FallEffort.Limp)],
            pelvis,
            chest,
            Frame(PelvisGroup, index => pelvis[index]).Transposed(),
            Frame(ChestGroup, index => chest[index]).Transposed(),
            head - neck);
    }

    /// <summary>How far a point is from a segment.</summary>
    private static double ToSegment(V3 point, V3 from, V3 to)
    {
        var along = to - from;
        var length = along.LengthSquared;
        var t = length < 1e-12
            ? 0
            : Math.Min(Math.Max(((point.X - from.X) * along.X + (point.Y - from.Y) * along.Y + (point.Z - from.Z) * along.Z) / length, 0), 1);
        return (along * t + from).DistanceTo(point);
    }

    /// <summary>The nearest points of two segments, <paramref name="p1"/> to <paramref name="q1"/> and
    /// <paramref name="p2"/> to <paramref name="q2"/>: how far along each, 0 to 1 (Ericson, Real-Time
    /// Collision Detection, 5.1.9).</summary>
    private static (double S, double T) Nearest(V3 p1, V3 q1, V3 p2, V3 q2)
    {
        var d1x = q1.X - p1.X;
        var d1y = q1.Y - p1.Y;
        var d1z = q1.Z - p1.Z;
        var d2x = q2.X - p2.X;
        var d2y = q2.Y - p2.Y;
        var d2z = q2.Z - p2.Z;
        var rx = p1.X - p2.X;
        var ry = p1.Y - p2.Y;
        var rz = p1.Z - p2.Z;
        var a = d1x * d1x + d1y * d1y + d1z * d1z;
        var e = d2x * d2x + d2y * d2y + d2z * d2z;
        var f = d2x * rx + d2y * ry + d2z * rz;
        static double Clamp(double value) => Math.Min(Math.Max(value, 0), 1);
        if (a <= 1e-12 && e <= 1e-12)
        {
            return (0, 0);
        }
        if (a <= 1e-12)
        {
            return (0, Clamp(f / e));
        }
        var c = d1x * rx + d1y * ry + d1z * rz;
        if (e <= 1e-12)
        {
            return (Clamp(-c / a), 0);
        }
        var b = d1x * d2x + d1y * d2y + d1z * d2z;
        var denominator = a * e - b * b;
        var s = denominator > 1e-12 ? Clamp((b * f - c * e) / denominator) : 0;
        var t = (b * s + f) / e;
        if (t < 0)
        {
            t = 0;
            s = Clamp(-c / a);
        }
        else if (t > 1)
        {
            t = 1;
            s = Clamp((b - c) / a);
        }
        return (s, t);
    }

    /// <summary>A way divided as three.js divides one: times one over the divisor.</summary>
    private static V3 Div(V3 v, double by) => v * (1 / by);

    /// <summary>The Euler angles, y first, of a turn, as three.js reads them off its matrix.</summary>
    internal static (double X, double Y, double Z) EulerYxz(Quat turn)
    {
        var m = Affine.Rotation(turn);
        var (m11, m12, m13) = (m.Ax.X, m.Ay.X, m.Az.X);
        var (m21, m22, m23) = (m.Ax.Y, m.Ay.Y, m.Az.Y);
        var (m31, m33) = (m.Ax.Z, m.Az.Z);
        var x = Math.Asin(-Math.Clamp(m23, -1, 1));
        return Math.Abs(m23) < 0.9999999
            ? (x, Math.Atan2(m13, m33), Math.Atan2(m21, m22))
            : (x, Math.Atan2(-m31, m11), 0);
    }

    /// <summary>The turn of an Euler's angles about x, then z, then y, as three.js makes it.</summary>
    private static Quat FromEulerXzy(double x, double y, double z)
    {
        var (c1, c2, c3) = (JsTrig.Cos(x / 2), JsTrig.Cos(y / 2), JsTrig.Cos(z / 2));
        var (s1, s2, s3) = (JsTrig.Sin(x / 2), JsTrig.Sin(y / 2), JsTrig.Sin(z / 2));
        return new Quat(
            s1 * c2 * c3 - c1 * s2 * s3,
            c1 * s2 * c3 - s1 * c2 * s3,
            c1 * c2 * s3 + s1 * s2 * c3,
            c1 * c2 * c3 + s1 * s2 * s3);
    }

    /// <summary>A point of the body as it moves: where it is, where it was as the sub-step began, its
    /// speed, one over its weight, and its surface's distance from it.</summary>
    private sealed class Mass(double w, double radius)
    {
        public double X;
        public double Y;
        public double Z;
        public double Px;
        public double Py;
        public double Pz;
        public double Vx;
        public double Vy;
        public double Vz;
        public readonly double W = w;
        public readonly double Radius = radius;
    }

    /// <summary>Two points of the body kept so far apart, or within a range; or pulled towards a length
    /// by a muscle, the <c>Index</c>th of a pose's.</summary>
    private sealed record Link(Mass A, Mass B, double Length);

    private sealed record Limit(Mass A, Mass B, double Least, double Most);

    private sealed record Pulled(Mass A, Mass B, int Index);

    /// <summary>A piece of the body as a capsule round the line from one of its points to another.</summary>
    private sealed record Capsule(Mass A, Mass B, double Radius);
}
