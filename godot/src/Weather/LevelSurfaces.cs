using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Everest.Core;
using Godot;

namespace Everest.Weather;

/// <summary>
/// The level's meshes as the snow needs them (#407): their triangles in the world, read once on the
/// main thread so the glacier's top can be baked from them on another (TopSurface), and grids of
/// heights handed to the shaders as textures of one float a texel.
/// </summary>
internal static class LevelSurfaces
{
    /// <summary>A mesh's points in the world, three numbers a point, and its triangles, three
    /// points each.</summary>
    public sealed record Triangles(float[] Points, int[] Indices);

    /// <summary>The triangles of every mesh under the level's <paramref name="kinds"/> (its
    /// children by name: "ground", "seracs"; Main's "Peaks"), and the box round them all.</summary>
    public static (List<Triangles> Meshes, Aabb Bounds) Of(Node level, params string[] kinds)
    {
        var meshes = new List<Triangles>();
        Aabb? bounds = null;
        foreach (var kind in kinds)
        {
            foreach (var node in level.GetNode(kind).FindChildren("*", "MeshInstance3D", true, false))
            {
                var instance = (MeshInstance3D)node;
                if (instance.Mesh is not Mesh mesh)
                {
                    continue;
                }
                var transform = instance.GlobalTransform;
                var box = transform * mesh.GetAabb();
                bounds = bounds is { } known ? known.Merge(box) : box;
                for (var surface = 0; surface < mesh.GetSurfaceCount(); surface++)
                {
                    var arrays = mesh.SurfaceGetArrays(surface);
                    var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                    if (indices.Length == 0)
                    {
                        indices = new int[vertices.Length];
                        for (var i = 0; i < indices.Length; i++)
                        {
                            indices[i] = i;
                        }
                    }
                    var points = new float[vertices.Length * 3];
                    for (var i = 0; i < vertices.Length; i++)
                    {
                        var point = transform * vertices[i];
                        (points[i * 3], points[i * 3 + 1], points[i * 3 + 2]) = (point.X, point.Y, point.Z);
                    }
                    meshes.Add(new Triangles(points, indices));
                }
            }
        }
        return (meshes, bounds ?? new Aabb());
    }

    /// <summary>The box round every mesh under the level's <paramref name="kind"/>, in the world.</summary>
    public static Aabb BoundsOf(Node level, string kind)
    {
        Aabb? bounds = null;
        foreach (var node in level.GetNode(kind).FindChildren("*", "MeshInstance3D", true, false))
        {
            var instance = (MeshInstance3D)node;
            if (instance.Mesh is Mesh mesh)
            {
                var box = instance.GlobalTransform * mesh.GetAabb();
                bounds = bounds is { } known ? known.Merge(box) : box;
            }
        }
        return bounds ?? new Aabb();
    }

    /// <summary>A grid's heights as a texture, one float a texel, row by row up the z axis.</summary>
    public static ImageTexture Texture(HeightGrid grid) => ImageTexture.CreateFromImage(Image(grid));

    /// <summary>The texture of a grid of the same size, its heights changed.</summary>
    public static void Update(ImageTexture texture, HeightGrid grid) => texture.Update(Image(grid));

    private static Image Image(HeightGrid grid)
    {
        var bytes = MemoryMarshal.AsBytes(grid.Heights.AsSpan()).ToArray();
        return Godot.Image.CreateFromData(grid.Columns, grid.Rows, false, Godot.Image.Format.Rf, bytes);
    }
}
