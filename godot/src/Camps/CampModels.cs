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

    /// <summary>A model's mesh cut coarser, from the levels of detail Godot's importer made of it:
    /// <paramref name="halved"/> times halved, or as coarse as it was made where it wasn't made so
    /// many; the mesh itself where it has none.</summary>
    public static Mesh Coarser(Mesh mesh, int halved)
    {
        var coarse = new ArrayMesh();
        for (var surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            var data = RenderingServer.MeshGetSurface(mesh.GetRid(), surface);
            var lods = data.TryGetValue("lods", out var found) ? found.AsGodotArray() : [];
            if (lods.Count == 0 || !data.TryGetValue("index_count", out var count) || (int)count == 0)
            {
                return mesh;
            }
            // The importer's indices are two bytes each, or four for a mesh of more than 65,535 points.
            var wide = data["index_data"].AsByteArray().Length / (int)count == 4;
            var bytes = lods[Math.Clamp(halved, 1, lods.Count) - 1].AsGodotDictionary()["index_data"].AsByteArray();
            var index = new int[bytes.Length / (wide ? 4 : 2)];
            for (var at = 0; at < index.Length; at++)
            {
                index[at] = wide ? BitConverter.ToInt32(bytes, at * 4) : BitConverter.ToUInt16(bytes, at * 2);
            }
            var arrays = mesh.SurfaceGetArrays(surface);
            arrays[(int)Mesh.ArrayType.Index] = index;
            coarse.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            coarse.SurfaceSetMaterial(surface, mesh.SurfaceGetMaterial(surface));
        }
        return coarse;
    }

    /// <summary>How many triangles a mesh draws, at its finest.</summary>
    public static int Triangles(Mesh mesh)
    {
        var triangles = 0;
        for (var surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            var arrays = mesh.SurfaceGetArrays(surface);
            var index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            triangles += (index.Length > 0 ? index.Length : arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length) / 3;
        }
        return triangles;
    }
}
