using System;
using Everest.Core.Camps;
using Everest.Core.Climbers;
using Godot;

namespace Everest.Camps;

/// <summary>
/// The camps' meshes for the engine (#454), from the geometries today's game builds and this one
/// builds the same way (<see cref="Geometry"/>): COLOR each point's colour in sRGB (eight bits a
/// channel band a linear dark), and for the cloth CUSTOM0 where the point is on the tent, metres
/// along it and its share across, and how free it is to shiver between the poles. Three.js turns a
/// triangle's front to the eye counter-clockwise, Godot clockwise: each triangle is turned round.
/// </summary>
internal static class CampMeshes
{
    /// <summary>A tent's cloth (<c>tent_fly.gdshader</c>, <c>tent_inner.gdshader</c>).</summary>
    public static ArrayMesh Cloth(Geometry geometry) => Cloth(geometry, null);

    /// <summary>A tent's cloth, only the triangles <paramref name="keep"/> keeps by where their
    /// corners are on the tent (metres along it, share across).</summary>
    public static ArrayMesh Cloth(Geometry geometry, Func<double, double, bool>? keep) => Made(ClothArrays(geometry, keep), ClothFormat);

    /// <summary>CUSTOM0 holds four floats a point.</summary>
    private const long ClothFormat = (long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift;

    private static Godot.Collections.Array ClothArrays(Geometry geometry, Func<double, double, bool>? keep)
    {
        var arrays = Arrays(geometry);
        var count = geometry.Count;
        var on = geometry.Has(TentCloth.OnChannel) ? geometry[TentCloth.OnChannel] : null;
        var slack = geometry.Has(TentCloth.SlackChannel) ? geometry[TentCloth.SlackChannel] : null;
        var custom = new float[count * 4];
        for (var point = 0; point < count; point++)
        {
            custom[point * 4] = on?[point, 0] ?? 0f;
            custom[point * 4 + 1] = on?[point, 1] ?? 0f;
            custom[point * 4 + 2] = slack?[point, 0] ?? 0f;
        }
        arrays[(int)Mesh.ArrayType.Custom0] = custom;
        if (keep is not null && on is not null)
        {
            var corners = (int[])arrays[(int)Mesh.ArrayType.Index];
            var kept = new System.Collections.Generic.List<int>(corners.Length);
            for (var corner = 0; corner + 2 < corners.Length; corner += 3)
            {
                var all = true;
                for (var side = 0; side < 3 && all; side++)
                {
                    var at = corners[corner + side];
                    all = keep(on[at, 0], on[at, 1]);
                }
                if (all)
                {
                    kept.AddRange([corners[corner], corners[corner + 1], corners[corner + 2]]);
                }
            }
            arrays[(int)Mesh.ArrayType.Index] = kept.ToArray();
        }
        return arrays;
    }

    /// <summary>Kit made of simple pieces, or anything else coloured point by point
    /// (<c>tent_kit.gdshader</c>, <c>tent_glow.gdshader</c>).</summary>
    public static ArrayMesh Solid(Geometry geometry) => Made(Arrays(geometry), 0);

    /// <summary>A quad of a side of 1, about its middle, facing +z: a puff of steam.</summary>
    public static ArrayMesh Quad()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new Vector3[] { new(-0.5f, -0.5f, 0), new(0.5f, -0.5f, 0), new(0.5f, 0.5f, 0), new(-0.5f, 0.5f, 0) };
        arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 2, 1, 0, 3, 2 };
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>A cloth's points moved, put into a mesh made of it before, as one surface again:
    /// a door as it swings open.</summary>
    public static void Remake(ArrayMesh mesh, Geometry geometry)
    {
        var material = mesh.GetSurfaceCount() > 0 ? mesh.SurfaceGetMaterial(0) : null;
        mesh.ClearSurfaces();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, ClothArrays(geometry, null), null, null, (Mesh.ArrayFormat)ClothFormat);
        if (material is not null)
        {
            mesh.SurfaceSetMaterial(0, material);
        }
    }

    /// <summary>The points, their normals and colours, and the triangles, turned round.</summary>
    private static Godot.Collections.Array Arrays(Geometry geometry)
    {
        if (!geometry.Has(Geometry.Normal))
        {
            geometry = geometry.Clone();
            Shapes.ComputeNormals(geometry);
        }
        var count = geometry.Count;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Vectors(geometry[Geometry.Position]);
        arrays[(int)Mesh.ArrayType.Normal] = Vectors(geometry[Geometry.Normal]);
        if (geometry.Has(TentCloth.ColourChannel))
        {
            var colour = geometry[TentCloth.ColourChannel];
            var colours = new Color[count];
            for (var point = 0; point < count; point++)
            {
                colours[point] = new Color(Srgb(colour[point, 0]), Srgb(colour[point, 1]), Srgb(colour[point, 2]));
            }
            arrays[(int)Mesh.ArrayType.Color] = colours;
        }
        arrays[(int)Mesh.ArrayType.Index] = Turned(geometry.Index ?? Sequence(count));
        return arrays;
    }

    private static ArrayMesh Made(Godot.Collections.Array arrays, long formats)
    {
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, (Mesh.ArrayFormat)formats);
        return mesh;
    }

    private static int[] Turned(int[] index)
    {
        var corners = (int[])index.Clone();
        for (var corner = 0; corner + 2 < corners.Length; corner += 3)
        {
            (corners[corner + 1], corners[corner + 2]) = (corners[corner + 2], corners[corner + 1]);
        }
        return corners;
    }

    private static int[] Sequence(int count)
    {
        var corners = new int[count];
        for (var at = 0; at < count; at++)
        {
            corners[at] = at;
        }
        return corners;
    }

    private static Vector3[] Vectors(Channel channel)
    {
        var vectors = new Vector3[channel.Count];
        for (var point = 0; point < vectors.Length; point++)
        {
            vectors[point] = new Vector3(channel[point, 0], channel[point, 1], channel[point, 2]);
        }
        return vectors;
    }

    /// <summary>A linear colour channel as sRGB, for eight bits to keep the darks.</summary>
    private static float Srgb(float linear) =>
        linear <= 0.0031308f ? linear * 12.92f : 1.055f * MathF.Pow(linear, 1 / 2.4f) - 0.055f;
}
