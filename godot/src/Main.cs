using Godot;

namespace Everest;

/// <summary>The Godot test's world (#393): built in code, so that the scene file stays small.</summary>
public partial class Main : Node3D
{
    public override void _Ready()
    {
        var camera = new Camera3D { Position = new Vector3(0, 1.6f, 4) };
        AddChild(camera);
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 30, 0), ShadowEnabled = true });
        AddChild(new MeshInstance3D { Mesh = new BoxMesh() });
        GD.Print($"Everest Godot test: {RenderingServer.GetVideoAdapterName()}, {ProjectSettings.GetSetting("rendering/renderer/rendering_method")}");
    }
}
