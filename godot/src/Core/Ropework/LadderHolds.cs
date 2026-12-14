using System;

namespace Everest.Core.Ropework;

/// <summary>Where one of a climber's hands or feet is on a ladder: how far up it, in metres from its
/// lower end, the rung it holds or stands on, or one between two as it moves; and how far through
/// that move it is, 0 holding to 1 at the next rung, or 0 on a rung. Nought up the ladder for a foot
/// on the ground at its foot.</summary>
public readonly record struct LadderLimb(double Up, double Moving);

/// <summary>A climber's hands and feet on a ladder: left hand, right hand, left foot, right foot.</summary>
public readonly record struct LadderLimbs(LadderLimb LeftHand, LadderLimb RightHand, LadderLimb LeftFoot, LadderLimb RightFoot)
{
    /// <summary>A limb by its number: 0 the left hand, 1 the right, 2 the left foot, 3 the right.</summary>
    public LadderLimb this[int limb] => limb switch
    {
        0 => LeftHand,
        1 => RightHand,
        2 => LeftFoot,
        3 => RightFoot,
        _ => throw new ArgumentOutOfRangeException(nameof(limb), "A climber has two hands and two feet"),
    };
}

/// <summary>
/// Hands and feet on a ladder that stands against a wall, rung by rung (#455, today's
/// <c>LadderHolds</c>). The physics moves a climber up a ladder as a point; a climber's hands and
/// feet go up it a rung at a time, one after the other: the right hand, the left foot, the left
/// hand, the right foot, each moved two rungs up while the other three hold, and held on its rung
/// while the body goes up past it. Each is where it is from how far up the ladder the climber is,
/// so a hand on a rung stays on it however the body moves, standing still or climbing, up or down,
/// and a hand that moves comes off one rung and onto another. Below the lowest rung a foot stands
/// on the ground; above the highest a hand keeps the highest.
/// </summary>
/// <param name="lowest">The lowest rung a climber reaches, metres up the ladder from its lower end.</param>
/// <param name="highest">The highest.</param>
public sealed class LadderHolds(double lowest, double highest)
{
    /// <summary>How far apart a ladder's rungs are, in metres: the route's ladders (<c>RouteKit</c>).</summary>
    public const double Spacing = 0.28;

    /// <summary>Each limb's turn and reach: when in the climb it moves, in rungs of the climber's own
    /// way up, of the two a limb's moves come round in; and how high over the climber's feet, in
    /// metres, the rung it holds is when it's just been put there, the highest it's held. A hand goes
    /// on a rung above the head, a foot on one just over the ground it stands on.</summary>
    private static readonly (double Turn, double Reach)[] Limbs = [(1, 1.72), (0, 1.72), (0.5, 0.36), (1.5, 0.36)];

    /// <summary>How much of a limb's turn, in rungs, its move up to the next rung takes: the rest it holds.</summary>
    private const double Move = 0.8;

    /// <summary>Where each hand and foot is with the climber's feet <paramref name="up"/> metres up the
    /// ladder from its lower end.</summary>
    public LadderLimbs At(double up)
    {
        LadderLimb Of(int limb) => Limb(up, Limbs[limb].Turn, Limbs[limb].Reach, Limbs[limb].Reach < 1);
        return new LadderLimbs(Of(0), Of(1), Of(2), Of(3));
    }

    /// <summary>The boots put down between two moments of a climb, <paramref name="before"/> and
    /// <paramref name="now"/> (#352): 0 the left, 1 the right, each that was moving and holds now, on
    /// its rung, or on the ground at the ladder's foot.</summary>
    public static int[] Landed(LadderLimbs before, LadderLimbs now)
    {
        var left = before.LeftFoot.Moving > 0 && now.LeftFoot.Moving == 0;
        var right = before.RightFoot.Moving > 0 && now.RightFoot.Moving == 0;
        return left && right ? [0, 1] : left ? [0] : right ? [1] : [];
    }

    /// <summary>One limb: <paramref name="turn"/> and <paramref name="reach"/> as <see cref="Limbs"/>
    /// gives them; a foot steps off the lowest rung onto the ground.</summary>
    private LadderLimb Limb(double up, double turn, double reach, bool foot)
    {
        // The climber's way up in rungs from the lowest, and where in its turns the limb is: each
        // turn two rungs of it, the limb on one rung for the first part and moving to the next.
        var climbed = (up - lowest) / Spacing;
        var turns = (climbed - turn) / 2;
        var round = Math.Floor(turns);
        var into = turns - round;
        // The rung it has held since its turn began: at its reach over the feet then, and lower
        // under them as they climb past it.
        var rung = 2 * round + JsRound(reach / Spacing + turn);
        const double hold = 1 - Move / 2;
        var moving = into < hold ? 0 : (into - hold) / (Move / 2);
        var eased = moving * moving * (3 - 2 * moving);
        var from = RungAt(rung, foot);
        var to = RungAt(rung + 2, foot);
        return new LadderLimb(from + (to - from) * eased, from == to ? 0 : moving);
    }

    /// <summary>How far up the ladder its rung <paramref name="index"/> from the lowest is, kept to its
    /// rungs: the ground under the lowest for a foot, and the highest above it for anything.</summary>
    private double RungAt(double index, bool foot)
    {
        var up = lowest + index * Spacing;
        if (up > highest + 1e-9)
        {
            return highest;
        }
        if (up < lowest - 1e-9)
        {
            return foot ? 0 : lowest;
        }
        return up;
    }

    /// <summary>JavaScript's <c>Math.round</c>: halves up, as today's game rounds.</summary>
    private static double JsRound(double value) => Math.Floor(value + 0.5);
}
