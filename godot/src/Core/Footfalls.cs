using System;
using System.Collections.Generic;
using Everest.Core.Level;

namespace Everest.Core;

/// <summary>
/// Where boots come down walking the route (#393): a step every <see cref="Gait.Step"/> metres,
/// left and right of the line, the toes turned a little out, never on a ladder or up a wall. Each
/// walker has a gait of their own, so two who walk the same line leave two lines of prints, one
/// half in the other's.
/// </summary>
public static class Footfalls
{
    /// <summary>A boot coming down: where in the world, the way its toe points (a yaw), which
    /// foot, and how far along the route.</summary>
    public readonly record struct Footfall(double X, double Y, double Z, double Heading, bool Left, double Distance);

    /// <summary>How someone walks: how far apart their steps are, how far apart their feet, how far
    /// they keep from the line's middle, how much their toes turn out, and how unevenly.</summary>
    public sealed record Gait(double Step, double Apart, double Aside, double ToeOut, double Wander, int Seed)
    {
        public static readonly Gait Player = new(0.62, 0.21, 0.0, 0.12, 0.02, 7);
        public static readonly Gait Pemba = new(0.66, 0.19, -0.05, 0.16, 0.025, 11);
    }

    /// <summary>The steepest the line may be for a boot to leave a print on it: past this the feet
    /// are kicking into a wall.</summary>
    public const double Steepest = 0.55;

    /// <summary>The steps someone with <paramref name="gait"/> takes from <paramref name="from"/> to
    /// <paramref name="to"/> metres along the line.</summary>
    public static IEnumerable<Footfall> Walk(Route route, double from, double to, Gait gait)
    {
        // Steps fall at whole numbers of strides from the route's start, so the same walker leaves
        // the same prints wherever they started walking.
        return Between(route, Math.Ceiling(from / gait.Step), to, gait, 1);
    }

    /// <summary>Only landings crossed this frame, in travel order. The departing endpoint
    /// is open so a stop or reversal on a mark never stamps it twice.</summary>
    public static IEnumerable<Footfall> Crossed(Route route, double from, double to, Gait gait)
    {
        if (from == to || Math.Abs(to - from) > 1.5)
        {
            return [];
        }
        var way = to > from ? 1 : -1;
        var first = way * (Math.Floor(way * from / gait.Step + 1e-9) + 1);
        return Between(route, first, to, gait, way);
    }

    private static IEnumerable<Footfall> Between(Route route, double first, double to, Gait gait, int way)
    {
        for (var count = first; way * (count * gait.Step - to) <= 1e-9; count += way)
        {
            var distance = count * gait.Step;
            var left = ((long)count & 1) == 0;
            var jitter = Jitter(gait.Seed, (long)count);
            var at = route.At(distance + jitter.Along * gait.Wander);
            if (at.Ladder is not null || Math.Abs(route.Steepness(distance)) > Steepest)
            {
                continue;
            }
            var heading = at.Heading;
            var (rightX, rightZ) = (Math.Cos(heading), -Math.Sin(heading));
            var side = gait.Aside + (left ? -0.5 : 0.5) * gait.Apart + jitter.Across * gait.Wander;
            var toeOut = (left ? 1 : -1) * (gait.ToeOut + jitter.Turn * 0.06);
            yield return new Footfall(at.X + rightX * side, at.Y, at.Z + rightZ * side, heading + toeOut + (way < 0 ? Math.PI : 0),
                way > 0 ? left : !left, distance);
        }
    }

    /// <summary>
    /// The trench the route's climbers have trodden before the player: a lane packed down the
    /// trail's middle and, in it, the prints of <paramref name="walkers"/> who walked it, the older
    /// the more slumped, as the snow has settled and been blown into them.
    /// </summary>
    public static void Tread(PrintMap map, Route route, int walkers = 7, int seed = 393, DrawnGround? ground = null)
    {
        var random = new Random(seed);
        var start = -route.Points[0].Z;
        var end = -route.Points[^1].Z;
        double Cover(double x, double z) => ground?.SurfaceAt(x, z).Cover ?? 1;
        map.Lane(start, end, 0.9, v => Cover(map.Trail.Aside(v), -v) * (0.012 + 0.012 * Wave(v, seed)),
            v => 0.05 * Math.Sin(v / 7.3 + seed));
        for (var walker = 0; walker < walkers; walker++)
        {
            var age = 1 - (walker + 1.0) / walkers;
            var gait = new Gait(
                0.58 + 0.12 * random.NextDouble(),
                0.17 + 0.07 * random.NextDouble(),
                (random.NextDouble() - 0.5) * 0.16,
                0.08 + 0.12 * random.NextDouble(),
                0.035,
                seed * 101 + walker);
            var depth = 0.018 + 0.02 * random.NextDouble();
            foreach (var step in Walk(route, 0, route.Length, gait))
            {
                var cover = Cover(step.X, step.Z);
                if (cover <= 0)
                {
                    continue;
                }
                map.Press(step.X, step.Z, step.Heading, step.Left, depth * cover * (0.8 + 0.4 * Jitter(gait.Seed, (long)(step.Distance * 7)).Along), 0.45 + 0.55 * age);
            }
        }
    }

    /// <summary>A step's own unevenness, the same every time: along, across and turned, each
    /// between −1 and 1.</summary>
    private static (double Along, double Across, double Turn) Jitter(int seed, long count)
    {
        var hash = unchecked(((ulong)count * 0x9E3779B97F4A7C15UL) ^ ((ulong)seed * 0xBF58476D1CE4E5B9UL));
        hash ^= hash >> 31;
        hash = unchecked(hash * 0x94D049BB133111EBUL);
        hash ^= hash >> 29;
        double Unit(int shift) => ((hash >> shift) & 0xFFFF) / 32767.5 - 1;
        return (Unit(0), Unit(16), Unit(32));
    }

    private static double Wave(double v, int seed) =>
        0.5 + 0.3 * Math.Sin(v / 11.0 + seed) + 0.2 * Math.Sin(v / 3.7 + 2 * seed);
}
