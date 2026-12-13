using System;
using System.Collections.Generic;
using Everest.Core.Ropes;
using Everest.Simulation;

namespace Everest.Core.Ropework;

/// <summary>What a climber is doing with the rope this frame, as the physics has it (#329).</summary>
/// <param name="Seconds">The frame's seconds.</param>
/// <param name="First">Whether the jumar's cowstail is on a rope.</param>
/// <param name="Second">Whether the carabiner's is.</param>
/// <param name="Clipping">Which cowstail's carabiner is going onto a rope: the hand's at it.</param>
/// <param name="JumarHeld">Whether the hand slides the jumar.</param>
/// <param name="Lowering">Lowering down a face of ice on the rope, through the figure-8.</param>
/// <param name="Hanging">Hanging on the rope, after a slip.</param>
/// <param name="Hauling">On their feet, the haul held: pulling the rope in for whoever hangs on it.</param>
/// <param name="Downhill">Going down the route on their feet with a carabiner on the rope: a hand runs down it.</param>
/// <param name="HeldBack">Whether a rope held back the step their key asked for.</param>
/// <param name="Able">Whether their hands are free for the rope: not dead, not lying with a bone
/// broken, not on their tools on a face of ice.</param>
public readonly record struct RopeMoment(
    double Seconds,
    bool First,
    bool Second,
    Cowstail? Clipping,
    bool JumarHeld,
    bool Lowering,
    bool Hanging,
    bool Hauling,
    bool Downhill,
    bool HeldBack,
    bool Able);

/// <summary>What a hand does with the rope: nothing; takes its device off the harness and clips it
/// on; takes it off the rope and back to the harness; slides the jumar; brakes the rope below the
/// figure-8; holds the rope above them; hauls on it, hand over hand; or runs down it.</summary>
public enum HandJob { Free, Clip, Unclip, Jumar, Brake, Above, Haul, Slide }

/// <summary>Where a device is: on the rope; on the rope in the hand, as the jumar is slid up it; in
/// the hand, off the rope; or clipped to the harness.</summary>
public enum DeviceAt { Rope, Held, Hand, Harness }

/// <summary>A hand at a moment: its job, how far through it it is, 0 to 1 (a clip's reach, an
/// unclip's way back), and how far out to it from where it hangs, 0 to 1.</summary>
public readonly record struct HandAt(HandJob Job, double Progress, double Out);

/// <summary>What the rope work is heard to do (#371): a device taken off the harness, a carabiner's
/// gate pressed open, its snap shut on the rope, taken off the rope, and racked on the harness again;
/// and by <see cref="ClimberRopes"/>, the jumar's cam ratcheting up the rope as the hand pushes it.</summary>
public enum RopeSoundKind { Unrack, Gate, Clip, Unclip, Rack, Jumar }

/// <summary>A sound of the rope work, and the hand it's in: 0 the left, 1 the right.</summary>
public readonly record struct RopeSound(int Hand, RopeSoundKind Kind);

/// <summary>
/// A climber's rope work as the 3D picture shows it (#329, today's <c>RopeWork</c>), the hands' part
/// of it: the left hand has the carabiner (the second cowstail), the right the jumar (the first), as
/// the 2D picture has them. The physics says what's on the rope and what's going on; this says what
/// each hand is doing about it and how far it's got, in the picture's own seconds. A clip is the hand
/// going to the harness for the device and taking it out to the rope, as long as
/// <see cref="ClipSeconds"/>, though the physics' clip is over sooner; an unclip, which the physics
/// does at once, the hand going to the device on the rope and taking it back to the harness. A hand
/// changes job as fast as a hand goes (<see cref="ReachSeconds"/>). And how hard the last tug of a
/// rope that held them back is still felt, 1 at once to 0. Pure: the figure and a test take the same
/// steps.
/// </summary>
public sealed class RopeWork
{
    /// <summary>How long a hand takes to go out to a job, and back from one, in seconds.</summary>
    public const double ReachSeconds = 0.3;

    /// <summary>How long a clip takes, from the harness to the rope, and an unclip, from the rope
    /// back: the body bends down for a rope lying low, and straightens.</summary>
    public const double ClipSeconds = 1.4;
    public const double UnclipSeconds = 1.2;

    /// <summary>How far through a clip the device is in the hand, off the harness, and on the rope;
    /// how far through an unclip it's off the rope, and on the harness again.</summary>
    public const double ClipTaken = 0.22;
    public const double ClipOn = 0.66;

    /// <summary>How far through a clip the hand lets the carabiner go, on the rope, its gate shut: the
    /// hand comes back from there.</summary>
    public const double ClipLet = 0.78;
    public const double UnclipOff = 0.42;
    public const double UnclipRacked = 0.86;

    /// <summary>How much of a clip or an unclip the carabiner's gate takes to open, the thumb pressing
    /// it in as the hand brings it to the rope, before the rope goes in or out; and to snap shut after.</summary>
    public const double GateOpening = 0.12;
    public const double GateSnap = 0.03;

    /// <summary>How long a pull of the haul takes, one hand's: out along the rope and back.</summary>
    public const double HaulSeconds = 1.3;

    /// <summary>How fast a tug dies away, a second.</summary>
    private const double TugFade = 7;

    /// <summary>What a clip and an unclip are heard to do, and how far through them (#371): the device
    /// off the harness, the gate pressed open, the rope in and the gate's snap; the gate pressed open
    /// on the rope, the rope out and the snap, and the device back on the harness.</summary>
    private static readonly (double At, RopeSoundKind Kind)[] ClipHeard =
    [
        (ClipTaken, RopeSoundKind.Unrack),
        (ClipOn - GateOpening, RopeSoundKind.Gate),
        (ClipOn, RopeSoundKind.Clip),
    ];

    private static readonly (double At, RopeSoundKind Kind)[] UnclipHeard =
    [
        (UnclipOff - GateOpening, RopeSoundKind.Gate),
        (UnclipOff, RopeSoundKind.Unclip),
        (UnclipRacked, RopeSoundKind.Rack),
    ];

    private readonly HandAt[] _hands = [new(HandJob.Free, 0, 0), new(HandJob.Free, 0, 0)];
    private (bool First, bool Second, bool HeldBack)? _was;
    private readonly List<RopeSound> _heard = [];

    /// <summary>What the hands were heard to do in the last frame (#371).</summary>
    public IReadOnlyList<RopeSound> Sounds => _heard;

    /// <summary>The left hand, then the right.</summary>
    public IReadOnlyList<HandAt> Both => _hands;

    /// <summary>How hard a rope's tug is still felt, 0 to 1.</summary>
    public double Tug { get; private set; }

    /// <summary>How far through the haul's two pulls the hands are, 0 to 1: the left pulls in the
    /// first half, the right in the second.</summary>
    public double Haul { get; private set; }

    /// <summary>Where the jumar is: in the right hand, on the rope, or on the harness.</summary>
    public DeviceAt Jumar => Device(1, _was?.First ?? false);

    /// <summary>Where the carabiner is: in the left hand, on the rope, or on the harness.</summary>
    public DeviceAt Carabiner => Device(0, _was?.Second ?? false);

    /// <summary>Whether the figure-8 is on the harness with the rope through it: lowering.</summary>
    public bool Eight => _hands[1].Job == HandJob.Brake;

    /// <summary>How far open the carabiner's gate is, 0 shut to 1 open: opened as the clip brings it to
    /// the rope and snapped shut on it; opened on the rope as the unclip takes it off, and shut.</summary>
    public double Gate => _hands[0].Job switch
    {
        HandJob.Clip => Opening(_hands[0].Progress, ClipOn),
        HandJob.Unclip => Opening(_hands[0].Progress, UnclipOff),
        _ => 0,
    };

    /// <summary>A frame on.</summary>
    public void Advance(RopeMoment moment)
    {
        var seconds = moment.Seconds;
        var was = _was ?? (moment.First, moment.Second, moment.HeldBack);
        Tug *= JsTrig.Exp(-TugFade * seconds);
        if (moment.HeldBack && !was.HeldBack)
        {
            Tug = 1;
        }
        _heard.Clear();
        for (var side = 0; side < 2; side++)
        {
            var on = side == 1 ? moment.First : moment.Second;
            var wasOn = side == 1 ? was.First : was.Second;
            var before = _hands[side];
            var after = Next(before, Job(side, moment, on, wasOn), seconds);
            _hands[side] = after;
            Hear(side, before, after);
        }
        Haul = moment.Hauling ? (Haul + seconds / (2 * HaulSeconds)) % 1 : 0;
        _was = (moment.First, moment.Second, moment.HeldBack);
    }

    /// <summary>What a hand's job is now: a clip and an unclip go on to their end.</summary>
    private HandJob Job(int side, RopeMoment moment, bool on, bool wasOn)
    {
        if (!moment.Able)
        {
            return HandJob.Free;
        }
        var own = side == 1 ? Cowstail.First : Cowstail.Second;
        var hand = _hands[side];
        if (moment.Clipping == own)
        {
            return HandJob.Clip;
        }
        if (hand.Job == HandJob.Clip && hand.Progress < 1 && on)
        {
            return HandJob.Clip;
        }
        // On a rope again without the physics' clip, as one stepped aside to let another by clips on
        // again: the hand clips it on all the same.
        if (on && !wasOn && !moment.Hanging && !moment.Lowering)
        {
            return HandJob.Clip;
        }
        if (wasOn && !on && !moment.Hanging)
        {
            return HandJob.Unclip;
        }
        if (hand.Job == HandJob.Unclip && hand.Progress < 1 && !on)
        {
            return HandJob.Unclip;
        }
        if (moment.Hanging && (moment.First || moment.Second))
        {
            return HandJob.Above;
        }
        if (moment.Lowering)
        {
            return side == 1 ? HandJob.Brake : HandJob.Above;
        }
        if (moment.Hauling && (moment.First || moment.Second))
        {
            return HandJob.Haul;
        }
        if (side == 1 && moment.JumarHeld && on)
        {
            return HandJob.Jumar;
        }
        if (side == 0 && moment.Downhill && on)
        {
            return HandJob.Slide;
        }
        return HandJob.Free;
    }

    private static HandAt Next(HandAt hand, HandJob job, double seconds)
    {
        var fresh = job != hand.Job;
        var lasts = job == HandJob.Clip ? ClipSeconds : job == HandJob.Unclip ? UnclipSeconds : ReachSeconds;
        var progress = Math.Min((fresh ? 0 : hand.Progress) + seconds / lasts, 1);
        // A clip and an unclip take the hand there as they go; another job, out as fast as a hand.
        var toward = job == HandJob.Free ? 0 : 1;
        var step = seconds / ReachSeconds;
        var @out = hand.Out < toward ? Math.Min(hand.Out + step, toward) : Math.Max(hand.Out - step, toward);
        return new HandAt(job, progress, @out);
    }

    /// <summary>What a hand was heard to do from <paramref name="before"/> to <paramref name="after"/>:
    /// each of its clip's or its unclip's sounds it went past.</summary>
    private void Hear(int side, HandAt before, HandAt after)
    {
        if (after.Job is not (HandJob.Clip or HandJob.Unclip))
        {
            return;
        }
        var from = after.Job == before.Job ? before.Progress : 0;
        foreach (var (at, kind) in after.Job == HandJob.Clip ? ClipHeard : UnclipHeard)
        {
            if (from < at && after.Progress >= at)
            {
                _heard.Add(new RopeSound(side, kind));
            }
        }
    }

    /// <summary>A gate <paramref name="progress"/> through its job, the rope going in or out of it at
    /// <paramref name="at"/>: opening before, and snapping shut after.</summary>
    private static double Opening(double progress, double at) =>
        progress < at
            ? Math.Max((progress - at + GateOpening) / GateOpening, 0)
            : Math.Max(1 - (progress - at) / GateSnap, 0);

    /// <summary>Where a hand's device is: in the hand from when a clip takes it off the harness to when
    /// it's on the rope, and from when an unclip takes it off the rope to when it's on the harness
    /// again; on the rope in the right hand while it slides the jumar; on the harness lowering, the
    /// jumar, which doesn't run down a rope; else on the rope while its cowstail is, or on the harness.</summary>
    private DeviceAt Device(int side, bool on)
    {
        var (job, progress, _) = _hands[side];
        return job switch
        {
            HandJob.Clip => progress < ClipTaken ? DeviceAt.Harness : progress < ClipOn ? DeviceAt.Hand : DeviceAt.Rope,
            HandJob.Unclip => progress < UnclipOff ? DeviceAt.Rope : progress < UnclipRacked ? DeviceAt.Hand : DeviceAt.Harness,
            HandJob.Jumar when on => DeviceAt.Held,
            HandJob.Brake => DeviceAt.Harness,
            _ => on ? DeviceAt.Rope : DeviceAt.Harness,
        };
    }
}
