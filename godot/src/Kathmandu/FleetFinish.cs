using Godot;

namespace Everest.Kathmandu;

/// <summary>One opaque draw per body or wheel, with a separate pass for transparent panes.
/// Share these materials between instances of a finish. Braking belongs to the individual mesh.</summary>
internal static class FleetFinish
{
    internal static ShaderMaterial Body(Color paint, float dust = .35f, bool linear = false)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/vehicle_body.gdshader") };
        material.SetShaderParameter("linear_vertex", linear);
        if (!linear)
        {
            material.SetShaderParameter("base_map", GD.Load<Texture2D>("res://vehicles/HeroAlbedo.png"));
            material.SetShaderParameter("normal_map", GD.Load<Texture2D>("res://vehicles/HeroNormal.png"));
            material.SetShaderParameter("arm_map", GD.Load<Texture2D>("res://vehicles/HeroARM.png"));
        }
        Tint(material, paint, dust);
        return material;
    }

    internal static void Tint(ShaderMaterial body, Color paint, float dust)
    {
        body.SetShaderParameter("paint", paint);
        body.SetShaderParameter("dust", Mathf.Clamp(dust, 0f, 1f));
    }

    /// <summary>All of a car of tools/fleet but its glass. Paint, age and plate are the instance's own.</summary>
    internal static ShaderMaterial Car(float dust = .35f, bool many = false)
    {
        var material = Street("car_body", dust);
        material.SetShaderParameter("prints", GD.Load<Texture2D>("res://vehicles/Prints.png"));
        material.SetShaderParameter("many", many);
        return material;
    }

    /// <summary>Its panes and lamp covers.</summary>
    internal static ShaderMaterial Panes(float dust = .35f) => Street("car_glass", dust);

    /// <summary>The expedition wagon's, with its own wipers.</summary>
    internal static ShaderMaterial Windscreen(float dust = .35f) => Street("car_windscreen", dust);

    private static ShaderMaterial Street(string shader, float dust)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
        material.SetShaderParameter("street", GD.Load<Texture2D>("res://vehicles/Street.png"));
        material.SetShaderParameter("dust", Mathf.Clamp(dust, 0f, 1f));
        return material;
    }

    internal static ShaderMaterial Glass(float dust = .35f, bool linear = false)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/vehicle_glass.gdshader") };
        material.SetShaderParameter("linear_vertex", linear);
        material.SetShaderParameter("dust", Mathf.Clamp(dust, 0f, 1f));
        return material;
    }
}

/// <summary>One fixed capture of the terminal, pavement and skyline. Tag the static
/// city before the fleet, cast or weather is built. No moving car can reflect itself.</summary>
internal sealed class ApronReflection
{
    internal const uint Vehicle = 1u << 17;
    private const uint Buildings = 1u << 18;
    private readonly ReflectionProbe _probe = new()
    {
        Name = "ApronReflection",
        Position = new(636, 2.45f, 151),
        Size = new(62, 18, 54),
        BoxProjection = true,
        MaxDistance = 79,
        EnableShadows = false,
        CullMask = Buildings,
        ReflectionMask = Vehicle,
        Intensity = .62f
    };

    internal ApronReflection(Node3D root)
    {
        foreach (var node in root.GetChildren())
        {
            if (node is MeshInstance3D or MultiMeshInstance3D or Label3D)
                ((VisualInstance3D)node).Layers |= Buildings;
            if (node is not StaticBody3D || node.Name != "CityGround") continue;
            foreach (var tile in node.GetChildren())
                if (tile is MeshInstance3D road) road.Layers |= Buildings;
        }
        root.AddChild(_probe);
    }

    private int _light = 64;
    internal void Step(float daylight, float rain)
    {
        int light = Mathf.RoundToInt(64 * daylight * (1f - .42f * rain));
        if (light == _light) return;
        _light = light;
        _probe.Intensity = .065f + .555f * light / 64;
    }
}
