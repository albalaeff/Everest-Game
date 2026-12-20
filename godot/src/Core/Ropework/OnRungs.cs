using System;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Physics;

namespace Everest.Core.Ropework;

/// <summary>A climber up a ladder that stands against a wall, their hands and feet on its rungs
/// (<see cref="LadderHolds"/>): where each hand grips and each ankle is, in their own frame, how far
/// each boot tips, and the holds themselves.</summary>
public readonly record struct RungHolds(Pair<V3> Hands, Pair<V3> Ankles, Pair<double> Toes, LadderLimbs Limbs);

/// <summary>
/// Hands and feet on a ladder's real rungs (#455, today's <c>Climbers.onRungs</c> and
/// <c>gripRungs</c>): each hand or foot that moves comes off its rung towards the body and goes onto
/// the next; a hand that holds a rung is posed until its fist closes round it.
/// </summary>
public static class OnRungs
{
    /// <summary>A hand on its rung: how far out from the ladder's middle, and, as it moves from one
    /// to the next, how far up and back off the rungs at the most, metres.</summary>
    private const double HandAside = 0.12;
    private const double HandLift = 0.05;
    private const double HandOff = 0.11;

    /// <summary>A boot on its rung: how far out from the middle; how high its ankle over the rung's
    /// middle; how far back off it, the sole on the rung under the ball of the foot; as it moves, how
    /// far up and back off at the most, metres; and how far its toe tips down, radians.</summary>
    private const double FootAside = 0.1;
    private const double FootOver = 0.014 + ClimberGait.Ankle;
    private const double FootBack = 0.07;
    private const double FootLift = 0.06;
    private const double FootOff = 0.12;
    private const double FootTip = 0.35;

    /// <summary>How far out to its side a knee bends up a ladder, the sine of its bend's turn from ahead.</summary>
    private const double KneesOut = 0.99;

    /// <summary>How many times a climber up a ladder is posed again for the fists to close round
    /// their rungs.</summary>
    private const int Passes = 2;

    /// <summary>The hands and feet on the ladder from <paramref name="from"/> to <paramref name="to"/> of
    /// <paramref name="kit"/>, the climber's feet <paramref name="up"/> metres up it, in the frame
    /// <paramref name="root"/>.</summary>
    public static RungHolds Of(RouteKit kit, Point from, Point to, double up, Affine root)
    {
        var (lowest, highest, _) = kit.Rungs(from, to, from);
        var limbs = new LadderHolds(lowest, highest).At(up);
        return Of(limbs, along => kit.OnLadder(from, to, along), root);
    }

    /// <summary>The hands and feet where <paramref name="limbs"/> has them on a ladder whose rungs'
    /// middles are where <paramref name="rung"/> says, metres up it, in the world; in the frame
    /// <paramref name="root"/>.</summary>
    public static RungHolds Of(LadderLimbs limbs, Func<double, V3> rung, Affine root)
    {
        var inverse = root.Inverse();
        V3 Hand(int side)
        {
            var (up, moving) = limbs[side];
            var lift = Math.Sin(Math.PI * moving);
            var at = inverse.Point(rung(up));
            return new V3(at.X + (side == 0 ? -1 : 1) * HandAside, at.Y + HandLift * lift, at.Z + HandOff * lift);
        }
        V3 Foot(int side)
        {
            var (up, moving) = limbs[2 + side];
            var lift = Math.Sin(Math.PI * moving);
            var at = inverse.Point(rung(up));
            // On the ground under the lowest rung, the boot flat on it; on a rung, its sole on top.
            var over = up == 0 ? ClimberGait.Ankle : FootOver;
            return new V3(at.X + (side == 0 ? -1 : 1) * FootAside, at.Y + over + FootLift * lift, at.Z + FootBack + FootOff * lift);
        }
        double Tip(int side) => FootTip * Math.Sin(Math.PI * limbs[2 + side].Moving);
        return new RungHolds(
            new Pair<V3>(Hand(0), Hand(1)),
            new Pair<V3>(Foot(0), Foot(1)),
            new Pair<double>(Tip(0), Tip(1)),
            limbs);
    }

    /// <summary>Which way a knee bends up a ladder (as the ice's wide knees, in the figure's own
    /// frame): out to its side, the rungs and the wall too near ahead of it to bend forward.</summary>
    private static V3 Knee(int side) => new((side == 0 ? -1 : 1) * KneesOut, 0, -Math.Sqrt(1 - KneesOut * KneesOut));

    /// <summary>Where the wrist goes for a hand to grip at <paramref name="grip"/>, before the hand's
    /// own turn is known: a little under it and back towards the body; <see cref="Grip"/> finds it.</summary>
    public static V3 Wrist(V3 grip) => new(grip.X, grip.Y - 0.08, grip.Z + 0.04);

    /// <summary>A stance up a ladder: the boots on their rungs, tipped as they move, and each hand
    /// in <paramref name="hands"/> going for its rung (none for a hand the rope work has).</summary>
    public static Stance On(Stance stance, RungHolds rungs, Pair<V3?> hands) => stance with
    {
        Ankles = rungs.Ankles,
        Toes = rungs.Toes,
        Knees = new Pair<V3>(Knee(0), Knee(1)),
        Wrists = new Pair<Hold>(
            hands.Left is { } left ? new Hold(Wrist(left)) : stance.Wrists.Left,
            hands.Right is { } right ? new Hold(Wrist(right)) : stance.Wrists.Right),
    };

    /// <summary>Once both hand cycles have reached the last bar, close on its actual axis
    /// (the body can face slightly across it). Open before the shoulder rises out of reach and
    /// bring the free wrists back beside the hips. Leave a wrist working the rope alone.</summary>
    internal static void Dismount(FigureFrame frame, KitBar bar, ref Pair<V3?> hands)
    {
        var inverse = frame.Pose.Root.Inverse();
        var middle = inverse.Point((bar.From + bar.To) * 0.5);
        var across = inverse.TurnedWay(bar.From - bar.To);
        var wrists = frame.Stance.Wrists;
        for (var side = 0; side < 2; side++)
        {
            if (hands[side] is null)
            {
                continue;
            }
            var sign = side == 0 ? -1 : 1;
            // The right glove comes back from the jumar at a steeper angle.
            // Leave room between each glove and its rail on this 36 cm bar.
            var hold = middle + across * (side == 0 ? -0.098 : 0.078);
            // At 77 cm above the feet the bar is already about 65 cm from
            // the shoulder, just inside the arm and closed hand's reach.
            const double release = 0.77;
            if (hold.Y >= release)
            {
                // Below the chest the wrist goes above the bar.
                hands = hands.With(side, hold);
                wrists = wrists.With(side, hold + new V3(0, Math.Clamp(1.15 - hold.Y, -0.08, 0.08), 0.065));
            }
            else
            {
                hands = hands.With(side, null);
                // Draw the fingers back clear of the bar before swinging out past
                // the rail ends. Use rise, so stopping on the ladder holds the pose.
                var free = release - hold.Y;
                var from = new V3(hold.X + sign * 0.04, release + 0.07, hold.Z + 0.075 + Math.Min(free * 1.5, 0.1));
                var rest = new V3(sign * 0.28, frame.Stance.Hips.Y - 0.05, -0.05);
                var t = Math.Clamp((free - 0.22) / 0.40, 0, 1);
                var clear = Math.Min(free / 0.16, 1);
                frame.Grips = frame.Grips.With(side, 0.8 * (1 - clear));
                wrists = wrists.With(side, from.Lerp(rest, t * t * (3 - 2 * t)));
            }
        }
        frame.Stance = frame.Stance with { Wrists = wrists };
        frame.Pose.Again(frame.Stance, frame.Grips);
        if (hands != default)
        {
            frame.Stance = Grip(frame.Pose, frame.Stance, hands, frame.Grips, last: true);
        }
    }

    /// <summary>Poses a climber up a ladder again until each hand that holds a rung grips it where
    /// <paramref name="hands"/> says, in their own frame: the wrist moved by however far the grip is
    /// off, as the arm's reach and the hand's turn allow, a few times over. The stance it ends in.</summary>
    public static Stance Grip(FigurePose pose, Stance stance, Pair<V3?> hands, Pair<double> grips) =>
        Grip(pose, stance, hands, grips, last: false);

    // Damp the correction as the forearm turns down over the top rung. Two full
    // passes can overshoot by several centimetres here.
    private static Stance Grip(FigurePose pose, Stance stance, Pair<V3?> hands, Pair<double> grips, bool last)
    {
        var wrists = stance.Wrists;
        Hold Moved(int side)
        {
            var wrist = wrists[side];
            if (hands[side] is not { } want)
            {
                return wrist;
            }
            var grip = pose.Fist(side);
            return wrist with { At = last ? wrist.At + (want - grip) * 0.8 : wrist.At + want - grip };
        }
        for (var pass = 0; pass < (last ? 5 : Passes); pass += 1)
        {
            wrists = new Pair<Hold>(Moved(0), Moved(1));
            stance = stance with { Wrists = wrists };
            pose.Again(stance, grips);
        }
        return stance;
    }
}
