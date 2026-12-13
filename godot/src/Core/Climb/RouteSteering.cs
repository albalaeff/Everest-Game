using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Climb;

/// <summary>What the steering reads of a climber: whether they're on a ladder, falling, hanging on the
/// rope, or on a face of ice on their tools.</summary>
public readonly record struct SteeredClimber(string? Ladder, bool Falling, bool Hanging, bool OnIce);

/// <summary>What the steering reads of the slope: the climber, how far along the ground they are, the
/// ladders, and the ground's line. <see cref="PhysicsSlope"/> reads the core's
/// <see cref="SlopePhysics"/>.</summary>
public interface ISteeredSlope
{
    SteeredClimber Climber(string id);

    double Along(string id);

    IReadOnlyList<Point> Ladder(string id);

    IReadOnlyList<string> Ladders { get; }

    Terrain Terrain { get; }
}

/// <summary>The core's slope physics as the steering reads it.</summary>
public sealed class PhysicsSlope(SlopePhysics physics) : ISteeredSlope
{
    public SteeredClimber Climber(string id)
    {
        var view = physics.Climber(id);
        return new SteeredClimber(view.Ladder, view.Falling, view.Hanging, view.OnIce);
    }

    public double Along(string id) => physics.Along(id);

    public IReadOnlyList<Point> Ladder(string id) => physics.Ladder(id);

    public IReadOnlyList<string> Ladders => physics.Ladders;

    public Terrain Terrain => physics.Terrain;
}

/// <summary>
/// Forward and back, in first person, as the walk the physics knows (today's `RouteSteering`,
/// src/rendering3d/route-steering.ts). The physics is steered by eight directions on a slope seen
/// from the side: right is up the route, and a ladder up a wall or a step of ice wants the key that
/// points up it. Through the climber's own eyes there's only forward, the way they look along the
/// route, and back; this works out which of the eight that is where they stand: along the route on
/// the ground, up or down with it on a ladder that stands or a face of ice, and up the rope when they
/// hang on it. So one key crosses the whole Icefall, and the simulation hears the same walks it
/// always has. Pure: the climb asks it each frame.
/// </summary>
public sealed class RouteSteering : ISteering
{
    /// <summary>How near a ladder's end, in metres along the ground, a climber heads the ladder's way.</summary>
    private const double AtALadder = 0.6;
    /// <summary>How far ahead the ground is looked at, and how steep it must be to be climbed, not
    /// walked: the sine of its angle.</summary>
    private const double Ahead = 0.45;
    private const double Steep = 0.5;

    /// <summary>A ladder as the steering knows it: how far along the ground each end is, and the way
    /// it heads from its first end to its second, across and up.</summary>
    private sealed record LaidLadder(string Id, double From, double To, double Across, double Up);

    private readonly ISteeredSlope _slope;
    private readonly LaidLadder[] _laid;

    public RouteSteering(ISteeredSlope slope)
    {
        _slope = slope;
        _laid = [.. slope.Ladders.SelectMany(id =>
        {
            var ends = slope.Ladder(id);
            if (ends.Count == 0)
            {
                return Array.Empty<LaidLadder>();
            }
            var (first, last) = (ends[0], ends[^1]);
            var length = Math.Sqrt((last.X - first.X) * (last.X - first.X) + (last.Y - first.Y) * (last.Y - first.Y));
            length = length == 0 ? 1 : length;
            return [new LaidLadder(
                id,
                slope.Terrain.Nearest(first).Along,
                slope.Terrain.Nearest(last).Along,
                (last.X - first.X) / length,
                (last.Y - first.Y) / length)];
        })];
    }

    /// <summary>The walk for a push <paramref name="forward"/> or back, by a climber who looks
    /// <paramref name="lookWay"/> along the route: 1 up it, −1 down.</summary>
    public Direction Way(string id, bool forward, int lookWay)
    {
        var climber = _slope.Climber(id);
        if (climber.Falling || climber.Hanging)
        {
            return forward ? Direction.Up : Direction.Down;
        }
        var way = forward ? lookWay : -lookWay;
        var rise = Rise(id, climber.Ladder, climber.OnIce, way);
        if (rise > Steep)
        {
            return way > 0 ? Direction.UpRight : Direction.UpLeft;
        }
        if (rise < -Steep)
        {
            return way > 0 ? Direction.DownRight : Direction.DownLeft;
        }
        return way > 0 ? Direction.Right : Direction.Left;
    }

    /// <summary>
    /// How steeply the way on rises, as the sine of its angle: the ladder's they're on, or about to
    /// step onto; otherwise the ground's just ahead, or, on a face of ice, the steeper of the ground
    /// just ahead and the face they've come up or down: a hand's width under its lip, the flat top is
    /// all that's ahead, and the push still climbs them over it (#344).
    /// </summary>
    private double Rise(string id, string? on, bool onIce, int way)
    {
        var along = _slope.Along(id);
        var ladder = _laid.FirstOrDefault(laid => laid.Id == on)
            ?? _laid.FirstOrDefault(laid =>
            {
                var ahead = ((way > 0 ? laid.From : laid.To) - along) * way;
                return ahead >= -1e-6 && ahead <= AtALadder;
            });
        if (ladder is not null)
        {
            return ladder.Up * way;
        }
        var ahead = RiseBetween(along, along + way * Ahead);
        if (!onIce)
        {
            return ahead;
        }
        var behind = RiseBetween(along - way * Ahead, along);
        return Math.Abs(behind) > Math.Abs(ahead) ? behind : ahead;
    }

    /// <summary>How steeply the ground rises from one point along it to another, as the sine of its angle.</summary>
    private double RiseBetween(double from, double to)
    {
        var start = _slope.Terrain.Point(from);
        var end = _slope.Terrain.Point(to);
        var far = Math.Sqrt((end.X - start.X) * (end.X - start.X) + (end.Y - start.Y) * (end.Y - start.Y));
        return far > 0 ? (end.Y - start.Y) / far : 0;
    }
}
