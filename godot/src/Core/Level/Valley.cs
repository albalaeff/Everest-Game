using System;

namespace Everest.Core.Level;

/// <summary>The valley's walls (#319): how high they stand over the glacier's own surface at a point of
/// the world, <c>x</c> to the right and <c>upValley</c> up the valley, in metres, without the moat along
/// the ice's edge.</summary>
public interface IValleyWalls
{
    double Height(double x, double upValley);
}

/// <summary>Makes the walls for a valley (#319), once its glacier's shape knows its own surface: from
/// the valley's plan (its walls unread), the trail, where the Cwm's lip and the route's end are up
/// the valley, and the glacier's own surface up it (<see cref="GlacierShape.BaseAt"/>).</summary>
public delegate IValleyWalls ValleyWallsMaker(Valley plan, Trail trail, double lip, double span, Func<double, double> glacier);

/// <summary>
/// The valley the Khumbu Glacier comes down, in plan (`Valley` in src/rendering3d/valley.ts): where
/// the ice lies and how wide it is, and the walls that rise from its edges. Placed as the
/// photographs and the maps show the real one (#366): the Icefall is squeezed between Everest's West
/// Shoulder, on the left going up, and Nuptse on the right, half as wide again at its foot as at its
/// top; above it the Western Cwm opens level between the two, to Lhotse's wall across its head;
/// below it the glacier widens and turns away to the right, round Nuptse's foot, so Base Camp stands
/// on the outside of the bend, and the ridge that carries Pumori's pyramid closes the view back down
/// the valley. The walls' own shapes are made up, not surveyed (#319). Pure, a function of the point
/// and the level's seed: the ground's meshes and the far walls' are both cut from it, so they meet.
/// </summary>
public sealed class Valley
{
    /// <summary>A summit standing on a ridge: where it is in the world, <c>X</c> to the right and
    /// <c>UpValley</c> up it, how high it stands over the glacier and how wide its foot is, in metres.</summary>
    private readonly record struct Summit(double X, double UpValley, double Height, double Foot);

    /// <summary>How far to the right of the trail's own line the ice's middle lies: at Base Camp, where
    /// the route sets off from the glacier's left edge, and at the Icefall's top, in metres.</summary>
    private static readonly (double Foot, double Lip) Middle = (24, 5);

    /// <summary>Half the ice's width: below Base Camp, at the Icefall's foot and at its top, and in the
    /// Cwm, in metres. The Icefall's narrows by the sources' share, 800 m to 500 m.</summary>
    private static readonly (double Below, double Foot, double Lip, double Cwm) HalfWidth = (150, 104, 66, 96);

    /// <summary>The glacier's turn below the Icefall: how far each metre down the valley carries its
    /// middle to the right once it has turned, and over how long it turns, in metres.</summary>
    private static readonly (double Drift, double Over) Turn = (0.9, 150);

    /// <summary>The moat between the ice and the valley's side: how deep, how far out from the ice's
    /// edge and how wide, in metres.</summary>
    private static readonly (double Deep, double At, double Wide) Moat = (2.6, 3, 6);

    /// <summary>The walls: how high each crest stands over the glacier and how far back from the ice's
    /// edge, in metres, and how much lower they stand down the valley; how much of its steepness a
    /// wall has at its very foot, where its avalanches' snow lies in an apron, and how far out it has
    /// all of it.</summary>
    private static readonly (double Crest, double Back) LeftWall = (1250, 1350);
    private static readonly (double Crest, double Back) RightWall = (1750, 1900);
    private const double LowerBehind = 0.5;
    private static readonly (double Share, double Over) Apron = (0.5, 170);

    /// <summary>Lhotse's wall across the head of the Cwm: how far up the valley its foot is, and how
    /// high and how far back its crest.</summary>
    private static readonly (double From, double Crest, double Back) Head = (2900, 2300, 2300);

    /// <summary>Pumori, behind Base Camp.</summary>
    private static readonly Summit Pumori = new(120, -2100, 900, 1000);

    private readonly FieldNoise _noise;
    private readonly IValleyWalls? _walls;
    private readonly double _foot;
    private readonly double _lip;
    private readonly double _span;
    private readonly double _seed;

    /// <param name="foot">Where the Icefall's foot is, Crampon Point, in metres up the valley from the route's start.</param>
    /// <param name="lip">Where its top is, the Cwm's lip.</param>
    /// <param name="span">Where the route ends.</param>
    /// <param name="seed">The level's seed.</param>
    /// <param name="walls">The walls, in place of today's made-up ones.</param>
    public Valley(double foot, double lip, double span, double seed, IValleyWalls? walls = null)
    {
        _walls = walls;
        _foot = foot;
        _lip = lip;
        _span = span;
        _seed = seed;
        _noise = new FieldNoise(seed + 500);
    }

    /// <summary>The same valley with <paramref name="walls"/> in place of its own.</summary>
    public Valley With(IValleyWalls walls) => new(_foot, _lip, _span, _seed, walls);

    /// <summary>How far to the right the ice's middle lies, <paramref name="upValley"/> metres up the valley.</summary>
    public double Axis(double upValley)
    {
        var climbed = FieldNoise.Smooth(_foot, _lip, upValley);
        var above = Middle.Foot + (Middle.Lip - Middle.Foot) * climbed;
        var beyond = Middle.Lip * (1 - FieldNoise.Smooth(_lip, _span, upValley));
        var below = Math.Max(_foot - upValley, 0) / Turn.Over;
        var turned = Turn.Drift * Turn.Over * (Math.Sqrt(1 + below * below) - 1);
        return (upValley > _lip ? beyond : above) + turned;
    }

    /// <summary>Half the ice's width there, in metres.</summary>
    public double Half(double upValley)
    {
        if (upValley < _foot)
        {
            var down = FieldNoise.Smooth(_foot, _foot - 110, upValley);
            return HalfWidth.Foot + (HalfWidth.Below - HalfWidth.Foot) * down;
        }
        if (upValley < _lip)
        {
            return HalfWidth.Foot + (HalfWidth.Lip - HalfWidth.Foot) * FieldNoise.Smooth(_foot, _lip, upValley);
        }
        var opened = FieldNoise.Smooth(_lip, _lip + 90, upValley);
        return HalfWidth.Lip + (HalfWidth.Cwm - HalfWidth.Lip) * opened;
    }

    /// <summary>How far to the right of the ice's middle a point is, as a share of the ice's
    /// half-width: −1 at its left edge, 1 at its right.</summary>
    public double Across(double x, double upValley) => (x - Axis(upValley)) / Half(upValley);

    /// <summary>How far outside the ice's edge a point is, in metres: under 0 on the ice.</summary>
    public double Outside(double x, double upValley) => Math.Abs(x - Axis(upValley)) - Half(upValley);

    /// <summary>How high over the glacier's own surface the valley's sides stand at a point, in metres:
    /// nothing on the ice, a moat along its edge, and past it the wall, steep from its foot and lying
    /// back to its crest, ribbed down its fall line; Lhotse's wall across the Cwm's head. Walls given
    /// in place of these (<see cref="IValleyWalls"/>) stand on the same moat.</summary>
    public double Sides(double x, double upValley)
    {
        var noise = _noise;
        var z = -upValley;
        var outside = Outside(x, upValley);
        var moatShare = (outside - Moat.At) / Moat.Wide;
        var moat = -Moat.Deep * Math.Exp(-(moatShare * moatShare));
        if (_walls is { } walls)
        {
            return Math.Max(walls.Height(x, upValley), 0) + (outside < -4 * Moat.Wide ? 0 : moat);
        }
        var headAt = upValley - Head.From + 500 * (noise.Fractal(x / 2500, 0.3, 3, 41) - 0.5);
        var head = headAt > 0 ? Head.Crest * Rise(headAt / Head.Back) * Summits(x + 1300, 43) : 0;
        if (outside <= 0 && head <= 0)
        {
            return outside < -4 * Moat.Wide ? 0 : moat;
        }
        var left = x < Axis(upValley);
        var wall = left ? LeftWall : RightWall;
        // A ridge is its summits and the cols between them, a couple of kilometres apart: the West
        // Shoulder climbs towards Everest up the valley; Nuptse's ridge stays high.
        var crest = left
            ? (wall.Crest + 0.2 * Math.Max(upValley, 0)) * Summits(z, 21)
            : wall.Crest * Summits(z + 700, 33);
        var behind = 1 - LowerBehind * FieldNoise.Smooth(200, -1400, upValley);
        var wander = 220 * (noise.Fractal(z * 0.0007, left ? 3.1 : 9.7, 3, left ? 5 : 9) - 0.5);
        var back = Math.Max(outside, 0);
        var share = (back + wander * back / (back + 250)) / wall.Back;
        // A gully between two buttresses lies back at its foot, where its avalanches fan out.
        var gully = FieldNoise.Smooth(0.5, 0.68, noise.Fractal(z / 95, left ? 5.3 : 1.7, 2, 70));
        var eased = FieldNoise.Smooth(0, Apron.Over, back);
        var apron = 1 - (1 - Apron.Share) * (0.35 + 0.65 * gully) * (1 - eased);
        var laidBack = (1 - 0.4 * gully * Math.Exp(-back / 240)) * apron;
        var height = Math.Max(crest * behind * Rise(share) * laidBack, head);
        height += Peak(Pumori, x, upValley);
        var mass = Math.Min(height / 300, 1);
        if (mass > 0)
        {
            // Buttresses and bowls, and a crest that is a knife's edge of rock in some stretches and a
            // smooth one of snow in others; near the ice, the ribs between the gullies.
            height *= 1 + 0.5 * mass * (noise.Ridged(x / 900, z / 900, 4, 50) - 0.45);
            var jagged = noise.Fractal(x / 1500, z / 1500, 2, 55);
            height += mass * 190 * jagged * jagged * (noise.Ridged(x / 380, z / 380, 2, 60) - 0.4);
            var near = FieldNoise.Smooth(0, 60, back) * Math.Exp(-back / 500);
            height += near * 14 * (noise.Ridged(z / 34 + back / 260, left ? 9.1 : 4.3, 2, 75) - 0.45);
        }
        return Math.Max(height, 0) + moat;
    }

    /// <summary>A wall's height as a share of its crest's, by how far back from its foot a point is as
    /// a share of the crest's distance: steep from the foot and lying back to the crest, as a great
    /// face does, and falling away behind it.</summary>
    private static double Rise(double share)
    {
        if (share <= 0)
        {
            return 0;
        }
        return share < 1 ? 1 - Math.Pow(1 - share, 1.3) : Math.Max(1 - (share - 1) * 0.7, 0);
    }

    /// <summary>How high a ridge's crest stands along it, as a share: its summits and its cols.</summary>
    private double Summits(double at, double layer) => 0.72 + 0.5 * _noise.Ridged(at / 2400, layer, 2, layer);

    /// <summary>A summit's own height at a point: a pyramid, its ridges and faces the noise's.</summary>
    private static double Peak(Summit summit, double x, double upValley)
    {
        var far = V8.Hypot(x - summit.X, upValley - summit.UpValley) / summit.Foot;
        return far < 1 ? summit.Height * Math.Pow(1 - far, 1.25) : 0;
    }
}
