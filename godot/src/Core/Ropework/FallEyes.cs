using System;
using Everest.Core.Climb;
using Everest.Core.Climbers;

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

    /// <summary>How much of a head's tip the neck bends at its base (today's <c>NECK_BENDS</c>).</summary>
    private const double NeckBends = 0.5;

    /// <summary>Where the head sits on the neck, in the neck's frame (the rig's own).</summary>
    private static readonly V3 HeadOnNeck = new(0, 0.09, -0.01);

    /// <summary>Where the eyes are in the world, the body as <paramref name="pose"/> was last posed,
    /// looking the world's way <paramref name="yaw"/> about the vertical and <paramref name="pitch"/>
    /// up, kept off <paramref name="ground"/> (looked at round <paramref name="middle"/>).</summary>
    public static V3 Of(FigurePose pose, double yaw, double pitch, IFallGround ground, V3 middle)
    {
        var (turn, tip) = HeadLook(pose, yaw, pitch);
        var bend = tip * NeckBends;
        var eye = new V3(0, ClimberRig.EyesUp - HeadOnNeck.Y, -ClimberRig.EyesForward - HeadOnNeck.Z)
            .Rotated(Quat.FromEuler(tip - bend, turn, 0, EulerOrder.Yxz)) + HeadOnNeck;
        eye = eye.Rotated(Quat.FromEuler(bend, 0, 0, EulerOrder.Yxz));
        var eyes = pose.OnBone(ClimberRig.Neck, eye.X, eye.Y, eye.Z);
        ground.Around(middle);
        var depth = ground.Depth(eyes, out var outward);
        return depth < OffTheGround ? eyes + outward * (OffTheGround - depth) : eyes;
    }

    /// <summary>The head's turn about its neck and its tip up, towards the world's way
    /// <paramref name="yaw"/> and <paramref name="pitch"/>, kept within the neck's reach.</summary>
    public static (double Turn, double Tip) HeadLook(FigurePose pose, double yaw, double pitch)
    {
        var neck = Quat.FromRotation(pose.Root) * pose.Rig.Turns[ClimberRig.Neck];
        var ahead = new V3(-Math.Sin(yaw) * Math.Cos(pitch), Math.Sin(pitch), -Math.Cos(yaw) * Math.Cos(pitch));
        var way = ahead.Rotated(neck.Inverse());
        var turn = Math.Atan2(-way.X, -way.Z);
        var tip = Math.Asin(Math.Clamp(way.Y, -1, 1));
        return (Math.Clamp(turn, -FirstPersonLook.Around, FirstPersonLook.Around), Math.Clamp(tip, FirstPersonLook.Down, FirstPersonLook.Up));
    }
}
