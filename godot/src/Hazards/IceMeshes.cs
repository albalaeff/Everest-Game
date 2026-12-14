using System.Collections.Generic;
using System.Linq;
using Everest.Core.Hazards;
using Godot;

namespace Everest.Hazards;

/// <summary>
/// The hazards' ice handed to Godot (#315): a piece's points, normals and how much of the sky each
/// sees, packed where the ground shader reads them (shaders/ground.gdshader, as #452's towers carry
/// them): a fresh break as bare ice (UV2's kind) a little way into the blue (UV's depth), the old
/// surface as a tower's, snow where it lies back. A standing tower gets levels of detail and a mesh of
/// its points alone for its shadow, as the level's towers do; a moving piece is small and gets none.
/// Triangles are wound Godot's way, clockwise.
/// </summary>
public static class IceMeshes
{
    /// <summary>How far into the blue a fresh break is drawn, in metres of the ground shader's depth.</summary>
    private const float FreshDepth = 1.4f;

    /// <summary>How far apart neighbours' normals may turn and be merged as a mesh is simplified for
    /// the distance, in degrees: Godot's importer's, as the level's towers use.</summary>
    private const float MergeAngle = 20;

    /// <summary>A mesh of <paramref name="pieces"/>, all in one, with levels of detail and a shadow
    /// mesh if <paramref name="detailed"/>.</summary>
    public static ArrayMesh Of(IEnumerable<IceMesh> pieces, bool detailed)
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var uv2 = new List<Vector2>();
        var colours = new List<Color>();
        var indices = new List<int>();
        foreach (var piece in pieces)
        {
            var start = points.Count;
            for (var at = 0; at < piece.Points.Count; at++)
            {
                var p = piece.Points[at];
                var n = piece.Normals[at];
                points.Add(new Vector3((float)p.X, (float)p.Y, (float)p.Z));
                normals.Add(new Vector3((float)n.X, (float)n.Y, (float)n.Z));
                var fresh = (float)piece.Fresh[at];
                uv.Add(new Vector2(fresh * FreshDepth, 0));
                uv2.Add(new Vector2(fresh, 0));
                var open = (float)piece.Open[at];
                colours.Add(new Color(open, open, open, open));
            }
            for (var at = 0; at + 2 < piece.Indices.Count; at += 3)
            {
                // Anticlockwise from outside, as three.js winds them; Godot winds them clockwise.
                indices.Add(start + piece.Indices[at]);
                indices.Add(start + piece.Indices[at + 2]);
                indices.Add(start + piece.Indices[at + 1]);
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colours.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        if (!detailed || indices.Count == 0)
        {
            var plain = new ArrayMesh();
            if (indices.Count > 0)
            {
                plain.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            }
            return plain;
        }
        var drawn = new ImporterMesh();
        drawn.AddSurface(Mesh.PrimitiveType.Triangles, arrays);
        drawn.GenerateLods(MergeAngle, 0, new Godot.Collections.Array());
        // The shadow's mesh: each point once, with the same levels of detail.
        var once = new Dictionary<Vector3, int>();
        var remap = new int[points.Count];
        var kept = new List<Vector3>();
        for (var at = 0; at < remap.Length; at++)
        {
            if (!once.TryGetValue(points[at], out var index))
            {
                once[points[at]] = index = kept.Count;
                kept.Add(points[at]);
            }
            remap[at] = index;
        }
        int[] Remapped(int[] list) => [.. list.Select(index => remap[index])];
        var lods = new Godot.Collections.Dictionary();
        for (var lod = 0; lod < drawn.GetSurfaceLodCount(0); lod++)
        {
            lods[drawn.GetSurfaceLodSize(0, lod)] = Remapped(drawn.GetSurfaceLodIndices(0, lod));
        }
        var bare = new Godot.Collections.Array();
        bare.Resize((int)Mesh.ArrayType.Max);
        bare[(int)Mesh.ArrayType.Vertex] = kept.ToArray();
        bare[(int)Mesh.ArrayType.Index] = Remapped([.. indices]);
        var shadow = new ImporterMesh();
        shadow.AddSurface(Mesh.PrimitiveType.Triangles, bare, null, lods);
        var mesh = drawn.GetMesh();
        mesh.ShadowMesh = shadow.GetMesh();
        return mesh;
    }
}
