using System;
using System.Collections.Generic;
using Everest.Core.Climb;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Level;

/// <summary>
/// The glacier's ground across the trail, as a body walks it (free movement, #338; today's
/// `FreeFooting` in src/rendering3d/free-footing.ts): where a climber the physics has at a point of
/// the route's line, so many metres to the right of the trail's middle, stands in the world, on the
/// glacier's own ground there; and how far a walk across goes before something's in the way. Nothing
/// stands in a tower of ice or a tent, nor goes up or down a step steeper than a body climbs on its
/// feet: a wall of ice, a crevasse's lip or the side of the trench the trail walks down in, nor past
/// the valley's walls. The trail's own middle is always clear: there the physics' line is the ground.
/// Where a climber stands across the glacier is the physics' (<c>ClimberView.Side</c>): this is what
/// the player's game reads of the ground to tell it how far the way is clear (<c>Across.To</c>), and,
/// handed to the slope physics as its glacier (<see cref="IGlacier"/>, #338), what the physics itself
/// stops every climber by and walks them at the pace of off the trail. Pure, and the same on every
/// machine.
/// </summary>
public sealed class FreeFooting : IFreeFooting, IGlacier
{
    /// <summary>A body's half-width, in metres: nothing comes nearer its middle.</summary>
    public const double Body = 0.32;

    /// <summary>The trail's middle, in metres to each side, where the physics' line is the ground and
    /// nothing is in the way.</summary>
    public const double OnLine = 0.6;

    /// <summary>The steepest a step goes up or down on the feet, as a rise over its run: 50°.</summary>
    public const double Steepest = 1.2;

    /// <summary>How far a step is looked at in one, in metres: the physics' stride across (#338).</summary>
    private const double Stride = Slope.GlacierStride;

    /// <summary>The towers are kept in bands this long up the valley, to look at few of them.</summary>
    private const double Band = 10;

    /// <summary>A tower of ice or a tent's pitch as a block in the way: its middle, how far it reaches
    /// each way from it, and how it's turned about the vertical.</summary>
    private readonly record struct Block(double X, double Z, double Half, double Deep, double Turn);

    private readonly DrawnGround? _ground;
    private readonly ITurningSky? _sky;
    private readonly Trail _trail;
    private readonly Func<double, double, double> _heightAt;
    private readonly Dictionary<long, List<Block>> _bands = [];

    /// <param name="trail">Where the route's line lies in the world.</param>
    /// <param name="ground">The ground as it's drawn.</param>
    /// <param name="seracs">The towers of ice, and the blocks fallen from them.</param>
    /// <param name="pads">The camps' tents' pitches.</param>
    /// <param name="sky">The expedition's weather for wind scour.</param>
    public FreeFooting(Trail trail, DrawnGround ground, IEnumerable<Serac> seracs, IEnumerable<Pad> pads, ITurningSky? sky = null)
        : this(trail, ground.HeightAt, seracs, pads)
    {
        _ground = ground;
        _sky = sky;
    }

    public double SnowCover(Point at, double side)
    {
        var spot = _trail.Place(at, side);
        return _ground is null ? 1 : Cover(_ground.SurfaceAt(spot.X, spot.Z), side, _sky?.Turn);
    }

    // Dry wind scours the loose shoulders. The packed trench is sheltered and storms bring new snow.
    internal static double Cover(GroundSkin skin, double side, SkyTurn? turn)
    {
        if (turn is null)
        {
            return skin.Cover;
        }
        var wind = (turn.From == HazardWeather.Wind ? 1 - turn.Share : 0)
            + (turn.To == HazardWeather.Wind ? turn.Share : 0);
        return skin.Cover * (1 - 0.75 * wind * (1 - Snowpack.Trodden(side)));
    }

    /// <param name="heightAt">How high the ground is drawn at a point of the world (x, z), −∞ where none is.</param>
    public FreeFooting(Trail trail, Func<double, double, double> heightAt, IEnumerable<Serac> seracs, IEnumerable<Pad> pads)
    {
        _trail = trail;
        _heightAt = heightAt;
        var blocks = new List<Block>();
        // A tower's shape is cut from its block and worn: most of it is inside.
        foreach (var serac in seracs)
        {
            blocks.Add(new Block(serac.X, serac.Z, serac.Width * 0.45, serac.Depth * 0.45, serac.Turn));
        }
        foreach (var pad in pads)
        {
            blocks.Add(new Block(pad.X, pad.Z, pad.Wide, pad.Long, pad.Heading));
        }
        foreach (var block in blocks)
        {
            var reach = V8.Hypot(block.Half, block.Deep) + Body;
            var first = (long)Math.Floor((-block.Z - reach) / Band);
            var last = (long)Math.Floor((-block.Z + reach) / Band);
            for (var band = first; band <= last; band++)
            {
                if (!_bands.TryGetValue(band, out var kept))
                {
                    _bands[band] = kept = [];
                }
                kept.Add(block);
            }
        }
    }

    /// <summary>How high the glacier's ground is where a climber at <paramref name="at"/> of the route's
    /// line, <paramref name="side"/> metres to the right of the trail's middle, stands (<see cref="Spot"/>).</summary>
    public double Height(Point at, double side) => Spot(at, side).Y;

    /// <summary>
    /// Where a climber the physics has at <paramref name="point"/> stands in the world,
    /// <paramref name="side"/> metres to the right of the trail: on the ground as it's drawn there,
    /// where the eyes see it, from the line's height on the trail's middle to the drawn ground's at its
    /// edge. Not the glacier's shape's own height: beside a wall of the route that was up to 2.5 m under
    /// the drawn ice, and the eyes looked out from inside it.
    /// </summary>
    public Spot Spot(Point point, double side)
    {
        var at = _trail.Place(point, side);
        var share = FieldNoise.Smooth(OnLine * 0.5, SlopePhysics.Trail, Math.Abs(side));
        if (share == 0)
        {
            return at;
        }
        var ground = _heightAt(at.X, at.Z);
        if (!double.IsFinite(ground))
        {
            return at;
        }
        return at with { Y = point.Y + (ground - point.Y) * share };
    }

    /// <summary>
    /// How far a walk across the glacier <paramref name="way"/>, to the right (1) or the left (−1), goes
    /// from <paramref name="side"/> metres to the right of the trail at <paramref name="point"/> before
    /// something's in the way, looking no further than <paramref name="horizon"/> metres on: the side it
    /// stops at, never past the valley's walls. One who stands in a tower already, as a jump put them,
    /// walks out of it.
    /// </summary>
    public double Reach(Point point, double side, int way, double horizon)
    {
        const double valley = SlopePhysics.Valley;
        var most = Math.Min(Math.Max(side + way * horizon, -valley), valley);
        var stuck = !Free(Spot(point, side));
        var here = side;
        var at = Spot(point, here);
        while ((most - here) * way > 1e-9)
        {
            var next = way > 0 ? Math.Min(here + Stride, most) : Math.Max(here - Stride, most);
            var there = Spot(point, next);
            if (Math.Abs(next) > OnLine && !Takes(at, there, stuck))
            {
                return here;
            }
            here = next;
            at = there;
        }
        return here;
    }

    /// <summary>
    /// How far a walk across goes before something's in the way, judged a whole stride at a time, the
    /// strides' marks a stride apart from the trail's middle (#338): from the mark at or behind where
    /// they stand to the one at or past <paramref name="horizon"/> metres on, the walk then going no
    /// further than the horizon. The same wherever in a stride they are and however short a way they
    /// look, so a walk isn't stopped by a bump a stride steps over, and the physics, judging each step,
    /// and the player's game, judging the way ahead, agree on where it stops: on a mark. Never behind
    /// where they stand.
    /// </summary>
    public double ReachOnStrides(Point point, double side, int way, double horizon)
    {
        var mark = (way > 0 ? Math.Floor(side / Stride) : Math.Ceiling(side / Stride)) * Stride;
        var end = side + way * horizon;
        var last = (way > 0 ? Math.Ceiling(end / Stride) : Math.Floor(end / Stride)) * Stride;
        var reach = Reach(point, mark, way, Math.Abs(last - mark));
        return way > 0 ? Math.Min(Math.Max(reach, side), end) : Math.Max(Math.Min(reach, side), end);
    }

    double IFreeFooting.Reach(Point point, double side, int way, double horizon) => ReachOnStrides(point, side, way, horizon);

    double IGlacier.Reach(Point at, double side, int way, double horizon) => ReachOnStrides(at, side, way, horizon);

    /// <summary>Whether a step along the route from <paramref name="from"/> to <paramref name="to"/> of
    /// the physics' plane is clear <paramref name="side"/> metres to the right of the trail.</summary>
    public bool ClearAlong(Point from, Point to, double side) => Clear(from, side, to, side);

    /// <summary>Whether a step from <paramref name="side"/> at <paramref name="from"/> to
    /// <paramref name="next"/> at <paramref name="to"/> is one a body takes: the ground there free and
    /// no steeper than the feet go.</summary>
    private bool Clear(Point from, double side, Point to, double next) =>
        Math.Abs(next) <= OnLine || Takes(Spot(from, side), Spot(to, next), false);

    /// <summary>Whether a body steps from <paramref name="here"/> to <paramref name="there"/> of the world:
    /// no tower or tent there, unless it stands in one already (<paramref name="stuck"/>), and no steeper
    /// than the feet go.</summary>
    private bool Takes(Spot here, Spot there, bool stuck)
    {
        if (!stuck && !Free(there))
        {
            return false;
        }
        var run = V8.Hypot(there.X - here.X, there.Z - here.Z);
        var rise = Math.Abs(there.Y - here.Y);
        return rise <= Steepest * run;
    }

    bool IGlacier.Free(Point at, double side) => Free(Spot(at, side));

    /// <summary>Whether a body stands at a point of the world: no tower or tent in it.</summary>
    public bool Free(Spot at)
    {
        if (!_bands.TryGetValue((long)Math.Floor(-at.Z / Band), out var band))
        {
            return true;
        }
        foreach (var block in band)
        {
            if (Inside(block, at))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Whether a point comes within a body's half-width of a block, turned as it is.</summary>
    private static bool Inside(Block block, Spot at)
    {
        var dx = at.X - block.X;
        var dz = at.Z - block.Z;
        var cos = Math.Cos(block.Turn);
        var sin = Math.Sin(block.Turn);
        var across = dx * cos - dz * sin;
        var along = dx * sin + dz * cos;
        return Math.Abs(across) < block.Half + Body && Math.Abs(along) < block.Deep + Body;
    }
}
