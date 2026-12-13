using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Content;
using Everest.Physics;

namespace Everest.Core.Level;

/// <summary>A point of the route's line the ground is hung on: how far along the ground it is, where it
/// is in the physics' plane, and whether it's on a wall, of a block or of a crevasse.</summary>
/// <param name="Wall">How much of a wall's face the point is, 1 on it, falling to 0 a couple of metres
/// along the ground past its lip and its foot: the face's lumps carry its lip and its foot with them.</param>
/// <param name="Relief">How far above the glacier's own surface the line is here, or below it, in metres.</param>
/// <param name="Feature">The crevasse or the block the line crosses here, or −1.</param>
public readonly record struct Row(double Along, double X, double Y, bool Steep, double Wall, double Relief, int Feature);

/// <summary>A point of the ground, with how far below the glacier's surface it lies, in metres: the
/// blue of a crevasse deepens by it.</summary>
public readonly record struct GroundPoint(double X, double Y, double Z, double Depth);

/// <summary>Ground levelled for a tent to stand on (#314): its middle in the world, the way its length
/// runs about the vertical (a yaw), half its length and half its width, and its height.</summary>
public readonly record struct Pad(double X, double Z, double Heading, double Long, double Wide, double Y);

/// <summary>
/// The shape of the glacier in 3D (`GlacierShape` in src/rendering3d/glacier-shape.ts). On the trail
/// the ground is the slope physics' own line, to the centimetre: every wall, every crevasse and every
/// hummock a climber's feet meet. To each side that line is carried out across the glacier, along the
/// bow the ice breaks in, and let go of; and past it the ground is the glacier's own, as the
/// photographs of the Khumbu's show it (#366): ice broken from one wall of the valley to the other
/// (<see cref="Valley"/>), along crevasses that cross it bowed down the valley in the middle, where the
/// ice flows fastest, into slabs that stand as the treads and risers of a stair, cut again along the
/// flow into blocks; a crevasse of the route's line runs on as one of them, opening and closing along
/// its length. Small jumbled blocks in the Popcorn, the tallest steps in the maze and the Upper
/// Icefall, a flat scored by narrow cracks on the Football Field, level snow cut by long crevasses in
/// the Cwm; below Crampon Point, the rubble's hummocks and the fins of bare ice that stand out of it.
/// Past the ice's edges, a moat and the valley's walls. Pure, and a function of the route and the
/// level's seed alone: the meshes are cut from it, and the towers stood on it.
/// </summary>
public sealed class GlacierShape : IPitchGround
{
    /// <summary>A crevasse the trail crosses, or a block it climbs over, as the ground beside the trail
    /// knows it: where it is up the valley, and how far it reaches to each side before it closes or
    /// gives way to the next block; how far under the glacier's surface it goes, or over it.</summary>
    private readonly record struct Feature(bool Crevasse, double Centre, double Half, double Left, double Right, double Deep);

    /// <summary>How broken a part of the route is: how tall its blocks stand over the glacier's surface,
    /// how wide each is, and how much of the swell and the hummocks it has; how tall its tallest towers
    /// of ice stand; and how the ice has broken across the glacier there, into slabs between crevasses
    /// (#366): how long a slab is down the glacier, how far its top stands over the glacier's surface
    /// or under it, how much of the glacier's slope it has lost (1 lies level, a tread of a stair whose
    /// riser is the wall of ice at its lower edge), half a crevasse's width where it is widest and how
    /// deep it is there, how much of a crevasse's length is open, and how far a slab runs across the
    /// glacier before a break along it cuts it, in metres.</summary>
    private readonly record struct Roughness(
        double Swell, double Size, double Height, double Towers,
        double Slab, double Step, double Level, double Gap, double Deep, double Open, double Cut);

    /// <summary>A break across the glacier, from one side of the ice to the other: a crevasse where it is
    /// open, and where it isn't, the step between the slab below it and the one above. <c>At</c> is in
    /// the flow's own measure (<see cref="Flow"/>); <c>Long</c> how far along it the crevasse opens and
    /// closes; <c>Held</c> the crevasse of the route's line it carries on from, to each side: within the
    /// line's own reach the line's crevasse is the ground, and this one opens past it.</summary>
    private readonly record struct Break(
        double At, double Gap, double Deep, double Open, double Long, (double Left, double Right)? Held, int Number);

    /// <summary>A slab of ice between two breaks: how broken it is, and how high the glacier's own
    /// surface is at its middle.</summary>
    private readonly record struct Slab(double From, double To, Roughness Rough, double Base);

    /// <summary>The broken ice at a point: how far its top stands over the glacier's surface, how deep a
    /// crevasse cuts it there, and how far down and up the flow the slab's edges are, in metres.</summary>
    private readonly record struct Broken(double Top, double Cut, double Below, double Above);

    private readonly record struct Part(string Id, double From, double To);

    /// <summary>How far apart the line's points are taken, at the most, in metres along the ground.</summary>
    public const double Step = 0.5;

    /// <summary>How far to each side the route's line shapes the ground: past it, the glacier's own.</summary>
    public const double Reach = 40;

    /// <summary>How far the ground goes on past each end of the route, and how wide the glacier is.</summary>
    public const double Before = 150;
    public const double After = 150;
    public const double HalfWidth = 230;

    /// <summary>Half the trodden trail's width: inside it the ground is the physics' line and nothing
    /// else, and off it a climber is off the trail (#338).</summary>
    private const double TrailHalf = SlopePhysics.Trail;

    /// <summary>How far above or below the glacier's surface the line must go to be a block or a crevasse.</summary>
    private const double FeatureRelief = 1;

    private static readonly IReadOnlyDictionary<string, Roughness> Parts = new Dictionary<string, Roughness>(StringComparer.Ordinal)
    {
        ["moraine"] = new(0.3, 4, 0.4, 0, 30, 0, 0, 0, 0, 0, 40),
        ["popcorn"] = new(0.7, 3.2, 1.9, 5, 7, 1.5, 0.5, 0.9, 5, 0.45, 9),
        ["maze"] = new(1, 8, 2.4, 17, 11, 3.2, 0.85, 1.7, 13, 0.6, 16),
        ["football-field"] = new(0.25, 7, 0.3, 4, 8, 0.2, 0, 0.4, 5, 0.6, 80),
        ["upper-icefall"] = new(1.1, 10, 2.8, 22, 10, 4.4, 0.9, 2.2, 17, 0.7, 18),
        ["western-cwm"] = new(0.35, 14, 0.3, 0, 26, 0.5, 0, 3.2, 22, 0.8, 300),
    };

    private static readonly Roughness Plain = new(0.3, 8, 0.4, 0, 40, 0, 0, 0, 0, 0, 60);

    /// <summary>How far down the valley the middle of a break lies from its ends, at the ice's edges,
    /// where the ice flows slowest, and how far a break wanders from its bow, in metres.</summary>
    private static readonly (double Deep, double Wander) Bow = (16, 7);

    /// <summary>How far past the ice's edge inwards the glacier is broken as its part is: nearer the
    /// edge it sinks to the moat.</summary>
    private const double Margin = 12;

    /// <summary>The fins of bare ice that stand out of the moraine's rubble: how tall the tallest, in
    /// metres, and how far past Crampon Point the last of them.</summary>
    private static readonly (double Tall, double Past) Fins = (9, 22);

    /// <summary>How far a crevasse the route's line doesn't cross must go under the glacier's surface for
    /// nothing to stand over it, in metres.</summary>
    private const double OpenDeep = 1.2;

    /// <summary>How far up the valley from Crampon Point the slabs take to stand as tall as their part's, in metres.</summary>
    private const double Front = 16;

    /// <summary>The grid the glacier's own surface is kept on, in metres up the valley.</summary>
    private const double Grid = 0.5;

    /// <summary>How far past a pad's edge the ground comes back to its own, in metres.</summary>
    public const double PadEdge = 0.35;

    private readonly Terrain _terrain;
    private readonly Trail _trail;
    private readonly IReadOnlyList<Stretch> _ice;
    /// <summary>The ground levelled for the camps' tents (#314): none until <see cref="Level"/> says.</summary>
    private IReadOnlyList<Pad> _pads = [];
    private readonly FieldNoise _noise;
    private readonly double[] _surface;
    private readonly Feature[] _features;
    private readonly Break[] _breaks;
    private readonly Slab[] _slabs;
    /// <summary>How far up the valley the route's line goes, and where its moraine ends.</summary>
    private readonly double _span;
    private readonly double _crampons;
    private readonly Part[] _parts;

    /// <param name="terrain">The slope physics' line.</param>
    /// <param name="trail">How the line winds across the glacier.</param>
    /// <param name="parts">The route's parts, by how far along the ground.</param>
    /// <param name="ice">The stretches of the ground, by how far along it, where the trail walks bare ice.</param>
    /// <param name="seed">The level's seed.</param>
    /// <param name="walls">Makes the valley's walls in place of today's made-up ones (#319).</param>
    public GlacierShape(Terrain terrain, Trail trail, IReadOnlyList<PartData> parts, IReadOnlyList<Stretch> ice, double seed, ValleyWallsMaker? walls = null)
    {
        _terrain = terrain;
        _trail = trail;
        _ice = ice;
        _noise = new FieldNoise(seed);
        _parts = [.. parts.Select(part => new Part(part.Id, terrain.Point(part.From).X, terrain.Point(part.To).X))];
        _span = terrain.Points.Count > 0 ? terrain.Points[^1].X : 0;
        _crampons = _parts.FirstOrDefault(part => part.Id == "moraine") is { Id: not null } moraine ? moraine.To : 0;
        var cwm = _parts.FirstOrDefault(part => part.Id == "western-cwm") is { Id: not null } top ? top.From : _span;
        _surface = Smoothed();
        var plan = new Valley(_crampons, cwm, _span, seed);
        Valley = walls is null ? plan : plan.With(walls(plan, trail, cwm, _span, BaseAt));
        var bare = LineRows();
        _features = Found(bare);
        _breaks = Broke();
        _slabs = new Slab[Math.Max(_breaks.Length - 1, 0)];
        for (var index = 0; index < _slabs.Length; index++)
        {
            var at = _breaks[index].At;
            var to = _breaks[index + 1].At;
            var middle = (at + to) / 2;
            _slabs[index] = new Slab(at, to, RoughnessAt(middle), SurfaceAt(middle));
        }
        var steepAt = bare.Where(row => row.Steep).Select(row => row.Along).ToArray();
        Rows = [.. bare.Select(row => row with { Feature = FeatureAt(row), Wall = WallShare(row, steepAt) })];
    }

    /// <summary>The line's rows the ground is hung on, in order up the valley.</summary>
    public IReadOnlyList<Row> Rows { get; }

    /// <summary>The valley the glacier lies in: where its ice is, and its walls.</summary>
    public Valley Valley { get; }

    /// <summary>The point of the ground <paramref name="side"/> metres to the right of the trail on a row of the line.</summary>
    public GroundPoint Across(Row row, double side)
    {
        var reach = Math.Abs(side);
        var off = FieldNoise.Smooth(TrailHalf, 5, reach);
        var upValley = row.X + Bend(row.X, side);
        var held = 1 - off;
        if (row.Feature >= 0 && row.Feature < _features.Length)
        {
            var feature = _features[row.Feature];
            var length = side < 0 ? feature.Left : feature.Right;
            if (feature.Crevasse)
            {
                var closing = FieldNoise.Smooth(0.35 * length, length, reach);
                var fromCentre = Math.Min(Math.Max(row.X - feature.Centre, -feature.Half), feature.Half);
                upValley -= 0.8 * closing * fromCentre;
                held = 1 - FieldNoise.Smooth(0.5 * length, length, reach);
            }
            else
            {
                held = 1 - FieldNoise.Smooth(0.45 * length, length, reach);
            }
        }
        var x = _trail.Aside(row.X) + side;
        if (row.Wall > 0)
        {
            // A face of ice is broken into facets, each leaning its own way.
            var facet = _noise.Cell(x, row.Y * 1.3, 2.4, 40);
            var lean = (facet.Id - 0.5) * 0.9 + facet.TowardX * 0.5 + facet.TowardZ * 0.3;
            var lumps = _noise.Fractal(x / 5, row.Y / 4, 2, 41) - 0.5;
            upValley += (lean + 1.6 * lumps) * off * row.Wall * Math.Min(held * 4, 1);
        }
        var (floor, share) = Floored(x, -upValley);
        // A pad levelled for a tent is flat right to its edge: the line's relief gives way there too.
        var relief = row.Relief * held * (1 - share);
        return new GroundPoint(x, floor.Y + relief, -upValley, floor.Depth + Math.Max(-relief, 0));
    }

    /// <summary>Levels the ground under the camps' tents, before its meshes are cut: each pad flat at its
    /// own height, the ground round it easing back to its own past its edge.</summary>
    public void Level(IReadOnlyList<Pad> pads)
    {
        _pads = pads;
    }

    /// <summary>How high the ground is at a point of the world, as its meshes have it near enough: the
    /// glacier's own, levelled under the tents, and near the trail the route's line on it.</summary>
    public double HeightAt(double x, double z)
    {
        var upValley = -z;
        var rows = Rows;
        var low = 0;
        var high = rows.Count - 1;
        while (high - low > 1)
        {
            var middle = (low + high) >> 1;
            if (rows[middle].X < upValley)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        var (floor, share) = Floored(x, z);
        if (rows.Count == 0)
        {
            return floor.Y;
        }
        var (below, above) = (rows[low], rows[high]);
        var near = Math.Abs(below.X - upValley) <= Math.Abs(above.X - upValley) ? below : above;
        var side = x - _trail.Aside(near.X);
        var off = FieldNoise.Smooth(TrailHalf, 5, Math.Abs(side));
        return floor.Y + near.Relief * (1 - off) * (1 - share);
    }

    /// <summary>How tall the towers of ice stand at their tallest, <paramref name="upValley"/> metres up
    /// it, in metres: none on the moraine and the Cwm's open snow, the tallest in the maze and the Upper
    /// Icefall.</summary>
    public double Towers(double upValley) => RoughnessAt(upValley).Towers;

    /// <summary>Whether a crevasse runs under a point of the world, or within <paramref name="margin"/>
    /// metres of it: one the trail crosses, or one of the glacier's own. Nothing is pitched there.</summary>
    public bool Crevassed(double x, double z, double margin) => Crossed(x, z, margin) || Open(x, z, margin);

    /// <summary>Whether one of the crevasses the trail crosses runs under a point of the world, or within
    /// <paramref name="margin"/> metres of it, where the route's line is still the ground: nothing stands there.</summary>
    public bool Crossed(double x, double z, double margin)
    {
        var upValley = -z;
        foreach (var feature in _features)
        {
            if (!feature.Crevasse)
            {
                continue;
            }
            var side = x - _trail.Aside(feature.Centre);
            var length = side < 0 ? feature.Left : feature.Right;
            if (Math.Abs(side) < length + margin
                && Math.Abs(upValley - feature.Centre - Bend(feature.Centre, side)) < feature.Half + margin)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether one of the glacier's own crevasses is open under a point of the world, or within
    /// <paramref name="margin"/> metres of it.</summary>
    public bool Open(double x, double z, double margin)
    {
        bool Under(double dx, double dz) =>
            Valley.Outside(x + dx, dz - z) < 0 && BrokenAt(x + dx, dz - z).Cut > OpenDeep;
        return Under(0, 0)
            || (margin > 0 && (Under(margin, 0) || Under(-margin, 0) || Under(0, margin) || Under(0, -margin)));
    }

    /// <summary>How far down the flow and up it the edges of the slab of ice a point stands on are, in
    /// metres: its lower edge is the lip it breaks off at.</summary>
    public (double Below, double Above) SlabAt(double x, double z)
    {
        var broken = BrokenAt(x, -z);
        return (broken.Below, broken.Above);
    }

    /// <summary>The glacier's own surface and the valley's sides on it at a point of the world, with none
    /// of the ice's breaks: what the far walls' mesh is cut from, so it meets the ground's.</summary>
    public double Beyond(double x, double z) => BaseAt(-z) + Valley.Sides(x, -z);

    /// <summary>How far to the right of the valley's axis the trail's centre is, <paramref name="upValley"/> metres up it.</summary>
    public double AsideOf(double upValley) => _trail.Aside(upValley);

    /// <summary>What the ice is at a row's point <paramref name="side"/> metres off the trail: 0 for the
    /// glacier's snow, up to 1 where the trail walks bare ice or a fin of ice stands out of the rubble
    /// (<see cref="Bare"/>); and down to −1 on snow the climbers' boots have trodden, along the trail's
    /// middle, as the physics has it trodden (#357).</summary>
    public double Kind(Row row, double side)
    {
        var bare = _ice.Any(stretch => row.Along >= stretch.From - 0.5 && row.Along <= stretch.To + 0.5);
        var onIce = bare ? 1 - FieldNoise.Smooth(2.5, 7, Math.Abs(side)) : 0;
        var hard = Math.Max(onIce, Bare(row.X, _trail.Aside(row.X) + side));
        var onRoute = row.Along >= 0 && row.Along <= _terrain.Length && !row.Steep;
        var trodden = onRoute ? Snowpack.Trodden(side) : 0;
        return hard > 0.02 ? hard : -trodden;
    }

    /// <summary>How much of the ground is stone at a point of the world: up to 1 where the moraine's
    /// rubble lies on the ice, all of it below Crampon Point, where the ice begins, and a strip along
    /// each edge of the ice, none on a fin of bare ice standing out of it; and up to 2 on the rock of
    /// the valley's walls.</summary>
    public double Rubble(double upValley, double x)
    {
        var outside = Valley.Outside(x, upValley);
        // Stones lie along the ice's edges too, shed by the walls, and the walls are rock.
        var edge = (outside - 3) / 8;
        var lateral = Math.Abs(outside - 3) < 20 ? 0.9 * Math.Exp(-(edge * edge)) : 0;
        var wall = FieldNoise.Smooth(7, 15, outside);
        var onIce = outside < 12 ? Moraine(upValley, x) : 0;
        var stone = Math.Max(onIce, Math.Max(lateral, wall));
        return stone * (1 - Bare(upValley, x)) + wall;
    }

    /// <summary>How much of the ground at a point of the world is a fin of bare ice, standing out of the
    /// moraine's rubble, 0 to 1.</summary>
    public double Bare(double upValley, double x) => FieldNoise.Smooth(0.3, 1.1, Fin(x, upValley));

    /// <summary>How much of the glacier's ice is under the moraine's rubble at a point, 0 to 1: all of it
    /// below Crampon Point, with a ragged edge.</summary>
    private double Moraine(double upValley, double x)
    {
        var end = _crampons;
        var ragged = (_noise.Fractal(x / 9, upValley / 9, 2, 50) - 0.5) * 10;
        return 1 - FieldNoise.Smooth(end - 4, end + 5, upValley + ragged);
    }

    /// <summary>How tall a fin of bare ice stands out of the rubble at a point, in metres: the sails of
    /// ice the sun leaves standing on the glacier below the Icefall, in rows down the flow, among Base
    /// Camp's tents' neighbours but never on the camp's own ground, and none much past Crampon Point.</summary>
    private double Fin(double x, double upValley)
    {
        var zone = (1 - FieldNoise.Smooth(_crampons + 4, _crampons + Fins.Past, upValley))
            * FieldNoise.Smooth(-Before + 10, -Before + 40, upValley);
        if (zone <= 0 || Valley.Outside(x, upValley) > -Margin)
        {
            return 0;
        }
        var side = Math.Abs(x - _trail.Aside(upValley));
        var camp = FieldNoise.Smooth(-84, -70, upValley)
            * (1 - FieldNoise.Smooth(9, 16, upValley))
            * (1 - FieldNoise.Smooth(50, 60, side));
        var clear = FieldNoise.Smooth(TrailHalf + 3, 12, side) * (1 - camp);
        var patch = FieldNoise.Smooth(0.4, 0.58, _noise.Fractal(x / 55, upValley / 55, 2, 83));
        var ridge = _noise.Ridged(x / 21, upValley / 34, 2, 82);
        var tall = Math.Max(ridge - 0.55, 0) / 0.45;
        // Far from the trail the ground's points are too far apart to carry a fin.
        var drawn = 1 - FieldNoise.Smooth(80, 120, side);
        return Fins.Tall * Math.Pow(tall, 1.4) * patch * zone * clear * drawn;
    }

    /// <summary>The glacier's own ground at a point of the world, away from the route's line: its
    /// surface, and on it the swell, the hummocks and the blocks of the part of the route it's level with.</summary>
    public GroundPoint Floor(double x, double z) => Floored(x, z).Point;

    /// <summary>The glacier's own ground at a point, and how much of it a tent's pad has levelled.</summary>
    private (GroundPoint Point, double Share) Floored(double x, double z)
    {
        var upValley = -z;
        var reach = Math.Abs(x - _trail.Aside(upValley));
        var outside = Valley.Outside(x, upValley);
        // The ice is broken as its part is from the trail's edge to the ice's own; the ground is smooth
        // at its far ends, where the far walls' mesh takes it on.
        var ends = FieldNoise.Smooth(-Before, -Before + 30, upValley)
            * (1 - FieldNoise.Smooth(_span + After - 30, _span + After, upValley));
        var rough = FieldNoise.Smooth(TrailHalf, 9, reach)
            * (1 - FieldNoise.Smooth(-Margin, 0, outside))
            * ends;
        var relief = 0.0;
        var depth = 0.0;
        if (rough > 0)
        {
            var roughness = RoughnessAt(upValley);
            var (swell, size, height) = (roughness.Swell, roughness.Size, roughness.Height);
            var lumps = (_noise.Fractal(x / 26, z / 26, 3, 1) - 0.5) * 5;
            var hummocks = (_noise.Ridged(x / 7, z / 7, 3, 2) - 0.4) * 0.7;
            var cell = _noise.Cell(x, z, size, 3);
            var turn = cell.Id * 2 * Math.PI * 7;
            var tilt = (cell.TowardX * Math.Cos(turn) + cell.TowardZ * Math.Sin(turn)) * 0.6;
            var crack = FieldNoise.Smooth(0.1, 0.02, cell.Next - cell.Nearest);
            var block = (Math.Pow(cell.Id, 1.3) + tilt - 0.4) * height;
            var broken = BrokenAt(x, upValley);
            // The moraine: cones of rubble on the ice, a few metres high, and the fins of bare ice.
            var moraine = Moraine(upValley, x);
            var cones = moraine
                * ((_noise.Ridged(x / 14, z / 14, 3, 80) - 0.35) * 2.6
                    + (_noise.Fractal(x / 48, z / 48, 2, 81) - 0.5) * 6 * FieldNoise.Smooth(9, 30, reach));
            depth = rough * Math.Max(broken.Cut, crack * height * 0.8);
            relief = rough * (swell * (lumps + hummocks) + block - crack * height * 0.8 + broken.Top - broken.Cut)
                + rough * cones
                + Fin(x, upValley);
        }
        var own = BaseAt(upValley) + Valley.Sides(x, upValley) + relief;
        var (y, share) = Levelled(x, z, own);
        return (new GroundPoint(x, y, z, depth * (1 - share)), share);
    }

    /// <summary>The broken ice at a point: the slab it's on, its top's height by the slab's own level and
    /// tilt, and the crevasse at the nearer of the slab's two edges or the break along the flow that
    /// cuts the slab, where either is open.</summary>
    private Broken BrokenAt(double x, double upValley)
    {
        var (breaks, slabs, noise) = (_breaks, _slabs, _noise);
        var flow = Flow(x, upValley);
        var low = 0;
        var high = breaks.Length - 1;
        while (high - low > 1)
        {
            var middle = (low + high) >> 1;
            if (breaks[middle].At <= flow)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        if (low >= slabs.Length)
        {
            return new Broken(0, 0, 0, 0);
        }
        var slab = slabs[low];
        var rough = slab.Rough;
        var length = slab.To - slab.From;
        var below = Math.Max(flow - slab.From, 0);
        var above = Math.Max(slab.To - flow, 0);
        var across = x - Valley.Axis(upValley);
        // Cut again along the flow, each slab at its own places, as bricks are laid.
        var ragged = (noise.Fractal(x / 23, upValley / 23, 2, 62) - 0.5) * 10;
        var at = (across + ragged) / rough.Cut + noise.Corner(low, 0, 63) * 7;
        var piece = Math.Floor(at);
        var along = at - piece;
        var held = Math.Min(rough.Cut, 30);
        // Each piece of a slab has lost its own share of the slope, so a riser is no straight wall from
        // one side of the glacier to the other.
        var level = rough.Level * Math.Min(0.35 + 1.1 * noise.Corner(low, piece, 70), 1);
        // The Icefall's foot is no wall: its first slabs stand up out of the moraine little by little.
        var front = FieldNoise.Smooth(_crampons - 2, _crampons + Front, upValley);
        var top = (2 * noise.Corner(low, piece, 64) - 1) * rough.Step * front
            - level * front * (SurfaceAt(upValley) - slab.Base)
            + (below / length - 0.5) * length * (noise.Corner(low, piece, 65) - 0.5) * 0.16 * rough.Level
            + (along - 0.5) * held * (noise.Corner(low, piece, 66) - 0.5) * 0.12 * rough.Level;
        var nearer = below < above ? low : low + 1;
        var cut = 0.0;
        if (nearer < breaks.Length && breaks[nearer].Gap > 0)
        {
            var edge = breaks[nearer];
            var side = x - _trail.Aside(upValley);
            var own = edge.Held is not { } kept ? 0 : side < 0 ? kept.Left : kept.Right;
            var past = edge.Held is null ? 1 : FieldNoise.Smooth(0.55 * own, 1.05 * own, Math.Abs(side));
            var lens = noise.At(across / edge.Long + nearer * 7.31, nearer * 1.93, 67);
            var opened = FieldNoise.Smooth(
                0.85 - edge.Open,
                1.15 - edge.Open,
                lens + 0.25 * (1 - past) + (edge.Held is null ? 0 : 0.2));
            var inside = 1 - FieldNoise.Smooth(0.8, 1, Math.Abs(Valley.Across(x, upValley)));
            var wide = edge.Gap * opened * past * inside;
            var from = Math.Min(below, above);
            if (from < wide)
            {
                cut = edge.Deep * Math.Pow(wide / edge.Gap, 0.7) * Math.Pow(1 - from / wide, 0.6);
            }
        }
        var joint = along < 0.5 ? piece : piece + 1;
        var narrow = rough.Gap * 0.45 * noise.Corner(low, joint, 68);
        var off = Math.Min(along, 1 - along) * rough.Cut;
        if (off < narrow && noise.Corner(low, joint, 69) < 0.6)
        {
            cut = Math.Max(cut, 0.45 * rough.Deep * Math.Pow(1 - off / narrow, 0.6));
        }
        return new Broken(top, cut, below, above);
    }

    /// <summary>Where a point is down the glacier in the flow's own measure, in metres: the ice flows
    /// fastest down the glacier's middle, so a break across it is bowed down the valley there, and
    /// wanders a little; along the route's line it is nearly the metres up the valley.</summary>
    private double Flow(double x, double upValley)
    {
        var share = Math.Min(Math.Abs(Valley.Across(x, upValley)), 1.3);
        var wander = (_noise.Fractal(x / 31, upValley / 31, 3, 60) - 0.5) * 2 * Bow.Wander;
        return upValley - Bow.Deep * share * share + wander;
    }

    /// <summary>The breaks across the glacier, in order up it: one for each crevasse the route's line
    /// crosses, where it crosses it, and between them as many as that part of the route has.</summary>
    private Break[] Broke()
    {
        static double Long(Roughness rough) => Math.Min(Math.Max(rough.Cut * 1.2, 22), 90);
        var breaks = new List<Break>();
        foreach (var feature in _features)
        {
            if (!feature.Crevasse)
            {
                continue;
            }
            var rough = RoughnessAt(feature.Centre);
            breaks.Add(new Break(
                Flow(_trail.Aside(feature.Centre), feature.Centre),
                Math.Max(feature.Half, 0.8),
                feature.Deep,
                Math.Max(rough.Open, 0.6),
                Long(rough),
                (feature.Left, feature.Right),
                0));
        }
        var held = breaks.Select(each => each.At).ToArray();
        var at = -Before - 60;
        for (var number = 1; at < _span + After + 60; number++)
        {
            var rough = RoughnessAt(at);
            at += rough.Slab * (0.65 + 0.7 * _noise.Corner(number, 0, 61));
            var near = false;
            foreach (var other in held)
            {
                if (Math.Abs(other - at) < 0.55 * rough.Slab)
                {
                    near = true;
                    break;
                }
            }
            if (near)
            {
                continue;
            }
            breaks.Add(new Break(
                at,
                rough.Gap * (0.45 + 0.75 * _noise.Corner(number, 1, 61)),
                rough.Deep * (0.5 + 0.5 * _noise.Corner(number, 2, 61)),
                rough.Open,
                Long(rough),
                null,
                number));
        }
        return [.. breaks.OrderBy(each => each.At).Select((each, number) => each with { Number = number })];
    }

    /// <summary>The ground's height <paramref name="y"/> at a point, levelled by the pad it's on or near:
    /// and how much of it is the pad's.</summary>
    private (double Y, double Share) Levelled(double x, double z, double y)
    {
        var levelled = y;
        var most = 0.0;
        const double edge = PadEdge;
        foreach (var pad in _pads)
        {
            var dx = x - pad.X;
            var dz = z - pad.Z;
            var far = pad.Long + pad.Wide + edge;
            if (dx * dx + dz * dz > far * far)
            {
                continue;
            }
            // Along the pad, the way its heading looks, and across it.
            var along = Math.Abs(-dx * Math.Sin(pad.Heading) - dz * Math.Cos(pad.Heading));
            var across = Math.Abs(dx * Math.Cos(pad.Heading) - dz * Math.Sin(pad.Heading));
            var outside = Math.Max(Math.Max(along - pad.Long, across - pad.Wide), 0);
            var share = 1 - FieldNoise.Smooth(0, edge, outside);
            if (share > 0)
            {
                levelled += (pad.Y - levelled) * share;
                most = Math.Max(most, share);
            }
        }
        return (levelled, most);
    }

    /// <summary>The glacier's own surface <paramref name="x"/> metres up the valley: the route's line with
    /// its crevasses filled and its blocks taken off, and smoothed.</summary>
    public double SurfaceAt(double x)
    {
        var surface = _surface;
        var at = (x + Before) / Grid;
        var index = (int)Math.Min(Math.Max(Math.Floor(at), 0), surface.Length - 2);
        var share = Math.Min(Math.Max(at - index, 0), 1);
        var low = surface[index];
        return low + (surface[index + 1] - low) * share;
    }

    /// <summary>The glacier's own surface anywhere up or down the valley: past the ground's ends it falls
    /// away down the valley and climbs on up the Cwm.</summary>
    public double BaseAt(double upValley)
    {
        const double from = -Before;
        var to = _span + After;
        var held = Math.Min(Math.Max(upValley, from), to);
        return SurfaceAt(held) + Math.Min(upValley - from, 0) * 0.05 + Math.Max(upValley - to, 0) * 0.07;
    }

    /// <summary>How far a row's point is carried up or down the valley <paramref name="side"/> metres from
    /// the trail: the crevasses and the walls cross the glacier as its breaks do, along the flow's bow,
    /// so one of the route's crevasses runs on into the break that carries it across the ice.</summary>
    private double Bend(double x, double side)
    {
        var far = FieldNoise.Smooth(TrailHalf, TrailHalf + 4, Math.Abs(side));
        if (far == 0)
        {
            return 0;
        }
        var on = _trail.Aside(x);
        var flow = Flow(on, x);
        var carried = 0.0;
        for (var pass = 0; pass < 3; pass++)
        {
            carried += flow - Flow(on + side, x + carried);
        }
        return carried * far;
    }

    /// <summary>How broken the ground is <paramref name="x"/> metres up the valley, eased from one part into the next.</summary>
    private Roughness RoughnessAt(double x)
    {
        const double blend = 8;
        double swell = 0, size = 0, height = 0, towers = 0, slab = 0, step = 0, level = 0, gap = 0, deep = 0, open = 0, cut = 0;
        var total = 0.0;
        foreach (var (id, from, to) in _parts)
        {
            var inside = Math.Min(x - from, to - x);
            if (inside <= -blend)
            {
                continue;
            }
            var weight = FieldNoise.Smooth(-blend, blend, inside);
            var part = Parts.TryGetValue(id, out var known) ? known : Plain;
            swell += part.Swell * weight;
            size += part.Size * weight;
            height += part.Height * weight;
            towers += part.Towers * weight;
            slab += part.Slab * weight;
            step += part.Step * weight;
            level += part.Level * weight;
            gap += part.Gap * weight;
            deep += part.Deep * weight;
            open += part.Open * weight;
            cut += part.Cut * weight;
            total += weight;
        }
        if (total <= 0)
        {
            return Plain;
        }
        return new Roughness(
            swell / total, size / total, height / total, towers / total, slab / total, step / total,
            level / total, gap / total, deep / total, open / total, cut / total);
    }

    /// <summary>How much of a wall a row is: all of one on a face, and less by how far along the ground
    /// the nearest face is, to none 2 m off. <paramref name="faces"/> are the faces' points, in order.</summary>
    private static double WallShare(Row row, double[] faces)
    {
        if (row.Steep)
        {
            return 1;
        }
        var low = 0;
        var high = faces.Length - 1;
        while (low < high)
        {
            var middle = (low + high) >> 1;
            if (faces[middle] < row.Along)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        double Face(int index) => index >= 0 && index < faces.Length ? faces[index] : double.PositiveInfinity;
        var nearest = Math.Min(Math.Abs(Face(low) - row.Along), Math.Abs(Face(low - 1) - row.Along));
        return 1 - FieldNoise.Smooth(0, 2, nearest);
    }

    /// <summary>The crevasse or the block a row is in, or −1.</summary>
    private int FeatureAt(Row row)
    {
        if (Math.Abs(row.Relief) < FeatureRelief && !row.Steep)
        {
            return -1;
        }
        return Array.FindIndex(
            _features,
            feature => Math.Abs(row.X - feature.Centre) <= feature.Half + 1e-6 && feature.Crevasse == row.Relief < 0);
    }

    /// <summary>The crevasses and the blocks along the line: each stretch of it that stays under the
    /// glacier's surface, or over it, with how far it reaches to each side, by the level's seed.</summary>
    private Feature[] Found(IReadOnlyList<Row> rows)
    {
        var features = new List<Feature>();
        Row? from = null;
        Row? last = null;
        var deepest = 0.0;
        void Close()
        {
            if (from is { } first && last is { } end && Math.Abs(deepest) >= 2 * FeatureRelief)
            {
                var crevasse = deepest < 0;
                var number = features.Count;
                var (near, far) = crevasse ? (24.0, 14.0) : (6.0, 9.0);
                features.Add(new Feature(
                    crevasse,
                    (first.X + end.X) / 2,
                    (end.X - first.X) / 2,
                    near + far * _noise.Corner(number, 0, 30),
                    near + far * _noise.Corner(number, 1, 30),
                    Math.Abs(deepest)));
            }
            from = null;
            deepest = 0;
        }
        foreach (var row in rows)
        {
            var side = Math.Abs(row.Relief) < FeatureRelief ? 0 : Math.Sign(row.Relief);
            if (from is not null && side != Math.Sign(deepest))
            {
                Close();
            }
            if (side != 0)
            {
                from ??= row;
                last = row;
                deepest = side * Math.Max(Math.Abs(deepest), Math.Abs(row.Relief));
            }
        }
        Close();
        return [.. features];
    }

    /// <summary>The line's points, every corner of it and points between them a step apart, and flat
    /// ground on past each end.</summary>
    private List<Row> LineRows()
    {
        var terrain = _terrain;
        var rows = new List<Row>();
        void Push(double along, double x, double y, bool steep) =>
            rows.Add(new Row(along, x, y, steep, 0, y - SurfaceAt(x), -1));
        var points = terrain.Points;
        if (points.Count == 0)
        {
            return rows;
        }
        var (first, last) = (points[0], points[^1]);
        for (var back = Before; back > 0; back -= 2 * Step)
        {
            Push(-back, first.X - back, first.Y, false);
        }
        for (var index = 0; index < points.Count; index++)
        {
            var (x, y) = (points[index].X, points[index].Y);
            var along = terrain.Alongs[index];
            Pair? next = index + 1 < points.Count ? points[index + 1] : null;
            Pair? before = index > 0 ? points[index - 1] : null;
            bool SteepTo(Pair? other) => other is { } o && Math.Abs(o.Y - y) > 2 * Math.Abs(o.X - x);
            Push(along, x, y, SteepTo(next) || SteepTo(before));
            if (next is not { } then)
            {
                continue;
            }
            var length = terrain.Alongs[index + 1] - along;
            var pieces = (int)Math.Ceiling(length / Step);
            for (var piece = 1; piece < pieces; piece++)
            {
                var share = (double)piece / pieces;
                Push(along + length * share, x + (then.X - x) * share, y + (then.Y - y) * share, SteepTo(next));
            }
        }
        for (var on = 2 * Step; on <= After; on += 2 * Step)
        {
            Push(terrain.Length + on, last.X + on, last.Y, false);
        }
        return rows;
    }

    /// <summary>The glacier's own surface on its grid: the line's height, its crevasses closed over and its
    /// blocks cut off, then smoothed; past the route's ends it lies level a while, then falls away down
    /// the valley and climbs on up it.</summary>
    private double[] Smoothed()
    {
        var terrain = _terrain;
        var points = terrain.Points;
        var firstY = points.Count > 0 ? points[0].Y : 0;
        var lastY = points.Count > 0 ? points[^1].Y : 0;
        var span = points.Count > 0 ? points[^1].X : 0;
        var count = (int)Math.Ceiling((Before + span + After) / Grid) + 1;
        const double level = 30;
        var line = new double[count];
        for (var index = 0; index < count; index++)
        {
            var x = index * Grid - Before;
            line[index] = x < 0 ? firstY + Math.Min(x + level, 0) * 0.04
                : x > span ? lastY + Math.Max(x - span - level, 0) * 0.05
                : terrain.Height(x);
        }
        double[] Spread(double[] values, double metres, Func<double, double, double> pick)
        {
            var result = new double[values.Length];
            var reach = (int)Simulation.JsMath.Round(metres / Grid);
            for (var index = 0; index < values.Length; index++)
            {
                var picked = values[index];
                for (var off = -reach; off <= reach; off++)
                {
                    picked = pick(picked, values[Math.Min(Math.Max(index + off, 0), count - 1)]);
                }
                result[index] = picked;
            }
            return result;
        }
        var closed = Spread(Spread(line, 5, Math.Max), 5, Math.Min);
        var opened = Spread(Spread(closed, 7, Math.Min), 7, Math.Max);
        const double sigma = 5 / Grid;
        var bellReach = (int)Simulation.JsMath.Round(3 * sigma);
        var smoothed = new double[count];
        for (var index = 0; index < count; index++)
        {
            var sum = 0.0;
            var weight = 0.0;
            for (var off = -bellReach; off <= bellReach; off++)
            {
                var bell = Math.Exp(-(off * off) / (2 * sigma * sigma));
                sum += bell * opened[Math.Min(Math.Max(index + off, 0), count - 1)];
                weight += bell;
            }
            smoothed[index] = sum / weight;
        }
        return smoothed;
    }
}
