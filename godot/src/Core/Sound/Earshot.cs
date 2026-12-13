using System;

namespace Everest.Core.Sound;

/// <summary>How a sound reaches the ears from where it's made: how loud, as a share of how loud it
/// is near; how bright, the pitch above which the air and the snow have taken it, in Hz; to which
/// side; and how much of it is the Icefall's echo, more the farther off.</summary>
public readonly record struct Reached(double Gain, double Cutoff, double Pan, double Echo);

/// <summary>
/// How far a kind of sound carries (#352, #371): as loud as the player's own within
/// <c>near</c> metres, quieter the farther off, and not heard at all past <c>heard</c>; duller the
/// farther, as the snow all round soaks up the high notes, to a third of its brightness every
/// <c>dulled</c> metres; more of it the echo off the ice the farther off it's made, which is how
/// the ears tell how far.
/// </summary>
public sealed class Earshot(double heard, double near, double dulled)
{
    /// <summary>The brightest a sound is heard, in Hz, and the dullest, far off.</summary>
    public const double Bright = 18000;
    public const double Dull = 500;

    /// <summary>How much of a sound is echo at the ears, and at most, far off; and how far off it's
    /// half of the most, in metres.</summary>
    private const double EchoOwn = 0.04;
    private const double EchoMost = 0.55;
    private const double EchoHalf = 25;

    /// <summary>How a sound made where <paramref name="from"/> says reaches the ears; none past
    /// earshot.</summary>
    public Reached? Reach(Heard from)
    {
        var far = Math.Max(from.Distance, 0);
        if (!from.Own && far > heard)
        {
            return null;
        }
        var side = Math.Min(Math.Max(from.Pan, -1), 1);
        if (from.Own)
        {
            return new Reached(1, Bright, side, EchoOwn);
        }
        return new Reached(
            1 / (1 + far / near),
            Dull + (Bright - Dull) * Math.Exp(-far / dulled),
            side,
            EchoOwn + (EchoMost - EchoOwn) * far / (far + EchoHalf));
    }
}
