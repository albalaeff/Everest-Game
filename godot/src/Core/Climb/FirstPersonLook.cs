using System;

namespace Everest.Core.Climb;

/// <summary>
/// Which way the climber looks (today's `FirstPersonLook`): the head turned left and right
/// (<see cref="Yaw"/>) and up and down (<see cref="Pitch"/>), in radians, by the mouse held by the
/// game window, as first-person games do, or by a stick. It's the picture's own: the simulation never
/// hears where a climber looks. A head turns no further than a neck and shoulders let it from the way
/// the body faces, and looks down to its own boots.
///
/// The mouse and the stick turn where the head is going; the head itself, which the picture is drawn
/// from, follows a few hundredths of a second behind, by the same share of the way each second however
/// many frames that second is cut into, as first-person games smooth a look: a mouse that reports
/// unevenly, or a frame late, doesn't jolt the picture.
/// </summary>
public sealed class FirstPersonLook
{
    /// <summary>Radians a pixel of mouse turns the head.</summary>
    public const double Mouse = 0.0022;
    /// <summary>How far the head tips: down to the boots, and up past the towers' tops.</summary>
    public const double Down = -1.45;
    public const double Up = 1.3;
    /// <summary>How far round from the way the body faces the head turns, neck and shoulders together,
    /// in radians, either way: past it, a body that can turn turns, and one that can't, on a ladder or
    /// a face, keeps the head from looking through its own back.</summary>
    public const double Around = 1.9;
    /// <summary>How long the head takes to come most of the way (1 − 1/e) to where it's turned, seconds.</summary>
    public const double Settle = 0.035;

    /// <summary>How far round from the body the head was going last frame, where it was going, and
    /// where the body faced: none while nothing holds it.</summary>
    private (double Off, double Yaw, double Body)? _held;

    /// <summary>The head's turn about the vertical: 0 looks up the valley, and it grows to the left.</summary>
    public double Yaw { get; private set; }

    /// <summary>The head's tip: 0 level, up positive.</summary>
    public double Pitch { get; private set; } = -0.08;

    /// <summary>Where the head is going: the turn it comes to once it settles.</summary>
    public double AimYaw { get; private set; }

    /// <summary>Where the head is going: the tip it comes to once it settles.</summary>
    public double AimPitch { get; private set; } = -0.08;

    /// <summary>Looks a way, at once: where the climb starts, a tent's way in, and a test's.</summary>
    public void Face(double yaw, double? pitch = null)
    {
        AimYaw = yaw;
        AimPitch = Tip(pitch ?? AimPitch);
        Yaw = AimYaw;
        Pitch = AimPitch;
        _held = null;
    }

    /// <summary>Turns where the head is going by so many radians, left and up positive.</summary>
    public void Turn(double left, double up)
    {
        AimYaw += left;
        AimPitch = Tip(AimPitch + up);
    }

    /// <summary>
    /// A frame, <paramref name="seconds"/> after the last, the body facing <paramref name="body"/> about
    /// the vertical: the head brought that much nearer to where it's going, and kept within
    /// <see cref="Around"/> of the body. A body that <paramref name="turns"/>, on its feet, turns after
    /// the head, and the head comes round with it; one that doesn't, on a ladder or a face, holds where
    /// the head is going too, so the mouse turned past the limit doesn't have to be turned back as far
    /// before the head moves. None for <paramref name="body"/> when nothing holds the head, as the god
    /// mode's camera flies.
    /// </summary>
    public void Follow(double seconds, double? body, bool turns = true)
    {
        if (body is not { } faced || turns)
        {
            _held = null;
        }
        else
        {
            // How far round from the body the head is going: from where it was last frame, by as far
            // as it was turned since and the body turned, so a fast turn of the mouse past the limit
            // is held at its own side, not at the other.
            var off = _held is { } held
                ? held.Off + (AimYaw - held.Yaw) - Round(faced - held.Body)
                : Round(AimYaw - faced);
            var kept = Within(off);
            // Moved by as much as it's over, so the turn keeps its count of whole turns.
            AimYaw += kept - off;
            _held = (kept, AimYaw, faced);
        }
        var share = seconds > 0 ? 1 - Math.Exp(-seconds / Settle) : 0;
        Yaw += (AimYaw - Yaw) * share;
        Pitch += (AimPitch - Pitch) * share;
        if (body is { } facing)
        {
            var off = Round(Yaw - facing);
            Yaw += Within(off) - off;
        }
    }

    /// <summary>An angle round from the body, kept within <see cref="Around"/> of it.</summary>
    private static double Within(double off) => Math.Clamp(off, -Around, Around);

    /// <summary>An angle the short way round, from −π to π.</summary>
    private static double Round(double angle) => Math.Atan2(Math.Sin(angle), Math.Cos(angle));

    private static double Tip(double pitch) => Math.Clamp(pitch, Down, Up);
}
