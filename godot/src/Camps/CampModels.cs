using System;
using Godot;

namespace Everest.Camps;

/// <summary>A model by the camps as the engine draws it: its mesh, the place its node gives it in
/// its file, its material (<c>tent_model.gdshader</c>), how big it is each way in its own metres,
/// and how far its lowest point is under its origin.</summary>
internal sealed record CampModel(Mesh Mesh, Transform3D Own, ShaderMaterial Material, Vector3 Size, float Bottom);

/// <summary>
/// The models the camps draw (#454, today's <c>Models</c>): the photoscanned rocks Base Camp's guy
/// lines are tied to, each tinted and greyed as today's are, and the pack in each tent. What
/// doesn't load is left out, and the tent draws what it would have stood for in code instead.
/// </summary>
internal static class CampModels
{
    /// <summary>The rocks: their files, how their colour is tinted (sRGB) and how much greyed.</summary>
    public static readonly (string File, int Tint, float Grey)[] Rocks =
    [
        ("res://camps/rocks/rock_07.glb", 0xc9c6c2, 0.75f),
        ("res://camps/rocks/rock_09.glb", 0xc2bfbb, 0.7f),
        ("res://camps/rocks/stone_01.glb", 0xbdbab6, 0.6f),
    ];

    /// <summary>The pack, standing on its origin, its front towards +z.</summary>
    public const string Pack = "res://camps/pack/pack.glb";

    /// <summary>A model's first mesh, if its file loads.</summary>
    public static CampModel? Load(string file, int tint = 0xffffff, float grey = 0)
    {
        if (!ResourceLoader.Exists(file) || GD.Load<PackedScene>(file) is not { } scene)
        {
            return null;
        }
        var root = scene.Instantiate<Node3D>();
        try
        {
            var found = root.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false);
            if (found.Count == 0 || found[0] is not MeshInstance3D mesh || mesh.Mesh is null)
            {
                return null;
            }
            // Where its node puts it, up through its parents to the file's root.
            var own = mesh.Transform;
            for (var parent = mesh.GetParent() as Node3D; parent is not null; parent = parent.GetParent() as Node3D)
            {
                own = parent.Transform * own;
            }
            var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/tent_model.gdshader") };
            if ((mesh.GetActiveMaterial(0) ?? mesh.Mesh.SurfaceGetMaterial(0)) is StandardMaterial3D standard)
            {
                material.SetShaderParameter("albedo_map", standard.AlbedoTexture);
                if (standard.NormalEnabled && standard.NormalTexture is { } normal)
                {
                    material.SetShaderParameter("has_normal", true);
                    material.SetShaderParameter("normal_map", normal);
                }
                if (standard.RoughnessTexture is { } rough)
                {
                    material.SetShaderParameter("has_rough", true);
                    material.SetShaderParameter("rough_map", rough);
                }
            }
            var colour = new Color((uint)((tint << 8) | 0xff)).SrgbToLinear();
            material.SetShaderParameter("tint", new Vector3(colour.R, colour.G, colour.B));
            material.SetShaderParameter("grey", grey);
            var box = own * mesh.Mesh.GetAabb();
            return new CampModel(mesh.Mesh, own, material, box.Size, -box.Position.Y);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"The camps' model {file} wasn't loaded: {exception.Message}");
            return null;
        }
        finally
        {
            root.Free();
        }
    }
}
