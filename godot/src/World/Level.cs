using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Everest.Core.Level;
using Everest.Snow;
using Godot;

namespace Everest.World;

/// <summary>
/// Today's Icefall in Godot (#393), from Base Camp to Camp 1, each kind drawn with its own material:
/// the glacier's ground and its towers with scanned snow, ice and rock, made when the level loads
/// from the C# core's <see cref="Icefall"/> (#452, <see cref="Glacier"/>); the valley's walls and
/// peaks, the kit, the ropes and the tents in the game's own colours, still the meshes exported from
/// the game (`level/*.glb`, tools/export-level.mjs).
/// </summary>
public sealed partial class Level : Node3D
{
    public ShaderMaterial Ground { get; private set; } = null!;
    public ShaderMaterial Seracs { get; private set; } = null!;

    public int Meshes { get; private set; }

    /// <summary>The place the ground and the towers are made from: the trail, the glacier's shape,
    /// the tents' pitches, the towers and the ground as drawn (<see cref="GlacierGround.Drawn"/>).</summary>
    public Icefall Icefall { get; private set; } = null!;

    private Graphics _graphics = new();
    private ShaderMaterial? _depthOnly;
    private readonly List<Piece> _pieces = [];
    private Vector3 _rankedFrom = new(float.NaN, float.NaN, float.NaN);

    public void Build(SnowPrints prints, Graphics graphics)
    {
        _graphics = graphics;
        var noise = Noise.Make();
        var relief = Relief.Make();
        Ground = GroundMaterial(noise, relief);
        prints.Lay(Ground);
        Seracs = GroundMaterial(noise, relief);
        var valley = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/valley.gdshader") };
        valley.SetShaderParameter("noise", noise);
        valley.SetShaderParameter("cliff_albedo", Texture("cliff_albedo"));
        valley.SetShaderParameter("cliff_normal", Texture("cliff_normal"));
        var kit = Kit(metal: 1, cloth: 0);
        var ropes = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rope.gdshader") };
        var tents = Kit(metal: 0, cloth: 1);
        var started = Time.GetTicksMsec();
        Icefall = Icefall.Build();
        var placed = Time.GetTicksMsec();
        Add(Glacier.Ground(Icefall.Ground), Ground, GeometryInstance3D.ShadowCastingSetting.On);
        Add(Glacier.Seracs(Icefall.Seracs), Seracs, GeometryInstance3D.ShadowCastingSetting.On);
        GD.Print($"Everest Godot test: the Icefall laid out in {placed - started} ms, its ground and towers made in {Time.GetTicksMsec() - placed} ms");
        Add("mountains", valley, GeometryInstance3D.ShadowCastingSetting.Off);
        Add("kit", kit, GeometryInstance3D.ShadowCastingSetting.On);
        // A 9 mm rope is under a texel of the sun's shadow map: its shadow would only flicker.
        Add("ropes", ropes, GeometryInstance3D.ShadowCastingSetting.Off);
        Add("tents", tents, GeometryInstance3D.ShadowCastingSetting.On);
    }

    private void Add(string kind, Material material, GeometryInstance3D.ShadowCastingSetting shadows)
    {
        var root = GD.Load<PackedScene>($"res://level/{kind}.glb").Instantiate<Node3D>();
        root.Name = kind;
        Add(root, material, shadows);
    }

    /// <summary>A kind's meshes, under <paramref name="root"/>, named for the kind.</summary>
    private void Add(Node3D root, Material material, GeometryInstance3D.ShadowCastingSetting shadows)
    {
        var kind = root.Name.ToString();
        AddChild(root);
        // EVEREST_KINDS paints each kind a flat colour of its own, to tell them apart in a picture.
        if (System.Environment.GetEnvironmentVariable("EVEREST_KINDS") is not null)
        {
            var colour = kind switch
            {
                "ground" => Colors.White,
                "seracs" => Colors.Green,
                "kit" => Colors.Red,
                "ropes" => Colors.Yellow,
                "tents" => Colors.Magenta,
                _ => Colors.Gray,
            };
            material = new StandardMaterial3D { AlbedoColor = colour, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        }
        // `--flat-ground` draws the ground and the ice one colour, unlit, to learn what their
        // shading costs: the time it saves is the ground shader's (#398).
        else if (_graphics.FlatGround && kind is "ground" or "seracs")
        {
            material = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.85f, 0.9f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        }
        var prepass = _graphics.Prepass && kind is "ground" or "seracs";
        var nearFirst = _graphics.NearFirst && kind is "ground" or "seracs";
        foreach (var node in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)node;
            mesh.MaterialOverride = material;
            mesh.CastShadow = shadows;
            Meshes++;
            if (nearFirst)
            {
                var own = (Material)material.Duplicate();
                mesh.MaterialOverride = own;
                _pieces.Add(new Piece(mesh, own));
            }
            if (prepass)
            {
                mesh.GetParent().AddChild(new MeshInstance3D
                {
                    Name = $"{mesh.Name}_depth",
                    Mesh = mesh.Mesh,
                    Transform = mesh.Transform,
                    MaterialOverride = _depthOnly ??= DepthOnly(),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }
    }

    /// <summary>
    /// `--near-first` (#398): each piece of the ground and the ice has a material of its own, its
    /// render priority ranked by how near the eye the piece is (-127 the nearest, up to -1; the
    /// other meshes stay at 0), ranked again whenever the eye has moved half a metre. Godot's
    /// Mobile renderer draws the opaque meshes by priority, then shader and material, never
    /// nearest first, and has no depth prepass: drawn nearest first, the ground the eye can't
    /// see fails the depth test before the ground shader runs on it.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_pieces.Count == 0 || GetViewport().GetCamera3D() is not { } camera)
        {
            return;
        }
        var eye = camera.GlobalPosition;
        if (eye.DistanceTo(_rankedFrom) < 0.5f)
        {
            return;
        }
        _rankedFrom = eye;
        foreach (var piece in _pieces)
        {
            piece.Box ??= piece.Mesh.GlobalTransform * piece.Mesh.GetAabb();
            piece.Distance = eye.Clamp(piece.Box.Value.Position, piece.Box.Value.End).DistanceTo(eye);
        }
        var ranked = _pieces.OrderBy(piece => piece.Distance).ToList();
        for (var rank = 0; rank < ranked.Count; rank++)
        {
            var priority = (int)Material.RenderPriorityMin + 1 + rank * 126 / Math.Max(1, ranked.Count - 1);
            if (ranked[rank].Material.RenderPriority != priority)
            {
                ranked[rank].Material.RenderPriority = priority;
            }
        }
    }

    private sealed class Piece(MeshInstance3D mesh, Material material)
    {
        public MeshInstance3D Mesh { get; } = mesh;
        public Material Material { get; } = material;
        public Aabb? Box { get; set; }
        public float Distance { get; set; }
    }

    /// <summary>
    /// `--prepass` (#398): the ground and the ice drawn once more, before anything else, with
    /// nothing but their depth (the lowest render priority: Godot's Mobile renderer draws the
    /// opaque meshes by priority, then shader and material, never nearest first). The ground
    /// shader then runs only where they show: the graphics chip skips every pixel that nearer
    /// ground hides before shading it. The scene shader's `invariant gl_Position` gives both
    /// draws the same depths.
    /// </summary>
    private static ShaderMaterial DepthOnly() => new()
    {
        Shader = new Shader
        {
            Code = "shader_type spatial;\nrender_mode unshaded, fog_disabled;\n\nvoid fragment() {\n\tALBEDO = vec3(0.0);\n}\n",
        },
        RenderPriority = (int)Material.RenderPriorityMin,
    };

    private static ShaderMaterial GroundMaterial(Texture2D noise, Texture2D relief)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ground.gdshader") };
        material.SetShaderParameter("noise", noise);
        material.SetShaderParameter("relief", relief);
        foreach (var (uniform, file) in new[]
        {
            ("snow", "snow_stamped"), ("drift", "snow_ripples"), ("ice", "ice"), ("rubble", "rubble"), ("rock", "rock"),
        })
        {
            material.SetShaderParameter($"{uniform}_albedo", Texture($"{file}_albedo"));
            material.SetShaderParameter($"{uniform}_normal", Texture($"{file}_normal"));
        }
        material.SetShaderParameter("snow_rough", Texture("snow_stamped_rough"));
        if (System.Environment.GetEnvironmentVariable("EVEREST_GROUND_DEBUG") is not null)
        {
            material.SetShaderParameter("debug_view", 1);
        }
        material.SetShaderParameter("drift_rough", Texture("snow_ripples_rough"));
        return material;
    }

    private static ShaderMaterial Kit(float metal, float cloth)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/kit.gdshader") };
        material.SetShaderParameter("metal", metal);
        material.SetShaderParameter("cloth", cloth);
        return material;
    }

    private static Texture2D Texture(string name) => GD.Load<Texture2D>($"res://textures/{name}.jpg");
}
