using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Core.Level;
using Everest.Physics;

namespace Everest.Core.Ropework;

/// <summary>
/// The ground a falling body comes down on (#375, today's <c>FallTerrain</c>, #455), as the climbers
/// stand on it: on the trail, the physics' own line, its walls and the floors of its crevasses
/// (<see cref="Terrain"/>), the same across the trail's width as along its middle; off it, the
/// glacier's ground as it's drawn, lifted or lowered from the line's, eased in from the trail's
/// middle to its edge as a climber off the trail stands. Snow grips a body sliding on it; ice, a
/// wall's face or the route's bare ice, hardly; stone, hard.
/// </summary>
/// <param name="terrain">The physics' line.</param>
/// <param name="trail">Where the trail runs across the valley.</param>
/// <param name="drawn">How high the glacier's ground is drawn at a point of the world (x, z): −∞ off it.
/// None for the line alone.</param>
/// <param name="ice">The stretches of the route along the ground that are bare ice.</param>
/// <param name="rubble">How many stones lie at a point, up the valley and across it, as the ground is
/// drawn: over a half is rock. None for no rock.</param>
public sealed class FallTerrain(
    Terrain terrain,
    Trail trail,
    Func<double, double, double>? drawn = null,
    IReadOnlyList<Stretch>? ice = null,
    Func<double, double, double>? rubble = null) : IFallGround
{
    /// <summary>How hard each kind of ground grips a body sliding on it: friction, cloth on it.</summary>
    public const double Snow = 0.35;
    public const double Ice = 0.12;
    public const double Rock = 0.55;

    /// <summary>How steep ground is a face, gripping as ice does, by its way out of the ground's height.</summary>
    private const double Face = 0.6;

    /// <summary>How far round a point the ground is looked at closely, in metres: past this from it,
    /// the ground is as far below as the line's height says.</summary>
    private const double Near = 0.4;

    /// <summary>The trail's middle, in metres to each side, where the physics' line is the ground
    /// (today's <c>FreeFooting.ON_LINE</c>).</summary>
    private const double OnLine = 0.6;

    /// <summary>How far the glacier's own ground is above the line's where the body is, and its grip.</summary>
    private double _lift;
    private double _gripping = Snow;

    /// <summary>Before a frame of a body's fall, its middle at <paramref name="middle"/> in the world:
    /// how far off the line the ground is there, and what it is.</summary>
    public void Around(V3 middle)
    {
        var x = -middle.Z;
        var side = middle.X - trail.Aside(x);
        var line = new Point(x, terrain.Height(x));
        _lift = 0;
        var share = FieldNoise.Smooth(OnLine * 0.5, SlopePhysics.Trail, Math.Abs(side));
        if (drawn is not null && share > 0)
        {
            var ground = drawn(trail.Aside(x) + side, -x);
            if (double.IsFinite(ground))
            {
                _lift = (ground - line.Y) * share;
            }
        }
        _gripping = Footing(terrain.Nearest(line).Along, side);
    }

    public double Depth(V3 at, out V3 outward)
    {
        var x = -at.Z;
        var y = at.Y - _lift;
        var height = terrain.Height(x);
        if (y - height > Near && y - terrain.Height(x - Near) > Near && y - terrain.Height(x + Near) > Near)
        {
            // Well clear of the ground and of any wall beside it.
            outward = new V3(0, 1, 0);
            return y - height;
        }
        var nearest = terrain.Nearest(new Point(x, y));
        var dx = x - nearest.X;
        var dy = y - nearest.Y;
        var away = JsMath.Hypot(dx, dy);
        var inside = y < height;
        if (away > 1e-6)
        {
            // Out of the ground the way from its surface to the point, or back to it from inside.
            var sign = inside ? -1 : 1;
            outward = new V3(0, sign * dy / away, -sign * dx / away);
        }
        else
        {
            outward = SurfaceOut(nearest.Along);
        }
        return inside ? -away : away;
    }

    public double Grip(V3 at, V3 outward) => outward.Y < Face ? Ice : _gripping;

    /// <summary>How hard the ground grips <paramref name="along"/> it, <paramref name="side"/> metres
    /// to the right of the trail's middle: bare ice, stones or snow.</summary>
    private double Footing(double along, double side)
    {
        if (ice is not null)
        {
            foreach (var stretch in ice)
            {
                if (along >= stretch.From && along <= stretch.To)
                {
                    return Ice;
                }
            }
        }
        if (rubble is null)
        {
            return Snow;
        }
        var x = terrain.Point(along).X;
        return rubble(x, trail.Aside(x) + side) > 0.5 ? Rock : Snow;
    }

    /// <summary>The way out of the ground at a point of its surface <paramref name="along"/> it, square
    /// to it: up on the flat, back from a wall's face.</summary>
    private V3 SurfaceOut(double along)
    {
        var before = terrain.Point(along - 0.01);
        var after = terrain.Point(along + 0.01);
        var tx = after.X - before.X;
        var ty = after.Y - before.Y;
        var length = JsMath.Hypot(tx, ty);
        length = length == 0 ? 1 : length;
        // The line goes up the valley, towards −z: square to it, out of the ground.
        return new V3(0, tx / length, ty / length);
    }
}
