using System;
using Everest.Core.Kit;
using Everest.Core.Ropework;
using Everest.Physics;

namespace Everest.Core.Climbers;

/// <summary>Pemba's transitions between the walk, his rope and the ladder. The path still
/// places him and the hooks still have the last word on every grip and rung.</summary>
public sealed class PembaMotion
{
    private const double Release = 0.25;
    private double _back;
    private double _released = Release;
    private double _height;
    private Pair<V3> _boots;
    private Pair<V3> _hands;
    private Pair<V3> _knees;
    private readonly Sprung _yaw = new(18);
    private readonly Sprung _pitch = new(18);

    /// <summary>At the bottom of a descent he is already looking back up the ladder. Don't
    /// start a half turn away and reverse it when the order to hold the rope arrives.</summary>
    public double Turn(double turn, bool facingBack, bool holdingBack, double seconds, bool reset)
    {
        if (reset)
        {
            _back = 0;
        }
        else if (facingBack)
        {
            _back = 1;
        }
        else if (!holdingBack)
        {
            _back = Math.Max(0, _back - seconds / 0.8);
        }
        return turn + (-Math.PI - turn) * Smooth(_back);
    }

    /// <summary>Take the speed out of the start of a glance or a look back at a stop.</summary>
    public Gaze Look(Gaze look, double seconds, bool reset)
    {
        if (reset)
        {
            _yaw.Put(look.Yaw);
            _pitch.Put(look.Pitch);
        }
        return new Gaze(_yaw.Go(look.Yaw, seconds), _pitch.Go(look.Pitch, seconds), look.Roll);
    }

    /// <summary>The walk blends from its last gait, which doesn't know where the rung
    /// solver actually put his limbs. Start the release at the joints as they were drawn,
    /// before the hooks take any of them back for a new job.</summary>
    public Stance LeaveRungs(Stance walk, ClimberRig rig, bool leaving, double seconds, bool reset)
    {
        if (reset)
        {
            _released = Release;
        }
        else if (leaving)
        {
            _released = 0;
            _height = rig.Places[ClimberRig.Pelvis].Y;
            _boots = new(rig.Places[ClimberRig.FootL], rig.Places[ClimberRig.FootR]);
            _hands = new(rig.Places[ClimberRig.HandL], rig.Places[ClimberRig.HandR]);
            V3 Bend(int leg) => (rig.Places[ClimberRig.ShinL + leg] -
                (rig.Places[ClimberRig.ThighL + leg] + _boots[leg]) * 0.5).Normalized();
            _knees = new(Bend(0), Bend(1));
        }
        _released = Math.Min(Release, _released + seconds);
        if (_released >= Release)
        {
            return walk;
        }
        var t = Smooth(_released / Release);
        Hold Hand(int side) => walk.Wrists[side] with { At = _hands[side].Lerp(walk.Wrists[side].At, t) };
        V3 Knee(int side) => _knees[side].Lerp(new V3(side == 0 ? -0.12 : 0.12, 0, -1), t);
        return walk with
        {
            Hips = walk.Hips with { Y = _height + (walk.Hips.Y - _height) * t },
            Ankles = new(_boots.Left.Lerp(walk.Ankles.Left, t), _boots.Right.Lerp(walk.Ankles.Right, t)),
            Wrists = new(Hand(0), Hand(1)),
            Knees = new(Knee(0), Knee(1)),
        };
    }

    /// <summary>The route rises above the last rung before the boots release. As in Walking,
    /// keep the hips low enough for both legs to reach, leaving the root and all holds alone.</summary>
    public static Stance ReachRungs(Stance stance)
    {
        const double reach = (ClimberRig.Thigh + ClimberRig.Shin) * 0.99;
        var sway = 0.04 * stance.Pace * Math.Sin(2 * Math.PI * stance.Phase);
        var pelvis = Quat.FromEuler(-stance.Lean * 0.3, stance.Twist, sway, EulerOrder.Yxz);
        var height = stance.Hips.Y;
        for (var leg = 0; leg < 2; leg++)
        {
            var joint = new V3((leg == 0 ? -1 : 1) * ClimberGait.HipWidth, -0.04, 0).Rotated(pelvis);
            var gap = stance.Ankles[leg] - (stance.Hips + joint);
            var vertical = reach * reach - gap.X * gap.X - gap.Z * gap.Z;
            if (vertical > 0)
            {
                height = Math.Min(height, stance.Ankles[leg].Y - joint.Y + Math.Sqrt(vertical));
            }
        }
        // Never pull the body after an out-of-range target on a damaged ladder.
        const double maxDrop = 0.1;
        height = Math.Max(height, stance.Hips.Y - maxDrop);
        return height < stance.Hips.Y ? stance with { Hips = stance.Hips with { Y = height } } : stance;
    }

    /// <summary>The rope already eases the bend back to zero once he leaves the ground.
    /// Use the same bend as his wrist targets until it dies away. Turning his trunk towards
    /// the rope mustn't rotate planted boots off their prints.</summary>
    public static Stance AtRope(Stance gait, RopeHands hands, GaitMode mode, double turn, bool onRungs = false)
    {
        var onFeet = mode is GaitMode.Ground or GaitMode.Across or GaitMode.Upright;
        var stance = RopeFrames.Held(gait, hands, onFeet);
        if (!onFeet || onRungs || hands.Stoop <= 0.001)
        {
            return stance;
        }
        var undo = -turn * Smooth(hands.Stoop / 0.2);
        var back = Quat.FromAxisAngle(V3.Up, undo);
        var splay = stance.Splay ?? new Pair<double>(-0.06, 0.06);
        var ankles = new Pair<V3>(stance.Ankles.Left.Rotated(back), stance.Ankles.Right.Rotated(back));
        // When his hips drop near a raised boot the usual forward pole can lie along
        // the leg. Swing the bend plane with the leg instead, opening the knees out.
        var outwards = Smooth((hands.Stoop - 0.1) / 0.6);
        V3 Knee(int side)
        {
            var sign = side == 0 ? -1 : 1;
            var forward = stance.Knees?[side] ?? new V3(sign * 0.12, 0, -1);
            var hip = stance.Hips + new V3(sign * ClimberGait.HipWidth, -0.04, 0);
            var axis = (hip - ankles[side]).Normalized();
            var across = new V3(sign, 0, -0.45).Rotated(back).Rotated(Quat.FromUnitVectors(V3.Up, axis));
            return forward.Lerp(across, outwards);
        }
        return stance with
        {
            Knees = new(Knee(0), Knee(1)),
            Ankles = ankles,
            Splay = new(splay.Left + undo, splay.Right + undo),
        };
    }

    /// <summary>Only the last step towards the near end of an intact upright ladder.
    /// Use the entry rung throughout the approach. Choosing a new leading boot from
    /// the moving hips can switch the two feet halfway through a step.</summary>
    public static Stance Approach(Stance walk, Affine root, RouteKit kit, SlopePhysics physics, int facing)
    {
        for (var i = 0; i < kit.Ladders.Count; i++)
        {
            var ladder = kit.Ladders[i];
            if (ladder.Swung || ladder.Condition == LadderCondition.Broken ||
                Math.Abs(ladder.Start.Y - ladder.End.Y) <= ladder.Length * OnRoute.Wall)
            {
                continue;
            }
            var end = facing >= 0 ? ladder.Start : ladder.End;
            var gap = root.Origin.DistanceTo(end) - RouteKit.RungOut;
            if (gap >= Footfalls.Gait.Pemba.Step || physics.LadderCondition(ladder.Id) == LadderCondition.Broken)
            {
                continue;
            }
            var points = physics.Ladder(ladder.Id);
            if (points.Count < 2)
            {
                continue;
            }
            var (from, to) = (points[0], points[^1]);
            var up = kit.Rungs(from, to, facing >= 0 ? from : to).Up;
            return Mount(walk, OnRungs.Of(kit, from, to, up, root), gap);
        }
        return walk;
    }

    /// <summary>Step onto an upright ladder over the last part of the approach. At
    /// handover use the rung solver's own boot positions, with no delay on the ladder.</summary>
    public static Stance Mount(Stance walk, RungHolds rungs, double distance)
    {
        var reach = Footfalls.Gait.Pemba.Step;
        var progress = Math.Clamp(1 - distance / reach, 0, 1);
        var t = Smooth(progress);
        if (progress == 0)
        {
            return walk;
        }
        var target = OnRungs.On(walk, rungs, default);
        if (progress == 1)
        {
            return target;
        }
        var left = rungs.Ankles.Left.Y >= rungs.Ankles.Right.Y;
        V3 Ankle(int leg)
        {
            var step = Smooth((progress - ((leg == 0) == left ? 0 : 0.25)) / 0.75);
            return walk.Ankles[leg].Lerp(target.Ankles[leg], step) + V3.Up * (0.28 * step * (1 - step));
        }
        V3 Knee(int leg) => (walk.Knees?[leg] ?? new V3(leg == 0 ? -0.12 : 0.12, 0, -1))
            .Lerp(target.Knees!.Value[leg], t);
        return walk with
        {
            Ankles = new(Ankle(0), Ankle(1)),
            Knees = new(Knee(0), Knee(1)),
            Toes = new(walk.Toes.Left + (target.Toes.Left - walk.Toes.Left) * t,
                walk.Toes.Right + (target.Toes.Right - walk.Toes.Right) * t),
        };
    }

    private static double Smooth(double share)
    {
        var t = Math.Clamp(share, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
