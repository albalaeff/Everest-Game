using System;
using Everest.Core.Climb;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Ropework;

/// <summary>
/// The player's eyes while their body is down (#375, today's <c>Climbers.eyes</c> and
/// <c>ClimberFigure.eyesOnNeck</c>, #455): falling, lying where it came to rest or getting up, the
/// head turns on the neck as the body carries it, towards where they look, as far as a neck turns
/// (their look's own reach from a body held upright); the neck bends at its base for part of the tip
/// and the head nods on top of it for the rest, so the eyes never come down among the shoulders; and
/// the eyes are kept off the ground and the ice, past the picture's nearest corners.
/// </summary>
public static class FallEyes
{
    /// <summary>How far the eyes are kept off the ground, in metres.</summary>
    public const double OffTheGround = 0.15;

    /// <summary>How close to a rail's centre the returning eyes can follow the head up, in metres.</summary>
    private const double RailReach = 0.1;

    /// <summary>Radius of the padded sleeve where it meets the cuff, in metres.</summary>
    private const double Sleeve = 0.06;

    /// <summary>How much of a head's tip the neck bends at its base (today's <c>NECK_BENDS</c>).</summary>
    private const double NeckBends = 0.5;

    /// <summary>Where the head sits on the neck, in the neck's frame (the rig's own).</summary>
    private static readonly V3 HeadOnNeck = new(0, 0.09, -0.01);

    /// <summary>Where the eyes are in the world, the body as <paramref name="pose"/> was last posed,
    /// looking the world's way <paramref name="yaw"/> about the vertical and <paramref name="pitch"/>
    /// up, kept off <paramref name="ground"/> and clear of the raised sleeve on a ladder return.</summary>
    public static V3 Of(FigurePose pose, double yaw, double pitch, IFallGround ground, ClimberView view, RouteKit? kit)
    {
        var (turn, tip) = HeadLook(pose, yaw, pitch);
        var bend = tip * NeckBends;
        var eye = new V3(0, ClimberRig.EyesUp - HeadOnNeck.Y, -ClimberRig.EyesForward - HeadOnNeck.Z)
            .Rotated(Quat.FromEuler(tip - bend, turn, 0, EulerOrder.Yxz)) + HeadOnNeck;
        eye = eye.Rotated(Quat.FromEuler(bend, 0, 0, EulerOrder.Yxz));
        var eyes = pose.OnBone(ClimberRig.Neck, eye.X, eye.Y, eye.Z);
        ground.Around(pose.OnBone(ClimberRig.Pelvis, 0, 0, 0));
        var depth = ground.Depth(eyes, out var outward);
        if (depth < OffTheGround)
        {
            return eyes + outward * (OffTheGround - depth);
        }
        if (view.Walking != Direction.Up || view.Second != view.First || Crossing(view, kit) is not { } ladder)
        {
            return eyes;
        }
        var room = Math.Min(depth - OffTheGround, ladder.Start.Y - OffTheGround - eyes.Y);
        var shoulder = pose.OnBone(ClimberRig.UpperArmL, 0, 0, 0);
        var elbow = pose.OnBone(ClimberRig.ForearmL, 0, 0, 0);
        // The middle of the cuff, five centimetres up the forearm from the wrist.
        var cuff = pose.OnBone(ClimberRig.HandL, 0, 0.05, 0);
        return PastCuff(eyes, yaw, shoulder, elbow, cuff, room);
    }

    /// <summary>When the left shoulder has crossed to the right of the look, the cuff can
    /// pass through the eyes. Lean away only while the elbow is in front, and up as the cuff drops.
    /// Limit the movement to the space clear of both ice and ladder.</summary>
    internal static V3 PastCuff(V3 eyes, double yaw, V3 shoulder, V3 elbow, V3 cuff, double room)
    {
        var right = new V3(Math.Cos(yaw), 0, -Math.Sin(yaw));
        var across = (shoulder - eyes).Dot(right);
        var ahead = (elbow - eyes).Dot(Ahead(yaw, 0));
        var lean = Math.Min(ClimberRig.EyesForward, Sleeve + ClimberRig.EyesForward - eyes.DistanceTo(cuff));
        lean = Math.Min(lean, Math.Min(across - ClimberRig.EyesForward, ahead - Sleeve));
        lean = Math.Min(lean, room);
        if (lean <= 0)
        {
            return eyes;
        }
        var away = V3.Up * Math.Max(0, eyes.Y - cuff.Y) - right * across;
        return eyes + away.Normalized() * lean;
    }

    private static KitLadder? Crossing(ClimberView view, RouteKit? kit)
    {
        if (kit is null || view is not { Falling: true, Hanging: true, Moving: true, Hauled: false, First: { } line })
        {
            return null;
        }
        // Only a short crossing on the jumar's own line, never a wall or a long span.
        foreach (var ladder in kit.Ladders)
        {
            if (ladder.Id == line && ladder.Condition == LadderCondition.Whole && ladder.Start.Y == ladder.End.Y &&
                ladder.Length <= 2 * RouteKit.Section)
            {
                return ladder;
            }
        }
        return null;
    }

    /// <summary>Coming back over a horizontal ladder, the head can be clear while the eyes
    /// on the posed neck still look through a rail. Bring them up only as far as its top,
    /// easing in with the head's rise and out with the distance from the rail.</summary>
    internal static V3 OverRail(V3 eyes, V3 head, double pitch, ClimberView view, RouteKit kit)
    {
        if (pitch <= 0 || Crossing(view, kit) is not { } ladder)
        {
            return eyes;
        }
        var off = eyes - ladder.Start;
        var along = off.Dot(ladder.Laid.Az);
        if (along < 0 || along > ladder.Length || Math.Abs(off.Y) >= RouteKit.Rail)
        {
            return eyes;
        }
        var across = Math.Abs(off.Dot(ladder.Right)) - RouteKit.Width / 2;
        var distance = Math.Sqrt(across * across + off.Y * off.Y);
        var top = ladder.Start.Y + RouteKit.Rail;
        // Limit the lift to the upward part of the face's reach. Keep the look itself.
        var lift = Math.Min(top - eyes.Y, head.Y - top);
        lift = Math.Min(lift, ClimberRig.EyesForward * Math.Sin(pitch));
        return eyes + V3.Up * Math.Max(0, Math.Min(lift, RailReach - distance));
    }

    /// <summary>
    /// A look the world's way <paramref name="yaw"/> about the vertical and <paramref name="pitch"/>
    /// up as the head of the body, however it lies now, can have it (today's <c>headLook</c>'s yaw and
    /// pitch): turned from its neck no further than the neck turns; a look past that comes back to the
    /// nearest the neck lets, so a body that tumbles carries the look round with it, and the eyes
    /// never look back through it. The look as it is where the neck lets it be, the yaw the short
    /// way round from <paramref name="yaw"/>, keeping its whole turns.
    /// </summary>
    public static (double Yaw, double Pitch) Kept(FigurePose pose, double yaw, double pitch)
    {
        var neck = Quat.FromRotation(pose.Root) * pose.Rig.Turns[ClimberRig.Neck];
        var way = Ahead(yaw, pitch).Rotated(neck.Inverse());
        var turn = Math.Atan2(-way.X, -way.Z);
        var tip = Math.Asin(Math.Clamp(way.Y, -1, 1));
        var keptTurn = Math.Clamp(turn, -FirstPersonLook.Around, FirstPersonLook.Around);
        var keptTip = Math.Clamp(tip, FirstPersonLook.Down, FirstPersonLook.Up);
        if (keptTurn == turn && keptTip == tip)
        {
            return (yaw, pitch);
        }
        var kept = Ahead(keptTurn, keptTip).Rotated(neck);
        var keptYaw = Math.Atan2(-kept.X, -kept.Z);
        return (yaw + Math.Atan2(Math.Sin(keptYaw - yaw), Math.Cos(keptYaw - yaw)), Math.Asin(Math.Clamp(kept.Y, -1, 1)));
    }

    /// <summary>The way ahead of a look <paramref name="yaw"/> about the vertical and
    /// <paramref name="pitch"/> up.</summary>
    private static V3 Ahead(double yaw, double pitch) =>
        new(-Math.Sin(yaw) * Math.Cos(pitch), Math.Sin(pitch), -Math.Cos(yaw) * Math.Cos(pitch));

    /// <summary>The head's turn about its neck and its tip up, towards the world's way
    /// <paramref name="yaw"/> and <paramref name="pitch"/>, kept within the neck's reach.</summary>
    public static (double Turn, double Tip) HeadLook(FigurePose pose, double yaw, double pitch)
    {
        var neck = Quat.FromRotation(pose.Root) * pose.Rig.Turns[ClimberRig.Neck];
        var way = Ahead(yaw, pitch).Rotated(neck.Inverse());
        var turn = Math.Atan2(-way.X, -way.Z);
        var tip = Math.Asin(Math.Clamp(way.Y, -1, 1));
        return (Math.Clamp(turn, -FirstPersonLook.Around, FirstPersonLook.Around), Math.Clamp(tip, FirstPersonLook.Down, FirstPersonLook.Up));
    }
}
