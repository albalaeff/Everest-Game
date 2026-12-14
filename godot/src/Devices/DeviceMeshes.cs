using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Godot;

namespace Everest.Devices;

/// <summary>
/// The devices' meshes for the engine (#486), from the geometries the core makes of them: a solid's
/// points in their pieces' colours (COLOR, in sRGB: eight bits keep the darks so), and the glove
/// holding one, with a blend shape for its thumb on each cap it presses. Three.js turns a triangle's
/// front to the eye anticlockwise, Godot clockwise: each triangle is turned round.
/// </summary>
internal static class DeviceMeshes
{
    /// <summary>A solid in its pieces' colours.</summary>
    public static ArrayMesh Solid(Geometry geometry)
    {
        var colour = geometry["aColor"];
        var colours = new Color[geometry.Count];
        for (var point = 0; point < colours.Length; point++)
        {
            colours[point] = new Color(Encoded(colour[point, 0]), Encoded(colour[point, 1]), Encoded(colour[point, 2]));
        }
        var arrays = Arrays(geometry);
        arrays[(int)Mesh.ArrayType.Color] = colours;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>The glove with its thumb at rest, and a blend shape for each of
    /// <paramref name="pressing"/>, its thumb on that cap: the picture blends to one as the thumb
    /// goes there. Its texture's places for the glove's look.</summary>
    public static ArrayMesh Glove(Geometry rest, IReadOnlyList<Geometry> pressing)
    {
        var arrays = Arrays(rest);
        var uv = rest[Geometry.Uv];
        var places = new Vector2[uv.Count];
        for (var point = 0; point < places.Length; point++)
        {
            places[point] = new Vector2(uv[point, 0], uv[point, 1]);
        }
        arrays[(int)Mesh.ArrayType.TexUV] = places;
        var mesh = new ArrayMesh { BlendShapeMode = Mesh.BlendShapeMode.Normalized };
        var shapes = new Godot.Collections.Array<Godot.Collections.Array>();
        for (var shape = 0; shape < pressing.Count; shape++)
        {
            mesh.AddBlendShape($"thumb{shape}");
            var moved = new Godot.Collections.Array();
            moved.Resize((int)Mesh.ArrayType.Max);
            moved[(int)Mesh.ArrayType.Vertex] = Vectors(pressing[shape][Geometry.Position]);
            moved[(int)Mesh.ArrayType.Normal] = Vectors(pressing[shape][Geometry.Normal]);
            shapes.Add(moved);
        }
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, shapes);
        return mesh;
    }

    /// <summary>A place and turn of the core's as the engine's.</summary>
    public static Transform3D Placed(Affine frame) =>
        new(new Basis(Vector(frame.Ax), Vector(frame.Ay), Vector(frame.Az)), Vector(frame.Origin));

    public static Vector3 Vector(V3 v) => new((float)v.X, (float)v.Y, (float)v.Z);

    public static Quaternion Turn(Quat q) => new((float)q.X, (float)q.Y, (float)q.Z, (float)q.W);

    private static Godot.Collections.Array Arrays(Geometry geometry)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = Vectors(geometry[Geometry.Position]);
        arrays[(int)Mesh.ArrayType.Normal] = Vectors(geometry[Geometry.Normal]);
        arrays[(int)Mesh.ArrayType.Index] = Turned(geometry.Index ?? Sequence(geometry.Count));
        return arrays;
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
        for (var corner = 0; corner < count; corner++)
        {
            corners[corner] = corner;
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

    private static float Encoded(float linear)
    {
        var value = Math.Clamp(linear, 0f, 1f);
        return value <= 0.0031308f ? value * 12.92f : 1.055f * MathF.Pow(value, 1 / 2.4f) - 0.055f;
    }
}
