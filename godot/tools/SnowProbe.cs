using System;
using Godot;
using Everest.Climbing;
using Everest.Content;
using Everest.Core;
using Everest.Core.Sound;
using Everest.Walking;

// Opt-in integration build only. Step the real scene in the same order as its process priorities.
public partial class SnowProbe : Node
{
    public bool Run(double along)
    {
        var scene = GetParent();
        var climb = scene.GetNode<Climb>("Climb");
        var walker = scene.GetNode<Walker>("Walker");
        var figures = scene.GetNode<Everest.Climbers.Climbers>("Climbers");
        var map = walker.Tracks.Map;
        var route = Route.Parse(FileAccess.GetFileAsString("res://level/route.json"));
        climb.SetProcess(false);
        climb.God.Weather(ClimbWeather.Clear);
        walker.Teleport(route.DistanceAt(along));
        var origin = climb.Stands(climb.Along, 0);
        climb.Look.Face(climb.Trail.Heading(-origin.Z));
        climb.Driven = (0, 1);
        var snow = 0;
        var ice = 0;
        var shallow = double.PositiveInfinity;
        var deep = 0.0;
        for (var i = 0; i < 240 && climb.Drawn.Side < 3.7; i++)
        {
            climb._Process(0.05);
            walker._Process(0.05);
            figures._Process(0.05);
            foreach (var hit in walker.Tracks.Contacts)
            {
                if (!hit.Own)
                {
                    continue;
                }
                var depth = map.DepthAtWorld(hit.Step.X, hit.Step.Z);
                if (hit.Footing == Footing.Snow && hit.Sink > 0 && depth > 0)
                {
                    snow++;
                    shallow = Math.Min(shallow, hit.Sink);
                    deep = Math.Max(deep, hit.Sink);
                }
                else if (hit.Footing == Footing.Ice && hit.Sink == 0 && depth == 0)
                {
                    ice++;
                }
                else
                {
                    return false;
                }
            }
        }
        climb.Driven = (0, 0);
        GD.Print($"Snow probe at {along} m, {snow} snow steps and {ice} ice steps");
        if (along == 390)
        {
            return snow >= 3 && deep > shallow + 0.01 && map.LiveCount > 0;
        }
        if (snow != 0 || ice < 3 || map.DepthAtWorld(origin.X, origin.Z) != 0)
        {
            return false;
        }
        for (var i = 0; i < PrintMap.MaxLive * 2; i++)
        {
            var (x, z) = map.Trail.FromMap(5 + (i % 16) * 0.4, 20 + i / 16);
            map.Stamp(x, z, 0, true, 0.03);
        }
        if (map.LiveCount != PrintMap.MaxLive)
        {
            return false;
        }
        for (var i = 0; i < PrintMap.MaxLive; i++)
        {
            map.Weather(101, climb.Rules.Weather.Turn);
        }
        return map.LiveCount == 0 && map.DepthAt(5, 35) == 0;
    }
}
