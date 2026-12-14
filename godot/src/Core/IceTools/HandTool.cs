using System;
using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.IceTools;

/// <summary>Which of a climber's ice tools: the ice axe every climber carries, or the technical tool
/// a second pick is.</summary>
public enum ToolOf { Axe, Tool }

/// <summary>Where a tool is: strapped to the pack, in the hand, or in the ice.</summary>
public enum ToolPlace { Pack, Hand, Ice }

/// <summary>A tool's shape in its own frame, the spike's point at the origin, the shaft up <c>+y</c>
/// and the pick out along <c>+x</c>, its teeth curving down: how far up the shaft the hand closes on
/// it, where the pick's point is, and a point down the middle of its blade five centimetres back
/// from that, the line from it to the point the way the blade goes into the ice, in metres.</summary>
public sealed record ToolShape(double Grip, double TipX, double TipY, double BladeX, double BladeY);

/// <summary>A tool's place in the climber's own frame (<c>x</c> to their right, <c>y</c> up,
/// <c>z</c> behind them): where its grip is, and the turn that takes its own frame into the
/// climber's.</summary>
public readonly record struct ToolPose(V3 Grip, Quat Turn);

/// <summary>Where a tool's pick is in the ice, in the climber's frame, whether it bites poorly, and
/// the way into the ice there, a length of 1: into a face in front of the climber unless it says,
/// as down into the ground over a face's lip.</summary>
public sealed class PickSeen(V3 at, bool poor, V3? into = null)
{
    public V3 At { get; set; } = at;

    public bool Poor { get; } = poor;

    public V3? Into { get; set; } = into;

    /// <summary>A pick of its own, apart from this one, whose point may move on.</summary>
    public PickSeen Copy() => new(At, Poor, Into);
}

/// <summary>
/// One of a climber's ice tools in one of their hands, as the picture moves it (#344, today's
/// <c>HandTool</c>): strapped to the pack, the hand reaching back over the shoulder for it; drawn off
/// it; cocked behind the head and swung into the ice, the head whipping through as the wrist flicks,
/// shuddering as the pick bites, and sinking a little as the weight comes onto it; out of a pick the
/// way a climber takes one out, the handle lifted so the teeth let go, rocked up and down to work it
/// loose, and the pick drawn back out along its curve, all at the pick it's leaving; carried in the
/// hand; and strapped on again, the hand going back to the body. Each move is a run of phases keyed
/// on the climber as they are each frame, so a tool on its way into a pick lands on it however the
/// body moves meanwhile, and a move cut short goes on from where the tool was. Pure, for the tests.
/// </summary>
public sealed class HandTool(ToolOf kind, int side, ToolShape shape)
{
    /// <summary>What a tool's moves go through: off the pack over the shoulder; levered, rocked loose
    /// and pulled out of the ice; cocked behind the head, struck in, biting and taking the weight;
    /// carried in the hand; and lifted back over the shoulder onto the pack.</summary>
    public enum Phase { Reach, Draw, Lever, Rock, Pull, Cock, Strike, Bite, Settle, Carry, Lift, Stow }

    /// <summary>A tool's place as its moves key it: its grip, in the climber's frame; how far its
    /// shaft is pitched forward from upright, about their right, in radians, its head going over
    /// towards the ice as it grows; and how far its head is turned out to its hand's side.</summary>
    private readonly record struct Key(V3 Grip, double Pitch, double Splay);

    public readonly record struct Step(Phase Phase, double Seconds);

    /// <summary>A move under way: its steps, how long it has run, the key it began from, and where it
    /// leaves the tool.</summary>
    private sealed class Move(Step[] steps, Key? start, ToolPlace ends)
    {
        public Step[] Steps { get; } = steps;

        public double Time { get; set; }

        public Key? Start { get; set; } = start;

        public ToolPlace Ends { get; } = ends;
    }

    /// <summary>How long each phase takes, in seconds.</summary>
    private static readonly Dictionary<Phase, double> Seconds = new()
    {
        [Phase.Reach] = 0.16,
        [Phase.Draw] = 0.2,
        [Phase.Lever] = 0.07,
        [Phase.Rock] = 0.12,
        [Phase.Pull] = 0.1,
        [Phase.Cock] = 0.15,
        [Phase.Strike] = 0.11,
        [Phase.Bite] = 0.13,
        [Phase.Settle] = 0.16,
        [Phase.Carry] = 0.22,
        [Phase.Lift] = 0.18,
        [Phase.Stow] = 0.18,
    };

    /// <summary>The cock after a draw off the pack, which comes up over the shoulder most of the way;
    /// and the one from the hand, which comes all the way up from beside the hip as the climber stands
    /// up on their front points under it (#372).</summary>
    private const double QuickCock = 0.09;
    public const double FullCock = 0.28;

    /// <summary>Held ready in the hand: the grip beside the hip, a little forward, the shaft pitched
    /// forward and the head turned out a little, the pick ahead.</summary>
    private static readonly Key Carried = new(new V3(0.26, 1.05, -0.2), 0.35, 0.18);

    /// <summary>Cocked to swing: the hand up over the shoulder and just outside it, so in the
    /// climber's own view the sleeve stays at the side as the tool comes over (#372), the head
    /// dropped back behind the neck.</summary>
    private static readonly Key Cocked = new(new V3(0.24, 1.8, 0.1), -1.95, 0.05);

    /// <summary>Coming off the pack over the shoulder, its head trailing down the back; the hand
    /// reaching back for it there.</summary>
    private static readonly Key Drawn = new(new V3(0.14, 1.62, 0.17), -2.75, 0);

    /// <summary>In the ice: how far the shaft is pitched over, its grip out from the ice under its
    /// head, and how much less a pick that bites poorly hangs; how far a sound pick's point goes into
    /// the ice, and a poor one's.</summary>
    private const double Hang = 0.2;
    private const double PoorHang = 0.06;
    private const double Deep = 0.022;
    private const double Shallow = 0.006;

    /// <summary>Out of the ice: the handle lifted towards the ice about the pick's point, so its teeth
    /// let go; rocked up and down about it, twice, backing out a little each time; then the head
    /// turned back about the hand and the tool drawn back from the ice, the pick coming out along its
    /// curve. Radians and metres.</summary>
    private const double LeverTurn = -0.13;
    private const double RockTurn = 0.07;
    private const double RockTimes = 2;
    private const double RockOut = 0.012;
    private const double PullBack = 0.09;
    private const double PullTurn = -0.5;

    /// <summary>The shaft's shudder as the pick strikes: how far, how many times a second, how fast it
    /// dies; and how much harder brittle ice that bites poorly shakes it.</summary>
    private const double ShudderRadians = 0.05;
    private const double ShudderHz = 17;
    private const double ShudderSeconds = 0.05;
    private const double ShudderPoor = 1.7;

    /// <summary>How much further the shaft swings in under its head, and its point goes in, as the
    /// climber's weight comes onto a pick: the teeth bedding in.</summary>
    private const double SagTurn = 0.035;
    private const double SagDeeper = 0.003;

    /// <summary>How the strike goes: the hand's way slowing to its end, the shaft's turn gathering
    /// speed, so the head whips through.</summary>
    private const double Whip = 3.2;

    /// <summary>A pick to key on before any's known: above the right shoulder.</summary>
    private static readonly PickSeen Somewhere = new(new V3(0.2, 1.9, -0.34), false);

    private static readonly V3 Right = new(1, 0, 0);
    private static readonly V3 Up = new(0, 1, 0);
    private static readonly V3 Forward = new(0, 0, 1);
    private static readonly Quat Quarter = Quat.FromAxisAngle(Up, Math.PI / 2);

    /// <summary>Out of the ice: levered, rocked loose and pulled back.</summary>
    private static readonly Step[] Out = [StepOf(Phase.Lever), StepOf(Phase.Rock), StepOf(Phase.Pull)];

    private ToolPlace _place = ToolPlace.Pack;
    private PickSeen? _pick;
    /// <summary>The pick it's coming out of, while it does.</summary>
    private PickSeen? _leaving;
    private Move? _move;
    /// <summary>How it was keyed last frame: where a move that cuts in begins.</summary>
    private Key? _last;
    /// <summary>Whether its pick went in this frame, or came out; and how far the climber's weight is
    /// on it, 0 to 1.</summary>
    private bool _struck;
    private bool _freed;
    private double _load;

    public ToolOf Kind { get; } = kind;

    /// <summary>The hand it's in: the left, −1, or the right, 1.</summary>
    public int Side { get; set; } = side;

    public ToolShape Shape { get; } = shape;

    /// <summary>Where it is, or where its move takes it.</summary>
    public ToolPlace Where => _move?.Ends ?? _place;

    /// <summary>Whether it's shown: off the pack, or on its way off it or onto it in the hand.</summary>
    public bool Shown
    {
        get
        {
            if (_move is null)
            {
                return _place != ToolPlace.Pack;
            }
            var phase = PhaseAt(_move).Step.Phase;
            return phase is not (Phase.Reach or Phase.Stow);
        }
    }

    /// <summary>Whether a move is under way.</summary>
    public bool Moving => _move is not null;

    /// <summary>Whether its pick went into the ice this frame.</summary>
    public bool Hit => _struck;

    /// <summary>The pick it came out of this frame, rocked loose, or none.</summary>
    public PickSeen? PulledOut => _freed ? _leaving : null;

    /// <summary>The phase its move is in, or none with no move: for the tests.</summary>
    public Phase? Now => _move is null ? null : PhaseAt(_move).Step.Phase;

    /// <summary>How much the hand is on it, 0 to 1: none while it's strapped to the pack, all of it in
    /// the hand or in the ice, and between while the hand reaches back over the shoulder for it on the
    /// pack, or comes away once it's strapped on again.</summary>
    public double Holding
    {
        get
        {
            if (_move is null)
            {
                return _place == ToolPlace.Pack ? 0 : 1;
            }
            var (_, share, _, step) = PhaseAt(_move);
            return step.Phase switch
            {
                Phase.Reach => Smooth(share),
                Phase.Stow => 1 - Smooth(share),
                _ => 1,
            };
        }
    }

    /// <summary>How far the climber's weight is coming onto it as it settles in the ice, 0 to 1.</summary>
    public double Loading => _load;

    /// <summary>How much it's held where its pick is rather than where the hand is, 0 to 1: all of it
    /// in the ice, its head whipping in over the strike, none in the hand.</summary>
    public double Pinned
    {
        get
        {
            if (_move is null)
            {
                return _place == ToolPlace.Ice ? 1 : 0;
            }
            var (_, share, _, step) = PhaseAt(_move);
            return step.Phase switch
            {
                Phase.Strike => Math.Pow(share, Whip),
                Phase.Bite or Phase.Settle or Phase.Lever or Phase.Rock => 1,
                Phase.Pull => 1 - Smooth(share),
                _ => 0,
            };
        }
    }

    /// <summary>How far up on their front points the climber is for its swing, 0 to 1 (#372): rising
    /// as its pick comes out of the ice and it's cocked, all the way as it strikes, and sinking back
    /// onto the tools as the new pick bites and takes their weight. None off a swing.</summary>
    public double Swinging
    {
        get
        {
            var move = _move;
            var striking = move is null ? -1 : Array.FindIndex(move.Steps, step => step.Phase == Phase.Strike);
            if (move is null || move.Ends != ToolPlace.Ice || striking < 0)
            {
                return 0;
            }
            var from = Until(move.Steps, striking - 1);
            var struck = Until(move.Steps, striking);
            var end = Until(move.Steps, move.Steps.Length - 1);
            if (move.Time < from)
            {
                return Smooth(move.Time / Math.Max(from, 1e-6));
            }
            if (move.Time < struck)
            {
                return 1;
            }
            return 1 - Smooth((move.Time - struck) / Math.Max(end - struck, 1e-6));
        }
    }

    /// <summary>The pick it's in, or on its way into.</summary>
    public PickSeen? InIce => Where == ToolPlace.Ice ? _pick : null;

    /// <summary>Swung into a pick: off the pack, out of the pick it was in, or from the hand. A swing on
    /// its way that hasn't struck yet goes on to the new pick.</summary>
    public void SwingTo(PickSeen pick)
    {
        var move = _move;
        var striking = move is null ? -1 : Array.FindIndex(move.Steps, step => step.Phase == Phase.Strike);
        if (move is not null && move.Ends == ToolPlace.Ice && striking >= 0 && move.Time < Until(move.Steps, striking))
        {
            _pick = pick;
            return;
        }
        var steps = new List<Step>();
        if (Where == ToolPlace.Pack)
        {
            steps.AddRange([StepOf(Phase.Reach), StepOf(Phase.Draw), new Step(Phase.Cock, QuickCock)]);
        }
        else if (Where == ToolPlace.Ice)
        {
            _leaving = _pick?.Copy();
            steps.AddRange(Out);
            steps.Add(StepOf(Phase.Cock));
        }
        else
        {
            steps.Add(new Step(Phase.Cock, FullCock));
        }
        steps.AddRange([StepOf(Phase.Strike), StepOf(Phase.Bite), StepOf(Phase.Settle)]);
        Begin([.. steps], ToolPlace.Ice);
        _pick = pick;
    }

    /// <summary>Its pick in the ice where it is now, a little moved as the body does: no swing.</summary>
    public void StayIn(PickSeen pick)
    {
        if (Where == ToolPlace.Ice)
        {
            _pick = pick;
        }
    }

    /// <summary>Out of the ice into the hand, its pick gone from the ice without a swing: levered out.</summary>
    public void Release()
    {
        if (Where != ToolPlace.Ice)
        {
            return;
        }
        _leaving = _pick?.Copy();
        Begin([.. Out, StepOf(Phase.Carry)], ToolPlace.Hand);
    }

    /// <summary>The pick it's coming out of, where it is now, and the way into the ice there, a little
    /// moved and turned as the body does.</summary>
    public void LeaveFrom(V3 at, V3? into = null)
    {
        if (_leaving is null)
        {
            return;
        }
        _leaving.At = at;
        if (into is { } way && _leaving.Into is not null)
        {
            _leaving.Into = way;
        }
    }

    /// <summary>Off the pack into the hand, ready.</summary>
    public void Draw()
    {
        if (Where != ToolPlace.Pack)
        {
            return;
        }
        Begin([StepOf(Phase.Reach), StepOf(Phase.Draw), StepOf(Phase.Carry)], ToolPlace.Hand);
    }

    /// <summary>Back onto the pack from the hand.</summary>
    public void Stow()
    {
        if (Where != ToolPlace.Hand)
        {
            return;
        }
        Begin([StepOf(Phase.Lift), StepOf(Phase.Stow)], ToolPlace.Pack);
    }

    /// <summary><paramref name="seconds"/> on: its move run on.</summary>
    public void Advance(double seconds)
    {
        _struck = false;
        _freed = false;
        var move = _move;
        if (move is null)
        {
            return;
        }
        var before = move.Time;
        move.Time += seconds;
        bool Passed(Phase phase)
        {
            var index = Array.FindIndex(move.Steps, step => step.Phase == phase);
            var end = index < 0 ? double.PositiveInfinity : Until(move.Steps, index);
            return before < end && move.Time >= end;
        }
        _struck = Passed(Phase.Strike);
        // Rocked loose, the pick comes out of the ice.
        _freed = Passed(Phase.Rock);
        if (move.Time >= Until(move.Steps, move.Steps.Length - 1))
        {
            _place = move.Ends;
            _move = null;
        }
    }

    /// <summary>
    /// Where it is this frame, in the climber's frame: its pose, or none on the pack, where the hand
    /// holds nothing. <paramref name="wall"/> is the way into the ice in front of the climber, a length
    /// of 1. Its pick in the ice is where it was last told it is.
    /// </summary>
    public ToolPose? Pose(V3 wall)
    {
        var move = _move;
        Key key;
        _load = 0;
        if (move is null)
        {
            key = Rest(wall);
        }
        else
        {
            var (index, share, time, _) = PhaseAt(move);
            var step = index < move.Steps.Length ? move.Steps[index] : StepOf(Phase.Settle);
            var start = move.Start ?? _last ?? Rest(wall);
            move.Start = start;
            var from = index - 1 >= 0 ? KeyOf(move.Steps[index - 1].Phase, wall) : start;
            var shudder = step.Phase == Phase.Bite
                ? ShudderRadians * (_pick?.Poor == true ? ShudderPoor : 1) * Math.Exp(-time / ShudderSeconds) * Math.Sin(2 * Math.PI * ShudderHz * time)
                : 0;
            var to = KeyOf(step.Phase, wall, shudder, share);
            key = step.Phase is Phase.Bite or Phase.Rock ? to : Mix(from, to, share, step.Phase);
            if (step.Phase == Phase.Bite)
            {
                _load = Smooth(share);
            }
            else if (step.Phase == Phase.Settle)
            {
                _load = 1;
            }
        }
        _last = key;
        if (Holding <= 0)
        {
            return null;
        }
        return new ToolPose(key.Grip, TurnOf(key));
    }

    /// <summary>
    /// Where it rests in the ice once the climber's weight is on it, its teeth bedded in, in the
    /// climber's frame: at its pick, or at the one it's coming out of with <paramref name="leaving"/>;
    /// none with no such pick. Where the ice is cut is found along the blade there, where it stays
    /// while the pick is in.
    /// </summary>
    public ToolPose? Settled(V3 wall, bool leaving = false)
    {
        var pick = leaving ? _leaving : _pick;
        if (pick is null)
        {
            return null;
        }
        var key = Planted(wall, pick, SagTurn, SagDeeper);
        return new ToolPose(key.Grip, TurnOf(key));
    }

    /// <summary>Where it rests with no move: in the ice at its pick, in the hand ready, or on the
    /// pack, the hand reaching back to it.</summary>
    private Key Rest(V3 wall) =>
        KeyOf(_place == ToolPlace.Ice ? Phase.Settle : _place == ToolPlace.Hand ? Phase.Carry : Phase.Reach, wall);

    /// <summary>The key a phase ends on: <paramref name="shudder"/> is how far the shaft is shaken off
    /// it as it bites, and <paramref name="share"/> how far through the phase it is, for a rock, which
    /// is keyed all the way through.</summary>
    private Key KeyOf(Phase phase, V3 wall, double shudder = 0, double share = 1)
    {
        switch (phase)
        {
            case Phase.Reach:
            case Phase.Stow:
            case Phase.Draw:
            case Phase.Lift:
                return Sided(Drawn);
            case Phase.Cock:
                return Sided(Cocked);
            case Phase.Carry:
                return Sided(Carried);
            case Phase.Lever:
                return Planted(wall, _leaving, LeverTurn);
            case Phase.Rock:
            {
                // Up and down about the pick's point, backing out of the ice as it loosens.
                var rocking = Math.Sin(2 * Math.PI * RockTimes * share) * RockTurn;
                return Planted(wall, _leaving, LeverTurn + rocking, -RockOut * share);
            }
            case Phase.Pull:
            {
                var loose = Planted(wall, _leaving, LeverTurn, -RockOut);
                return new Key(loose.Grip + (_leaving?.Into ?? wall) * -PullBack, loose.Pitch + PullTurn, loose.Splay);
            }
            case Phase.Strike:
            case Phase.Bite:
                return Planted(wall, _pick, shudder);
            default:
                return Planted(wall, _pick, SagTurn, SagDeeper);
        }
    }

    /// <summary>A key for the hand on its side: the left's mirrors the right's.</summary>
    private Key Sided(Key key) => key with { Grip = key.Grip with { X = key.Grip.X * Side } };

    /// <summary>In the ice at a pick: the pick's point a little into the ice, the shaft hanging under
    /// its head, out from the ice at the grip, and where the grip is for that; turned
    /// <paramref name="turn"/> further about the point, and the point <paramref name="deeper"/> further
    /// in. All of it turned down with the ice: into a face in front of the climber as it is, into the
    /// ground over a face's lip a right angle further, the shaft lying back over it towards them.</summary>
    private Key Planted(V3 wall, PickSeen? at, double turn, double deeper = 0)
    {
        var pick = at ?? _pick ?? Somewhere;
        var into = pick.Into ?? wall;
        var pitch = (pick.Poor ? PoorHang : Hang) + Tilt(into) + turn;
        var key = new Key(V3.Zero, pitch, 0);
        var tip = pick.At + into * ((pick.Poor ? Shallow : Deep) + deeper);
        // From the pick's point back down to the grip, in the tool's own frame, turned.
        var back = new V3(Shape.TipX, Shape.TipY - Shape.Grip, 0).Rotated(TurnOf(key));
        return key with { Grip = tip - back };
    }

    /// <summary>How far the way into the ice at a pick is turned down from straight ahead of the
    /// climber, about their right, in radians: none into a face in front of them, a right angle into
    /// the ground over its lip.</summary>
    private static double Tilt(V3 into) => Math.Atan2(-into.Y, -into.Z);

    /// <summary>The tool's frame in the climber's for a key: its pick ahead of them and its shaft up,
    /// then pitched over about their right and its head turned out to its side.</summary>
    private Quat TurnOf(Key key) =>
        Quat.FromAxisAngle(Forward, -key.Splay * Side) * Quat.FromAxisAngle(Right, -key.Pitch) * Quarter;

    private void Begin(Step[] steps, ToolPlace ends) => _move = new Move(steps, _last, ends);

    private static Step StepOf(Phase phase) => new(phase, Seconds[phase]);

    /// <summary>When a move's step <paramref name="index"/> ends, from its start.</summary>
    private static double Until(Step[] steps, int index)
    {
        var time = 0.0;
        for (var step = 0; step <= index && step < steps.Length; step++)
        {
            time += steps[step].Seconds;
        }
        return time;
    }

    /// <summary>Which step a move is in, how far through it, and how long it has been in it.</summary>
    private static (int Index, double Share, double Into, Step Step) PhaseAt(Move move)
    {
        var start = 0.0;
        for (var index = 0; index < move.Steps.Length; index++)
        {
            var step = move.Steps[index];
            if (move.Time < start + step.Seconds || index == move.Steps.Length - 1)
            {
                var into = Math.Max(move.Time - start, 0);
                return (index, Math.Min(into / step.Seconds, 1), into, step);
            }
            start += step.Seconds;
        }
        return (0, 1, 0, move.Steps.Length > 0 ? move.Steps[0] : StepOf(Phase.Carry));
    }

    /// <summary>Between two keys: the strike's hand slowing to its end and its shaft gathering speed,
    /// so the head whips through; any other phase eased at both ends.</summary>
    private static Key Mix(Key from, Key to, double share, Phase phase)
    {
        var way = phase == Phase.Strike ? 1 - Math.Pow(1 - share, Whip) : Smooth(share);
        var turn = phase == Phase.Strike ? Math.Pow(share, Whip) : Smooth(share);
        return new Key(from.Grip.Lerp(to.Grip, way), from.Pitch + (to.Pitch - from.Pitch) * turn, from.Splay + (to.Splay - from.Splay) * turn);
    }

    public static double Smooth(double share)
    {
        var clamped = Math.Clamp(share, 0, 1);
        return clamped * clamped * (3 - 2 * clamped);
    }
}
