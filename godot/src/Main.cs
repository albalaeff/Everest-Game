using System;
using System.Text.Json;
using Everest.Climbing;
using Everest.Core;
using Everest.Core.Climb;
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

    internal StartupTrace? Startup { get; private set; }

    private Options? _options;

    public override void _EnterTree()
    {
        Startup = StartupTrace.Open(this);
        // Validate before the sound and menu children read the same arguments in _Ready.
        var arguments = OS.GetCmdlineUserArgs();
        try
        {
            var options = Options.Parse(arguments);
            // The benchmark ignores the player's saved graphics settings.
            _options = options.Benchmark ? options : Options.Parse(arguments, Interface.Settings.Load().Graphics);
        }
        catch (Exception error) when (error is FormatException or OverflowException or ArgumentException)
        {
            GD.PrintErr($"Invalid Everest options: {error.Message}");
            // Quit takes effect at the end of the frame. Don't start child scripts or upload snow.
            foreach (var child in GetChildren())
            {
                child.Free();
            }
            ProcessMode = ProcessModeEnum.Disabled;
            GetTree().Quit(2);
        }
    }

    public override void _Ready()
    {
        if (_options is not { } options)
        {
            return;
        }
        Startup?.Mark("main.ready.begin");
        Interface.Screens.Sweep();
        LastOut.Wait(GetTree());
        Startup?.Mark(options.Benchmark ? "mode.benchmark" : options.ClimbThrough ? "mode.climb_through" : "mode.menu");
        var routeJson = FileAccess.GetFileAsString("res://level/route.json");
        var route = Route.Parse(routeJson);
        var light = LightTable.Parse(FileAccess.GetFileAsString("res://level/light.json"));
        var trail = new Trail(Span(routeJson));

        var map = new PrintMap(trail, -route.Points[0].Z - 3, -route.Points[^1].Z + 3);
        var level = new Level { Name = "Level" };
        AddChild(level);
        Startup?.Mark("level.begin");
        _prints = level.Build(map, route, options.Graphics);
        Startup?.Mark("level.end");
        var daylight = new Daylight { Name = "Daylight" };
        AddChild(daylight);
        daylight.Build(light, options.Graphics);
        Startup?.Mark("climb.setup.begin");
        var climb = new Climb { Name = "Climb" };
        AddChild(climb);
        // With nothing saved, the climb waits at Base Camp for the player's climber and pack (#489),
        // unless it's put somewhere at once. The climb through starts afresh and keeps nothing, so
        // the player's own climb stays as they left it.
        var awaitBegin = !options.Benchmark && !options.ClimbThrough && options.Along is null && options.Hour is null;
        var saves = options.Benchmark || options.ClimbThrough ? null : Saves;
        climb.Build(daylight, running: !options.Benchmark, saves, options.Assisted, awaitBegin, options.Seed);
        if (climb.Running)
        {
            KhumbuPace.Apply(climb.Rules, climb.Sherpa);
        }
        // Off the trail a body walks the glacier's own ground, stopped by its towers, tents, steps too
        // steep for the feet and the valley's walls (free movement, #338).
        var icefall = level.Icefall;
        var glacier = new FreeFooting(icefall.Trail, icefall.Ground.Drawn, icefall.Seracs, icefall.Pitch.Pads, climb.Rules.Weather);
        climb.Footing.Ready(glacier);
        // The physics' own, too: it stops every climber there, Pemba as well as the player, and walks
        // them at the pace its slope costs (#338).
        climb.Physics.Glacier = glacier;
        Startup?.Mark("climb.setup.end");
        GetNode<Kit.Kit>("Kit").Build(climb.Physics, climb.Trail);
        GetNode<Hazards.Hazards>("Hazards").Build(level, climb);
        Startup?.Mark("kit_hazards.end");
        var walker = new Walker { Name = "Walker" };
        AddChild(walker);
        walker.Build(route, map, climb, icefall.Ground.Drawn, daylight);

        Startup?.Mark("walker.end");
        var graphics = options.Graphics;
        Picture.Draw(GetViewport(), daylight, graphics);
        // The whole screen to itself, at the screen's own size, as a game runs and as it's timed.
        DisplayServer.WindowSetMode(options.Fullscreen ? DisplayServer.WindowMode.ExclusiveFullscreen : DisplayServer.WindowMode.Windowed);

        Startup?.Mark("picture_window.end");
        var settings = graphics.Differences(new Graphics());
        GD.Print($"Everest Godot test: {RenderingServer.GetVideoAdapterName()}, {RenderingServer.GetCurrentRenderingMethod()}, {level.Meshes} meshes, {(settings.Length > 0 ? settings : "the usual settings")}");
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
            Startup?.Mark("placement.end");
            var hud = new WalkHud { Name = "Hud" };
            AddChild(hud);
            hud.Build(daylight, walker);
            if (options.ClimbThrough)
            {
                var through = new ClimbThrough { Name = "ClimbThrough", Startup = Startup };
                through.Build(options, climb, walker, route);
                AddChild(through);
            }
        }
        if (Startup is { } trace)
        {
            trace.Mark("main.ready.end");
            Callable.From(() => trace.Mark("main.deferred")).CallDeferred();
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
