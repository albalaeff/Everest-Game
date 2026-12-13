using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Level;

/// <summary>
/// The route's line where the feet go, from Base Camp to Camp 1, on the ground and over the ladders,
/// in the world's metres, every quarter metre of the way (Stage 2, #451): the C# core's own ground
/// (<see cref="Terrain"/>) and ladders, bent into the world by the <see cref="Trail"/>, as
/// `tools/export-level.mjs` once read them off today's game for the test (#393). On the ground a
/// point is the ground's, every quarter metre along it; over a ladder the line runs straight from
/// one end to the other, a point each quarter metre of the ladder's own length, named for it.
/// </summary>
public static class RouteLine
{
    /// <summary>How far apart the line's points are, along the ground and along a ladder, in metres.</summary>
    public const double Step = 0.25;

    /// <summary>The line from the route's start to <paramref name="to"/> metres along the ground.</summary>
    public static IReadOnlyList<Route.Point> Of(Terrain terrain, IReadOnlyList<LadderLayout> ladders, Trail trail, double to)
    {
        var points = new List<Route.Point>();
        void Put(Point point, double along, string? ladder)
        {
            var spot = trail.Place(point);
            points.Add(new Route.Point(along, spot.X, spot.Y, spot.Z, trail.Heading(point.X), ladder));
        }
        for (var along = 0.0; along <= to + 1e-9; along += Step)
        {
            var at = along;
            var ladder = ladders.FirstOrDefault(one => at >= one.From && at < one.To);
            if (ladder is null)
            {
                Put(terrain.Point(along), along, null);
                continue;
            }
            var start = terrain.Point(ladder.From);
            var finish = terrain.Point(ladder.To);
            var length = Math.Sqrt((finish.X - start.X) * (finish.X - start.X) + (finish.Y - start.Y) * (finish.Y - start.Y));
            var steps = Math.Max(1, (int)JsMath.Round(length / Step));
            for (var step = 0; step < steps; step++)
            {
                var share = (double)step / steps;
                Put(
                    new Point(start.X + (finish.X - start.X) * share, start.Y + (finish.Y - start.Y) * share),
                    ladder.From + (ladder.To - ladder.From) * share,
                    ladder.Id);
            }
            along = ladder.To - Step;
        }
        return points;
    }
}
