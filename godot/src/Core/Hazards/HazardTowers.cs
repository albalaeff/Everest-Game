using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Core.Level;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Hazards;

/// <summary>A tower of ice standing over a serac stretch of the route (#315): the stretch it stands
/// over, a zone's or a training collapse's; the spot of the trail under it, how far along the
/// ground; its foot, in the world, and the way out from it to the trail, level; its shape, one of
/// the level's (<see cref="SeracField.Shapes"/>), and how it's sized, turned and leant, as a
/// matrix of twelve numbers, column by column.</summary>
public sealed record HazardTower(string Over, double Along, V3 Foot, V3 Out, int Shape, double Width, double Height, double Depth, double Lean, double[] Matrix)
{
    /// <summary>Where the trail is under it, in the world.</summary>
    public V3 Trail { get; init; }
}

/// <summary>
/// The towers that stand over the route's serac stretches (#315), as the 2D picture stands its own
/// over them (`HazardSigns.seracs`): the level's towers keep clear of the trail, and none stands near
/// the football field's or the hanging glacier's, so a serac that goes there needs one of these.
/// Spread along each stretch where the trail goes on foot (not where a ladder carries it over a
/// crevasse's walls), a few metres to one side of the trail and the next to the other, each on the
/// highest ice about its foot and leaning out over the trail, as tall as the 2D picture's; a
/// training collapse's tower stands right over its stretch. Pure, and the same every climb: they're
/// drawn from the level's seed and the stretches alone.
/// </summary>
public static class HazardTowers
{
    /// <summary>How tall they stand over the ice about them, in turn, in metres: the 2D picture's
    /// (`HazardSigns.TOWER_METRES`), over the 9 m the sources give the Icefall's.</summary>
    public static readonly double[] Heights = [15, 21, 17];

    /// <summary>About how far apart they stand along a stretch of the trail, in metres of the world,
    /// and how few stand over one.</summary>
    public const double Spacing = 9;
    public const int Fewest = 2;

    /// <summary>How far the trail's edge stays clear of a tower's foot, in metres: the level's
    /// (<c>SeracField</c>'s 2.4), and how far over the trail it leans, in radians.</summary>
    public const double Clear = 2.4;
    public const double Lean = 0.1;

    /// <summary>How far round its foot the ice is looked over for the highest, as a share of its
    /// half-width; and how much lower than the trail it may be before that side is no place for it
    /// (a crevasse), and how much higher (a wall), in metres.</summary>
    private const double Around = 0.8;

    /// <summary>How far on or back from its spot along the ground a tower may stand, in turn, where
    /// the ice at its spot won't hold it, in metres.</summary>
    private static readonly double[] Shifts = [0, 1.5, -1.5, 3, -3, 4.5, -4.5, 6, -6, 7.5, -7.5];
    private const double Lowest = 2.5;
    private const double Highest = 18;

    /// <summary>The towers over each serac stretch of <paramref name="zones"/>, and over each serac
    /// training event of <paramref name="events"/>: right over it, in place of the nearest of the
    /// zone's it's on, or one of its own off the zones. <paramref name="height"/> is how high the
    /// drawn ground is at a point of the world (−∞ off it); <paramref name="crossed"/> the stretches
    /// of the ground a ladder carries the trail over.</summary>
    public static IReadOnlyList<HazardTower> Stand(
        IEnumerable<HazardZone> zones,
        IEnumerable<HazardZone> events,
        Terrain terrain,
        Trail trail,
        Func<double, double, double> height,
        IReadOnlyList<(double From, double To)> crossed,
        double seed = Icefall.Seed)
    {
        var towers = new List<HazardTower>();
        var stretches = zones.Where(zone => zone.Kind == HazardKind.Serac).ToList();
        var staged = events.Where(staged => staged.Kind == HazardKind.Serac).ToList();
        foreach (var zone in stretches)
        {
            var spots = Spots(zone, terrain, trail, crossed);
            foreach (var each in staged.Where(each => Middle(each) >= zone.From && Middle(each) <= zone.To))
            {
                var at = Walked(Middle(each), crossed, zone);
                if (spots.Count > 0)
                {
                    var nearest = spots.Select((along, index) => (along, index)).MinBy(pair => Math.Abs(pair.along - at)).index;
                    spots[nearest] = at;
                }
            }
            var index = 0;
            foreach (var along in spots.Order())
            {
                // Where the ice won't hold one (a crevasse's lip beside the trail), a little way on.
                foreach (var shift in Shifts)
                {
                    var at = along + shift;
                    if (at < zone.From || at > zone.To || Crossed(at, crossed) || towers.Any(tower => tower.Over == zone.Id && Math.Abs(tower.Along - at) < Spacing / 2))
                    {
                        continue;
                    }
                    if (Tower(zone.Id, at, index, terrain, trail, height, seed) is { } tower)
                    {
                        towers.Add(tower);
                        break;
                    }
                }
                index++;
            }
        }
        foreach (var each in staged.Where(each => !stretches.Any(zone => Middle(each) >= zone.From && Middle(each) <= zone.To)))
        {
            towers.AddRange(Over(each, terrain, trail, height, crossed, seed));
        }
        return towers;
    }

    /// <summary>The tower that stands over a training collapse staged off the serac stretches (#245):
    /// one of its own, right over its stretch.</summary>
    public static IReadOnlyList<HazardTower> Over(
        HazardZone staged,
        Terrain terrain,
        Trail trail,
        Func<double, double, double> height,
        IReadOnlyList<(double From, double To)> crossed,
        double seed = Icefall.Seed)
    {
        var along = Walked(Middle(staged), crossed, staged);
        var tower = Tower(staged.Id, along, 0, terrain, trail, height, seed);
        return tower is null ? [] : [tower];
    }

    /// <summary>Where the towers stand along a stretch, metres along the ground: spread over the
    /// stretch's walked length in the world, at about <see cref="Spacing"/>, the fewest
    /// <see cref="Fewest"/>.</summary>
    private static List<double> Spots(HazardZone zone, Terrain terrain, Trail trail, IReadOnlyList<(double From, double To)> crossed)
    {
        const double step = 0.5;
        var walked = new List<(double Along, double Length)>();
        var length = 0.0;
        V3? last = null;
        for (var along = zone.From; along <= zone.To + 1e-9; along += step)
        {
            if (Crossed(along, crossed))
            {
                last = null;
                continue;
            }
            var at = World(trail, terrain, along);
            if (last is { } before)
            {
                length += Math.Sqrt((at.X - before.X) * (at.X - before.X) + (at.Z - before.Z) * (at.Z - before.Z));
            }
            walked.Add((along, length));
            last = at;
        }
        if (walked.Count == 0)
        {
            return [];
        }
        var count = Math.Max(Fewest, (int)Math.Round(length / Spacing));
        var spots = new List<double>();
        for (var index = 0; index < count; index++)
        {
            var wanted = length * (index + 0.5) / count;
            spots.Add(walked.MinBy(each => Math.Abs(each.Length - wanted)).Along);
        }
        return [.. spots.Distinct()];
    }

    /// <summary>The tower over the trail <paramref name="along"/> the ground, the
    /// <paramref name="index"/>th of its stretch: to the right of the trail or the left, every other
    /// one the other way, where the ice is, standing on the highest of it about its foot, leaning out
    /// over the trail; none where neither side has ice to stand on.</summary>
    private static HazardTower? Tower(string over, double along, int index, Terrain terrain, Trail trail, Func<double, double, double> height, double seed)
    {
        var random = SeededRandom.FromSeed(seed * 7919 + Hash(over) + index * 104729);
        var shape = (int)Math.Floor(random.Fraction() * SeracField.ShapeCount);
        var tall = Heights[index % Heights.Length] * (0.9 + 0.2 * random.Fraction());
        var width = 7 + 3 * random.Fraction();
        var depth = width * (0.7 + 0.3 * random.Fraction());
        var at = World(trail, terrain, along);
        // Across the trail, level: the trail's own heading at that point turned a quarter.
        var ahead = World(trail, terrain, along + 1) - World(trail, terrain, along - 1);
        var flat = new V3(ahead.X, 0, ahead.Z);
        var forward = flat.LengthSquared > 1e-9 ? flat.Normalized() : new V3(0, 0, -1);
        var right = new V3(-forward.Z, 0, forward.X);
        var half = Math.Max(width, depth) / 2;
        var first = index % 2 == 0 ? 1 : -1;
        foreach (var side in (ReadOnlySpan<int>)[first, -first])
        {
            var foot = at + right * (side * (half + Clear + 0.6));
            var ground = height(foot.X, foot.Z);
            if (!(ground > at.Y - Lowest && ground < at.Y + Highest))
            {
                continue;
            }
            // The highest ice about its foot, and the lowest, which it's sunk to.
            var (top, bottom) = (ground, ground);
            foreach (var (dx, dz) in new[] { (1.0, 0.0), (-1.0, 0.0), (0.0, 1.0), (0.0, -1.0), (0.7, 0.7), (-0.7, 0.7), (0.7, -0.7), (-0.7, -0.7) })
            {
                var y = height(foot.X + dx * half * Around, foot.Z + dz * half * Around);
                if (double.IsFinite(y))
                {
                    top = Math.Max(top, y);
                    bottom = Math.Min(bottom, y);
                }
            }
            var standing = new V3(foot.X, bottom - 0.12 * tall, foot.Z);
            var toward = right * -side;
            var overall = tall + (top - bottom) + 0.12 * tall;
            var lean = Lean * (0.8 + 0.4 * random.Fraction());
            return new HazardTower(over, along, standing, toward, shape, width, overall, depth, lean, Matrix(standing, toward, width, overall, depth, lean))
            {
                Trail = at,
            };
        }
        return null;
    }

    /// <summary>A tower's place: its unit shape stretched by its size, leant <paramref name="lean"/>
    /// towards <paramref name="toward"/> about its foot, its depth along that way, and moved to its
    /// foot; twelve numbers, column by column.</summary>
    public static double[] Matrix(V3 foot, V3 toward, double width, double height, double depth, double lean)
    {
        var deep = toward.Normalized();
        var across = V3.Up.Cross(deep).Normalized();
        var turn = Quat.FromAxisAngle(across, lean);
        var x = across.Rotated(turn) * width;
        var y = V3.Up.Rotated(turn) * height;
        var z = deep.Rotated(turn) * depth;
        return [x.X, x.Y, x.Z, y.X, y.Y, y.Z, z.X, z.Y, z.Z, foot.X, foot.Y, foot.Z];
    }

    /// <summary>Where the trail is <paramref name="along"/> the ground, in the world.</summary>
    public static V3 World(Trail trail, Terrain terrain, double along)
    {
        var spot = trail.Place(terrain.Point(Math.Clamp(along, 0, terrain.Length)));
        return new V3(spot.X, spot.Y, spot.Z);
    }

    private static double Middle(HazardZone zone) => (zone.From + zone.To) / 2;

    private static bool Crossed(double along, IReadOnlyList<(double From, double To)> crossed) =>
        crossed.Any(span => along > span.From + 0.25 && along < span.To - 0.25);

    /// <summary>The walked spot nearest <paramref name="along"/>: itself, or the nearer end of the
    /// ladder over it, kept within <paramref name="zone"/>.</summary>
    private static double Walked(double along, IReadOnlyList<(double From, double To)> crossed, HazardZone zone)
    {
        foreach (var (from, to) in crossed)
        {
            if (along > from + 0.25 && along < to - 0.25)
            {
                var near = along - from < to - along ? from : to;
                return Math.Clamp(near, zone.From, zone.To);
            }
        }
        return along;
    }

    /// <summary>A stretch's name as a number, the same on every machine.</summary>
    public static int Hash(string text)
    {
        unchecked
        {
            var hash = (int)2166136261;
            foreach (var character in text)
            {
                hash = (hash ^ character) * 16777619;
            }
            return hash & 0x7fffffff;
        }
    }
}
