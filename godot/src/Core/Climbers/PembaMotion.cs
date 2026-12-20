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

    private (Stance Shown, Stance Walk, Pair<double> Grips)? _lastStep;
    private Stance? _takeoff;
    private Stance? _caught;
    private double _elapsed;

    /// <summary>The fall starts from the previous bones. Keep the rope's wrists, grip
    /// and body pose, but give the solver the walk underneath the step aside.</summary>
    public void BeforeFall(FigurePose pose, bool fallen, bool reset)
    {
        if (reset)
        {
            _takeoff = _caught = null;
        }
        else if (fallen && _lastStep is { } last)
        {
            // Save the drawn contacts in world space before the fall moves the root.
            var feet = pose.Rig.Places;
            _takeoff = last.Shown with
            {
                Ankles = new(pose.Root.Point(feet[ClimberRig.FootL]), pose.Root.Point(feet[ClimberRig.FootR])),
            };
            _elapsed = 0;
            pose.Again(last.Shown with
            {
                Ankles = last.Walk.Ankles, Toes = last.Walk.Toes, Splay = last.Walk.Splay,
            }, last.Grips);
        }
        else if (!fallen && _takeoff is not null)
        {
            // Caught before the boots had let go. Rise from the legs as last drawn.
            _takeoff = null;
            _elapsed = 0;
        }
        _lastStep = null;
    }

    /// <summary>After the hooks, ease just the legs into the fall. On a quick recovery
    /// follow the same rise as the body, from the caught pose in its own frame.</summary>
    public void AfterStep(FigureFrame frame, Stance requested, Stance? walk)
    {
        var stance = frame.Stance;
        var falling = frame.Mode == GaitMode.Hanging;
        var from = falling ? _takeoff : _caught;
        var duration = falling ? Release : ClimberFall.Rising;
        if (from is not null && _elapsed + frame.Seconds < duration)
        {
            _elapsed += frame.Seconds;
            var t = Smooth(_elapsed / duration);
            var to = falling ? stance : requested;
            var local = falling ? frame.Pose.Root.Inverse() : Affine.Identity;
            V3 Ankle(int leg) => local.Point(from.Ankles[leg]).Lerp(to.Ankles[leg], t);
            V3 Knee(int leg)
            {
                var forward = new V3(leg == 0 ? -0.12 : 0.12, 0, -1);
                return (from.Knees?[leg] ?? forward).Lerp(to.Knees?[leg].Normalized() ?? forward, t);
            }
            Pair<double> Mix(Pair<double> a, Pair<double> b) =>
                new(a.Left + (b.Left - a.Left) * t, a.Right + (b.Right - a.Right) * t);
            frame.Stance = stance with
            {
                Ankles = new(Ankle(0), Ankle(1)),
                Knees = new(Knee(0), Knee(1)),
                Toes = Mix(from.Toes, to.Toes),
                Splay = Mix(from.Splay!.Value, to.Splay ?? new(-0.06, 0.06)),
            };
            if (falling)
            {
                _caught = frame.Stance;
            }
            return;
        }
        _takeoff = _caught = null;
        // Never undo a hook's placement or a release from the rungs.
        if (walk is not null && frame.Mode == GaitMode.Ground && _released >= Release && stance.Splay is not null &&
            stance.Ankles == requested.Ankles && stance.Knees == walk.Knees)
        {
            _lastStep = (stance, walk, frame.Grips);
        }
    }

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
        var height = stance.Hips.Y;
        for (var leg = 0; leg < 2; leg++)
        {
            var joint = HipOffset(stance, leg);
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

    /// <summary>When he stops between prints, put the free boot down beside the loaded
    /// one. Keep the standing boot facing up the trail when he looks over his shoulder.</summary>
    public static Stance Settle(Stance walk, Walking steps, double distance, double turn, double settled)
    {
        if (settled < 0.0001 || walk.Splay is not { } splay)
        {
            return walk;
        }
        var planted = steps.At(distance, walk.Pace, turn);
        var back = Quat.FromAxisAngle(V3.Up, -turn);
        var ankles = walk.Ankles;
        var toes = walk.Toes;
        for (var leg = 0; leg < 2; leg++)
        {
            // Walking blends a print towards a flat boot under the hips in the turned
            // frame. Only that part needs undoing. The print is already in world space.
            var x = walk.Hips.X + (leg == 0 ? -1 : 1) * (ClimberGait.HipWidth + 0.01);
            var under = new V3(x, 0, 0);
            var flat = ankles[leg] + (under.Rotated(back) - under) * settled;
            var phase = steps.OnPrint(leg, distance);
            // A boot trailing a whole boot length has to come alongside at a stop.
            // Don't drag it back onto that spent print as he takes off again.
            var behind = planted.Ankles[leg].Rotated(Quat.FromAxisAngle(V3.Up, turn)).Z;
            var weight = Smooth(phase / 0.25) * Smooth((1 - phase) / 0.5) * Smooth((0.28 - behind) / 0.2);
            ankles = ankles.With(leg, flat.Lerp(planted.Ankles[leg], weight));
            toes = toes.With(leg, toes[leg] + (planted.Toes[leg] - toes[leg]) * weight);
            var yaw = splay[leg] - turn * settled;
            splay = splay.With(leg, yaw + (planted.Splay!.Value[leg] - yaw) * weight);
            if (weight > 0)
            {
                // Starting uphill, the hips can rise before the old heel would lift.
                // Roll about the same front points just enough to stay within reach.
                var (ankle, pitch) = RollOff(walk.Hips + HipOffset(walk, leg), ankles[leg], toes[leg], splay[leg]);
                ankles = ankles.With(leg, ankle);
                toes = toes.With(leg, pitch);
            }
        }
        return walk with { Ankles = ankles, Toes = toes, Splay = splay };
    }

    private static V3 HipOffset(Stance stance, int leg)
    {
        var sway = 0.04 * stance.Pace * Math.Sin(2 * Math.PI * stance.Phase);
        var pelvis = Quat.FromEuler(-stance.Lean * 0.3, stance.Twist, sway, EulerOrder.Yxz);
        return new V3((leg == 0 ? -1 : 1) * ClimberGait.HipWidth, -0.04, 0).Rotated(pelvis);
    }

    // Keep a rigid point on the sole when a full flat plant would straighten
    // the leg. The trailing boot pushes off its toe, the leading boot lands on its heel.
    private static (V3, double) RollOff(V3 hip, V3 ankle, double pitch, double yaw, bool landing = false)
    {
        const double reach = (ClimberRig.Thigh + ClimberRig.Shin) * 0.99;
        if (hip.DistanceTo(ankle) <= reach)
        {
            return (ankle, pitch);
        }
        var sole = new V3(0, -ClimberGait.Ankle, landing ? 0.104 : -0.17);
        double Pitch(double roll) => landing ? pitch - roll : pitch + roll;
        V3 Point(double roll) => sole.Rotated(Quat.FromEuler(-Pitch(roll), yaw, 0, EulerOrder.Yxz));
        var anchor = ankle + Point(0);
        var low = 0.0;
        var high = 0.3;
        for (var i = 0; i < 10; i++)
        {
            var mid = (low + high) / 2;
            if (hip.DistanceTo(anchor - Point(mid)) > reach)
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }
        return (anchor - Point(high), Pitch(high));
    }

    /// <summary>Step out to hold the line, then back along the same steps. The regular
    /// prints face up the trail. Following them through a half turn crosses the legs and
    /// interpolating their wrapped yaw through zero can spin a boot in one frame.</summary>
    public Stance StepAside(Stance walk, double turn, double progress, double aside, double forward)
    {
        var share = Smooth(progress);
        var facingBack = Smooth(_back);
        var blend = Smooth(Math.Max(progress / 0.23, facingBack));
        var back = Quat.FromAxisAngle(V3.Up, -turn);
        var ankles = walk.Ankles;
        var toes = walk.Toes;
        var splay = walk.Splay ?? new Pair<double>(-0.06, 0.06);
        for (var leg = 0; leg < 2; leg++)
        {
            // Two short steps each. Only one foot lifts at a time. While the other
            // bears weight, aim for a fixed point along the diagonal step.
            var sign = leg == 0 ? -1 : 1;
            var phase = 4 * progress - leg;
            var first = Smooth(phase);
            var second = Smooth(phase - 2);
            // Aim the first landing at the middle of its support interval.
            var station = first * (leg == 0 ? 0.375 : 0.625);
            station += (1 - station) * second;
            var lift = 4 * (first * (1 - first) + second * (1 - second));
            var yaw = Math.PI * (share - station) * (1 - facingBack);
            var shift = new V3(aside, 0, -forward).Rotated(back) * (station - share);
            var boot = new V3(sign * 0.14, ClimberGait.Ankle - 0.03 + 0.075 * lift, 0)
                .Rotated(Quat.FromAxisAngle(V3.Up, yaw)) + shift;
            // Keep the inside foot clear as the pelvis pivots over the stance.
            boot = boot with { X = sign * Math.Max(sign * boot.X, 0.07) };
            splay = splay.With(leg, splay[leg] + (yaw - sign * 0.1 - splay[leg]) * blend);
            var target = ankles[leg].Lerp(boot, blend);
            var hip = walk.Hips + HipOffset(walk, leg);
            var (ankle, pitch) = RollOff(hip, target, toes[leg] * (1 - blend), splay[leg], target.Z < hip.Z);
            ankles = ankles.With(leg, ankle);
            toes = toes.With(leg, pitch);
        }
        return walk with { Ankles = ankles, Toes = toes, Splay = splay };
    }

    /// <summary>On the diagonal step, the front of a boot can reach higher ground
    /// than the route under his hips. Lift it out along the slope normal, leaving
    /// the usual 3 cm of sink. Fade at either end of the step and ignore cliffs.</summary>
    public static Stance ClearStep(Stance stance, Affine root, double progress, Level.DrawnGround ground)
    {
        if (stance.Splay is not { } splay)
        {
            return stance;
        }
        const double front = 0.17;
        var blend = Smooth(progress / 0.12) * Smooth((1 - progress) / 0.12);
        var ankles = stance.Ankles;
        for (var leg = 0; leg < 2; leg++)
        {
            var boot = Quat.FromEuler(-stance.Toes[leg], splay[leg], 0, EulerOrder.Yxz);
            V3 Sole(double ahead) => root.Point(ankles[leg] + new V3(0, -ClimberGait.Ankle, -ahead).Rotated(boot));
            var toe = Sole(front);
            var middle = Sole(ClimberGait.Sole);
            var top = ground.HeightAt(toe.X, toe.Z);
            var rise = top - ground.HeightAt(middle.X, middle.Z);
            var depth = top - toe.Y - 0.03;
            if (!(depth > 0 && rise > 0 && double.IsFinite(rise)))
            {
                continue;
            }
            var grade = rise / (front - ClimberGait.Sole);
            var back = new V3(0, 0, 1).Rotated(Quat.FromAxisAngle(V3.Up, splay[leg]));
            var lift = blend * Smooth(rise / 0.01) * Smooth((0.32 - depth) / 0.08) * depth / (1 + grade * grade);
            ankles = ankles.With(leg, ankles[leg] + (V3.Up + back * grade) * lift);
        }
        return stance with { Ankles = ankles };
    }

    /// <summary>The rope already eases the bend back to zero once he leaves the ground.
    /// Use the same bend as his wrist targets until it dies away. Turning his trunk towards
    /// the rope mustn't rotate planted boots off their prints.</summary>
    public static Stance AtRope(Stance gait, RopeHands hands, GaitMode mode, double turn, bool onRungs = false)
    {
        var onFeet = mode is GaitMode.Ground or GaitMode.Across or GaitMode.Upright;
        var stance = RopeFrames.Held(gait, hands, onFeet);
        // The walking blend can retain a print yaw for the first few rung frames.
        // Use the rig's usual rung orientation from first contact.
        if (onRungs && mode == GaitMode.Upright && stance.Splay is not null)
        {
            return stance with { Splay = null };
        }
        // Keep the normal stance for residual turns within the boot's usual splay.
        // The fall solver starts from these same bones.
        var brace = mode == GaitMode.Ground && gait.Splay is not null
            ? Smooth((Math.Abs(turn) - 0.06) / 0.04) : 0;
        if (!onFeet || onRungs || (hands.Stoop <= 0.001 && brace == 0))
        {
            return stance;
        }
        // Rope yaw and stoop ease independently. Even a shallow reach turns the root.
        var stoop = Smooth(hands.Stoop / 0.2);
        var undo = -turn * (stoop + (1 - stoop) * brace);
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
            if (hands.Stoop > 0.5)
            {
                // Deep in a crouch the raised ankle passes very close to the hip.
                // Bend across the direction of travel so a fore-aft swing doesn't
                // whip the knee up and down. Fade out before the leg goes horizontal.
                var leg = (stance.Hips + HipOffset(stance, side) - ankles[side]).Normalized();
                var lateral = leg.Cross(new V3(0, 0, sign).Rotated(back));
                var folded = Smooth((hands.Stoop - 0.5) / 0.4) * Smooth(leg.Y / 0.15);
                across = across.Lerp(lateral.Normalized(), folded);
            }
            return forward.Lerp(across, outwards);
        }
        return stance with
        {
            Knees = hands.Stoop <= 0.001 ? stance.Knees : new(Knee(0), Knee(1)),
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
        // The rope may have turned his torso well away from his prints. Unwind
        // that correction as the feet leave the prints, before the rung takeover.
        var target = OnRungs.On(walk, rungs, default) with { Splay = null };
        if (progress == 1)
        {
            return target;
        }
        // Change direction after the leading boot is halfway through its lift.
        var align = Smooth((progress - 0.375) / 0.625);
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
            Splay = walk.Splay is { } yaw
                ? new Pair<double>(yaw.Left + (-0.06 - yaw.Left) * align, yaw.Right + (0.06 - yaw.Right) * align)
                : walk.Splay,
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
