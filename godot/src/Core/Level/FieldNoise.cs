using System;
using Everest.Simulation;

namespace Everest.Core.Level;

/// <summary>A cell of broken ice a point falls in: how far its centre is, how far the next nearest, the
/// cell's own number from 0 to 1, and the way to its centre, in cells.</summary>
public readonly record struct IceCell(double Nearest, double Next, double Id, double TowardX, double TowardZ);

/// <summary>
/// The noise the 3D ground is shaped by (`FieldNoise` in src/rendering3d/field-noise.ts): smooth
/// lumps, ridges and cells of broken blocks over a plane, each a pure function of the point and the
/// level's seed, so the same level is built the same on every machine, a vertex at a time, with no
/// table to fill first. Values run 0 to 1.
/// </summary>
public sealed class FieldNoise(double seed)
{
    private readonly double _seed = seed;

    /// <summary>A number from 0 to 1 for a corner of the grid, the same every time.</summary>
    public double Corner(double x, double z, double layer = 0)
    {
        var hash = unchecked(
            JsMath.ToInt32(x) * 374761393 + JsMath.ToInt32(z) * 668265263 + JsMath.ToInt32(_seed + layer) * 1442695041);
        hash = unchecked((hash ^ (hash >>> 13)) * 1274126177);
        hash ^= hash >>> 16;
        return unchecked((uint)hash) / 4294967296.0;
    }

    /// <summary>Smooth lumps a unit across.</summary>
    public double At(double x, double z, double layer = 0)
    {
        var left = Math.Floor(x);
        var near = Math.Floor(z);
        var across = Eased(x - left);
        var along = Eased(z - near);
        var a = Corner(left, near, layer);
        var b = Corner(left + 1, near, layer);
        var c = Corner(left, near + 1, layer);
        var d = Corner(left + 1, near + 1, layer);
        return a + (b - a) * across + (c - a) * along + (a - b - c + d) * across * along;
    }

    /// <summary>Lumps in <paramref name="octaves"/> layers, each twice as fine and half as strong as the one before.</summary>
    public double Fractal(double x, double z, int octaves, double layer = 0)
    {
        var sum = 0.0;
        var weight = 0.0;
        var strength = 1.0;
        var scale = 1.0;
        for (var octave = 0; octave < octaves; octave++)
        {
            sum += At(x * scale, z * scale, layer + octave * 17) * strength;
            weight += strength;
            strength *= 0.5;
            scale *= 2.03;
        }
        return sum / weight;
    }

    /// <summary>Ridges: the lumps folded about their middle, sharp along the crests.</summary>
    public double Ridged(double x, double z, int octaves, double layer = 0)
    {
        var sum = 0.0;
        var weight = 0.0;
        var strength = 1.0;
        var scale = 1.0;
        var carried = 1.0;
        for (var octave = 0; octave < octaves; octave++)
        {
            var fold = 1 - Math.Abs(2 * At(x * scale, z * scale, layer + octave * 31) - 1);
            var crest = fold * fold;
            sum += crest * strength * carried;
            weight += strength;
            carried = Math.Min(1, crest * 1.6 + 0.2);
            strength *= 0.5;
            scale *= 2.07;
        }
        return sum / weight;
    }

    /// <summary>The broken block a point is in, among blocks <paramref name="size"/> metres across.</summary>
    public IceCell Cell(double x, double z, double size, double layer = 0)
    {
        var cellX = x / size;
        var cellZ = z / size;
        var column = Math.Floor(cellX);
        var row = Math.Floor(cellZ);
        var nearest = 9.0;
        var next = 9.0;
        var id = 0.0;
        var towardX = 0.0;
        var towardZ = 0.0;
        for (var dz = -1; dz <= 1; dz++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var offX = column + dx + 0.12 + 0.76 * Corner(column + dx, row + dz, layer) - cellX;
                var offZ = row + dz + 0.12 + 0.76 * Corner(column + dx, row + dz, layer + 7) - cellZ;
                var distance = V8.Hypot(offX, offZ);
                if (distance < nearest)
                {
                    next = nearest;
                    nearest = distance;
                    id = Corner(column + dx, row + dz, layer + 13);
                    towardX = offX;
                    towardZ = offZ;
                }
                else if (distance < next)
                {
                    next = distance;
                }
            }
        }
        return new IceCell(nearest, next, id, towardX, towardZ);
    }

    /// <summary>0 below <paramref name="from"/>, 1 above <paramref name="to"/>, eased between;
    /// <paramref name="from"/> may be the greater, for a fall.</summary>
    public static double Smooth(double from, double to, double value)
    {
        var share = Math.Min(Math.Max((value - from) / (to - from), 0), 1);
        return share * share * (3 - 2 * share);
    }

    private static double Eased(double share) => share * share * (3 - 2 * share);
}
