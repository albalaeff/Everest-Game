using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Everest.Content;
using Everest.Simulation;

namespace Everest.Core.Level;

/// <summary>
/// The Icefall's route as the C# core lays it (Stage 2, #451), written to `level/route.json` for the
/// nodes that walk it until the climb itself runs on the core: the route's line from Base Camp to
/// Camp 1 (<see cref="RouteLine"/>), its ladders, where the player and Pemba stand as a climb sets
/// off alone, and how far the route runs across the physics' plane (the <see cref="Trail"/>'s span).
/// `RouteLineTests` holds the file to what the core makes; `UPDATE_ROUTE=1 dotnet test tests` writes
/// it again.
/// </summary>
public static class IcefallRoute
{
    /// <summary>The seed the climb is set off with: the route's line and its ladders are the same on any.</summary>
    private const double Seed = 451;

    /// <summary>The route's file as the core lays it.</summary>
    public static string Json()
    {
        var knowledge = new KnowledgeBase(KnowledgeFiles.All);
        var mountain = new Mountain(knowledge);
        var rules = mountain.Rules();
        Expedition.Start(mountain.Scenario(Seed, alone: true), rules.All);
        var physics = rules.Physics;
        var terrain = physics.Terrain;
        var span = terrain.Points[^1].X;
        var trail = new Trail(span);
        var ladders = mountain.Route.Layout.Ladders;
        var line = RouteLine.Of(terrain, ladders, trail, terrain.Length);
        var climbers = new JsonObject();
        foreach (var id in new[] { Section.Player, "pemba" })
        {
            var view = physics.Climber(id);
            var spot = trail.Place(new Physics.Point(view.X, view.Y));
            climbers[id] = new JsonArray(Fixed(spot.X, 3), Fixed(spot.Y, 3), Fixed(spot.Z, 3));
        }
        var file = new JsonObject
        {
            ["note"] = "The route's line as the C# core lays it, bent into the world by the trail (IcefallRoute, #451): [along, x, y, z, heading, ladder] every quarter metre, from Base Camp to Camp 1; the world's metres, -z up the valley.",
            ["span"] = span,
            ["ladders"] = new JsonArray([.. ladders.Select(ladder => (JsonNode)new JsonObject
            {
                ["id"] = ladder.Id,
                ["from"] = ladder.From,
                ["to"] = ladder.To,
            })]),
            ["climbers"] = climbers,
            ["points"] = new JsonArray([.. line.Select(point => (JsonNode)new JsonArray(
                Fixed(point.Along, 4),
                Fixed(point.X, 4),
                Fixed(point.Y, 4),
                Fixed(point.Z, 4),
                Fixed(point.Heading, 5),
                point.Ladder))]),
        };
        return file.ToJsonString(new JsonSerializerOptions { WriteIndented = false }) + "\n";
    }

    /// <summary><paramref name="value"/> to so many decimals, as today's export wrote it (`toFixed`),
    /// and no "-0".</summary>
    private static double Fixed(double value, int decimals)
    {
        var text = value.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        var number = double.Parse(text, CultureInfo.InvariantCulture);
        return number == 0 ? 0 : number;
    }
}
