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
        Tint(material, paint, dust);
        return material;
    }

    internal static void Tint(ShaderMaterial body, Color paint, float dust)
    {
        body.SetShaderParameter("paint", paint);
        body.SetShaderParameter("dust", Mathf.Clamp(dust, 0f, 1f));
    }

    internal static ShaderMaterial Glass(float dust = .35f, bool linear = false)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/vehicle_glass.gdshader") };
        material.SetShaderParameter("linear_vertex", linear);
        material.SetShaderParameter("dust", Mathf.Clamp(dust, 0f, 1f));
        return material;
    }
}
