using System;
using System.Collections.Generic;
using Everest.Physics;

namespace Everest.Core.Climb;

/// <summary>
/// How far along the route a climber is drawn. The physics' own measure is the ground's point
/// nearest them (<see cref="SlopePhysics.Along"/>), which is right everywhere but on a ladder across
/// a crevasse: the ground under it dips into the crevasse, so the nearest point stays at the near
/// lip until halfway over and then jumps to the far one, some 30 m further along the ground, and
/// the eyes and the body stood still and then leapt. On a ladder, the route's line runs straight
/// from one end to the other (<c>RouteLine</c>), the ground's measure mixed between them; so is a
/// climber's here, by how far along the ladder they stand.
/// </summary>
public sealed class DrawnAlong
{
    private readonly SlopePhysics _physics;
    private readonly Dictionary<string, (Point From, Point To, double FromAlong, double ToAlong)> _ladders = [];

    public DrawnAlong(SlopePhysics physics, IEnumerable<LadderLayout> ladders)
    {
        _physics = physics;
        foreach (var ladder in ladders)
        {
            _ladders[ladder.Id] = (physics.Terrain.Point(ladder.From), physics.Terrain.Point(ladder.To), ladder.From, ladder.To);
        }
    }

    /// <summary>How far along the ground <paramref name="climber"/> is drawn, in metres.</summary>
    public double Of(string climber)
    {
        var view = _physics.Climber(climber);
        if (view.Ladder is { } id && _ladders.TryGetValue(id, out var ladder))
        {
            var (dx, dy) = (ladder.To.X - ladder.From.X, ladder.To.Y - ladder.From.Y);
            var length = dx * dx + dy * dy;
            if (length > 1e-9)
            {
                var share = Math.Clamp(((view.X - ladder.From.X) * dx + (view.Y - ladder.From.Y) * dy) / length, 0, 1);
                return ladder.FromAlong + (ladder.ToAlong - ladder.FromAlong) * share;
            }
        }
        return _physics.Along(climber);
    }
}
