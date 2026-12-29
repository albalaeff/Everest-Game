using Godot;

namespace Everest.Kathmandu;

/// <summary>The fleet's materials: one for all that is opaque, one for panes, shared by every vehicle.
/// Paint, wear, plate and lamps belong to the instance.</summary>
internal static class FleetFinish
{
    /// <summary>The bicycle's and the rickshaw's, a material for each paint.</summary>
    internal static ShaderMaterial Cycle(Color paint, float dust = .35f)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/vehicle_body.gdshader") };
        material.SetShaderParameter("paint", paint);
        material.SetShaderParameter("dust", Mathf.Clamp(dust, 0f, 1f));
        return material;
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
}

/// <summary>One fixed capture of the terminal, pavement and skyline. Tag the static
/// city before the fleet, cast or weather is built. No moving car can reflect itself.</summary>
internal sealed class ApronReflection
{
    internal const uint Vehicle = 1u << 17;
    internal const uint Buildings = 1u << 18;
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
