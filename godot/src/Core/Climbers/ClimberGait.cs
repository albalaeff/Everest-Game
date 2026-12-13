using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>How a climber is moving, as the picture poses them: on their feet on the ground;
/// across a ladder laid over a crevasse; up or down one that stands against a wall, or a face of
/// ice on its rope; on a face of ice on their tools and front points; hanging on their rope; or
/// down, lying where they came to rest.</summary>
public enum GaitMode
{
    Ground,
    Across,
    Upright,
    Ice,
    Hanging,
    Down,
}

/// <summary>What a frame tells the gait: how far the climber went since the last one, forwards
/// positive, in metres; how long the frame was; how they're moving; how high the ground is
/// <c>ahead</c> metres in front of them, over the ground under them; how far a boot sinks into what
/// it comes down on there; where each hand has something to hold, or nothing, so it swings; and on
/// a face of ice, how far up on their front points they are, 0 hanging back to 1 standing.</summary>
public sealed record GaitFrame(
    double Metres,
    double Seconds,
    GaitMode Mode,
    Func<double, double> Ground,
    Func<double, double>? Sink = null,
    Pair<Hold?>? Holds = null,
    double? Standing = null);

/// <summary>
/// A climber's steps, made from how far they've gone (#403, today's <c>ClimberGait</c>). The
/// physics moves a climber as a point; the picture gives the point legs: a stride is so many
/// metres long, so the feet come down as often as the ground goes by, and a foot on the ground
/// stays where it was put until it's lifted, on the flat, on a slope and across a ladder's rungs
/// alike. In soft snow a boot sinks in where it's put, the body with it, and is pulled up out of
/// its hole and over the snow; each boot put down is told (<see cref="Landed"/>).
/// </summary>
public sealed class ClimberGait
{
    /// <summary>A body 1.78 m tall in its boots: the hips over the soles standing, the knees a
    /// little bent under the pack, the ankle over the sole, and how far apart the hips' joints are.</summary>
    public const double Hips = 0.99;
    public const double Ankle = 0.1;
    public const double HipWidth = 0.1;

    /// <summary>How far in front of the ankle the middle of the boot's sole is, in metres.</summary>
    public const double Sole = 0.044;

    /// <summary>How far the hips sink as the weight passes from one foot to the other.</summary>
    private const double SinkDown = 0.045;

    /// <summary>How long a step is, in metres, by how they're moving.</summary>
    private static double Step(GaitMode mode) => mode switch
    {
        GaitMode.Across => 0.56,
        GaitMode.Upright => 0.28,
        GaitMode.Ice => 0.22,
        _ => 0.5,
    };

    /// <summary>On the ice: how far in front of the ankle a boot's front points are in the ice, how
    /// far it's pulled back off it to be kicked in again, how far the body sinks onto a boot kicked
    /// in, and how fast it rises off it again, a second.</summary>
    private const double KickReach = -0.14;
    private const double KickBack = 0.11;
    private const double KickSink = 0.022;
    private const double KickRise = 9;

    /// <summary>On the ice, hanging back on the tools and up on the front points: the hips, how far
    /// the trunk leans forward, and how far out to the side the knees go.</summary>
    private static readonly (double HipsY, double HipsZ, double Lean, double Knees) Hang = (0.72, 0.16, -0.45, 0.75);
    private static readonly (double HipsY, double HipsZ, double Lean, double Knees) Up = (0.93, 0.02, -0.2, 0.4);

    /// <summary>How fast a climber on the ice stands up on their front points, and sinks back onto
    /// the tools, at the most, as a share of the way a second.</summary>
    private const double StandUp = 3.5;
    private const double StandDown = 2;

    /// <summary>How long the hips and the trunk take to go onto a face of ice or off it, in seconds.</summary>
    private const double Onto = 0.4;

    /// <summary>How high a boot is lifted in a step, and how fast a walk starts and stops, a second.</summary>
    private const double Lift = 0.13;
    private const double Ease = 7;

    private static readonly int[] None = [];

    private double _phase;
    private double _pace;
    private double _raised = 1;
    private GaitMode? _mode;
    private (V3 Hips, double Lean)? _last;
    private (V3 Hips, double Lean)? _from;
    private double _since;

    /// <summary>The boots put down in the last step, 0 the left and 1 the right.</summary>
    public IReadOnlyList<int> Landed { get; private set; } = None;

    /// <summary>The body a frame later.</summary>
    public Stance Next(GaitFrame frame) => OntoFace(frame, Posed(frame));

    /// <summary>How a climber on a face of ice holds their body, <paramref name="raised"/> from
    /// hanging back on straight arms, 0, to up on their front points, 1, eased between the two.</summary>
    public static (V3 Hips, double Lean, double Knees) OnIce(double raised)
    {
        var share = Math.Clamp(raised, 0, 1);
        var eased = share * share * (3 - 2 * share);
        double Between(double from, double to) => from + (to - from) * eased;
        return (new V3(0, Between(Hang.HipsY, Up.HipsY), Between(Hang.HipsZ, Up.HipsZ)), Between(Hang.Lean, Up.Lean), Between(Hang.Knees, Up.Knees));
    }

    /// <summary>Onto a face of ice from how they stood, or off it onto their feet: the hips and the
    /// trunk go from how they were to the stance over a moment, not in a frame.</summary>
    private Stance OntoFace(GaitFrame frame, Stance stance)
    {
        var before = _mode;
        _mode = frame.Mode;
        if (before is { } was && was != frame.Mode && (was == GaitMode.Ice || frame.Mode == GaitMode.Ice))
        {
            _from = _last;
            _since = 0;
        }
        var drawn = stance;
        if (_from is { } from)
        {
            _since += frame.Seconds;
            var share = Math.Min(_since / Onto, 1);
            var eased = share * share * (3 - 2 * share);
            drawn = stance with { Hips = from.Hips.Lerp(stance.Hips, eased), Lean = from.Lean + (stance.Lean - from.Lean) * eased };
            if (share >= 1)
            {
                _from = null;
            }
        }
        _last = (drawn.Hips, drawn.Lean);
        return drawn;
    }

    private Stance Posed(GaitFrame frame)
    {
        var (metres, seconds, mode, ground) = (frame.Metres, frame.Seconds, frame.Mode, frame.Ground);
        var stride = Step(mode);
        var before = _phase;
        var advance = metres / (2 * stride);
        _phase = ((_phase + advance) % 1 + 1) % 1;
        var moving = Math.Abs(metres) > 1e-5 ? 1 : 0;
        var onFeet = mode != GaitMode.Hanging && mode != GaitMode.Down;
        Landed = moving == 1 && onFeet ? PutDown(before, advance) : None;
        _pace += (moving - _pace) * Math.Min(seconds * Ease, 1);
        var (phase, pace) = (_phase, _pace);
        if (mode == GaitMode.Ice)
        {
            return OnTheIce(stride, metres, seconds, frame.Holds, frame.Standing ?? 0);
        }
        // Off the ice they stand, and come onto it from standing.
        _raised = 1;
        if (mode == GaitMode.Upright)
        {
            return Uprights(stride, frame.Holds);
        }
        if (mode == GaitMode.Hanging)
        {
            return Hanging(seconds, frame.Holds);
        }
        var across = mode == GaitMode.Across;
        var feet = new (double Ahead, double Lift, double Under, double Tip)[2];
        for (var foot = 0; foot < 2; foot++)
        {
            var own = (phase + foot * 0.5) % 1;
            var planted = own < 0.5;
            var swing = (own - 0.5) / 0.5;
            var eased = swing * swing * (3 - 2 * swing);
            var ahead = (planted ? 0.5 - 2 * own : eased - 0.5) * stride * pace;
            var raised = planted ? 0 : Math.Sin(Math.PI * swing) * pace;
            // Sunk into soft snow, a boot is pulled up out of its hole first: it clears the snow
            // by as much as it clears hard ground.
            var deep = Math.Max(frame.Sink?.Invoke(ahead) ?? 0, 0);
            var lift = raised * (Lift + deep);
            var under = Math.Clamp(ground(ahead), -0.4, 0.4) - deep;
            feet[foot] = (ahead, lift, under, raised * Lift);
        }
        var low = Math.Min(feet[0].Under, feet[1].Under);
        var high = Math.Max(feet[0].Under, feet[1].Under);
        var dip = SinkDown * pace * (0.5 + 0.5 * Math.Cos(4 * Math.PI * phase));
        var crouch = across ? 0.07 : 0;
        var hips = new V3(0.018 * pace * Math.Sin(2 * Math.PI * phase), Hips + low + 0.35 * (high - low) - dip - crouch, 0);
        var slope = Math.Atan2(ground(0.4) - ground(-0.4), 0.8);
        V3 AnkleOf(int foot) => new(
            (foot == 0 ? -1 : 1) * (across ? 0.12 : HipWidth + 0.01),
            feet[foot].Under + feet[foot].Lift + Ankle,
            -feet[foot].Ahead);
        double Toe(int foot) => -slope * 0.8 + feet[foot].Tip * 2.2;
        var lean = (across ? 0.24 : 0.07 + 0.09 * pace) + Math.Max(slope, 0) * 0.35;
        V3 Swing(int foot)
        {
            var side = foot == 0 ? -1 : 1;
            // An arm swings with the other leg, the elbow a little bent.
            var forward = Math.Sin(2 * Math.PI * (phase + foot * 0.5)) * 0.15 * pace;
            return across
                ? new V3(side * 0.4, hips.Y + 0.06, -0.16)
                : new V3(side * 0.29, hips.Y - 0.1 + Math.Abs(forward) * 0.25, -0.05 - forward);
        }
        return new Stance(
            hips,
            lean,
            0.06 * pace * Math.Sin(2 * Math.PI * phase),
            new Pair<V3>(AnkleOf(0), AnkleOf(1)),
            new Pair<double>(Toe(0), Toe(1)),
            new Pair<Hold>(Held(frame.Holds?.Left, Swing(0)), Held(frame.Holds?.Right, Swing(1))),
            phase,
            pace);
    }

    /// <summary>The boots put down as a stride goes on from <paramref name="before"/> by
    /// <paramref name="advance"/> of a stride, 0 the left and 1 the right.</summary>
    private static IReadOnlyList<int> PutDown(double before, double advance)
    {
        var down = new List<int>(2);
        for (var foot = 0; foot < 2; foot++)
        {
            var own = before + foot * 0.5;
            // Forwards, a boot comes down as its own phase comes round to 0; back, as it falls to 0.5.
            var landed = advance > 0
                ? Math.Floor(own + advance) > Math.Floor(own)
                : Math.Floor(own - 0.5) > Math.Floor(own + advance - 0.5);
            if (landed)
            {
                down.Add(foot);
            }
        }
        return down.Count == 0 ? None : down;
    }

    /// <summary>On a ladder up a wall, or on a face: the boots on the rungs a step apart, the hands
    /// on the rails above, each moving up as its side's turn comes.</summary>
    private Stance Uprights(double stride, Pair<Hold?>? holds)
    {
        var (phase, pace) = (_phase, _pace);
        double Rung(int foot)
        {
            var own = (phase + foot * 0.5) % 1;
            return own < 0.5 ? (0.5 - 2 * own) * stride : ((own - 0.5) / 0.5 * 2 - 1) * 0.5 * stride;
        }
        V3 AnkleOf(int foot) => new((foot == 0 ? -1 : 1) * 0.11, Ankle + 0.14 + Rung(foot) * pace, -0.3);
        V3 Wrist(int foot) => new((foot == 0 ? -1 : 1) * 0.19, 1.52 + Rung(1 - foot) * pace, -0.36);
        return new Stance(
            new V3(0, Hips - 0.06, 0.06),
            0.16,
            0,
            new Pair<V3>(AnkleOf(0), AnkleOf(1)),
            new Pair<double>(0.25, 0.25),
            new Pair<Hold>(Held(holds?.Left, Wrist(0)), Held(holds?.Right, Wrist(1))),
            phase,
            pace);
    }

    /// <summary>On a face of ice on the front points: a boot stays where it was kicked in while the
    /// body goes up over it, and the other, its turn come, is pulled back off the ice, lifted and
    /// kicked in a step higher, the body sinking a little onto it as its points bite. At rest they
    /// hang back from the tools on straight arms; to swing a tool in or step up under one, they stand
    /// up to the ice over a moment, and sink back onto the tools after, slower.</summary>
    private Stance OnTheIce(double stride, double metres, double seconds, Pair<Hold?>? holds, double standing)
    {
        var (phase, pace) = (_phase, _pace);
        double Own(int foot) => (phase + foot * 0.5) % 1;
        double Rung(int foot)
        {
            var at = Own(foot);
            return at < 0.5 ? (0.5 - 2 * at) * stride : ((at - 0.5) / 0.5 * 2 - 1) * 0.5 * stride;
        }
        // Its swing's share, in the upper half of its cycle, or none while it's planted.
        double Swing(int foot) => Own(foot) < 0.5 ? -1 : (Own(foot) - 0.5) / 0.5;
        V3 AnkleOf(int foot)
        {
            var share = Swing(foot);
            // Pulled back as it lifts, and driven in again over the end of its swing.
            var off = share < 0 ? 0 : Math.Sin(Math.PI * Math.Min(share / 0.85, 1)) * KickBack * pace;
            return new V3((foot == 0 ? -1 : 1) * 0.12, Ankle + 0.05 + Rung(foot) * pace, KickReach + off);
        }
        double Toe(int foot)
        {
            var share = Swing(foot);
            return share < 0 ? 0.04 : 0.04 - 0.3 * Math.Sin(Math.PI * share) * pace;
        }
        // A boot kicked in takes the weight: the body sinks onto it and rises again.
        var landed = Math.Min(Own(0), Own(1));
        var kicked = Math.Abs(metres) > 1e-5 ? Math.Exp(-landed * stride * KickRise * 6) : 0;
        var dip = KickSink * pace * kicked;
        V3 Wrist(int foot) => new((foot == 0 ? -1 : 1) * 0.24, 1.62, -0.3);
        // Up on the front points while the feet go up, or a tool is swung; hanging back otherwise.
        var wanted = Math.Max(standing, pace);
        _raised = wanted > _raised ? Math.Min(_raised + StandUp * seconds, wanted) : Math.Max(_raised - StandDown * seconds, wanted);
        var body = OnIce(_raised);
        var wide = body.Knees;
        V3 Knee(int foot) => new((foot == 0 ? -1 : 1) * wide, 0, -Math.Sqrt(1 - wide * wide));
        return new Stance(
            body.Hips with { Y = body.Hips.Y - dip },
            body.Lean,
            0,
            new Pair<V3>(AnkleOf(0), AnkleOf(1)),
            new Pair<double>(Toe(0), Toe(1)),
            new Pair<Hold>(Held(holds?.Left, Wrist(0)), Held(holds?.Right, Wrist(1))),
            phase,
            pace,
            new Pair<V3>(Knee(0), Knee(1)));
    }

    /// <summary>Where a wrist goes: to what it holds, all the way or the share of the way the hold
    /// says, from where it would be with nothing to hold.</summary>
    private static Hold Held(Hold? hold, V3 free)
    {
        if (hold is not { } held)
        {
            return free;
        }
        var share = held.Share ?? 1;
        if (share >= 1)
        {
            return held;
        }
        return new Hold(free.Lerp(held.At, share), held.Elbow);
    }

    /// <summary>Hanging on the rope: sat in the harness, the legs loose under them, the hands on
    /// the rope, where it is if the frame says.</summary>
    private Stance Hanging(double seconds, Pair<Hold?>? holds)
    {
        _phase = (_phase + seconds * 0.15) % 1;
        var sway = Math.Sin(2 * Math.PI * _phase) * 0.05;
        return new Stance(
            new V3(0, Hips, 0),
            -0.12,
            sway,
            new Pair<V3>(new V3(-0.13, 0.18, -0.22 + sway), new V3(0.13, 0.14, -0.3 - sway)),
            new Pair<double>(0.5, 0.5),
            new Pair<Hold>(Held(holds?.Left, new V3(-0.08, 1.62, -0.2)), Held(holds?.Right, new V3(0.08, 1.5, -0.22))),
            _phase,
            0);
    }
}
