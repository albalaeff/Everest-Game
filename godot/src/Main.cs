using System;
using System.Text.Json;
using Everest.Climbing;
using Everest.Core;
using Everest.Core.Level;
using Everest.Simulation;
using Everest.Snow;
using Everest.Timing;
using Everest.Walking;
using Everest.World;
using Godot;

namespace Everest;

/// <summary>
/// The Godot game's Icefall (#393, #400): the level, the snow pressed by boots, the sky and the light
/// by the mountain's clock, the climb played by the C# core (#451) and the player's eyes on it, and
/// the built-in benchmark when it's asked for (`-- --benchmark`; Options lists the rest).
/// </summary>
public partial class Main : Node3D
{
    /// <summary>The folder the climb is saved in, with what the player chose for it at Base Camp.</summary>
    public static string Saves => ProjectSettings.GlobalizePath("user://saves");

    private SnowPrints _prints = null!;

    public override void _Ready()
    {
        var options = Options.Parse(OS.GetCmdlineUserArgs());
        var routeJson = FileAccess.GetFileAsString("res://level/route.json");
        var route = Route.Parse(routeJson);
        var light = LightTable.Parse(FileAccess.GetFileAsString("res://level/light.json"));
        var trail = new Trail(Span(routeJson));

        var started = Time.GetTicksMsec();
        var map = new PrintMap(trail, -route.Points[0].Z - 3, -route.Points[^1].Z + 3);
        Footfalls.Tread(map, route);
        _prints = new SnowPrints(map);
        GD.Print($"Everest Godot test: the trail's trench trodden in {Time.GetTicksMsec() - started} ms, {map.Count} layers");

        var level = new Level { Name = "Level" };
        AddChild(level);
        level.Build(_prints, options.Graphics);
        var daylight = new Daylight { Name = "Daylight" };
        AddChild(daylight);
        daylight.Build(light, options.Graphics);
        var climb = new Climb { Name = "Climb" };
        AddChild(climb);
        // With nothing saved, the climb waits at Base Camp for the player's climber and pack (#489),
        // unless it's put somewhere at once.
        var awaitBegin = !options.Benchmark && options.Along is null && options.Hour is null;
        climb.Build(daylight, running: !options.Benchmark, saves: options.Benchmark ? null : Saves, options.Assisted, awaitBegin);
        GetNode<Kit.Kit>("Kit").Build(climb.Physics, climb.Trail);
        GetNode<Hazards.Hazards>("Hazards").Build(level, climb);
        var walker = new Walker { Name = "Walker" };
        AddChild(walker);
        walker.Build(route, map, climb);

        var viewport = GetViewport();
        // FSR needs Forward+; the Mobile renderer scales the 3D up as it is.
        var renderer = RenderingServer.GetCurrentRenderingMethod();
        viewport.Scaling3DMode = renderer == "forward_plus" ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        viewport.Scaling3DScale = (float)options.Scale;
        var graphics = options.Graphics;
        viewport.Msaa3D = graphics.Msaa switch
        {
            0 => Viewport.Msaa.Disabled,
            4 => Viewport.Msaa.Msaa4X,
            8 => Viewport.Msaa.Msaa8X,
            _ => Viewport.Msaa.Msaa2X,
        };
        viewport.ScreenSpaceAA = graphics.Smaa ? Viewport.ScreenSpaceAAEnum.Smaa : graphics.Fxaa ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        viewport.MeshLodThreshold = (float)graphics.Lod;
        viewport.AnisotropicFilteringLevel = graphics.Aniso switch
        {
            0 => Viewport.AnisotropicFiltering.Disabled,
            2 => Viewport.AnisotropicFiltering.Anisotropy2X,
            4 => Viewport.AnisotropicFiltering.Anisotropy4X,
            16 => Viewport.AnisotropicFiltering.Anisotropy16X,
            _ => Viewport.AnisotropicFiltering.Anisotropy8X,
        };
        RenderingServer.GlobalShaderParameterSet("ground_far", (float)graphics.Far);
        // The whole screen to itself, at the screen's own size, as a game runs and as it's timed.
        DisplayServer.WindowSetMode(options.Fullscreen ? DisplayServer.WindowMode.ExclusiveFullscreen : DisplayServer.WindowMode.Windowed);

        var settings = graphics.Differences(new Graphics());
        GD.Print($"Everest Godot test: {RenderingServer.GetVideoAdapterName()}, {renderer}, {level.Meshes} meshes, {(settings.Length > 0 ? settings : "the usual settings")}");
        if (options.Benchmark)
        {
            var benchmark = new Benchmark { Name = "Benchmark" };
            benchmark.Build(options, route, walker, daylight);
            AddChild(benchmark);
        }
        else
        {
            // The god mode's hour and place, when the command line asks for them.
            if (options.Hour is { } hour)
            {
                climb.God.Hour(MountainClock.Text(hour * 3600));
            }
            if (options.Along is { } along)
            {
                walker.Teleport(route.DistanceAt(along));
            }
            else
            {
                walker.Arrive();
            }
            walker.Lamp.Visible = daylight.Dark;
            var hud = new WalkHud { Name = "Hud" };
            AddChild(hud);
            hud.Build(daylight, walker);
        }
    }

    public override void _Process(double delta)
    {
        _prints.Upload();
    }

    /// <summary>How far the route runs across the physics' plane, from the route's file; the
    /// Icefall's if the file doesn't say.</summary>
    private static double Span(string routeJson)
    {
        using var document = JsonDocument.Parse(routeJson);
        return document.RootElement.TryGetProperty("span", out var span) ? span.GetDouble() : 281.0;
    }
}
