using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Physics;

namespace Everest.Core.Ropework;

/// <summary>What a fallen frame needs of the world: the climb's view of the climber and their id,
/// how long the frame was, where the physics has their feet in the world, how the route had them
/// moving before they came off, what their cowstails' devices hold (<see cref="ClimberRopes.Anchors"/>),
/// the ladders' bars near a point, and the ground.</summary>
public sealed record FallScene(
    ClimberView View,
    string Id,
    double Seconds,
    V3 Spot,
    IReadOnlyList<FallAnchor?> Anchors,
    Func<V3, double, IReadOnlyList<KitBar>> Bars,
    IFallGround Ground);

/// <summary>How a fallen climber is posed this frame: the skeleton as the falling body has it, and how
/// far the hands have gone to the rope it hangs on, 0 to 1.</summary>
public sealed record FallDrawn(FallPose Pose, double Grab);

/// <summary>
/// One climber's own falls as the picture draws them (#375, today's <c>Climbers.drawFall</c> and its
/// fellows, #455): off their feet, or lying where they came to rest, dead or hurt, their body falls as
/// <see cref="FallingBody"/> has it, from how they stood as they came off, kicked as a body is that
/// comes off what it stood on (off a ladder across a crevasse to its side, the rope's if they're
/// clipped to one; off a ladder up a wall or a face backwards off the ice; on the ground its feet gone
/// from under it; crumpled where it stood), caught by their cowstails at the harness, against the
/// ladders' rails and rungs and on the ground, never further than its leash from where the physics has
/// them. How hard it tries goes from thrown out falling to sat in the harness hanging, still lying hurt,
/// and not at all dead; hanging on the rope, alive, the hands go to the devices once the climber can
/// reach for them. On their feet again, they get up from how the body lay over a moment.
/// </summary>
public sealed class ClimberFall
{
    /// <summary>A falling body's middle kept within <see cref="Leash"/> metres of <see cref="Over"/>
    /// metres over where the physics has the climber's feet; how hard it tries, thrown out falling, sat
    /// in the harness hanging, lying hurt, and how fast that changes, a second; how long it lies on
    /// something before it lets go, in seconds; how fast a body comes off what it stood on at the most,
    /// in m/s; how long a climber hanging on their rope takes to reach for it, in seconds, and how long
    /// the hands take to get there; and how long getting up takes, in seconds.</summary>
    public const double Leash = 1.2;
    public const double Over = 0.45;
    public const double Flail = 0.3;
    public const double Hang = 0.6;
    public const double Hurt = 0.04;
    public const double Trying = 2;
    public const double Lies = 0.35;
    public const double Fastest = 8;
    public const double Reacts = 0.25;
    public const double Grabbing = 0.4;
    public const double Rising = 0.8;

    /// <summary>How a body comes off what it stood on, its feet and its head kicked, in m/s: off a
    /// ladder over a crevasse, to its side; off a ladder up a wall or a face, backwards off it; its feet
    /// gone from under it on the ground; crumpled where it stood.</summary>
    private const double AcrossFeet = 1.7;
    private const double AcrossHead = 0.9;
    private const double WallFeet = -0.5;
    private const double WallHead = -1.4;
    private const double GroundFeet = 2.2;
    private const double GroundHead = -0.7;
    private const double Crumple = 0.5;

    /// <summary>How far, in metres, a figure crossing a ladder may be drawn from where the physics has
    /// its feet and still fall from where it's drawn.</summary>
    private const double Astray = 0.25;

    private double _strength;
    private double _off;
    private double _lain;
    private double _grab;
    private Rise? _rising;
    private V3 _stood = new(double.NaN, 0, 0);
    private GaitMode? _mode;

    public FallingBody Body { get; } = new();

    public FallTies Ties { get; } = new();

    /// <summary>Whether the body is down: falling, lying where it came to rest, or getting up from it.</summary>
    public bool Down => Body.Falling || _rising is not null;

    /// <summary>Whether a climber's own body falls in the picture (#375): off their feet, or lying where
    /// they came to rest, dead or hurt; not a casualty on a rescue line or on someone's back.</summary>
    public static bool Fallen(ClimberView view) =>
        !view.Hauled && view.OnLine is null && view.CarriedBy is null && (view.Falling || view.Dead || view.Down);

    /// <summary>How a climber on their feet is moving, as the physics has them: up the ice, up or down
    /// a ladder steeper than it's long (<paramref name="ladder"/>, its ends, the one they're on), or
    /// across one, or on the ground; down, dead or hurt, and hanging, falling or hauled. What a fall's
    /// kick goes by, today's game's own choice: the route the figure's drawn on can lag the physics,
    /// as across a crevasse's ladder.</summary>
    public static GaitMode ModeOf(ClimberView view, IReadOnlyList<Point>? ladder)
    {
        if (view.Dead || view.Down)
        {
            return GaitMode.Down;
        }
        if (view.Falling || view.Hanging || view.Hauled)
        {
            return GaitMode.Hanging;
        }
        if (view.OnIce && !view.Lowering)
        {
            return GaitMode.Ice;
        }
        if (view.Lowering)
        {
            return GaitMode.Upright;
        }
        if (view.Ladder is not null && ladder is { Count: > 1 })
        {
            var (from, to) = (ladder[0], ladder[1]);
            return Math.Abs(to.Y - from.Y) > Math.Abs(to.X - from.X) ? GaitMode.Upright : GaitMode.Across;
        }
        return GaitMode.Ground;
    }

    /// <summary>A frame on their feet: where the physics has them, <paramref name="spot"/> in the
    /// world, and how the physics has them moving (<see cref="ModeOf"/>). A fall that's over, they
    /// start getting up.</summary>
    public void Stood(V3 spot, GaitMode mode)
    {
        if (Body.Falling)
        {
            var pose = Body.Place();
            _rising = new Rise(pose.Root, pose.Stance);
            Body.Stop();
            _grab = 0;
        }
        _mode = mode;
        _stood = spot;
    }

    /// <summary>Getting up from a fall, <paramref name="seconds"/> on: the figure's root, as the route
    /// has it, brought from where the body lay, as far as they've come.</summary>
    public Affine BringUp(Affine root, double seconds)
    {
        if (_rising is not { } rising)
        {
            return root;
        }
        rising.Seconds += seconds;
        var share = Eased(rising.Seconds / Rising);
        var at = rising.Root.Origin.Lerp(root.Origin, share);
        var turn = Quat.FromRotation(rising.Root).Slerp(Quat.FromRotation(root), share);
        return Affine.Compose(at, turn, V3.One);
    }

    /// <summary>A climber's stance as they get up from a fall: from the body's as it lay to
    /// <paramref name="stance"/>, as far as they've come; once up, <paramref name="stance"/>.</summary>
    public Stance Risen(Stance stance)
    {
        if (_rising is not { } rising)
        {
            return stance;
        }
        var share = Eased(rising.Seconds / Rising);
        if (share >= 1)
        {
            _rising = null;
            return stance;
        }
        var from = rising.Stance;
        double Mix(double a, double b) => a + (b - a) * share;
        V3 Point(V3 a, V3 b) => new(Mix(a.X, b.X), Mix(a.Y, b.Y), Mix(a.Z, b.Z));
        Hold Hand(int side)
        {
            var elbow = share < 0.5 ? from.Wrists[side].Elbow : stance.Wrists[side].Elbow;
            return new Hold(Point(from.Wrists[side].At, stance.Wrists[side].At), elbow);
        }
        return stance with
        {
            Hips = Point(from.Hips, stance.Hips),
            Lean = Mix(from.Lean, stance.Lean),
            Twist = Mix(from.Twist, stance.Twist),
            Ankles = new Pair<V3>(Point(from.Ankles.Left, stance.Ankles.Left), Point(from.Ankles.Right, stance.Ankles.Right)),
            Toes = new Pair<double>(Mix(from.Toes.Left, stance.Toes.Left), Mix(from.Toes.Right, stance.Toes.Right)),
            Wrists = new Pair<Hold>(Hand(0), Hand(1)),
            Knees = share < 0.5 ? from.Knees : stance.Knees,
        };
    }

    /// <summary>A fallen frame: the body started if it wasn't falling (from how
    /// <paramref name="figure"/> stood), how hard it tries, a step of its fall, and the skeleton posed
    /// from it.</summary>
    public FallDrawn Fall(FallScene scene, FigurePose figure)
    {
        var view = scene.View;
        var seconds = scene.Seconds;
        if (!Body.Falling)
        {
            Start(scene, figure);
        }
        _rising = null;
        _mode = GaitMode.Hanging;
        // How hard it tries: thrown out falling, sat in the harness hanging, still lying hurt, and not
        // at all dead; once it has lain on something a moment, it lets go.
        _lain = Body.Lying ? _lain + seconds : 0;
        var (effort, wanted) = view.Dead
            ? (FallEffort.Limp, 0.0)
            : view.Hanging
                ? (FallEffort.Hang, Hang)
                : view.Down || _lain > Lies
                    ? (FallEffort.Limp, Hurt)
                    : (FallEffort.Flail, Flail);
        _strength += (wanted - _strength) * Math.Min(seconds * Trying, 1);
        // Hanging on the rope, alive, the hands go to the cowstails' devices as soon as the climber can
        // reach for them, and hold on, the body upright under them.
        _off += seconds;
        var reaching = view.Hanging && !view.Dead && _off > Reacts;
        _grab = Toward(_grab, reaching ? 1 : 0, seconds / Grabbing);
        var middle = Body.Middle();
        scene.Ground.Around(middle);
        Body.Step(new FallFrame(
            seconds,
            scene.Ground,
            scene.Bars(middle, Leash),
            Ties.Follow(scene.Anchors, seconds),
            new FallLeash(scene.Spot + new V3(0, Over, 0), Leash),
            effort,
            _strength,
            _grab));
        _stood = scene.Spot;
        return new FallDrawn(Body.Place(), _grab);
    }

    /// <summary>Where a hand of a falling body goes: where the body has its wrist, or
    /// <paramref name="grab"/> of the way to the rope it holds.</summary>
    public static Hold ReachFor(Hold free, Hold? hold, double grab)
    {
        if (hold is not { } held || grab <= 0)
        {
            return free;
        }
        var share = grab * (held.Share ?? 1);
        var elbow = share > 0.5 ? held.Elbow ?? free.Elbow : free.Elbow;
        return new Hold(free.At + (held.At - free.At) * share, elbow);
    }

    /// <summary>A climber's fall begins: the body as the figure stood, or, never drawn, or drawn
    /// somewhere else, standing where the physics has them; going as fast as the physics had them going
    /// since the last frame, and kicked as a body is that comes off what it stood on.</summary>
    private void Start(FallScene scene, FigurePose figure)
    {
        var there = scene.Spot;
        var off = there - figure.Root.Origin;
        if (double.IsNaN(_stood.X) || off.Length > Leash * 2)
        {
            var forward = figure.Root.Az;
            figure.Place(there.X, there.Y, there.Z, Math.Atan2(forward.X, forward.Z));
            figure.Pose(ClimberRig.RestStance);
            _mode = null;
            off = V3.Zero;
        }
        else if (_mode != GaitMode.Across || off.Length <= Astray)
        {
            off = V3.Zero;
        }
        // Across a crevasse's ladder the route the figure walks lags the physics, and the figure can
        // stand on a lip while the physics has it out on the ladder: it falls from where it stood on
        // the ladder, not from the lip. Anywhere else its stand-off is its own, as up a wall's rungs.
        var points = Array.ConvertAll(FallingBody.Points, point => figure.OnBone(point.Bone, point.At.X, point.At.Y, point.At.Z) + off);
        var speed = V3.Zero;
        if (!double.IsNaN(_stood.X) && scene.Seconds > 0)
        {
            speed = (there - _stood) / Math.Max(scene.Seconds, 1.0 / 60);
            if (speed.Length > Fastest)
            {
                speed = speed.Normalized() * Fastest;
            }
        }
        var (feet, head) = Kick(scene, figure, speed);
        Body.Start(points, new FallStart(speed, feet, head));
        Ties.Loose(Body.Point(FallingBody.At.Belay));
        _off = 0;
        _strength = scene.View.Dead ? 0 : Flail;
        _lain = 0;
        _grab = 0;
    }

    /// <summary>How a body comes off what it stood on, its feet and its head kicked.</summary>
    private (V3 Feet, V3 Head) Kick(FallScene scene, FigurePose figure, V3 speed)
    {
        var turn = Quat.FromRotation(figure.Root);
        var forward = (new V3(0, 0, -1).Rotated(turn) with { Y = 0 }).Normalized();
        var right = (new V3(1, 0, 0).Rotated(turn) with { Y = 0 }).Normalized();
        switch (_mode)
        {
            case GaitMode.Across:
                var way = OffTheLadder(scene, figure, right);
                return (right * (AcrossFeet * way), right * (AcrossHead * way));
            case GaitMode.Upright:
            case GaitMode.Ice:
                return (forward * WallFeet, forward * WallHead);
            case GaitMode.Ground:
                var going = speed with { Y = 0 };
                var along = going.LengthSquared > 0.04 ? going.Normalized() : forward;
                return (along * GroundFeet, along * GroundHead);
            default:
                return (V3.Zero, right * (Crumple * SomeWay(scene.Id, scene.View)));
        }
    }

    /// <summary>Which way off a ladder across a crevasse a climber falls, along <paramref name="right"/>:
    /// towards the rope they're clipped to, which holds them under it; or one way or the other, the same
    /// each time the same fall is seen.</summary>
    private static int OffTheLadder(FallScene scene, FigurePose figure, V3 right)
    {
        foreach (var anchor in scene.Anchors)
        {
            if (anchor is { } rope)
            {
                var off = (rope.At - figure.Root.Origin).Dot(right);
                if (Math.Abs(off) > 0.02)
                {
                    return off > 0 ? 1 : -1;
                }
                break;
            }
        }
        return SomeWay(scene.Id, scene.View);
    }

    /// <summary>One way or the other for a climber's fall, the same each time it's seen: by who they
    /// are and how many times they have fallen.</summary>
    private static int SomeWay(string id, ClimberView view)
    {
        var sum = view.Falls.Count;
        foreach (var letter in id)
        {
            sum += letter;
        }
        return sum % 2 == 0 ? 1 : -1;
    }

    private static double Toward(double from, double to, double most) =>
        from < to ? Math.Min(from + most, to) : Math.Max(from - most, to);

    /// <summary>A share of a move eased in and out, 0 to 1.</summary>
    private static double Eased(double share)
    {
        var t = Math.Min(Math.Max(share, 0), 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Getting up from a fall: how the body lay, its root and its stance, and how far up
    /// they've come, in seconds.</summary>
    private sealed class Rise(Affine root, Stance stance)
    {
        public Affine Root { get; } = root;

        public Stance Stance { get; } = stance;

        public double Seconds { get; set; }
    }
}
