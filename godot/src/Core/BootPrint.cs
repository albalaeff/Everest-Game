using System;

namespace Everest.Core;

/// <summary>
/// The shape a boot presses into the snow, as today's game draws its prints (`TextureBaker.BOOT`
/// and `PRINT`): a double boot's sole, 31.6 cm long and 12.4 cm across at the ball, narrower at
/// the heel, the heel and the ball pressed in deepest and the arch less, and under it a crampon's
/// points, two rows of five. In metres about the print's middle, a right boot's, its toe to +y and
/// its right to +x; a left boot's is the same, mirrored.
/// </summary>
public static class BootPrint
{
    /// <summary>How far from its middle a print reaches, across and along, with its walls.</summary>
    public const double HalfAcross = 0.075;
    public const double HalfAlong = 0.175;

    /// <summary>1 well inside the sole's outline, falling to 0 over the last
    /// <paramref name="wall"/> metres in to it: how steep the print's walls are.</summary>
    public static double Inside(double x, double y, double wall)
    {
        // Narrower at the heel than at the ball.
        var half = 0.05 + 0.012 * SmoothStep(-0.12, 0.06, y);
        const double length = 0.155;
        var round = Math.Sqrt(Square(x / half) + Square(y / length));
        if (round > 1.3)
        {
            return 0;
        }
        // How far in from the outline the point is, in metres: the outline's ellipse, by its slope.
        var slope = Math.Sqrt(Square(x / (half * half)) + Square(y / (length * length))) / Math.Max(round, 1e-6);
        var inward = (1.05 - round) / Math.Max(slope, 1e-6);
        if (round < 1e-6)
        {
            inward = 1.05 * half;
        }
        return SmoothStep(0, wall, inward);
    }

    /// <summary>How far into a crampon point's hole a point is: two rows of five down the sole.</summary>
    public static double Points(double x, double y)
    {
        if (Math.Abs(y) > 0.135)
        {
            return 0;
        }
        var across = Math.Abs(x) - 0.034;
        var along = Modulo(y + 0.135, 0.056) - 0.028;
        return 1 - SmoothStep(0.004, 0.011, Math.Sqrt(across * across + along * along));
    }

    /// <summary>
    /// How far below the snow's surface a print <paramref name="depth"/> metres deep is at a point,
    /// in metres, and how far inside its outline the point is (1 well inside, 0 outside). A fresh
    /// print (<paramref name="slumped"/> 0) has steep walls and its crampon's holes; an old one (1)
    /// has slumped into a soft hollow with neither.
    /// </summary>
    public static (double Depth, double Inside) Pressed(double x, double y, double depth, double slumped)
    {
        // A right boot's forefoot reaches a little in, towards its big toe on the left.
        x += 0.007 * SmoothStep(-0.04, 0.1, y);
        // A fresh print's walls stand nearly straight; an old one's have slumped.
        var inside = Inside(x, y, 0.012 + 0.03 * slumped);
        if (inside <= 0)
        {
            return (0, 0);
        }
        var arch = Math.Exp(-Square((y + 0.015) / 0.035));
        var pressed = inside * (1 - 0.15 * arch) * depth;
        var holes = Points(x, y) * inside * 0.012 * (1 - slumped);
        return (pressed + holes, inside);
    }

    public static double SmoothStep(double from, double to, double value)
    {
        var share = Math.Clamp((value - from) / (to - from), 0, 1);
        return share * share * (3 - 2 * share);
    }

    private static double Square(double value) => value * value;

    private static double Modulo(double value, double by) => value - by * Math.Floor(value / by);
}
