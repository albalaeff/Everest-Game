using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.IceTools;

/// <summary>A pick of a climber's in the ice, as their tools are told of it: where it is in the
/// physics' plane, where in the climber's own frame down the trail's middle, the way across the ice to
/// their right there, and the way into the ice there, each a length of 1, and whose hand's tool it is.</summary>
public sealed record ToolPick(Point Plane, V3 At, V3 Across, V3 Into, Hand Hand);

/// <summary>What a climber's tools are told each frame: their picks in the ice, the one they hang
/// from first, and whether that one bites poorly; how many tools they carry; and whether the tools are
/// wanted out, on the ice or at a face of it to be climbed.</summary>
public sealed record ToolsFrame(IReadOnlyList<ToolPick> Picks, bool Poor, int Carried, bool Ready);

/// <summary>Where the body the tools are on holds them, in its own frame, once it's posed: the point a
/// hand closes on; each forearm, its elbow and its wrist; and each shoulder the arm reaches from. 0 the
/// left, 1 the right. <see cref="FigureBody"/> reads them off a posed figure.</summary>
public interface IToolBody
{
    V3 Hand(int side);

    (V3 Elbow, V3 Wrist) Forearm(int side);

    V3 Shoulder(int side);
}

/// <summary>A scanned glove closed round a tool's shaft, in the tool's own frame: where its wrist's
/// joint is, and the way from it up the forearm, a length of 1 (<see cref="ToolGlove"/>'s).</summary>
public readonly record struct GloveGrip(V3 Wrist, V3 Forearm);

/// <summary>A pick's blade as it goes into the ice or comes out of it, in the world, the tool as it's
/// drawn: a point down the middle of the blade a little back from its point, out of the ice; its
/// point, in the ice; and the way through its flat, a length of 1. The ice is cut where the line
/// between the two crosses it, along the blade's flat.</summary>
public readonly record struct Blade(V3 From, V3 Point, V3 Flat);

/// <summary>What a climber's pick did to the ice this frame: struck in along its blade, biting poorly
/// or not, or pulled out of it.</summary>
public readonly record struct Strike(ToolOf Kind, Blade Blade, bool Struck, bool Poor);

/// <summary>Where a tool is drawn this frame, in the climber's own frame, or not at all: where its own
/// frame's origin (the spike's point) is and how it's turned; and which hand's glove is on it.</summary>
public readonly record struct ToolDrawn(bool Shown, V3 At, Quat Turn, int Side);

/// <summary>
/// A climber's ice tools as the picture draws them (#344, today's <c>ClimberTools</c>): the ice axe
/// and, with a second tool, the technical tool, each in its hand, as the physics has them, the axe in
/// the right and the second tool in the left; on the axe alone, the axe in whichever hand last swung
/// it. Each is drawn off the pack at a face of ice, swung into each pick its hand puts in, levered out
/// of it for the next, and strapped on again a while after the climber has left the ice
/// (<see cref="HandTool"/>). Each frame it says where the figure's hands go (<see cref="Update"/>),
/// and once the figure is posed, it puts the tools in them, or a tool in the ice where its pick is
/// (<see cref="Place"/>). The player's own hands are the scanned glove closed round each shaft
/// (<see cref="GloveGrip"/>), the figure's own hidden: the wrist goes where the glove's is, the elbow
/// the way its forearm goes. Another climber's hands are the figure's own, the shaft through the fist.
/// A hand stays on its tool: a pick the body has climbed past, below the shoulder and out of the arm's
/// reach, is taken out of the ice into the hand, and a tool the hand can't reach where it is comes
/// with the hand (#373). A pick that strikes the ice, or comes out of it, is told as a
/// <see cref="Strike"/>. Pure: everything is in the climber's frame, placed in the world by the
/// <c>root</c> each frame passes.
/// </summary>
public sealed class ClimberTools
{
    /// <summary>The tools' shapes, in their own frames: the Grivel axe off the pack, and the technical
    /// tool's model, held on its handle between the pinky rest and the trigger.</summary>
    public static readonly ToolShape AxeShape = new(0.08, 0.14, 0.375, 0.09, 0.399);
    public static readonly ToolShape ToolShape = new(0.115, 0.139, 0.366, 0.089, 0.392);

    /// <summary>How far across the physics' plane the ground is looked at on each side of a pick, to
    /// tell a face's from the ground's over its lip, and how near a pick is to be on it, in metres.</summary>
    private const double Beside = 0.02;
    private const double On = 0.01;
    /// <summary>Where the right shoulder is in a climber's frame, the arm reaching from it, and the
    /// left's mirrors it; how far past the wrist a hand closes on what it holds.</summary>
    private static readonly V3 ShoulderAt = new(0.19, 1.43, 0.03);
    private const double Palm = 0.085;
    /// <summary>How long the tools stay in the hand off the ice before they go back on the pack, in seconds.</summary>
    private const double StowAfter = 1.5;
    /// <summary>How near two picks are to be the same one, in metres.</summary>
    private const double Same = 1e-3;
    /// <summary>How far up the glove's forearm the figure's own forearm ends, into the glove's cuff.</summary>
    private const double Tuck = 0.035;
    /// <summary>How far an arm reaches from its shoulder to its wrist, a little short of straight.</summary>
    public const double Arm = (ClimberRig.UpperArm + ClimberRig.Forearm) * 0.99;
    /// <summary>How far a hand is let be drawn off the tool it holds before the tool comes with it.</summary>
    private const double OffTheHand = 0.02;
    /// <summary>How far to the side of a climber's middle each hand's pick goes in, in metres, unless
    /// the player looked elsewhere; how far each hand reaches, out to its own side and across to the
    /// other's; and how far apart, to the side, two picks at about one height stay.</summary>
    public const double Aside = 0.2;
    private const double ReachOut = 0.45;
    private const double ReachOver = 0.1;
    private const double ApartSide = 0.09;
    private const double ApartHeight = 0.25;
    /// <summary>The way into the ice in front of a climber, in their own frame.</summary>
    public static readonly V3 Wall = new(0, 0, -1);

    private static readonly ToolOf[] Both = [ToolOf.Axe, ToolOf.Tool];

    private readonly Dictionary<ToolOf, HandTool> _tools;
    private readonly Dictionary<ToolOf, GloveGrip[]?> _gloves;
    private readonly bool _own;
    private readonly Dictionary<ToolOf, V3> _wanted = new() { [ToolOf.Axe] = V3.Zero, [ToolOf.Tool] = V3.Zero };
    private readonly Dictionary<ToolOf, double> _holding = new() { [ToolOf.Axe] = 0, [ToolOf.Tool] = 0 };
    private readonly V3[] _elbows = new V3[2];
    private readonly V3[] _wrists = new V3[2];
    private readonly V3[] _ways = new V3[2];
    private readonly V3[] _shoulders = new V3[2];
    private bool _posed;
    private readonly Dictionary<ToolOf, Point?> _seen = new() { [ToolOf.Axe] = null, [ToolOf.Tool] = null };
    private readonly Dictionary<ToolOf, V3> _inWorld = new() { [ToolOf.Axe] = V3.Zero, [ToolOf.Tool] = V3.Zero };
    private readonly Dictionary<ToolOf, V3> _leaving = new() { [ToolOf.Axe] = V3.Zero, [ToolOf.Tool] = V3.Zero };
    private readonly Dictionary<ToolOf, V3> _intoWorld = new() { [ToolOf.Axe] = V3.Zero, [ToolOf.Tool] = V3.Zero };
    private readonly Dictionary<ToolOf, V3> _leavingInto = new() { [ToolOf.Axe] = Wall, [ToolOf.Tool] = Wall };
    private double _idle;
    private int _carried = 1;
    private readonly Dictionary<ToolOf, ToolPose> _poses = new() { [ToolOf.Axe] = default, [ToolOf.Tool] = default };
    private readonly Dictionary<ToolOf, bool> _shown = new() { [ToolOf.Axe] = false, [ToolOf.Tool] = false };
    private readonly Dictionary<ToolOf, double> _asides = new() { [ToolOf.Axe] = Aside, [ToolOf.Tool] = -0.2 };
    private readonly Dictionary<Hand, double?> _aimed = new() { [Hand.Left] = null, [Hand.Right] = null };
    private readonly List<Strike> _strikes = [];
    private Affine _root = Affine.Identity;

    /// <summary>The tools of a climber; <paramref name="own"/> says they're the player's, whose hands
    /// are the scanned gloves closed round each shaft (<paramref name="axeGloves"/> and
    /// <paramref name="toolGloves"/>, the left's and the right's, if the hand's model loaded).</summary>
    public ClimberTools(bool own = false, GloveGrip[]? axeGloves = null, GloveGrip[]? toolGloves = null)
    {
        _own = own;
        _tools = new()
        {
            [ToolOf.Axe] = new HandTool(ToolOf.Axe, 1, AxeShape),
            [ToolOf.Tool] = new HandTool(ToolOf.Tool, -1, ToolShape),
        };
        _gloves = new() { [ToolOf.Axe] = own ? axeGloves : null, [ToolOf.Tool] = own ? toolGloves : null };
    }

    /// <summary>A tool's shape by kind.</summary>
    public static ToolShape ShapeOf(ToolOf kind) => kind == ToolOf.Axe ? AxeShape : ToolShape;

    /// <summary>A tool, for the picture and the tests to read.</summary>
    public HandTool this[ToolOf kind] => _tools[kind];

    /// <summary>What the picks did to the ice this frame (<see cref="Update"/>).</summary>
    public IReadOnlyList<Strike> Strikes => _strikes;

    /// <summary>How far to the right of a climber's middle a pick goes in when they looked
    /// <paramref name="aside"/> metres to its right: as far as <paramref name="hand"/> reaches, or
    /// either hand, for a hand not yet chosen.</summary>
    public static double Reach(Hand? hand, double aside)
    {
        var low = hand == Hand.Right ? -ReachOver : -ReachOut;
        var high = hand == Hand.Left ? ReachOver : ReachOut;
        return Math.Min(Math.Max(aside, low), high);
    }

    /// <summary>The player looked <paramref name="aside"/> metres to the right of their middle as
    /// <paramref name="hand"/> swung: its next pick goes in there, as far as the hand reaches.</summary>
    public void AimFor(Hand hand, double aside) => _aimed[hand] = Reach(hand, aside);

    /// <summary>How far up on their front points the climber is for a swing of either tool's, 0 to 1.</summary>
    public double Swinging => Carrying().Select(kind => _tools[kind].Swinging).DefaultIfEmpty(0).Max();

    /// <summary>Whether the axe is out of the pack: in the hand, or on its way off it or onto it.</summary>
    public bool AxeOut => _tools[ToolOf.Axe].Shown;

    /// <summary>Whether either tool is drawn this frame.</summary>
    public bool AnyShown => _shown[ToolOf.Axe] || _shown[ToolOf.Tool];

    /// <summary>
    /// A frame, <paramref name="seconds"/> after the last, the climber's frame placed in the world by
    /// <paramref name="root"/>: each tool swung into a new pick of its hand's, levered out of one gone
    /// from the ice, drawn off the pack at a face, or strapped on a while after; and where each hand
    /// goes for it, in the climber's frame, or none for a hand with no tool to hold or reach for.
    /// </summary>
    public Pair<Hold?> Update(double seconds, ToolsFrame frame, Affine root)
    {
        _root = root;
        _strikes.Clear();
        _carried = frame.Carried;
        var axe = _tools[ToolOf.Axe];
        var tool = _tools[ToolOf.Tool];
        // On the axe alone, it's in the hand that last swung it.
        if (frame.Carried < 2 && frame.Picks.Count > 0)
        {
            axe.Side = frame.Picks[0].Hand == Hand.Left ? -1 : 1;
        }
        var unturned = root.Inverse();
        foreach (var kind in Carrying())
        {
            var held = _tools[kind];
            var hand = held.Side < 0 ? Hand.Left : Hand.Right;
            var pick = frame.Picks.FirstOrDefault(one => one.Hand == hand);
            var poor = pick is not null && ReferenceEquals(pick, frame.Picks[0]) && frame.Poor;
            var was = _seen[kind];
            if (pick is not null)
            {
                var same = was is { } there && Math.Abs(there.X - pick.Plane.X) < Same && Math.Abs(there.Y - pick.Plane.Y) < Same;
                if (!same)
                {
                    // A new pick goes in where the player looked for it, or to its hand's side.
                    var aside = _aimed[hand] ?? (hand == Hand.Left ? -Aside : Aside);
                    _asides[kind] = BesideTheOther(kind, pick, aside);
                    _aimed[hand] = null;
                }
                var at = pick.At + pick.Across * _asides[kind];
                var into = pick.Into;
                if (same)
                {
                    held.StayIn(new PickSeen(at, poor, into));
                }
                else
                {
                    if (was is not null)
                    {
                        LeftBehind(kind);
                    }
                    held.SwingTo(new PickSeen(at, poor, into));
                    _seen[kind] = pick.Plane;
                }
                _inWorld[kind] = root.Point(at);
                _intoWorld[kind] = root.TurnedWay(into);
                if (same && OutOfReach(kind, held))
                {
                    // Climbed up past it, as past the lower tool or over a lip onto both: out of the ice.
                    LeftBehind(kind);
                    held.Release();
                }
            }
            else if (was is not null)
            {
                LeftBehind(kind);
                held.Release();
                _seen[kind] = null;
            }
            held.LeaveFrom(unturned.Point(_leaving[kind]), unturned.TurnedWay(_leavingInto[kind]));
            if (frame.Ready && held.Where == ToolPlace.Pack)
            {
                held.Draw();
            }
            _holding[kind] = 0;
        }
        var inHand = Carrying().Any(kind => _tools[kind].Where == ToolPlace.Hand);
        _idle = !frame.Ready && inHand ? _idle + seconds : 0;
        foreach (var kind in Carrying())
        {
            var held = _tools[kind];
            if (_idle > StowAfter && held.Where == ToolPlace.Hand && !held.Moving)
            {
                held.Stow();
            }
            held.Advance(seconds);
        }
        // A second tool left behind in a camp is on the pack, unseen.
        if (frame.Carried < 2 && tool.Where != ToolPlace.Pack)
        {
            tool.Stow();
        }
        var holds = new Pair<Hold?>(null, null);
        foreach (var kind in Both)
        {
            var held = _tools[kind];
            var pose = held.Pose(Wall);
            var carried = kind == ToolOf.Axe || frame.Carried >= 2;
            _shown[kind] = pose is not null && carried && held.Shown;
            _holding[kind] = pose is not null && carried ? held.Holding : 0;
            if (pose is { } posed)
            {
                _poses[kind] = posed;
                if (_holding[kind] > 0)
                {
                    holds = holds.With(held.Side < 0 ? 0 : 1, ReachFor(kind, posed, held.Side));
                }
            }
        }
        foreach (var kind in Carrying())
        {
            Tell(kind);
        }
        return holds;
    }

    /// <summary>
    /// The way into the ice at a pick at <paramref name="pick"/>, a point of the physics' plane, the
    /// ground <paramref name="height"/> high at each <c>x</c> across it: into a face, the way the
    /// ground rises past it, where the pick is below the face's top; otherwise square into the ground,
    /// down into it over a face's lip, a length of 1.
    /// </summary>
    public static Point IntoIce(Func<double, double> height, Point pick)
    {
        var before = height(pick.X - Beside);
        var after = height(pick.X + Beside);
        if (pick.Y < Math.Max(before, after) - On)
        {
            return new Point(after > before ? 1 : -1, 0);
        }
        var rise = (after - before) / (2 * Beside);
        var length = Math.Sqrt(rise * rise + 1);
        return new Point(rise / length, -1 / length);
    }

    /// <summary>Once the figure is posed: each tool shown where its hand holds it, or its pick in the
    /// ice where that is, and between the two over the strike; with the scanned glove on it in the
    /// player's hand, whose own hand is to be hidden (<paramref name="hidden"/>, the left's and the right's).</summary>
    public Pair<ToolDrawn> Place(IToolBody body, out Pair<bool> hidden)
    {
        for (var side = 0; side < 2; side++)
        {
            (_elbows[side], _wrists[side]) = body.Forearm(side);
            _shoulders[side] = body.Shoulder(side);
            var way = _wrists[side] - _elbows[side];
            _ways[side] = way.LengthSquared > 1e-8 ? way / way.Length : V3.Zero;
        }
        _posed = true;
        hidden = new Pair<bool>(false, false);
        var drawn = new Pair<ToolDrawn>(default, default);
        foreach (var kind in Both)
        {
            var held = _tools[kind];
            var side = held.Side < 0 ? 0 : 1;
            var gloved = _gloves[kind] is not null;
            if (!_shown[kind])
            {
                drawn = drawn.With(kind == ToolOf.Axe ? 0 : 1, new ToolDrawn(false, V3.Zero, Quat.Identity, side));
                continue;
            }
            var (grip, turn) = _poses[kind];
            // Where the hand is, the tool goes with it, unless its pick holds it in the ice: the glove's
            // wrist to the figure's, or the grip to the figure's fist.
            V3 off;
            if (!gloved)
            {
                off = body.Hand(side) - grip;
            }
            else
            {
                off = _wrists[side] - _wanted[kind];
                hidden = hidden.With(side, true);
            }
            // In the ice it stays at its pick, unless the arm can't reach it there: then it comes with
            // the hand as far as it must, as a pick does that's being pulled out.
            var apart = off.Length;
            var follow = Math.Max(1 - held.Pinned, apart > OffTheHand ? 1 - OffTheHand / apart : 0);
            var at = off * follow + grip;
            // The tool's own frame: its spike's point back down the shaft from the grip.
            var origin = new V3(0, -ShapeOf(kind).Grip, 0).Rotated(turn) + at;
            drawn = drawn.With(kind == ToolOf.Axe ? 0 : 1, new ToolDrawn(true, origin, turn, side));
        }
        return drawn;
    }

    /// <summary>Nothing in the hands: in a tent, the tools are on the pack where it's leant.</summary>
    public void Stowed()
    {
        _shown[ToolOf.Axe] = false;
        _shown[ToolOf.Tool] = false;
    }

    /// <summary>Where to the side a new pick of <paramref name="kind"/>'s goes, wanted
    /// <paramref name="aside"/>: beside the other tool's, to its own hand's side, where the other's is
    /// in the ice at about the same height, so the heads don't go through each other.</summary>
    private double BesideTheOther(ToolOf kind, ToolPick pick, double aside)
    {
        var other = kind == ToolOf.Axe ? ToolOf.Tool : ToolOf.Axe;
        if (_seen[other] is not { } there || _carried < 2)
        {
            return aside;
        }
        var theirs = _asides[other];
        if (Math.Abs(there.Y - pick.Plane.Y) >= ApartHeight || Math.Abs(aside - theirs) >= ApartSide)
        {
            return aside;
        }
        return theirs + (pick.Hand == Hand.Left ? -ApartSide : ApartSide);
    }

    /// <summary>The tools the climber carries: the axe, and the second tool with it.</summary>
    private ToolOf[] Carrying() => _carried >= 2 ? Both : _carried >= 1 ? [ToolOf.Axe] : [];

    /// <summary>Preview the other wrist on the same shaft as this pick beds in. Use the
    /// settled pose so the empty hand doesn't follow the swing or shudder.</summary>
    internal Hold? Receiving()
    {
        var axe = _tools[ToolOf.Axe];
        if (!_own || _carried != 1 || !_shown[ToolOf.Axe] || _gloves[ToolOf.Axe] is not { } gloves ||
            axe.InIce is not { Poor: false, Into.Y: > -0.5 } || axe.Settled(Wall) is not { } settled)
        {
            return null;
        }
        return OnShaft(gloves[axe.Side < 0 ? 1 : 0], AxeShape, settled);
    }

    private static Hold OnShaft(GloveGrip glove, ToolShape shape, ToolPose pose)
    {
        var elbow = glove.Forearm.Rotated(pose.Turn);
        var wanted = (glove.Wrist with { Y = glove.Wrist.Y - shape.Grip }).Rotated(pose.Turn) + pose.Grip + elbow * Tuck;
        return new Hold(wanted, elbow);
    }

    /// <summary>Where the wrist goes for a hand to hold a tool where its pose has it. The scanned
    /// glove's wrist, where it is on the tool, a little up its forearm, and the elbow the way that goes;
    /// or, the figure's own hand, a palm's length back from the grip down the forearm as it was last
    /// drawn, or towards the shoulder before it has been.</summary>
    private Hold ReachFor(ToolOf kind, ToolPose pose, int side)
    {
        var at = side < 0 ? 0 : 1;
        var share = _holding[kind];
        var grip = pose.Grip;
        if (_gloves[kind] is { } gloves && _shown[kind])
        {
            var hold = OnShaft(gloves[at], ShapeOf(kind), pose);
            _wanted[kind] = hold.At;
            return hold with { Share = share };
        }
        var way = _ways[at];
        if (way.LengthSquared < 0.5)
        {
            way = (grip - new V3(ShoulderAt.X * side, ShoulderAt.Y, ShoulderAt.Z)).Normalized();
            _ways[at] = way;
        }
        var reached = grip + way * -Palm;
        _wanted[kind] = reached;
        return new Hold(reached, null, share);
    }

    /// <summary>Whether a tool settled in the ice is out of its hand's reach below the shoulder, as
    /// the hand last reached for it: the body has climbed up past its pick.</summary>
    private bool OutOfReach(ToolOf kind, HandTool held)
    {
        if (!_posed || held.Where != ToolPlace.Ice || held.Moving)
        {
            return false;
        }
        var shoulder = _shoulders[held.Side < 0 ? 0 : 1];
        var wanted = _wanted[kind];
        return wanted.Y < shoulder.Y && wanted.DistanceTo(shoulder) >= Arm;
    }

    /// <summary>A tool's pick is coming out of the ice where it was last seen in it, which stays where
    /// it is in the world as the body moves on.</summary>
    private void LeftBehind(ToolOf kind)
    {
        _leaving[kind] = _inWorld[kind];
        _leavingInto[kind] = _intoWorld[kind];
    }

    /// <summary>A tool's pick that struck the ice this frame, or came out of it: along its blade, as
    /// the tool rests in the ice at that pick once the weight is on it, which is where it's drawn while
    /// the pick is in.</summary>
    private void Tell(ToolOf kind)
    {
        var held = _tools[kind];
        var struck = held.Hit ? held.InIce : null;
        var pulled = held.PulledOut;
        if (struck is null && pulled is null)
        {
            return;
        }
        if (held.Settled(Wall, struck is null) is not { } pose)
        {
            return;
        }
        var (grip, turn) = pose;
        var shape = ShapeOf(kind);
        V3 InWorld(double x, double y) => _root.Point(new V3(x, y - shape.Grip, 0).Rotated(turn) + grip);
        var blade = new Blade(InWorld(shape.BladeX, shape.BladeY), InWorld(shape.TipX, shape.TipY), _root.TurnedWay(new V3(0, 0, 1).Rotated(turn)));
        _strikes.Add(new Strike(kind, blade, struck is not null, struck?.Poor ?? false));
    }
}

/// <summary>A posed figure as the tools read it (<see cref="IToolBody"/>): its hands, forearms and
/// shoulders in its own frame, as today's figure gives them.</summary>
public sealed class FigureBody(FigurePose pose) : IToolBody
{
    public V3 Hand(int side) => pose.Root.Inverse().Point(pose.Hand(side));

    public (V3 Elbow, V3 Wrist) Forearm(int side) => (
        pose.Rig.Places[side == 0 ? ClimberRig.ForearmL : ClimberRig.ForearmR],
        pose.Rig.Places[side == 0 ? ClimberRig.HandL : ClimberRig.HandR]);

    public V3 Shoulder(int side) => pose.Rig.Places[side == 0 ? ClimberRig.UpperArmL : ClimberRig.UpperArmR];
}
