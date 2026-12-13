using Everest.Core;
using Everest.Snow;
using Godot;

namespace Everest.World;

/// <summary>
/// Today's Icefall in Godot (#393), from Base Camp to past the big crevasse: the meshes exported
/// from the game (`level/*.glb`, tools/export-level.mjs), each kind drawn with its own material:
/// the glacier's ground and its towers with scanned snow, ice and rock, the valley's walls and
/// peaks, and the kit, the ropes and the tents in the game's own colours.
/// </summary>
public sealed partial class Level : Node3D
{
    public ShaderMaterial Ground { get; private set; } = null!;
    public ShaderMaterial Seracs { get; private set; } = null!;

    public int Meshes { get; private set; }

    private Graphics _graphics = new();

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
        Add("ground", Ground, GeometryInstance3D.ShadowCastingSetting.On);
        Add("seracs", Seracs, GeometryInstance3D.ShadowCastingSetting.On);
        Add("mountains", valley, GeometryInstance3D.ShadowCastingSetting.Off);
        Add("kit", kit, GeometryInstance3D.ShadowCastingSetting.On);
        // A 9 mm rope is under a texel of the sun's shadow map: its shadow would only flicker.
        Add("ropes", ropes, GeometryInstance3D.ShadowCastingSetting.Off);
        Add("tents", tents, GeometryInstance3D.ShadowCastingSetting.On);
    }

    private void Add(string kind, Material material, GeometryInstance3D.ShadowCastingSetting shadows)
    {
        var scene = GD.Load<PackedScene>($"res://level/{kind}.glb");
        var root = scene.Instantiate<Node3D>();
        root.Name = kind;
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
        foreach (var node in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)node;
            mesh.MaterialOverride = material;
            mesh.CastShadow = shadows;
            Meshes++;
        }
    }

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
