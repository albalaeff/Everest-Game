using Everest.Simulation;

namespace Everest.Physics;

// The climber's falls on the glacier's own ground off the trail (#338): a body under gravity across
// the glacier as well as along it, landing on the ground as the level draws it, held by its towers,
// tents and walls, sliding down its slope as far as the snow lets it.
public sealed partial class Climber
{
    /// <summary>How far each way round a point the glacier's slope is measured, in metres: half a
    /// stride, as the glacier judges a walk across.</summary>
    private const double Around = Slope.GlacierStride / 2;

    /// <summary>How much steeper than this, as a rise over its run, the ground rises between where a
    /// falling body was and where it went for it to be a wall it is thrown against, and goes no
    /// further into: about 72°, past the ground the slope measured round a point can lay it on.</summary>
    private const double WallRise = 3;

    /// <summary>
    /// Off the trail on the glacier's own ground, they fall across it as well as along it: one who
    /// slips, or is knocked off their feet, there (not on a ladder, a face, a rope down one or a
    /// rescue line, which are on the route's line), once the game has handed its ground in.
    /// </summary>
    private bool FallsOnGlacier(Slope slope) =>
        slope.Glacier is not null && !OnTrail && _onLadder is null && _onIce is null && _lowering is null && _onLine is null;

    /// <summary>How far up the ground is <paramref name="side"/> metres to the right of the trail's
    /// middle, <paramref name="x"/> up the valley: the glacier's own, eased in from the route's line on
    /// the trail's middle.</summary>
    private static double GroundUnder(Slope slope, IGlacier glacier, double x, double side) =>
        glacier.Height(new Point(x, slope.Terrain.Height(x)), side);

    /// <summary>How far along the route's ground its surface is <paramref name="x"/> up the valley.</summary>
    private static double AlongOver(Terrain terrain, double x) => terrain.Nearest(new Point(x, terrain.Height(x))).Along;

    /// <summary>Whether the body's last sub-step took it into a wall: a tower or a tent, the valley's
    /// walls, or ground that rose far steeper than any slope between where it was and where it is.</summary>
    private bool IntoWall(Slope slope, IGlacier glacier, Falling falling)
    {
        var body = falling.Body;
        var (x, side, oldX, oldSide) = (body.X, _side, body.OldX, falling.OldSide ?? _side);
        var run = Math.Sqrt((x - oldX) * (x - oldX) + (side - oldSide) * (side - oldSide));
        if (run <= Exact)
        {
            return false;
        }
        if (Math.Abs(side) > Slope.Valley || !glacier.Free(new Point(x, slope.Terrain.Height(x)), side))
        {
            return true;
        }
        var rise = GroundUnder(slope, glacier, x, side) - GroundUnder(slope, glacier, oldX, oldSide);
        return rise > WallRise * run && body.Y < GroundUnder(slope, glacier, x, side);
    }

    /// <summary>The way out of the glacier's ground at a point, a length of 1: up from its slope
    /// there, along the valley (x), up (y) and across it (side). The slope each way is the gentler of
    /// the ground's just before the point and just past it, none where one rises and the other falls:
    /// at the foot or the lip of a step, the ground the body is on, not the step's face, which a body
    /// meets as a wall (<see cref="IntoWall"/>).</summary>
    private static (double X, double Y, double Side) OutOf(Slope slope, IGlacier glacier, double x, double side)
    {
        var here = GroundUnder(slope, glacier, x, side);
        var upX = Gentler(here - GroundUnder(slope, glacier, x - Around, side), GroundUnder(slope, glacier, x + Around, side) - here);
        var upSide = Gentler(here - GroundUnder(slope, glacier, x, side - Around), GroundUnder(slope, glacier, x, side + Around) - here);
        var length = Math.Sqrt(upX * upX + 1 + upSide * upSide);
        return (-upX / length, 1 / length, -upSide / length);

        static double Gentler(double before, double after) =>
            before * after <= 0 ? 0 : (Math.Abs(before) < Math.Abs(after) ? before : after) / Around;
    }

    /// <summary>How a body falling on the glacier's own ground lands on it, as <see
    /// cref="Particle.Landing"/> has it on the route's line: its speed into the ground, or into a wall
    /// it went into, and whether the ground pushes it back up more than across, which is ground it came
    /// down on, not a face it was thrown against. Above the ground, neither.</summary>
    private (double Speed, bool FromBelow) LandingOnGlacier(Slope slope, IGlacier glacier, Falling falling)
    {
        var body = falling.Body;
        var seconds = slope.SubstepSeconds;
        var oldSide = falling.OldSide ?? _side;
        if (IntoWall(slope, glacier, falling))
        {
            var (x, side) = (body.X - body.OldX, _side - oldSide);
            return (Math.Sqrt(x * x + side * side) / seconds, false);
        }
        var ground = GroundUnder(slope, glacier, body.X, _side);
        if (body.Y >= ground)
        {
            return (0, false);
        }
        var (outX, outY, outSide) = OutOf(slope, glacier, body.X, _side);
        var into = -((body.X - body.OldX) * outX + (body.Y - body.OldY) * outY + (_side - oldSide) * outSide);
        return (Math.Max(0, into) / seconds, outY >= Math.Sqrt(outX * outX + outSide * outSide));
    }

    /// <summary>
    /// Puts a body falling on the glacier's own ground back on it, as <see cref="Particle.Land"/>
    /// does on the route's line: a wall it went into stops it going further across or along, where it
    /// was, its fall down it going on; gone into the ground, it's pushed out the way out of it there,
    /// and friction takes from its slide over the ground what Coulomb's law gives, up to the snow's
    /// grip times how far it was pushed out. Says whether it touched the ground.
    /// </summary>
    private bool LandOnGlacier(Slope slope, IGlacier glacier, Falling falling)
    {
        var body = falling.Body;
        if (IntoWall(slope, glacier, falling))
        {
            // Thrown against it: no further across or along, and no speed left that way.
            body.Set(body.OldX, body.Y, body.OldX, body.OldY);
            _side = falling.OldSide ?? _side;
        }
        var ground = GroundUnder(slope, glacier, body.X, _side);
        if (body.Y >= ground)
        {
            return false;
        }
        var (outX, outY, outSide) = OutOf(slope, glacier, body.X, _side);
        var depth = (ground - body.Y) * outY;
        var (x, y, side) = (body.X + outX * depth, body.Y + outY * depth, _side + outSide * depth);
        var (oldX, oldY, oldSide) = (body.OldX, body.OldY, falling.OldSide ?? _side);
        // Its slide over the ground in the sub-step: what's left of its way once the part into or out
        // of the ground is taken off.
        var (wayX, wayY, waySide) = (x - oldX, y - oldY, side - oldSide);
        var outward = wayX * outX + wayY * outY + waySide * outSide;
        var (slideX, slideY, slideSide) = (wayX - outward * outX, wayY - outward * outY, waySide - outward * outSide);
        var slide = Math.Sqrt(slideX * slideX + slideY * slideY + slideSide * slideSide);
        var friction = OnTrail ? slope.FrictionAt(new Point(x, y)) : slope.Settings.Friction;
        var grip = friction * depth;
        var kept = slide <= grip ? 0 : (slide - grip) / slide;
        x -= slideX * (1 - kept);
        y -= slideY * (1 - kept);
        side -= slideSide * (1 - kept);
        if (!glacier.Free(new Point(x, slope.Terrain.Height(x)), side))
        {
            // Out of the ground, never into a tower's side it lies against.
            (x, side) = (body.X, _side);
        }
        body.Set(x, y, oldX, oldY);
        _side = side;
        return true;
    }
}
