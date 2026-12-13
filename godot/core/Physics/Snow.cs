using System.Globalization;
using Everest.Simulation;

namespace Everest.Physics;

/// <summary>A stretch of the ground, by how far along it its ends are.</summary>
public sealed record Stretch(double From, double To);

/// <summary>One of the waves the snow rises and falls in: its length, and how high its crests rise.</summary>
public sealed record SnowWave(double Length, double Height);

/// <summary>How the snow lies on a section's line, in metres, as the section's file gives it and
/// saves keep it.</summary>
/// <param name="Waves">The waves it rises and falls in, from the long swells to the crust's own bumps.</param>
/// <param name="Rounding">How far each side of a break of slope it evens the line out.</param>
/// <param name="Margin">How far round a wall, a ladder or a level stretch it lies on the line.</param>
/// <param name="Blend">How far past that it takes to rise to its full relief.</param>
/// <param name="Seed">Its draw: the same seed, the same snow.</param>
/// <param name="Level">Where else it lies on the line: the camps' stretches, and round them.</param>
public sealed record SnowLayout(
    IReadOnlyList<SnowWave> Waves,
    double Rounding,
    double Margin,
    double Blend,
    double Seed,
    IReadOnlyList<Stretch> Level);

/// <summary>
/// The snow on a section's line (#168, docs/conventions/slope-physics.md → The slope): a ground of
/// its own, its points <see cref="Step"/> apart across, the walls upright as the line has them.
/// It's measured along the line under it, so whatever the layout lays by how far along the ground,
/// a ladder's end, a rope's anchor, a camp, a hazard or a climber, stays where it was; and it turns
/// only at the line's corners, so a step stops there and walks the snow's slope where it sets off.
/// </summary>
public sealed class Snow : Terrain
{
    /// <summary>How far apart across its points are: the engine's number, how finely the physics
    /// works the snow out, not the mountain's.</summary>
    public const double Step = 0.25;

    /// <summary>The snow as <paramref name="layout"/> lays it on <paramref name="line"/>, level along
    /// each of <paramref name="ladders"/> too.</summary>
    public Snow(Terrain line, SnowLayout layout, IReadOnlyList<Stretch>? ladders = null)
        : this(line, Laid(line, new Relief(line, layout, ladders ?? [])))
    {
    }

    private Snow(Terrain line, (Pair[] Points, double[] Alongs) laid)
        : base(laid.Points, new Measure(laid.Alongs, line.Corners))
    {
    }

    /// <summary>The snow's points over the line, and how far along the line each is: every
    /// <see cref="Step"/> across each of its segments, and each of its corners, a wall's top and
    /// foot as they are.</summary>
    private static (Pair[] Points, double[] Alongs) Laid(Terrain line, Relief relief)
    {
        var points = new List<Pair>();
        var alongs = new List<double>();
        for (var index = 0; index < line.Points.Count; index++)
        {
            var (x, y) = line.Points[index];
            var along = line.Alongs[index];
            if (index > 0 && x > line.Points[index - 1].X)
            {
                var (fromX, fromY) = line.Points[index - 1];
                var start = line.Alongs[index - 1];
                var steps = (int)Math.Ceiling((x - fromX) / Step);
                for (var step = 1; step < steps; step++)
                {
                    var share = (double)step / steps;
                    var across = fromX + (x - fromX) * share;
                    points.Add(new Pair(across, fromY + (y - fromY) * share + relief.Lift(across)));
                    alongs.Add(start + (along - start) * share);
                }
            }
            points.Add(new Pair(x, y + relief.Lift(x)));
            alongs.Add(along);
        }
        return ([.. points], [.. alongs]);
    }

    /// <summary>
    /// How far the snow lies above its line at each point across: the line's hollows filled and its
    /// edges rounded, as snow lies on a break of slope, and over it the swells and hummocks of a
    /// glacier's snow, from the seeded generator of its own. By every wall, along every ladder and
    /// over every level stretch it lies on the line, and it rises smoothly to its full relief past
    /// them.
    /// </summary>
    private sealed class Relief
    {
        /// <summary>How many random heights each wave has, before it repeats: hundreds of metres.</summary>
        private const int Knots = 512;

        private readonly SnowLayout _layout;
        private readonly Flat[] _flats;
        private readonly Bend[] _bends;
        private readonly double[][] _knots;

        public Relief(Terrain line, SnowLayout layout, IReadOnlyList<Stretch> ladders)
        {
            _layout = layout;
            var (waves, rounding, margin, blend, seed, _) = layout;
            if (!(rounding > 0 && margin >= 0 && blend > 0 && waves.All(wave => wave.Length > 0)))
            {
                throw new ArgumentException("The snow needs its rounding, its blend and its waves' lengths");
            }
            Flat Across(Stretch stretch)
            {
                var (from, to) = stretch;
                if (!(from >= 0 && from <= to && to <= line.Length))
                {
                    throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The snow lies level from {from} to {to} m along, off the ground"));
                }
                return new Flat(line.Point(from).X, line.Point(to).X);
            }
            var flats = ladders.Concat(layout.Level).Select(Across).ToList();
            var bends = new List<Bend>();
            var points = line.Points;
            for (var index = 0; index < points.Count; index++)
            {
                var (x, y) = points[index];
                if (index > 0 && points[index - 1].X == x)
                {
                    flats.Add(new Flat(x, x));
                }
                if (index == 0 || index == points.Count - 1 || points[index - 1].X == x || points[index + 1].X == x)
                {
                    continue;
                }
                var (beforeX, beforeY) = points[index - 1];
                var (afterX, afterY) = points[index + 1];
                var slopeIn = (y - beforeY) / (x - beforeX);
                var slopeOut = (afterY - y) / (afterX - x);
                bends.Add(new Bend(x, slopeOut - slopeIn));
            }
            _flats = [.. flats.Select(flat => new Flat(flat.From - margin, flat.To + margin))];
            _bends = [.. bends];
            var random = SeededRandom.FromSeed(seed);
            _knots = new double[waves.Count][];
            for (var wave = 0; wave < waves.Count; wave++)
            {
                _knots[wave] = new double[Knots];
                for (var knot = 0; knot < Knots; knot++)
                {
                    _knots[wave][knot] = random.Fraction() * 2 - 1;
                }
            }
        }

        /// <summary>How far the snow lies above the line at <paramref name="x"/>: below it on a
        /// rounded edge.</summary>
        public double Lift(double x)
        {
            var share = Share(x);
            if (share == 0)
            {
                return 0;
            }
            var rounding = _layout.Rounding;
            var lift = 0.0;
            foreach (var (at, turn) in _bends)
            {
                var away = Math.Abs(x - at);
                if (away < rounding)
                {
                    // The line averaged over the rounding's reach, less the line: a parabola either side.
                    lift += turn * (rounding - away) * (rounding - away) / (4 * rounding);
                }
            }
            var waves = _layout.Waves;
            for (var index = 0; index < waves.Count; index++)
            {
                lift += waves[index].Height * Wave(_knots[index], x / waves[index].Length);
            }
            return lift * share;
        }

        /// <summary>How much of its relief the snow has at <paramref name="x"/>: none on a level
        /// stretch, all of it a blend's width past one, rising smoothly between.</summary>
        private double Share(double x)
        {
            var away = double.PositiveInfinity;
            foreach (var (from, to) in _flats)
            {
                away = Math.Min(away, x < from ? from - x : x > to ? x - to : 0);
            }
            var share = Math.Min(away / _layout.Blend, 1);
            return share * share * (3 - 2 * share);
        }

        /// <summary>A wave's height at <paramref name="place"/>, in its own lengths: its random
        /// heights at each whole length, eased from one to the next, between −1 and 1.</summary>
        private static double Wave(double[] knots, double place)
        {
            var count = knots.Length;
            if (count == 0)
            {
                return 0;
            }
            var below = Math.Floor(place);
            var share = place - below;
            var index = (int)(((below % count) + count) % count);
            var from = knots[index];
            var to = knots[(index + 1) % count];
            var eased = share * share * (3 - 2 * share);
            return from + (to - from) * eased;
        }

        /// <summary>A break of slope the snow rounds: where it is across, and how much steeper the
        /// line goes on.</summary>
        private readonly record struct Bend(double X, double Turn);

        /// <summary>A stretch across, in metres, where the snow lies on the line.</summary>
        private readonly record struct Flat(double From, double To);
    }
}
