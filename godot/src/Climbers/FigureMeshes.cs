using System;
using Everest.Core.Climbers;
using Godot;

namespace Everest.Climbers;

/// <summary>
/// A climber's meshes for the engine (#403), from the geometries today's game builds and this one
/// builds the same way (<see cref="Geometry"/>): the points of the rest pose, each with its bones
/// and its shares of them for the shaders to bend it by (<c>shaders/skin.gdshaderinc</c>), and
/// what each shader reads. Three.js turns a triangle's front to the eye counter-clockwise, Godot
/// clockwise: each triangle is turned round. The meshes' bounds are wide enough for any pose.
/// </summary>
internal static class FigureMeshes
{
    /// <summary>Round a figure's root, as far as a body in any pose reaches, metres.</summary>
    private static readonly Aabb Reach = new(new Vector3(-1.8f, -1.8f, -1.8f), new Vector3(3.6f, 4.2f, 3.6f));

    /// <summary>The sculpted body and its gear (<c>figure.gdshader</c>): COLOR its first colour in
    /// sRGB and how much of the sky it sees; CUSTOM0 its second colour and both stuffs, the first
    /// in the high four bits; CUSTOM1 which side of the edge between the two it is.</summary>
    public static ArrayMesh Body(Geometry geometry)
    {
        var count = geometry.Count;
        var colour = geometry["aColor"];
        var second = geometry.Has("aColor2") ? geometry["aColor2"] : colour;
        var kind = geometry.Has("aKind") ? geometry["aKind"] : null;
        var otherKind = geometry.Has("aKind2") ? geometry["aKind2"] : kind;
        var side = geometry.Has("aSide") ? geometry["aSide"] : null;
        var open = geometry.Has("aOcclusion") ? geometry["aOcclusion"] : null;
        var colours = new Color[count];
        var looks = new byte[count * 4];
        var sides = new float[count];
        for (var point = 0; point < count; point++)
        {
            var (r, g, b) = Srgb(colour, point);
            colours[point] = new Color(r, g, b, open?[point, 0] ?? 1f);
            var (r2, g2, b2) = Srgb(second, point);
            looks[point * 4] = Byte(r2);
            looks[point * 4 + 1] = Byte(g2);
            looks[point * 4 + 2] = Byte(b2);
            var stuff = (int)MathF.Round(kind?[point, 0] ?? 0);
            var otherStuff = (int)MathF.Round(otherKind?[point, 0] ?? stuff);
            looks[point * 4 + 3] = (byte)(stuff * 16 + otherStuff);
            sides[point] = side?[point, 0] ?? -1f;
        }
        var arrays = Arrays(geometry);
        arrays[(int)Mesh.ArrayType.Color] = colours;
        arrays[(int)Mesh.ArrayType.Custom0] = looks;
        arrays[(int)Mesh.ArrayType.Custom1] = sides;
        return Made(arrays, Format(Mesh.ArrayCustomFormat.Rgba8Unorm, Mesh.ArrayFormat.FormatCustom0Shift)
            | Format(Mesh.ArrayCustomFormat.RFloat, Mesh.ArrayFormat.FormatCustom1Shift));
    }

    /// <summary>The real jacket and trousers (<c>garment.gdshader</c>): their texture's places, and
    /// in CUSTOM0 which part of a garment each point is and how much of the sky it sees.</summary>
    public static ArrayMesh Garments(Geometry geometry)
    {
        var count = geometry.Count;
        var roles = geometry["aRole"];
        var open = geometry["aOpen"];
        var parts = new float[count * 2];
        for (var point = 0; point < count; point++)
        {
            parts[point * 2] = roles[point, 0];
            parts[point * 2 + 1] = open[point, 0];
        }
        var arrays = Arrays(geometry);
        arrays[(int)Mesh.ArrayType.TexUV] = Places(geometry);
        arrays[(int)Mesh.ArrayType.Custom0] = parts;
        return Made(arrays, Format(Mesh.ArrayCustomFormat.RgFloat, Mesh.ArrayFormat.FormatCustom0Shift));
    }

    /// <summary>A real head (<c>face.gdshader</c>): its texture's places, as three.js has them.</summary>
    public static ArrayMesh Head(Geometry geometry)
    {
        var arrays = Arrays(geometry);
        arrays[(int)Mesh.ArrayType.TexUV] = Places(geometry);
        return Made(arrays, 0);
    }

    /// <summary>The scanned glove (<c>glove.gdshader</c>): its points, normals and texture places,
    /// already where its own bones have them, drawn where its node is.</summary>
    public static ArrayMesh Glove(Geometry geometry)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Vectors(geometry[Geometry.Position]);
        arrays[(int)Mesh.ArrayType.Normal] = Vectors(geometry[Geometry.Normal]);
        arrays[(int)Mesh.ArrayType.TexUV] = Places(geometry);
        arrays[(int)Mesh.ArrayType.Index] = Turned(geometry.Index ?? Sequence(geometry.Count));
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>A piece of the suit made of simple pieces (<see cref="Solid"/>), not bent by the
    /// figure's bones but drawn where its node is (<c>figure.gdshader</c>, every point on the first
    /// bone, which is left still): the cuff on a glove's wrist.</summary>
    public static ArrayMesh Unbent(Geometry geometry)
    {
        var still = geometry.Clone();
        still.Set(Geometry.Bones, Channel.Filled(still.Count, 0, 0, 0, 0));
        still.Set(Geometry.Weights, Channel.Filled(still.Count, 1, 0, 0, 0));
        var mesh = Body(still);
        mesh.CustomAabb = default;
        return mesh;
    }

    /// <summary>The points, their normals, their bones (CUSTOM2, numbers over 255) and their shares
    /// of them (CUSTOM3), and the triangles, turned round.</summary>
    private static Godot.Collections.Array Arrays(Geometry geometry)
    {
        var count = geometry.Count;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Vectors(geometry[Geometry.Position]);
        arrays[(int)Mesh.ArrayType.Normal] = Vectors(geometry[Geometry.Normal]);
        var bones = geometry[Geometry.Bones];
        var shares = geometry[Geometry.Weights];
        var at = new byte[count * 4];
        var share = new float[count * 4];
        for (var point = 0; point < count; point++)
        {
            for (var which = 0; which < 4; which++)
            {
                at[point * 4 + which] = (byte)Math.Clamp((int)MathF.Round(bones[point, which]), 0, 255);
                share[point * 4 + which] = shares[point, which];
            }
        }
        arrays[(int)Mesh.ArrayType.Custom2] = at;
        arrays[(int)Mesh.ArrayType.Custom3] = share;
        arrays[(int)Mesh.ArrayType.Index] = Turned(geometry.Index ?? Sequence(count));
        return arrays;
    }

    /// <summary>The triangles' corners, each triangle turned round: three.js's fronts as Godot's.</summary>
    private static int[] Turned(int[] index)
    {
        var corners = (int[])index.Clone();
        for (var corner = 0; corner + 2 < corners.Length; corner += 3)
        {
            (corners[corner + 1], corners[corner + 2]) = (corners[corner + 2], corners[corner + 1]);
        }
        return corners;
    }

    private static ArrayMesh Made(Godot.Collections.Array arrays, long formats)
    {
        var mesh = new ArrayMesh { CustomAabb = Reach };
        var format = formats
            | Format(Mesh.ArrayCustomFormat.Rgba8Unorm, Mesh.ArrayFormat.FormatCustom2Shift)
            | Format(Mesh.ArrayCustomFormat.RgbaFloat, Mesh.ArrayFormat.FormatCustom3Shift);
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, (Mesh.ArrayFormat)format);
        return mesh;
    }

    private static long Format(Mesh.ArrayCustomFormat format, Mesh.ArrayFormat shift) => (long)format << (int)shift;

    private static Vector3[] Vectors(Channel channel)
    {
        var vectors = new Vector3[channel.Count];
        for (var point = 0; point < vectors.Length; point++)
        {
            vectors[point] = new Vector3(channel[point, 0], channel[point, 1], channel[point, 2]);
        }
        return vectors;
    }

    private static Vector2[] Places(Geometry geometry)
    {
        var uv = geometry[Geometry.Uv];
        var places = new Vector2[uv.Count];
        for (var point = 0; point < places.Length; point++)
        {
            places[point] = new Vector2(uv[point, 0], uv[point, 1]);
        }
        return places;
    }

    private static int[] Sequence(int count)
    {
        var corners = new int[count];
        for (var corner = 0; corner < count; corner++)
        {
            corners[corner] = corner;
        }
        return corners;
    }

    /// <summary>A point's colour, kept in linear light, in sRGB: eight bits keep the darks so.</summary>
    private static (float R, float G, float B) Srgb(Channel colour, int point) =>
        (Encoded(colour[point, 0]), Encoded(colour[point, 1]), Encoded(colour[point, 2]));

    private static float Encoded(float linear)
    {
        var value = Math.Clamp(linear, 0f, 1f);
        return value <= 0.0031308f ? value * 12.92f : 1.055f * MathF.Pow(value, 1 / 2.4f) - 0.055f;
    }

    private static byte Byte(float share) => (byte)Math.Clamp((int)MathF.Round(share * 255), 0, 255);
}
