using Everest.Kathmandu.Asan;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Asan's modelled fruit and vegetables, for the shops, whose rooms are dressed in GDScript.</summary>
public sealed partial class Produce : RefCounted
{
    private static ShaderMaterial? _skin;

    /// <summary>One piece, by its place in <see cref="Good"/>'s list, at one of three levels of detail.</summary>
    public static ArrayMesh Piece(int good, int level, int variant) => Wares.Mesh((Good)good, level, variant, closeProduce: level == 0);

    public static ShaderMaterial Skin()
    {
        if (_skin is not null) return _skin;
        _skin = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/asan.gdshader") };
        _skin.SetShaderParameter("grain", StreetMesh.Noise());
        return _skin;
    }
}
