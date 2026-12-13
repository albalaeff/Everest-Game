using System;

namespace Everest.Core.Ropes;

/// <summary>
/// A kernmantle rope's sheath, once round it (across) and as far along it (up), as today's game
/// bakes it (<c>TextureBaker.ROPE</c>, #329, #453): sixteen yarns each way wound round the core at
/// 45°, braided two over and two under, as a static line's sheath is. The slopes of the yarn on
/// top in red and green, along the rope and round it; which yarn is a tracer of another colour in
/// blue, a light one at half and a dark one at full; and how high the yarn stands in alpha, for the
/// grooves' shade. Baked once when the kit is built, into bytes a texture is made of.
/// </summary>
public static class RopeBraid
{
    /// <summary>How long the pattern is along the rope, once round it, in metres: a yarn's turn at
    /// 45° round a 9 mm rope.</summary>
    public const double Metres = 0.028;

    /// <summary>The pattern <paramref name="size"/> texels square, four bytes a texel (red, green,
    /// blue, alpha), row by row from the first; each texel the pattern at its middle.</summary>
    public static byte[] Bake(int size = 512)
    {
        var bytes = new byte[size * size * 4];
        for (var row = 0; row < size; row++)
        {
            for (var column = 0; column < size; column++)
            {
                var (r, g, b, a) = Pattern((column + 0.5) / size, (row + 0.5) / size);
                var at = (row * size + column) * 4;
                bytes[at] = Byte(r);
                bytes[at + 1] = Byte(g);
                bytes[at + 2] = Byte(b);
                bytes[at + 3] = Byte(a);
            }
        }
        return bytes;
    }

    /// <summary>The pattern at a point of it, each number 0 to 1.</summary>
    public static (double R, double G, double B, double A) Pattern(double u, double v)
    {
        const double dx = 1.0 / 512.0;
        var here = Yarn(u, v);
        var slopeX = (Yarn(u, v + dx) - here) / dx;
        var slopeY = (Yarn(u + dx, v) - here) / dx;
        var a = Math.Floor((u + v) * 16);
        var b = Math.Floor((u - v) * 16);
        var aOnTop = Mod(a + b, 4) < 2;
        var carrier = Mod(aOnTop ? a : b + 5, 16);
        var tracer = carrier is 3 or 11 ? 0.5 : carrier == 7 ? 1.0 : 0.0;
        return (Math.Clamp(0.5 - slopeX * 0.004, 0, 1), Math.Clamp(0.5 - slopeY * 0.004, 0, 1), tracer, here);
    }

    /// <summary>How high the yarn on top stands at a point: highest along its middle, a little
    /// higher where it crosses over the yarn under it.</summary>
    private static double Yarn(double u, double v)
    {
        var a = (u + v) * 16;
        var b = (u - v) * 16;
        var aOnTop = Mod(Math.Floor(a) + Math.Floor(b), 4) < 2;
        var across = aOnTop ? Fract(a) : Fract(b);
        var along = aOnTop ? Fract(b) : Fract(a);
        return Math.Pow(Math.Sin(Math.PI * across), 0.7) * (0.72 + 0.28 * Math.Sin(Math.PI * along));
    }

    /// <summary>GLSL's <c>mod</c>: never negative for a positive <paramref name="by"/>.</summary>
    private static double Mod(double value, double by) => value - by * Math.Floor(value / by);

    private static double Fract(double value) => value - Math.Floor(value);

    private static byte Byte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255, MidpointRounding.AwayFromZero);
}
