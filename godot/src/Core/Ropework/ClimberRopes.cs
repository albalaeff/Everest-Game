using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Ropes;
using Everest.Physics;

namespace Everest.Core.Ropework;

/// <summary>Where each hand goes for the rope work this frame, in the climber's own frame, or nowhere
/// (it swings as the gait has it); how hard each grips, 0 to 1; and how far the body bends down for
/// the rope, 0 to 1 (<see cref="ClimberRopes.Stooped"/>).</summary>
public readonly record struct RopeHands(Pair<Hold?> Holds, Pair<double> Grips, double Stoop);

/// <summary>What holds a falling climber (#375): a device riding its rope, where the rope runs
/// through it, and how far its cowstail reaches from the belay loop.</summary>
public readonly record struct FallAnchor(V3 At, double Reach);

/// <summary>
/// A climber's rope work in 3D (#329, today's <c>ClimberRopes</c>, #455): their two cowstails, each a
/// rope of its own in the ropes' world (<see cref="RopeWorld"/>) from the harness's belay loop to its
/// device, and the devices: the jumar on the first, the right hand's, and a screwgate carabiner on the
/// second, the left's, as the 2D picture has them; and the figure-8 they lower on.
/// <see cref="RopeWork"/> says what each hand is doing; this says where. A device on its rope rides it
/// where it goes, its weight on it, until its cowstail comes taut: then it holds the rope where the
/// cowstail reaches, the rope lifted off the snow to the climber, and taut to the anchor above a
/// climber who hangs on it or lowers on it. A clip takes a device from where it hangs on the harness
/// out to the rope in the hand; an unclip brings it back. Sliding the jumar, the right hand pushes it
/// up the rope a forearm's length and holds it while the body comes up to it, and pushes again.
/// Lowering, the rope runs through the figure-8 on the belay loop to the right hand, braking it at the
/// hip, the left on the rope above; hanging, both hands are on the rope above; hauling, they pull it
/// in, hand over hand; going down easy ground, the left runs down it. A rope that held them back jerks
/// taut. Pure: the Ropework node draws what this says, and the tests take the same steps.
/// </summary>
public sealed class ClimberRopes
{
    /// <summary>How long each cowstail is, from the belay loop to where it's tied to its device, in
    /// metres: the carabiner's, the left's, then the jumar's.</summary>
    public static readonly double[] Cowstails = [0.43, 0.6];

    /// <summary>A cowstail: dynamic rope, 10 mm, 70 g a metre, its points about this far apart.</summary>
    public const double CowstailRadius = 0.005;
    private const double CowstailKilos = 0.07;
    private const double CowstailSpacing = 0.06;

    /// <summary>The cowstails' colours: the player's, a Sherpa's, another climber's.</summary>
    public const int PlayerColour = 0x1ea89a;
    public const int SherpaColour = 0x4c9a2e;
    public const int OtherColour = 0x8a4fc0;

    /// <summary>Where a hand rests between jobs, in the climber's frame, the right's.</summary>
    private static readonly V3 Rest = new(0.27, 0.9, -0.08);

    /// <summary>Which way an elbow goes at the rope work, in the climber's frame, the right's: out to
    /// its side and a little up and back, as one's does reaching down for a rope, as much as the hand
    /// is out to its job (<see cref="Hold.Elbow"/>). The rig's own way turns with the trunk, and bent
    /// right over for a rope on the snow it can lie along an arm reaching down, which then flips its
    /// elbow from one side to the other between two frames.</summary>
    private static readonly V3 Elbow = new(0.8, 0.2, 0.55);

    /// <summary>How far an arm reaches from its shoulder to where its fist holds.</summary>
    private const double Arm = 0.6;

    /// <summary>How far the fist, where a hand holds what it holds, is from the wrist; and how far up
    /// the forearm from the scanned glove's wrist the figure's goes, so its cuff goes over the sleeve.</summary>
    private const double HandLength = 0.085;
    private const double Tuck = 0.035;

    /// <summary>How far the scanned glove's forearm may go from the figure's, radians, a device in the
    /// hand rolled about its length to bring them together, for the glove to be drawn on it: nearer
    /// than the first to take the glove on, further than the second to take it off.</summary>
    private const double MisfitOn = 0.5;
    private const double MisfitOff = 1;

    /// <summary>How a device in the hand turns about its length to bring the glove's forearm round to
    /// the figure's: so soon, in seconds, no faster than a hand turns it, radians a second, and only
    /// while the figure's forearm goes far enough across the device's length.</summary>
    private const double RollSeconds = 0.05;
    private const double RollMost = 6;
    private const double RollAcross = 0.35;

    /// <summary>How long a device let go of on its rope takes to come from where the hand let it go to
    /// where it rides the rope, in seconds.</summary>
    private const double Letting = 0.2;

    /// <summary>How long a device in the hand takes to come to where the glove has it as the glove goes
    /// on, or back as it comes off, in seconds.</summary>
    private const double Fitting = 0.12;

    /// <summary>How far out a hand still is from its last job, 0 to 1, for its next to start from there.</summary>
    private const double StillOut = 0.05;

    /// <summary>How high the belay loop is over the climber's feet, in metres: where the physics has a
    /// device is along the route beside the feet, and on the rope it's beside the belay loop (#329).</summary>
    public const double Harness = 0.9;

    /// <summary>The jumar's stroke: how far up the rope from beside the belay loop the hand pushes it,
    /// how far below it the body comes before the next push, and how fast it's pushed, a second.</summary>
    private const double Ahead = 0.4;
    private const double Behind = 0.05;
    private const double Push = 1.4;

    /// <summary>How long the right hand takes to lift the jumar from where it rides the rope to its
    /// stroke, once the fist closes on it, in seconds.</summary>
    private const double LiftSeconds = 0.4;

    /// <summary>Where its rope can't come up to the jumar's stroke, taut by an anchor, the right hand
    /// holds the jumar as near the stroke as the rope comes, rather than an empty fist at the stroke as
    /// today's game does (#455), and the body bends for it all the way this much short, in metres.</summary>
    private const double ShortBends = 0.3;

    /// <summary>Past the end of its line, or so taut the rope comes no nearer than this to the stroke, in
    /// metres, or where the rope comes further than this past the arm's reach, the body bent for it, the
    /// right hand lets the jumar go, its cam holding the rope (#455); and takes it again once the rope
    /// comes this near, within reach.</summary>
    private const double LetGo = 0.45;
    private const double ReachGive = 0.15;
    private const double TakeAgain = 0.3;

    /// <summary>How long the right hand takes to come back from the jumar it let go of to swinging free,
    /// and to go out to it again, in seconds.</summary>
    private const double LetSeconds = 0.35;

    /// <summary>How far up its rope a jumar let go of stays ahead of where the physics has it.</summary>
    private const double Cammed = 0.45;

    /// <summary>How far a rope's tug jerks a device towards the climber, in metres.</summary>
    private const double TugMetres = 0.07;

    /// <summary>How fast a device slides along its rope to where the physics has it, in metres a second
    /// at the most, and how soon it gets there, in seconds.</summary>
    private const double Sliding = 3;
    private const double SlidesIn = 0.06;

    /// <summary>How much of a clip or an unclip a device in the hand takes to turn from how it hung on
    /// the harness, or to how it hangs on the rope.</summary>
    private const double Turning = 0.2;

    /// <summary>How much of an unclip's way the hand pulls the device in by its cowstail.</summary>
    private const double Pulling = 0.3;

    /// <summary>How high a hand lifts a device on its way, in metres.</summary>
    private const double Lift = 0.09;

    /// <summary>How much of a clip's or an unclip's way the fingers take to close on the device.</summary>
    private const double Closing = 0.08;

    /// <summary>How far a hand must be out to its job, 0 to 1, for it to hold the rope.</summary>
    private const double Gripped = 0.98;

    /// <summary>Bending down for the rope where it's lower than a hand reaches standing: at the most,
    /// the hips so much lower and further back, in metres, and the trunk leaning so much further
    /// forward, in radians.</summary>
    public const double StoopDrop = 0.6;
    public const double StoopBack = 0.12;
    public const double StoopLean = 1.5;

    /// <summary>Turning towards the rope a hand goes for, on their feet: so much of the way round to
    /// it, and at the most so far, in radians.</summary>
    private const double TurnShare = 0.85;
    private const double TurnMost = 1.3;

    /// <summary>How quick the body bends and turns for the rope, a second, as a spring.</summary>
    private const double BodyQuick = 12;

    /// <summary>How far apart the hands on the rope above are, hanging, along it, and how far along it
    /// the hand going down holds it ahead of the carabiner, in metres.</summary>
    private static readonly double[] Above = [0.48, 0.3];
    private const double Slide = 0.18;

    /// <summary>Where the hands grip a carabiner, on its spine, in its frame.</summary>
    public static readonly V3 CarabinerGrip = new(-0.022, -0.036, 0);

    /// <summary>The jumar's top hole, where it hangs from a gear loop.</summary>
    private static readonly V3 JumarTop = new(0.004, 0.083, 0);

    /// <summary>Where the jumar starts its stroke, slid in the right hand: so far to the right of the
    /// belay loop, in front of it, and up the way the rope goes, in metres; and how far below and above
    /// the device the rope's way is taken.</summary>
    private const double StrokeAside = 0.1;
    private const double StrokeAhead = 0.12;
    private const double StrokeFrom = 0.12;
    private const double Upway = 0.6;

    /// <summary>Whose rope work it is, to the ropes: each climber's own.</summary>
    private static int _owners;

    private readonly int _owner = ++_owners;
    private readonly FixedLines _lines;
    private readonly RopeGloves? _gloves;
    private readonly RopeWork _work = new();
    private readonly SoftRope[] _cowstails;
    private readonly Device[] _devices = [new(), new()];
    private double _stroke = double.NaN;
    private bool _pushing;
    private readonly List<RopeSound> _heard = [];
    private bool _holding;
    private readonly bool _today;
    private bool _let;
    /// <summary>How far back from the jumar it let go of the right hand has come, 0 to 1.</summary>
    private double _backFromJumar;
    private double _lifted;
    private Affine _liftedFrom = Affine.Identity;
    private readonly Sprung _stooping = new(BodyQuick);
    private readonly Sprung _turning = new(BodyQuick);
    private readonly List<V3> _drawn = [];
    private V3 _belay;
    private readonly FallAnchor?[] _held = new FallAnchor?[2];
    private readonly V3[] _hands = new V3[2];
    private readonly V3[] _grasps = new V3[2];
    private readonly V3[] _lastHolds = new V3[2];
    private readonly V3[] _fists = new V3[2];
    private readonly bool[] _fisting = new bool[2];
    private readonly HandJob[] _lastJobs = [HandJob.Free, HandJob.Free];
    private readonly V3[] _jobFrom = new V3[2];
    private readonly bool[] _gloving = new bool[2];
    private readonly bool[] _inGlove = new bool[2];
    private readonly bool[] _fitted = new bool[2];
    private readonly double[] _rolls = new double[2];
    private readonly V3[] _gluedAt = new V3[2];
    private readonly double[] _fits = new double[2];
    private readonly bool[] _wasHeld = new bool[2];
    private readonly V3[] _letFrom = new V3[2];
    private readonly double[] _letting = [double.PositiveInfinity, double.PositiveInfinity];
    private double _seconds;
    private int _bearer = 1;

    /// <summary>A device on a cowstail this frame: the rope it's on, or was last; how far along it, in
    /// the picture's metres; whether its cowstail is taut; whether it's on its rope, tied to the
    /// harness (not in a hand, nor racked), and with the climber's weight on it; where it is in the
    /// world.</summary>
    private sealed class Device
    {
        public string? Rope;
        public double Param;
        public bool Taut;
        public bool OnRope;
        public bool Loaded;
        public Affine Place = Affine.Identity;
    }

    /// <summary>A climber's rope work, its cowstails made in <paramref name="world"/>, its devices on
    /// <paramref name="lines"/>, the cowstails <paramref name="colour"/>; the player's hands in the
    /// scanned glove on their devices with <paramref name="gloves"/>. <paramref name="today"/>: the
    /// right hand at the jumar's stroke wherever its rope comes, as today's game has it, for the check
    /// against it (<see cref="ShortBends"/>, <see cref="LetGo"/>).</summary>
    public ClimberRopes(RopeWorld world, FixedLines lines, int colour, RopeGloves? gloves = null, bool today = false)
    {
        _today = today;
        _lines = lines;
        _gloves = gloves;
        _cowstails = new SoftRope[2];
        Strands = new RopeStrand[2];
        for (var side = 0; side < 2; side++)
        {
            var length = Cowstails[side];
            _cowstails[side] = world.Rope(
                new RopeMake(
                    [new V3(0, 1, 0), new V3(length * 0.6, 0.8, 0)],
                    length,
                    CowstailSpacing,
                    CowstailKilos,
                    CowstailRadius,
                    15,
                    0.9,
                    true,
                    true,
                    true),
                tied: true);
            Strands[side] = new RopeStrand((_cowstails[side].Count - 1) * 3 + 1, CowstailRadius, colour);
        }
    }

    /// <summary>The cowstails as drawn, the carabiner's, then the jumar's, after <see cref="Draw"/>.</summary>
    public RopeStrand[] Strands { get; }

    /// <summary>The cowstails' ropes, the carabiner's, then the jumar's.</summary>
    public IReadOnlyList<SoftRope> Ropes => _cowstails;

    /// <summary>Whether it's shown: not while the climber is in a tent, their rope work put away.</summary>
    public bool Shown { get; private set; } = true;

    /// <summary>Where the carabiner is in the world, and its gate, swung in about its hinge as far as
    /// the thumb has pressed it; where the jumar is; the figure-8, and whether it's on the harness.</summary>
    public Affine CarabinerPlace => _devices[0].Place;

    public Affine GatePlace
    {
        get
        {
            var hinge = RopeHardware.GateHinge;
            var swing = Affine.Rotation(Quat.FromAxisAngle(new V3(0, 0, 1), _work.Gate * RopeHardware.GateOpen));
            return _devices[0].Place * Affine.Translation(hinge.X, hinge.Y, hinge.Z) * swing * Affine.Translation(-hinge.X, -hinge.Y, -hinge.Z);
        }
    }

    public Affine JumarPlace => _devices[1].Place;

    public Affine EightPlace { get; private set; } = Affine.Identity;

    public bool Eight => _work.Eight;

    /// <summary>Whether a hand, 0 the left, 1 the right, is drawn in the scanned glove on its device
    /// this frame: the figure's own is hidden.</summary>
    public bool Gloved(int side) => _gloving[side];

    /// <summary>Where the scanned glove on a hand's device goes, in the world: the device's shaft.</summary>
    public Affine GlovePlace(int side) => _devices[side].Place * RopeGloves.Shaft(side == 0 ? RopeGrip.Carabiner : RopeGrip.Jumar);

    /// <summary>How far the body is turned towards the rope a hand goes for, about the vertical, in
    /// radians, to the left: on top of the way it faces, from the next frame.</summary>
    public double Turn => _turning.Value;

    /// <summary>What the rope work was heard to do in the last frame (#371): the hands' clips and
    /// unclips, and each push of the jumar up its rope.</summary>
    public IReadOnlyList<RopeSound> Sounds => _heard;

    /// <summary>What the hands are doing with the rope: the left's job, then the right's.</summary>
    public (HandJob Left, HandJob Right) Jobs => (_work.Both[0].Job, _work.Both[1].Job);

    /// <summary>Where the devices are: the carabiner's, then the jumar's.</summary>
    public (DeviceAt Carabiner, DeviceAt Jumar) Places => (_work.Carabiner, _work.Jumar);

    /// <summary>Each device's rope and how far along it, the carabiner's then the jumar's.</summary>
    public (string? Rope, double Param) DeviceOn(int side) => (_devices[side].Rope, _devices[side].Param);

    /// <summary>
    /// Before the pose, <paramref name="seconds"/> after the last frame: what the hands do with the
    /// rope, as the physics has the climber (<paramref name="view"/>), going <paramref name="way"/>
    /// along the route, and where each goes for it, from where the ropes were last drawn; and from
    /// where it comes, in their own frame: <paramref name="free"/>, as its rung up a ladder, or else by
    /// the hip; and where the devices are drawn in the physics' plane (<paramref name="devices"/>, the
    /// carabiner's and the jumar's): between its last two steps, as the body is. The body bends down
    /// for a rope only <paramref name="bending"/>, on its feet.
    /// </summary>
    public RopeHands Reach(
        ClimberView view,
        IRopeBody body,
        double seconds,
        int way,
        Pair<V3?> free = default,
        Pair<Point?>? devices = null,
        bool bending = true)
    {
        _seconds = seconds;
        var at = devices ?? new Pair<Point?>(view.SecondAt, view.FirstAt);
        var first = view.First is not null;
        var second = view.Second is not null;
        var able = !view.Dead && !view.Down && !view.OnIce && view.CarriedBy is null && view.Carrying is null;
        _work.Advance(new RopeMoment(
            seconds,
            first,
            second,
            view.Clipping,
            view.JumarHeld,
            view.Lowering,
            view.Hanging || (view.Falling && (first || second)),
            view.Hauling && view.HaulHeld,
            way < 0 && !view.Falling && view.Ladder is null,
            view.HeldBack is not null,
            able));
        _heard.Clear();
        _heard.AddRange(_work.Sounds);
        for (var side = 0; side < 2; side++)
        {
            var rope = side == 1 ? view.First : view.Second;
            var device = _devices[side];
            if (rope is not null && at[side] is { } point)
            {
                // Where the picture's rope lay as far along the physics' chain as the physics has the
                // device, beside the belay loop: put there as it's clipped, and sliding there smoothly after.
                var wanted = _lines.Param(rope, new Point(point.X, point.Y + Harness));
                var slid = Slid(device.Param, wanted, seconds);
                device.Param = device.Rope != rope
                    ? wanted
                    : side == 1 && !_holding
                        ? Cam(rope, device.Param, wanted, slid)
                        : slid;
                device.Rope = rope;
            }
        }
        _bearer = first ? 1 : second ? 0 : _bearer;
        var pushed = _pushing;
        SlideJumar(seconds, body);
        _backFromJumar = Math.Min(Math.Max(_backFromJumar + (_let ? seconds : -seconds) / LetSeconds, 0), 1);
        if (_pushing && !pushed)
        {
            // The cam ratchets up the rope as the hand pushes the jumar.
            _heard.Add(new RopeSound(1, RopeSoundKind.Jumar));
        }
        var holds = new Hold?[2];
        var grips = new double[2];
        // Where each hand goes, and how far the body bends down for it: as far as the rope it goes for
        // needs, as far on its way to it as it is; a hand holding the rope holds it where it is as the
        // body straightens.
        var bend = 0.0;
        var turn = 0.0;
        var turnShare = 0.0;
        var aimed = new bool[2];
        var root = body.Root;
        var inverse = root.Inverse();
        for (var side = 0; side < 2; side++)
        {
            var hand = Worked(side);
            if (hand.Job != _lastJobs[side])
            {
                // A new job starts from where the hand is: out at the last, if it hasn't come back yet.
                _lastJobs[side] = hand.Job;
                _jobFrom[side] = hand.Out > StillOut ? _lastHolds[side] : Hanging(side);
            }
            var fist = hand.Job == HandJob.Clip && hand.Progress >= RopeWork.ClipOn;
            if (fist && !_fisting[side])
            {
                _fists[side] = _lastHolds[side];
            }
            _fisting[side] = fist;
            if (hand.Out <= 0)
            {
                continue;
            }
            if (Target(side, body, hand.Job, hand.Progress) is not { } target)
            {
                continue;
            }
            _lastHolds[side] = inverse.Point(target);
            aimed[side] = true;
            if (bending)
            {
                var (share, ropePoint) = Ropeward(side, body, hand, target);
                if (share > 0)
                {
                    var local = inverse.Point(ropePoint);
                    bend = Math.Max(bend, StoopFor(local, side) * share);
                    // Turned towards a device's rope, so much of the way round as the body faced before.
                    if (hand.Job is not (HandJob.Above or HandJob.Haul or HandJob.Slide) && share > turnShare)
                    {
                        var bearing = Math.Atan2(local.X, -local.Z) - _turning.Value;
                        turn = Math.Min(Math.Max(-TurnShare * bearing, -TurnMost), TurnMost) * share;
                        turnShare = share;
                    }
                }
            }
        }
        var bent = _stooping.Value;
        var stoop = _stooping.Go(bend, seconds);
        _turning.Go(turn, seconds);
        for (var side = 0; side < 2; side++)
        {
            var hand = Worked(side);
            if (hand.Out <= 0)
            {
                continue;
            }
            var last = _lastHolds[side];
            // Back from its job, it hangs from its shoulder as the body straightens.
            last = aimed[side] ? WithinReach(last, side, stoop) : last + ShoulderAt(stoop, side) - ShoulderAt(bent, side);
            _lastHolds[side] = last;
            // The wrist, back from the fist towards the shoulder: never from how a device in the hand
            // was turned last frame, which turns with the arm, or the two would chase each other.
            var shoulder = ShoulderAt(stoop, side);
            var towards = last - shoulder;
            var wrist = last + towards * (-HandLength / Math.Max(towards.Length, 1e-6));
            // On its way out to its job or back, from where it would be with nothing to hold, as the
            // gait has it (Hold.Share), so it comes and goes from there whatever the body does; or up
            // a ladder, from its rung.
            var share = Eased(hand.Out);
            var elbow = new V3(Elbow.X * (side * 2 - 1) * share, Elbow.Y * share, Elbow.Z * share);
            holds[side] = free[side] is { } from ? new Hold(from.Lerp(wrist, share), elbow) : new Hold(wrist, elbow, share);
            grips[side] = hand.Out * Gripping(hand);
        }
        return new RopeHands(new Pair<Hold?>(holds[0], holds[1]), new Pair<double>(grips[0], grips[1]), stoop);
    }

    /// <summary>
    /// A stance bent down for the rope, <paramref name="stoop"/> of the way, 0 to 1: the hips lower and
    /// back, the trunk leaning forward; a hand that holds nothing hanging from its shoulder where it
    /// went, and one on its way to what it holds as much less of the way as it's gone
    /// (<paramref name="held"/>, each hand's share of the way to its hold, 0 to 1).
    /// </summary>
    public static Stance Stooped(Stance stance, double stoop, Pair<double> held)
    {
        if (stoop <= 0)
        {
            return stance;
        }
        Hold Wrist(int side)
        {
            var wrist = stance.Wrists[side];
            var loose = 1 - Math.Min(Math.Max(held[side], 0), 1);
            if (loose <= 0)
            {
                return wrist;
            }
            var shift = (ShoulderAt(stoop, side) - ShoulderAt(0, side)) * loose;
            return wrist with { At = wrist.At + shift };
        }
        return stance with
        {
            Hips = new V3(stance.Hips.X, stance.Hips.Y - StoopDrop * stoop, stance.Hips.Z + StoopBack * stoop),
            Lean = stance.Lean + StoopLean * stoop,
            Wrists = new Pair<Hold>(Wrist(0), Wrist(1)),
        };
    }

    /// <summary>What holds a falling climber (#375), the carabiner's cowstail and the jumar's: each
    /// device riding its rope, where the rope runs through it as the physics has the rope taut, and how
    /// far its cowstail reaches from the belay loop; none for a device in a hand or on the harness.</summary>
    public IReadOnlyList<FallAnchor?> Anchors()
    {
        for (var side = 0; side < 2; side++)
        {
            var device = _devices[side];
            _held[side] = device.Rope is { } rope && device.OnRope
                ? new FallAnchor(_lines.Reference(rope, device.Param), ReachOf(side))
                : null;
        }
        return _held;
    }

    /// <summary>
    /// After the pose, before the ropes' steps: each device where the hands put it, or on its rope,
    /// tied within its cowstail's reach of the belay loop, holding the rope where the cowstail reaches;
    /// and each cowstail's first end at the belay loop.
    /// </summary>
    public void Hold(ClimberView view, IRopeBody body)
    {
        _belay = body.BelayLoop();
        _hands[0] = body.Hand(0);
        _hands[1] = body.Hand(1);
        var root = body.Root;
        for (var side = 0; side < 2; side++)
        {
            _grasps[side] = root.Point(body.Fist(side));
        }
        var loaded = view.Hanging || view.Lowering || (view.Falling && !view.Dead);
        Array.Clear(_gloving);
        Array.Clear(_inGlove);
        for (var side = 0; side < 2; side++)
        {
            var device = _devices[side];
            var at = side == 1 ? _work.Jumar : _work.Carabiner;
            var rope = device.Rope is null ? null : _lines.Rope(device.Rope);
            device.OnRope = false;
            var held = false;
            var riding = false;
            if ((side == 1 && _work.Eight) || at == DeviceAt.Harness || rope is null)
            {
                device.Place = RackedFrame(side, body);
            }
            else if (at == DeviceAt.Rope && Taking(side) > 0)
            {
                Fisted(side, rope, device, Taking(side), body);
                held = true;
            }
            else if (at == DeviceAt.Hand)
            {
                InHand(side, rope, device, body);
                held = true;
            }
            else if (at == DeviceAt.Held && _holding)
            {
                SlidUp(rope, device, body);
            }
            else
            {
                OnRope(side, rope, device, loaded);
                riding = true;
            }
            if (_wasHeld[side] && riding)
            {
                // Let go of on its rope: from where the hand had it, as it was last drawn.
                _letFrom[side] = device.Place.Origin;
                _letting[side] = 0;
            }
            _wasHeld[side] = held;
        }
        for (var side = 0; side < 2; side++)
        {
            // A device out of the hand takes the glove on afresh next time, and is turned in it afresh.
            _fitted[side] &= _gloving[side];
            if (!_inGlove[side])
            {
                _rolls[side] = 0;
                _fits[side] = 0;
            }
        }
        Lowering(view);
        RopeInHands();
        foreach (var cowstail in _cowstails)
        {
            cowstail.End(0, _belay);
        }
    }

    /// <summary>After the fixed lines' steps, before the cowstails': each device on its rope where the
    /// rope went, and each cowstail's other end tied to its device.</summary>
    public void Tie()
    {
        for (var side = 0; side < 2; side++)
        {
            var device = _devices[side];
            if (device.OnRope && device.Rope is not null && _lines.Rope(device.Rope) is { } rope)
            {
                Riding(side, rope, device);
            }
            _cowstails[side].End(1, TieOf(side));
        }
    }

    /// <summary>After the ropes' steps: each cowstail drawn where it hangs (<see cref="Strands"/>).</summary>
    public void Draw()
    {
        if (!Shown)
        {
            return;
        }
        for (var side = 0; side < 2; side++)
        {
            var cowstail = _cowstails[side];
            var count = RopeStrand.Smoothed(cowstail.Points, cowstail.Count, 3, _drawn, cowstail.BentAt);
            Strands[side].Along(_drawn, count);
        }
    }

    /// <summary>Shown, or not: the climber is in a tent, their rope work put away.</summary>
    public void Show(bool shown)
    {
        Shown = shown;
        foreach (var cowstail in _cowstails)
        {
            cowstail.Live = shown;
        }
    }

    /// <summary>The jumar's stroke up the rope as the right hand slides it: pushed a forearm's length
    /// up from where the physics has it, and held there, gripping, while the body comes up to it; down
    /// a rope, it goes down with them. Where the hand doesn't slide it, the physics' place.</summary>
    private void SlideJumar(double seconds, IRopeBody body)
    {
        var device = _devices[1];
        var hand = _work.Both[1];
        if (hand.Job != HandJob.Jumar || device.Rope is null || _today)
        {
            _let = false;
        }
        else if (_let || (_holding && _lifted >= 1))
        {
            var (shortBy, beyond) = Reaching(device.Rope, body.Root);
            if (_let ? shortBy < TakeAgain && beyond < ReachGive / 2 : shortBy > LetGo || beyond > ReachGive)
            {
                _let = !_let;
            }
        }
        if (hand.Job != HandJob.Jumar || device.Rope is null || hand.Out < Gripped || _let)
        {
            // Let go, the jumar stays where the hand left it, its cam holding the rope.
            if (_holding && !double.IsNaN(_stroke))
            {
                device.Param = _stroke;
            }
            _holding = false;
            _lifted = 0;
            _stroke = device.Param;
            _pushing = false;
            return;
        }
        if (!_holding)
        {
            // The fist closes on it where it rides the rope: lifted from there to the stroke.
            _holding = true;
            _lifted = 0;
            _liftedFrom = body.Root.Inverse() * device.Place;
        }
        if (_lifted < 1)
        {
            _lifted = Math.Min(_lifted + seconds / LiftSeconds, 1);
            _stroke = device.Param;
            _pushing = false;
            return;
        }
        if (double.IsNaN(_stroke))
        {
            _stroke = device.Param;
        }
        var up = _lines.Upper(device.Rope) == 1 ? 1 : -1;
        var ahead = (_stroke - device.Param) * up;
        if (_pushing)
        {
            _stroke += up * Push * seconds;
            if ((_stroke - device.Param) * up >= Ahead)
            {
                _pushing = false;
            }
        }
        else if (ahead <= -Behind)
        {
            _pushing = true;
        }
        var most = device.Param + up * (Ahead + 0.02);
        var least = device.Param - up * (Behind + 0.06);
        _stroke = up > 0 ? Math.Min(Math.Max(_stroke, least), most) : Math.Max(Math.Min(_stroke, least), most);
    }

    /// <summary>A hand at its job, as the rope work has it: the right one less far out as it comes back
    /// from a jumar it let go of (<see cref="LetGo"/>).</summary>
    private HandAt Worked(int side)
    {
        var hand = _work.Both[side];
        return side == 1 && _backFromJumar > 0 ? hand with { Out = hand.Out * (1 - _backFromJumar) } : hand;
    }

    /// <summary>How far short of where the stroke has the jumar its rope <paramref name="id"/> comes, in
    /// the world, the climber's frame <paramref name="root"/>: from the stroke to as near it as the rope
    /// can come; none as today's game has it.</summary>
    private V3 Short(string id, Affine root)
    {
        if (_today || _lines.Rope(id) is not { } rope || double.IsNaN(_stroke))
        {
            return V3.Zero;
        }
        var at = Stroked(id, root, false);
        return rope.Reachable(_stroke, at) - at;
    }

    /// <summary>How far short of the stroke the rope <paramref name="id"/> comes, and how far the right
    /// hand would go past the arm's reach of its shoulder to hold the jumar where it comes, the body bent
    /// for it, in metres, the climber's frame <paramref name="root"/>.</summary>
    private (double Short, double Beyond) Reaching(string id, Affine root)
    {
        var shortBy = Short(id, root);
        var local = root.Inverse().Point(Stroked(id, root, true) + shortBy);
        var stoop = StoopFor(local, 1) * Math.Min(shortBy.Length / ShortBends, 1);
        return (shortBy.Length, local.DistanceTo(ShoulderAt(stoop, 1)) - Arm);
    }

    /// <summary>Where a hand goes in the world for its job, <paramref name="progress"/> through it:
    /// none, swinging free.</summary>
    private V3? Target(int side, IRopeBody body, HandJob job, double progress)
    {
        var own = job is HandJob.Above or HandJob.Haul or HandJob.Slide ? _bearer : side;
        var device = _devices[own];
        var rope = device.Rope is null ? null : _lines.Rope(device.Rope);
        var root = body.Root;
        if (job == HandJob.Brake)
        {
            return root.Point(new V3(0.24, 0.86, 0.1));
        }
        if (rope is null || device.Rope is null)
        {
            return job is HandJob.Clip or HandJob.Unclip ? body.GearLoop(side) : null;
        }
        var up = _lines.Upper(device.Rope) == 1 ? 1 : -1;
        switch (job)
        {
            case HandJob.Jumar:
            {
                if (_let)
                {
                    // Let go of where its rope can't come up to the hand: swinging free.
                    return null;
                }
                // As near the stroke as its rope comes.
                var stroke = Stroked(device.Rope, root, true) + Short(device.Rope, root);
                if (_holding && _lifted >= 1)
                {
                    return stroke;
                }
                // The hand goes for the jumar where it rides the rope, and lifts it from there.
                var from = _holding ? root * _liftedFrom : device.Place;
                var on = from.Point(RopeHardware.JumarGrip);
                var share = _holding ? Eased(_lifted) : 0;
                return on.Lerp(stroke, share);
            }
            case HandJob.Clip:
            case HandJob.Unclip:
            {
                var rack = body.GearLoop(side) + new V3(0, -0.05, 0);
                var on = GripOn(side, rope, device.Param, body);
                var rest = root.Point(Hanging(side));
                var from = root.Point(_jobFrom[side]);
                if (job == HandJob.Clip)
                {
                    if (progress < RopeWork.ClipTaken)
                    {
                        return from.Lerp(rack, Eased(progress / RopeWork.ClipTaken));
                    }
                    if (progress >= RopeWork.ClipOn)
                    {
                        // The rope in it, the hand holds it where it put it in, the gate snapping shut;
                        // then lets it go and comes back as the body comes up.
                        var fist = root.Point(_fists[side]);
                        var back = (progress - RopeWork.ClipLet) / (1 - RopeWork.ClipLet);
                        return fist.Lerp(rest, Eased(Math.Min(Math.Max(back, 0), 1)));
                    }
                    return Arc(rack, on, (progress - RopeWork.ClipTaken) / (RopeWork.ClipOn - RopeWork.ClipTaken));
                }
                if (progress < RopeWork.UnclipOff)
                {
                    return from.Lerp(on, Eased(progress / RopeWork.UnclipOff));
                }
                return Arc(on, rack, Math.Min((progress - RopeWork.UnclipOff) / (RopeWork.UnclipRacked - RopeWork.UnclipOff), 1));
            }
            case HandJob.Above:
                return rope.Point(device.Param + up * Above[side]);
            case HandJob.Slide:
                return rope.Point(device.Param - up * Slide);
            case HandJob.Haul:
            {
                // Each hand reaches down the rope and pulls it in to the chest, the two in turn.
                var turn = (_work.Haul + side * 0.5) % 1;
                var reaching = turn < 0.5 ? turn / 0.5 : 1 - (turn - 0.5) / 0.5;
                var @out = rope.Point(device.Param - up * (0.25 + 0.4 * reaching));
                var chest = root.Point(new V3((side * 2 - 1) * 0.12, 1.12, -0.28));
                return @out.Lerp(chest, turn < 0.5 ? 0 : JsTrig.Sin(Math.PI * (turn - 0.5)) * 0.6);
            }
            default:
                return null;
        }
    }

    /// <summary>Where a hand grips a device on its rope <paramref name="param"/> metres along it, in
    /// the world.</summary>
    private V3 GripOn(int side, SoftRope rope, double param, IRopeBody body)
    {
        var at = rope.Point(param);
        var frame = Aligned(side, rope, param, at, body.BelayLoop());
        return frame.Point(side == 1 ? RopeHardware.JumarGrip : CarabinerGrip);
    }

    /// <summary>A device's frame on its rope at <paramref name="at"/>, <paramref name="param"/> metres
    /// along it: the jumar along the rope, up it, its grip towards the climber at
    /// <paramref name="towards"/>; the carabiner hanging from the rope towards them, the rope through
    /// its top.</summary>
    private Affine Aligned(int side, SoftRope rope, double param, V3 at, V3 towards)
    {
        var device = _devices[side];
        var up = device.Rope is not null && _lines.Upper(device.Rope) == 0 ? -1 : 1;
        var along = rope.Ahead(param) * up;
        if (side == 1)
        {
            return RopeHardware.Framed(at, along, towards - at);
        }
        // The carabiner's long way from the rope to its sling, square to the rope through it.
        var off = at - towards;
        var hang = off + along * -off.Dot(along);
        hang = hang.LengthSquared < 1e-8 ? new V3(0, 1, 0) : hang.Normalized();
        return RopeHardware.Framed(at, hang, hang.Cross(along));
    }

    /// <summary>How a device hangs from its gear loop on the harness: the carabiner from its top bend,
    /// the jumar from its top hole, its grip out from the hip.</summary>
    private static Affine RackedFrame(int side, IRopeBody body)
    {
        var loop = body.GearLoop(side);
        var root = body.Root;
        var outward = root.Point(new V3((side * 2 - 1) * 2, 1, 0)) - root.Point(new V3(0, 1, 0));
        var frame = RopeHardware.Framed(loop, new V3(0, 1, 0), outward);
        if (side == 1)
        {
            var offset = frame.Point(JumarTop) - loop;
            frame = frame with { Origin = loop - offset };
        }
        return frame;
    }

    /// <summary>A device in the hand off the rope, on its way to it or from it: its grip in the fist,
    /// its top towards the rope; turning from how it hung on the harness as the hand takes it off, and
    /// to how it hangs on the rope as the hand clips it on, and back the other way taking it off.</summary>
    private void InHand(int side, SoftRope rope, Device device, IRopeBody body)
    {
        var hand = _grasps[side];
        var onRope = rope.Point(device.Param);
        var towards = onRope - hand;
        if (towards.LengthSquared < 1e-6)
        {
            towards = new V3(0, 1, 0);
        }
        var outward = new V3(0, 1, 0).Cross(towards);
        var place = RopeHardware.Framed(V3.Zero, towards, outward);
        var (racked, roped) = Turned(side);
        var share = Math.Max(racked, roped);
        var rackedAt = V3.Zero;
        if (share > 0)
        {
            var other = racked > roped ? RackedFrame(side, body) : Aligned(side, rope, device.Param, onRope, _belay);
            rackedAt = other.Origin;
            place = Affine.Rotation(Quat.FromRotation(place).Slerp(Quat.FromRotation(other), share));
        }
        // Its grip in the fist, or in the glove; by the harness going to where it hangs from its gear loop.
        var glued = Glue(side, ref place, body);
        var grip = side == 1 ? RopeHardware.JumarGrip : CarabinerGrip;
        var held = (hand - place.Point(grip)).Lerp(_gluedAt[side], glued);
        if (racked > roped)
        {
            held = held.Lerp(rackedAt, racked);
        }
        device.Place = place with { Origin = held };
    }

    /// <summary>A device in a gloved hand where the hand is (<paramref name="place"/>, turned as it's to
    /// be, at the origin): rolled about its length (its <c>y</c>) so the scanned glove's forearm comes as
    /// near the figure's as it can; the glove drawn on it if the two meet, and where the device would go
    /// for the glove's wrist to be the figure's (<c>_gluedAt</c>). How far the device goes there from
    /// where the figure's fist has it, 0 to 1: coming there over <see cref="Fitting"/> as the glove goes
    /// on, and back as it comes off; none if the hand isn't gloved.</summary>
    private double Glue(int side, ref Affine place, IRopeBody body)
    {
        if (_gloves is null)
        {
            return 0;
        }
        var grip = side == 0 ? RopeGrip.Carabiner : RopeGrip.Jumar;
        var glove = _gloves.Glove(grip, side);
        var shaft = RopeGloves.Shaft(grip);
        var root = body.Root;
        // The figure's forearm in the world, from its wrist towards its elbow.
        var (elbow, wrist) = body.Forearm(side);
        var arm = root.TurnedWay(elbow - wrist);
        // The device rolled about its length, coming round to bring the glove's forearm to the figure's,
        // while the figure's goes far enough across the device's length to say which way.
        var length = place.Ay.Normalized();
        var turn = (place with { Origin = V3.Zero }) * shaft;
        var away = turn.TurnedWay(glove.Forearm);
        away += length * -away.Dot(length);
        var toward = arm + length * -arm.Dot(length);
        var sure = Math.Min(Math.Max(toward.Length / RollAcross - 1, 0), 1);
        if (away.LengthSquared > 1e-6 && sure > 0)
        {
            var angle = Math.Atan2(length.Dot(away.Cross(toward)), away.Dot(toward));
            var gap = angle - _rolls[side];
            var shortest = Math.Atan2(JsTrig.Sin(gap), JsTrig.Cos(gap));
            var step = shortest * (1 - JsTrig.Exp(-_seconds / RollSeconds)) * sure;
            var fastest = RollMost * _seconds;
            _rolls[side] += Math.Min(Math.Max(step, -fastest), fastest);
        }
        var at = place.Origin;
        place = (Affine.Rotation(Quat.FromAxisAngle(length, _rolls[side])) * place) with { Origin = at };
        // The glove's forearm, and the figure's wrist up it, in the device's frame turned as the device
        // is in the world.
        turn = (place with { Origin = V3.Zero }) * shaft;
        var forearm = turn.TurnedWay(glove.Forearm);
        var gloveWrist = turn.Point(glove.Wrist) + forearm * Tuck;
        _inGlove[side] = true;
        var fitted = forearm.AngleTo(arm) <= (_fitted[side] ? MisfitOff : MisfitOn);
        _fitted[side] = fitted;
        _gloving[side] = fitted;
        // Where the device goes for the glove's wrist to be the figure's, which the device comes to as
        // the glove goes on and leaves as it comes off, rather than jump between the two.
        _gluedAt[side] = root.Point(wrist) - gloveWrist;
        var fit = _seconds / Fitting;
        _fits[side] = Math.Min(Math.Max(_fits[side] + (fitted ? fit : -fit), 0), 1);
        return _fits[side];
    }

    /// <summary>How far a device on its rope is in the hand, 0 to 1: from when a clip puts the rope
    /// into it until the hand lets it go; and as an unclip's hand comes to it, until the rope's out of
    /// it, the hand pulling it in by its cowstail over the last of the way.</summary>
    private double Taking(int side)
    {
        var (job, progress, _) = _work.Both[side];
        if (job == HandJob.Clip)
        {
            return progress >= RopeWork.ClipOn && progress < RopeWork.ClipLet ? 1 : 0;
        }
        if (job == HandJob.Unclip && progress < RopeWork.UnclipOff)
        {
            return Eased((progress - RopeWork.UnclipOff + Pulling) / Pulling);
        }
        return 0;
    }

    /// <summary>How closed a hand at its job is, 0 to 1: a clip's and an unclip's from the last of the
    /// way to the device until it lets it go, open coming back; every other job's as it comes to the
    /// rope or the jumar.</summary>
    private static double Gripping(HandAt hand)
    {
        var (job, progress, _) = hand;
        double Closed(double taken, double gone) =>
            progress >= gone ? 0 : Math.Min(Math.Max((progress - taken + Closing) / Closing, 0), 1);
        return job switch
        {
            HandJob.Clip => Closed(RopeWork.ClipTaken, RopeWork.ClipLet),
            HandJob.Unclip => Closed(RopeWork.UnclipOff, RopeWork.UnclipRacked),
            _ => 1,
        };
    }

    /// <summary>A device on its rope in the hand, as a clip puts the rope into it and an unclip takes it
    /// out: hanging as it hangs on the rope, <paramref name="share"/> of the way from where it rode to
    /// its grip in the fist, the rope drawn up into it there.</summary>
    private void Fisted(int side, SoftRope rope, Device device, double share, IRopeBody body)
    {
        var at = rope.Point(device.Param);
        var place = Aligned(side, rope, device.Param, at, _belay);
        var glued = share < 1 ? 0 : Glue(side, ref place, body);
        var offset = place.Point(side == 1 ? RopeHardware.JumarGrip : CarabinerGrip) - at;
        var fist = (_grasps[side] - offset).Lerp(_gluedAt[side], glued);
        device.Place = place with { Origin = at.Lerp(fist, share) };
        rope.Hold(device.Param, device.Place.Origin, _owner);
    }

    /// <summary>Where on the rope a hand's job takes it, in the world, and how far on its way there the
    /// hand is, 0 to 1: the body bends for it as far as that.</summary>
    private (double Share, V3 At) Ropeward(int side, IRopeBody body, HandAt hand, V3 target)
    {
        var (job, progress, @out) = hand;
        var device = _devices[side];
        var rope = device.Rope is null ? null : _lines.Rope(device.Rope);
        switch (job)
        {
            case HandJob.Clip:
            case HandJob.Unclip:
            {
                if (rope is null)
                {
                    return (0, target);
                }
                if (job == HandJob.Clip && progress >= RopeWork.ClipOn)
                {
                    // Down where the hand holds the rope in it; coming up as it lets it go and comes back.
                    return (1 - Eased((progress - RopeWork.ClipLet) / (1 - RopeWork.ClipLet)), body.Root.Point(_fists[side]));
                }
                var on = GripOn(side, rope, device.Param, body);
                // Going for the rope, as far on as the hand will be a spring's lag later.
                var lasts = job == HandJob.Clip ? RopeWork.ClipSeconds : RopeWork.UnclipSeconds;
                var ahead = progress + _stooping.Lag / lasts;
                if (job == HandJob.Clip)
                {
                    return (Eased((ahead - RopeWork.ClipTaken) / (RopeWork.ClipOn - RopeWork.ClipTaken)), on);
                }
                return (progress < RopeWork.UnclipOff
                    ? Eased(ahead / RopeWork.UnclipOff)
                    : 1 - Eased((progress - RopeWork.UnclipOff) / (RopeWork.UnclipRacked - RopeWork.UnclipOff)), on);
            }
            case HandJob.Jumar:
            {
                if (_holding && _lifted >= 1)
                {
                    // Down to the jumar where its rope can't come up to the stroke.
                    return (Math.Min(Short(device.Rope!, body.Root).Length / ShortBends, 1), target);
                }
                var from = _holding ? body.Root * _liftedFrom : device.Place;
                return (Eased(@out) * (_holding ? 1 - Eased(_lifted) : 1), from.Point(RopeHardware.JumarGrip));
            }
            default:
                return (@out < Gripped ? Eased(@out) : 0, target);
        }
    }

    /// <summary>How far a device in the hand is turned to how it hangs on the harness, and to how it
    /// hangs on the rope, each 0 to 1: just off either, and just before it's on either.</summary>
    private (double Racked, double Roped) Turned(int side)
    {
        var (job, progress, _) = _work.Both[side];
        return job switch
        {
            HandJob.Clip => (Eased(1 - (progress - RopeWork.ClipTaken) / Turning), Eased((progress - RopeWork.ClipOn + Turning) / Turning)),
            HandJob.Unclip => (Eased((progress - RopeWork.UnclipRacked + Turning) / Turning), Eased(1 - (progress - RopeWork.UnclipOff) / Turning)),
            _ => (0, 0),
        };
    }

    /// <summary>The jumar slid up the rope in the right hand: in the fist, the way the stroke goes, and
    /// the rope through it, held there.</summary>
    private void SlidUp(SoftRope rope, Device device, IRopeBody body)
    {
        if (device.Rope is null)
        {
            return;
        }
        var root = body.Root;
        var hand = _grasps[1];
        var way = UpwayOf(device.Rope, device.Param);
        var at = Stroked(device.Rope, root, false);
        var place = RopeHardware.Framed(at, way, _belay - at);
        var lifting = _lifted < 1;
        var rode = V3.Zero;
        if (lifting)
        {
            // Turning from how it rode the rope to the stroke's way as the hand lifts it.
            var from = root * _liftedFrom;
            rode = from.Origin;
            place = Affine.Rotation(Quat.FromRotation(from).Slerp(Quat.FromRotation(place), Eased(_lifted)));
        }
        else
        {
            place = place with { Origin = V3.Zero };
        }
        var glued = Glue(1, ref place, body);
        if (glued >= 1)
        {
            // In the glove, the rope drawn through it there.
            device.Place = place with { Origin = _gluedAt[1] };
            rope.Hold(_stroke, _gluedAt[1], _owner);
            return;
        }
        var offset = place.Point(RopeHardware.JumarGrip);
        var wanted = (hand - offset).Lerp(_gluedAt[1], glued);
        if (lifting)
        {
            // Up from where it rode to the fist, as the hand pulls it up by its sling: where the rope
            // hangs out of the hand's reach too.
            wanted = rode.Lerp(wanted, Eased(_lifted));
        }
        var held = rope.Hold(_stroke, wanted, _owner);
        device.Place = place with { Origin = held };
    }

    /// <summary>
    /// Where the jumar is as the right hand slides it, in the world, the climber's frame
    /// <paramref name="root"/>: in front of the right hip, up the way the rope goes as far as the
    /// stroke has it; or, <paramref name="grip"/>, where the fist closes on its grip there. The way is
    /// the rope's as the physics has it, not as the picture's rope hangs, which the jumar holds: so the
    /// hand doesn't chase the rope it moves.
    /// </summary>
    private V3 Stroked(string id, Affine root, bool grip)
    {
        var device = _devices[1];
        var up = _lines.Upper(id) == 1 ? 1 : -1;
        var way = UpwayOf(id, device.Param);
        var right = root.Ax.Normalized();
        var ahead = -root.Az.Normalized();
        var at = _belay + right * StrokeAside + ahead * StrokeAhead + way * (StrokeFrom + (_stroke - device.Param) * up);
        return grip ? RopeHardware.Framed(at, way, _belay - at).Point(RopeHardware.JumarGrip) : at;
    }

    /// <summary>The way up the rope <paramref name="id"/> <paramref name="param"/> metres along it, as
    /// the physics has the rope: from a little below to a little above; a length of 1.</summary>
    private V3 UpwayOf(string id, double param)
    {
        var up = _lines.Upper(id) == 1 ? 1 : -1;
        var below = _lines.Reference(id, param - up * Upway);
        var way = _lines.Reference(id, param + up * Upway) - below;
        return way.LengthSquared > 1e-8 ? way.Normalized() : new V3(0, 1, 0);
    }

    /// <summary>A device on its rope, its cowstail clipped to it: tied within the cowstail's reach of
    /// the belay loop, jerked closer by a tug; or, <paramref name="loaded"/> with the climber hanging on
    /// it or lowering, holding the rope taut towards where the physics has it.</summary>
    private void OnRope(int side, SoftRope rope, Device device, bool loaded)
    {
        if (device.Rope is null)
        {
            return;
        }
        device.OnRope = true;
        device.Loaded = loaded;
        var reach = ReachOf(side);
        if (loaded)
        {
            // Where the physics has the rope taut: there, or as far towards it as the cowstail reaches
            // from a body hanging further off (#375).
            var off = _lines.Reference(device.Rope, device.Param) - _belay;
            var far = off.Length;
            var wanted = (far > 0 ? off * (Math.Min(far, reach) / far) : off) + _belay;
            rope.Hold(device.Param, wanted, _owner);
            return;
        }
        rope.Tether(device.Param, _belay, reach, side == 1 ? RopeHardware.JumarKilos : RopeHardware.CarabinerKilos, _owner);
    }

    /// <summary>How far a device on its rope reaches from the belay loop, in metres: its cowstail, and
    /// the device to where the rope runs through it, less a tug's jerk.</summary>
    private double ReachOf(int side)
    {
        var tie = side == 1 ? RopeHardware.JumarTie : RopeHardware.CarabinerTie;
        return Cowstails[side] + HandGrip.Hypot(tie.X, tie.Y, tie.Z) - TugMetres * _work.Tug;
    }

    /// <summary>A device riding its rope where the rope is now; its cowstail taut if it holds the rope
    /// at its reach.</summary>
    private void Riding(int side, SoftRope rope, Device device)
    {
        var at = rope.Point(device.Param);
        device.Taut = device.Loaded || at.DistanceTo(_belay) > ReachOf(side) - 0.01;
        if (_letting[side] < Letting)
        {
            // Just let go of: coming from where the hand had it, if the rope didn't come to the hand.
            at = _letFrom[side].Lerp(at, Eased(_letting[side] / Letting));
            _letting[side] += _seconds;
        }
        device.Place = Aligned(side, rope, device.Param, at, _belay);
    }

    /// <summary>The jumar's place up its rope <paramref name="id"/>, from <paramref name="param"/>, as
    /// the physics wants it at <paramref name="wanted"/>, <paramref name="slid"/> there as a carabiner
    /// would be: its cam doesn't let it run down the rope while its cowstail is slack.</summary>
    private double Cam(string id, double param, double wanted, double slid)
    {
        var up = _lines.Upper(id) == 1 ? 1 : -1;
        var ahead = (param - wanted) * up;
        if (ahead <= 0)
        {
            return slid;
        }
        var most = (Math.Min(ahead, Cammed) - ahead) * up + param;
        return up > 0 ? Math.Max(most, slid) : Math.Min(most, slid);
    }

    /// <summary>A device's place along its rope, <paramref name="param"/>, slid towards
    /// <paramref name="wanted"/> over <paramref name="seconds"/>: smoothly, and no faster than a
    /// carabiner runs along a rope.</summary>
    private static double Slid(double param, double wanted, double seconds)
    {
        var gap = wanted - param;
        var step = gap * (1 - JsTrig.Exp(-seconds / SlidesIn));
        var most = Sliding * seconds;
        return param + Math.Min(Math.Max(step, -most), most);
    }

    /// <summary>Lowering: the figure-8 on the belay loop, the rope through its big ring and up to the
    /// anchor above, the jumar's rope's; the rope out of it to the right hand braking at the hip.</summary>
    private void Lowering(ClimberView view)
    {
        var device = _devices[1];
        var id = view.First ?? view.Second;
        var rope = id is null ? null : _lines.Rope(id);
        if (!_work.Eight || rope is null || id is null)
        {
            return;
        }
        var param = id == view.First ? device.Param : _devices[0].Param;
        var up = _lines.Upper(id) == 1 ? 1 : -1;
        var above = rope.Point(param + up * 0.6);
        var hang = _belay + new V3(0, -0.05, 0);
        EightPlace = RopeHardware.Framed(hang, above - hang, _hands[1] - hang);
        var through = EightPlace.Point(RopeHardware.EightBig);
        rope.Hold(param, through, _owner);
        var brake = _hands[1];
        rope.Hold(param - up * (brake.DistanceTo(through) * 1.1 + 0.06), brake, _owner);
    }

    /// <summary>The hands that hold the rope itself, on it where they are: hanging, lowering, hauling,
    /// running down it.</summary>
    private void RopeInHands()
    {
        for (var side = 0; side < 2; side++)
        {
            var (job, _, @out) = _work.Both[side];
            // A hand on its way to the rope doesn't hold it yet.
            if (job is not (HandJob.Above or HandJob.Haul or HandJob.Slide) || @out < Gripped)
            {
                continue;
            }
            var device = _devices[_bearer];
            if (device.Rope is null || _lines.Rope(device.Rope) is not { } rope)
            {
                continue;
            }
            var up = _lines.Upper(device.Rope) == 1 ? 1 : -1;
            // Through the fist, where a rung goes through it.
            var hand = _grasps[side];
            var from = rope.Point(device.Param);
            var way = job == HandJob.Above ? up : -up;
            rope.Hold(device.Param + way * (hand.DistanceTo(from) * 1.04 + 0.04), hand, _owner);
        }
    }

    /// <summary>Where a cowstail is tied to its device, in the world.</summary>
    private V3 TieOf(int side) => _devices[side].Place.Point(side == 1 ? RopeHardware.JumarTie : RopeHardware.CarabinerTie);

    /// <summary>A hand's way from one place to another, <paramref name="share"/> along it, lifted in an
    /// arc as a hand goes from the harness out to the rope: the less, the further down it goes, to a
    /// rope on the snow not at all.</summary>
    private static V3 Arc(V3 from, V3 to, double share)
    {
        var eased = Eased(share);
        var lift = Lift * Math.Min(Math.Max(1 + (to.Y - from.Y) / 0.3, 0), 1);
        return from.Lerp(to, eased) + new V3(0, lift * JsTrig.Sin(Math.PI * eased), 0);
    }

    /// <summary>Where a hand rests between jobs, in the climber's frame: hanging from its shoulder, as
    /// far down as the body is bent.</summary>
    private V3 Hanging(int side)
    {
        var down = ShoulderAt(_stooping.Value, side) - ShoulderAt(0, side);
        return new V3(Rest.X * (side * 2 - 1), Rest.Y, Rest.Z) + down;
    }

    /// <summary>Where a shoulder is in the climber's frame, the body bent <paramref name="stoop"/> of
    /// the way down.</summary>
    private static V3 ShoulderAt(double stoop, int side) =>
        ClimberRig.Shoulder(new V3(0, ClimberGait.Hips - StoopDrop * stoop, StoopBack * stoop), StoopLean * stoop, side);

    /// <summary>How far the body bends down, 0 to 1, for a hand to reach <paramref name="local"/>, in
    /// the climber's frame: the least that brings it within the arm's reach; or, if none does, the
    /// nearest it comes.</summary>
    private static double StoopFor(V3 local, int side)
    {
        const double reach = Arm * 0.97;
        double Far(double stoop) => local.DistanceTo(ShoulderAt(stoop, side));
        if (Far(0) <= reach)
        {
            return 0;
        }
        const int tries = 8;
        var nearest = 0.0;
        var least = double.PositiveInfinity;
        for (var step = 1; step <= tries; step++)
        {
            var stoop = (double)step / tries;
            var distance = Far(stoop);
            if (distance <= reach)
            {
                // Between the last that didn't and this one, the least that does.
                var low = (double)(step - 1) / tries;
                var high = stoop;
                for (var pass = 0; pass < 5; pass++)
                {
                    var middle = (low + high) / 2;
                    if (Far(middle) <= reach)
                    {
                        high = middle;
                    }
                    else
                    {
                        low = middle;
                    }
                }
                return high;
            }
            if (distance < least)
            {
                least = distance;
                nearest = stoop;
            }
        }
        return nearest;
    }

    /// <summary>A point of the climber's frame brought within the arm's reach of its shoulder, the body
    /// bent <paramref name="stoop"/> of the way down.</summary>
    private static V3 WithinReach(V3 local, int side, double stoop)
    {
        var shoulder = ShoulderAt(stoop, side);
        var far = local.DistanceTo(shoulder);
        return far > Arm ? (local - shoulder) * (Arm / far) + shoulder : local;
    }

    private static double Eased(double share)
    {
        var clamped = Math.Min(Math.Max(share, 0), 1);
        return clamped * clamped * (3 - 2 * clamped);
    }
}
