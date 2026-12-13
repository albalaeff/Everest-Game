using System;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Godot;

namespace Everest.Kit;

/// <summary>
/// The route's still kit as Godot draws it (<c>kit.gdshader</c>, #453): a ladder or a stretch's
/// anchors, made by the core (<see cref="RouteKit"/>, <see cref="RopeAnchors"/>) as one geometry,
/// each point with its colour; metal shining (UV2's first number one) and the slings and the
/// lashings' cord dull (nought).
/// </summary>
public static class KitMesh
{
    private static readonly (float R, float G, float B)[] Dull = [Linear(KitColours.AnchorSling), Linear(KitColours.Lashing)];

    public static ArrayMesh Of(Geometry geometry)
    {
        var count = geometry.Count;
        var position = geometry[Geometry.Position];
        var normal = geometry[Geometry.Normal];
        var colour = geometry["aColor"];
        var vertices = new Vector3[count];
        var normals = new Vector3[count];
        var colours = new Color[count];
        var shine = new Vector2[count];
        for (var point = 0; point < count; point++)
        {
            vertices[point] = new Vector3(position[point, 0], position[point, 1], position[point, 2]);
            normals[point] = new Vector3(normal[point, 0], normal[point, 1], normal[point, 2]);
            var (r, g, b) = (colour[point, 0], colour[point, 1], colour[point, 2]);
            colours[point] = new Color(r, g, b);
            shine[point] = new Vector2(Array.Exists(Dull, dull => Near(dull, r, g, b)) ? 0 : 1, 0);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colours;
        arrays[(int)Mesh.ArrayType.TexUV2] = shine;
        arrays[(int)Mesh.ArrayType.Index] = StrandMesh.Turned(geometry.Index ?? Sequence(count));
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>The core's affine as Godot's transform: the same columns and place.</summary>
    public static Transform3D Transform(Affine affine) => new(
        new Basis(Vector(affine.Ax), Vector(affine.Ay), Vector(affine.Az)),
        Vector(affine.Origin));

    public static Vector3 Vector(V3 v) => new((float)v.X, (float)v.Y, (float)v.Z);

    public static V3 Point(Vector3 v) => new(v.X, v.Y, v.Z);

    private static (float R, float G, float B) Linear(int hex)
    {
        var linear = Colours.Linear(hex);
        return ((float)linear.X, (float)linear.Y, (float)linear.Z);
    }

    private static bool Near((float R, float G, float B) colour, float r, float g, float b) =>
        Math.Abs(colour.R - r) + Math.Abs(colour.G - g) + Math.Abs(colour.B - b) < 0.01f;

    private static int[] Sequence(int count)
    {
        var corners = new int[count];
        for (var corner = 0; corner < count; corner++)
        {
            corners[corner] = corner;
        }
        return corners;
    }
}
