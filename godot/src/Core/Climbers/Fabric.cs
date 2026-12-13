using System;
using System.Threading.Tasks;

namespace Everest.Core.Climbers;

/// <summary>
/// The pattern of a climber's cloth (#403), as today's game bakes it on the graphics card
/// (<c>TextureBaker.FABRIC</c>), baked here on the processor once at load: the slopes of its
/// creases in red and green, long folds running across it as they run round a sleeve or a leg,
/// softer ones between; the weave of its threads in blue; and the blotches that wear and dirt
/// leave in alpha. It repeats, each way.
/// </summary>
public static class Fabric
{
    /// <summary>The pattern <paramref name="size"/> texels each way, four bytes a texel, row by
    /// row from the texture's first row (its v = 0).</summary>
    public static byte[] Bake(int size = 512)
    {
        var texels = new byte[size * size * 4];
        Parallel.For(0, size, row =>
        {
            for (var column = 0; column < size; column++)
            {
                var (u, v) = ((column + 0.5) / size, (row + 0.5) / size);
                var (red, green, blue, alpha) = Pattern(u, v);
                var at = (row * size + column) * 4;
                texels[at] = Byte(red);
                texels[at + 1] = Byte(green);
                texels[at + 2] = Byte(blue);
                texels[at + 3] = Byte(alpha);
            }
        });
        return texels;
    }

    /// <summary>The pattern at a place of the texture, each part 0 to 1.</summary>
    public static (double Red, double Green, double Blue, double Alpha) Pattern(double u, double v)
    {
        const double dx = 1.0 / 1024;
        var here = Creases(u, v);
        var slopeU = (Creases(u + dx, v) - here) / dx;
        var slopeV = (Creases(u, v + dx) - here) / dx;
        var (threadU, threadV) = (u * 2 * Math.PI * 192, v * 2 * Math.PI * 192);
        var weave = 0.5 + 0.5 * Math.Sin(threadU) * Math.Sin(threadV + Math.PI / 2 * (Math.Sin(threadU * 0.5) >= 0 ? 1 : 0));
        var wear = Fractal(u + 0.37, v + 0.37, 6, 6, 5);
        return (Math.Clamp(0.5 - slopeU * 0.012, 0, 1), Math.Clamp(0.5 - slopeV * 0.012, 0, 1), weave, wear);
    }

    private static double Creases(double u, double v)
    {
        var wander = Fractal(u, v, 4, 4, 3);
        var folds = Fractal(u, v + wander * 0.08, 5, 26, 4);
        var soft = Fractal(u + 0.23, v + 0.23, 9, 9, 3);
        return folds * 0.75 + soft * 0.25;
    }

    /// <summary>Layers of lumps, the first <paramref name="across"/> cells across and
    /// <paramref name="up"/> up, each layer twice as fine and half as strong; each keeps a whole
    /// number of cells each way, so it meets itself.</summary>
    private static double Fractal(double u, double v, double across, double up, int octaves)
    {
        var (sum, strength, total) = (0.0, 0.5, 0.0);
        for (var octave = 0; octave < octaves; octave++)
        {
            var (x, y) = (u * across, v * up);
            var (cellX, cellY) = (Math.Floor(x), Math.Floor(y));
            var (shareX, shareY) = (x - cellX, y - cellY);
            shareX = shareX * shareX * (3 - 2 * shareX);
            shareY = shareY * shareY * (3 - 2 * shareY);
            var a = Corner(cellX, cellY, across, up, octave);
            var b = Corner(cellX + 1, cellY, across, up, octave);
            var c = Corner(cellX, cellY + 1, across, up, octave);
            var d = Corner(cellX + 1, cellY + 1, across, up, octave);
            sum += strength * (a + (b - a) * shareX + (c + (d - c) * shareX - a - (b - a) * shareX) * shareY);
            total += strength;
            strength *= 0.5;
            across *= 2;
            up *= 2;
        }
        return sum / total;
    }

    private static double Corner(double cellX, double cellY, double across, double up, int octave)
    {
        var x = Wrap(cellX, across) + octave * 7.3;
        var y = Wrap(cellY, up) + octave * 7.3;
        var hashed = Math.Sin(x * 127.1 + y * 311.7) * 43758.5453;
        return hashed - Math.Floor(hashed);
    }

    private static double Wrap(double cell, double period) => cell - period * Math.Floor(cell / period);

    private static byte Byte(double share) => (byte)Math.Clamp((int)Math.Round(share * 255), 0, 255);
}
