using System;
using Everest.Core.Climbers;

namespace Everest.Core.IceTools;

/// <summary>
/// A body holding its ice tools (#456, today's <c>Climbers</c> on a face): each hand that holds a tool
/// goes where the tools say, all the way or the share of the way they say; on a face of ice the body
/// stands up on its front points as far as it takes for each hand to reach the tool it holds from its
/// shoulder, all the way while a tool swings, and sinks back onto the tools after, slower, as today's
/// gait has it (<see cref="ClimberGait.OnIce"/>). The route's own body is posed up a face as if
/// standing (<see cref="OnRoute"/>): its hips, lean and knees are taken from there to how far up the
/// tools have it, the bob of its kicks kept.
/// </summary>
public sealed class ToolStance
{
    /// <summary>How far an arm reaches from the shoulder to the wrist, a little short of straight, in
    /// metres, and in how many steps from hanging back to up on the front points it's tried.</summary>
    public const double Arm = (ClimberRig.UpperArm + ClimberRig.Forearm) * 0.97;
    private const int Steps = 8;

    /// <summary>How fast a climber on the ice stands up on their front points, and sinks back onto the
    /// tools, at the most, as a share of the way a second (today's gait's).</summary>
    private const double StandUp = 3.5;
    private const double StandDown = 2;

    /// <summary>How far up on the front points the body is now, 0 hanging back to 1 standing.</summary>
    public double Raised { get; private set; } = 1;

    /// <summary>
    /// <paramref name="stance"/> as the tools have it this frame, <paramref name="seconds"/> after the
    /// last: each hand to the tool it <paramref name="holds"/>, if it holds one; on the ice
    /// (<paramref name="mode"/>), stood up for the tools as far as <paramref name="swinging"/> and the
    /// holds take, or the feet going up do (the stance's own pace).
    /// </summary>
    public Stance Held(Stance stance, Pair<Hold?> holds, GaitMode mode, double swinging, double seconds)
    {
        var wrists = new Pair<Hold>(Held(holds.Left, stance.Wrists.Left), Held(holds.Right, stance.Wrists.Right));
        if (mode != GaitMode.Ice)
        {
            Raised = 1;
            return stance with { Wrists = wrists };
        }
        var wanted = Math.Max(Standing(swinging, holds), stance.Pace);
        Raised = wanted > Raised ? Math.Min(Raised + StandUp * seconds, wanted) : Math.Max(Raised - StandDown * seconds, wanted);
        var up = ClimberGait.OnIce(1);
        var body = ClimberGait.OnIce(Raised);
        var wide = body.Knees;
        V3 Knee(int foot) => new((foot == 0 ? -1 : 1) * wide, 0, -Math.Sqrt(1 - wide * wide));
        return stance with
        {
            Hips = stance.Hips + (body.Hips - up.Hips),
            Lean = stance.Lean + (body.Lean - up.Lean),
            Knees = stance.Knees is null ? null : new Pair<V3>(Knee(0), Knee(1)),
            Wrists = wrists,
        };
    }

    /// <summary>How far up off hanging back on straight arms a climber on a face of ice stands: all the
    /// way while a tool swings, <paramref name="swinging"/> of the way as it comes and goes, and else as
    /// far as it takes for each hand to reach the tool it holds, <paramref name="holds"/>, from its
    /// shoulder, which for a tool high over the head is up on the front points.</summary>
    public static double Standing(double swinging, Pair<Hold?> holds)
    {
        for (var step = 0; step <= Steps; step++)
        {
            var raised = Math.Max(swinging, (double)step / Steps);
            var (hips, lean, _) = ClimberGait.OnIce(raised);
            var reaches = true;
            for (var side = 0; side < 2; side++)
            {
                if (holds[side] is { } hold && (hold.Share ?? 1) >= 0.5 && ClimberRig.Shoulder(hips, lean, side).DistanceTo(hold.At) > Arm)
                {
                    reaches = false;
                }
            }
            if (reaches || raised >= 1)
            {
                return raised;
            }
        }
        return 1;
    }

    /// <summary>Where a wrist goes: to what it holds, all the way or the share of the way the hold says,
    /// from where it would be with nothing to hold.</summary>
    private static Hold Held(Hold? hold, Hold free)
    {
        if (hold is not { } held)
        {
            return free;
        }
        var share = held.Share ?? 1;
        return share >= 1 ? held : new Hold(free.At.Lerp(held.At, share), held.Elbow);
    }
}
