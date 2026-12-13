using System;
using System.Collections.Generic;
using Everest.Content;
using Everest.Core;
using Everest.Core.Kit;
using Everest.Core.Level;
using Everest.Core.Ropes;
using Everest.Physics;
using Everest.Simulation;
using Everest.World;
using Godot;

namespace Everest.Kit;

/// <summary>
/// What the route is made of, built by Godot from the C# core's physics (#453): the aluminium
/// ladders across the crevasses and up the walls, a broken one swinging down into its crevasse; the
/// fixed ropes anchor to anchor beside the trail, stepped each frame by their own physics within 30 m
/// of the player and swung by the weather's wind, each drawn as finely as it's near the eye; and
/// the anchors, their pickets and screws, carabiners and slings, and the ropes' knots, shown near
/// the eye (<see cref="RouteKit"/>, <see cref="FixedLines"/>, <see cref="RopeAnchors"/>, ported
/// from today's game point for point and checked against it). Main hands it the climb's physics
/// and trail (<see cref="Build"/>); until it does, the kit builds the Icefall's own, as the climb
/// starts it. Runs after the climbers (priority 20, theirs 10), whose gear will hold the ropes.
/// </summary>
public sealed partial class Kit : Node3D
{
    private readonly List<(KitLadder Ladder, MeshInstance3D Mesh)> _ladders = [];
    private readonly List<(FixedLine Line, StrandMesh Strand, MeshInstance3D Mesh)> _lines = [];
    private readonly List<(AnchorStretch Stretch, MeshInstance3D Hardware, MeshInstance3D? Knots)> _stretches = [];
    private readonly Dictionary<FixedLine, int> _written = [];
    private Daylight? _daylight;
    private IcefallWind? _wind;
    private double _seconds;
    private bool _built;

    /// <summary>The ropes' world: the fixed lines, and the climbers' cowstails tied to what's on them
    /// when their rope work comes (#455).</summary>
    public RopeWorld Ropes { get; } = new();

    /// <summary>The ladders and the fixed lines as laid, once built.</summary>
    public RouteKit? Route { get; private set; }

    /// <summary>Where the player's feet are in the world: the ropes within 30 m of them move. The
    /// eye's place until the climb says.</summary>
    public Func<Vector3>? Feet { get; set; }

    public override void _Ready()
    {
        ProcessPriority = 20;
        // `EVEREST_LOOK="kit=0"` leaves the kit out, to see what it costs.
        if (Daylight.Look("kit", 1f) <= 0)
        {
            SetProcess(false);
            return;
        }
        // Main builds the level and the climb in its own _Ready, after this one: if it hasn't handed
        // the kit the climb's physics by the end of the frame, the kit makes its own.
        Callable.From(() =>
        {
            if (!_built)
            {
                var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
                var rules = mountain.Rules();
                Expedition.Start(mountain.Scenario(393, alone: true), rules.All);
                Build(rules.Physics, new Trail(rules.Physics.Terrain.Points[^1].X));
            }
        }).CallDeferred();
    }

    /// <summary>The kit laid where <paramref name="physics"/> has it, placed along
    /// <paramref name="trail"/>: the climb's, read as it changes (a ladder that breaks, a rope a
    /// climber holds).</summary>
    public void Build(SlopePhysics physics, Trail trail)
    {
        if (_built)
        {
            return;
        }
        _built = true;
        var started = Time.GetTicksMsec();
        var slope = new RouteSlope(physics);
        var lines = new FixedLines(slope, trail, Ropes);
        Route = new RouteKit(slope, trail, lines);
        var laid = Time.GetTicksMsec();

        var metal = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/kit.gdshader") };
        metal.SetShaderParameter("metal", 1f);
        metal.SetShaderParameter("cloth", 0f);
        var rope = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rope.gdshader") };
        rope.SetShaderParameter("braid", Braid());

        foreach (var ladder in Route.Ladders)
        {
            var mesh = new MeshInstance3D
            {
                Name = ladder.Id,
                Mesh = KitMesh.Of(ladder.Geometry),
                MaterialOverride = metal,
                Transform = KitMesh.Transform(ladder.Matrix),
            };
            AddChild(mesh);
            _ladders.Add((ladder, mesh));
        }
        var index = 0;
        foreach (var stretch in lines.Anchors.Stretches)
        {
            var hardware = new MeshInstance3D { Name = $"anchors-{index}", Mesh = KitMesh.Of(stretch.Hardware), MaterialOverride = metal };
            AddChild(hardware);
            MeshInstance3D? knots = null;
            if (stretch.Knots is not null)
            {
                // A knot is under a texel of the sun's shadow map: its shadow would only flicker.
                knots = new MeshInstance3D
                {
                    Name = $"knots-{index}",
                    Mesh = StrandMesh.Still(stretch.Knots),
                    MaterialOverride = rope,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                AddChild(knots);
            }
            _stretches.Add((stretch, hardware, knots));
            index++;
        }
        foreach (var line in lines.Lines)
        {
            var strand = StrandMesh.Moving(line.Strand);
            var mesh = new MeshInstance3D
            {
                Name = $"rope-{line.Id}",
                Mesh = strand.Mesh,
                MaterialOverride = rope,
                // A 9 mm rope is under a texel of the sun's shadow map: its shadow would only flicker.
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(mesh);
            _lines.Add((line, strand, mesh));
        }
        var knowledge = new KnowledgeBase(KnowledgeFiles.All);
        _wind = new IcefallWind(knowledge);
        _daylight = GetParent()?.GetNodeOrNull<Daylight>("Daylight");
        Draw(Eye());
        GD.Print($"Everest Godot: the route's kit laid in {laid - started} ms and made in {Time.GetTicksMsec() - laid} ms: {Route.Ladders.Count} ladders, {lines.Lines.Count} fixed lines, {lines.Anchors.Stretches.Count} stretches of anchors");
    }

    public override void _Process(double delta)
    {
        if (Route is null)
        {
            return;
        }
        var seconds = Math.Clamp(delta, 0, 0.1);
        _seconds += seconds;
        var feet = Feet?.Invoke() ?? Eye();
        Route.Update(KitMesh.Point(feet), seconds);
        foreach (var (ladder, mesh) in _ladders)
        {
            var transform = KitMesh.Transform(ladder.Matrix);
            if (transform != mesh.Transform)
            {
                mesh.Transform = transform;
            }
        }
        var (way, gust) = Wind();
        Ropes.Step(seconds, way, gust);
        Draw(Eye());
    }

    /// <summary>The fixed lines drawn as finely as they're near <paramref name="eye"/>, written over
    /// their meshes where they moved; the anchors and the knots shown near it.</summary>
    private void Draw(Vector3 eye)
    {
        Route!.Lines.Draw(KitMesh.Point(eye));
        foreach (var (line, strand, mesh) in _lines)
        {
            mesh.Visible = line.Visible;
            if (line.Visible && (!_written.TryGetValue(line, out var version) || version != line.Version))
            {
                mesh.CustomAabb = strand.Write(line.Strand);
                _written[line] = line.Version;
            }
        }
        foreach (var (stretch, hardware, knots) in _stretches)
        {
            hardware.Visible = stretch.HardwareShown;
            if (knots is not null)
            {
                knots.Visible = stretch.KnotsShown;
            }
        }
    }

    /// <summary>The wind on the ropes now: which way, level, and how hard (<see cref="RopeWind"/>),
    /// from the weather the sky shows, turning from one weather to the next as it does.</summary>
    private (V3 Way, double Gust) Wind()
    {
        if (_wind is null || _daylight is null)
        {
            return (new V3(0.45, 0, -0.9), 0.15);
        }
        var hour = _daylight.Hour;
        var turn = _daylight.Turn;
        var share = Math.Clamp(turn.Share, 0, 1);
        var kmh = _wind.At(hour, turn.From, _seconds) + (_wind.At(hour, turn.To, _seconds) - _wind.At(hour, turn.From, _seconds)) * share;
        var (fx, fz) = _wind.Towards(hour, turn.From, _seconds);
        var (tx, tz) = _wind.Towards(hour, turn.To, _seconds);
        var way = new V3(fx + (tx - fx) * share, 0, fz + (tz - fz) * share);
        return (way.LengthSquared > 1e-6 ? way : new V3(0, 0, -1), RopeWind.Strength(kmh));
    }

    private Vector3 Eye() => GetViewport()?.GetCamera3D()?.GlobalPosition ?? Vector3.Zero;

    /// <summary>The sheath's braid (<see cref="RopeBraid"/>), with its mipmaps.</summary>
    private static ImageTexture Braid()
    {
        const int size = 512;
        var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, RopeBraid.Bake(size));
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
