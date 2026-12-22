using System;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Combine the hard surfaces of each moving part. Coordinates use -Z for the nose.</summary>
internal sealed class Model
{
    private readonly SurfaceTool _tool = new();
    public Model() => _tool.Begin(Mesh.PrimitiveType.Triangles);

    private void Triangle(Vector3 a, Vector3 b, Vector3 c, Color col)
    {
        var normal = (c - a).Cross(b - a).Normalized();
        _tool.SetColor(col);
        _tool.SetNormal(normal);
        _tool.AddVertex(a);
        _tool.AddVertex(b);
        _tool.AddVertex(c);
    }

    private void Strip(Vector3[] from, Vector3[] to, Color col)
    {
        for (int i = 0; i < from.Length; i++)
        {
            int n = (i + 1) % from.Length;
            Triangle(from[i], from[n], to[i], col);
            Triangle(to[i], from[n], to[n], col);
        }
    }

    public void Loft(Color color, params (float Y, float Width, float Front, float Back)[] rows)
    {
        Vector3[]? last = null;
        foreach (var (y, w, f, b) in rows)
        {
            float x = w / 2, k = Math.Min(w * .078f, (b - f) * .18f);
            Vector3[] ring = [new(-x+k,y,f),new(x-k,y,f),new(x,y,f+k),new(x,y,b-k),
                new(x-k,y,b),new(-x+k,y,b),new(-x,y,b-k),new(-x,y,f+k)];
            if (last != null) Strip(last, ring, color);
            else for (int i = 2; i < ring.Length; i++) Triangle(ring[0], ring[i], ring[i - 1], color);
            last = ring;
        }
        if (last != null) for (int i = 2; i < last.Length; i++) Triangle(last[0], last[i - 1], last[i], color);
    }

    public void Box(float x, float y, float z, float w, float h, float d, Color c, float roll = 0, float pitch = 0)
    {
        var frame = Basis.FromEuler(new(pitch, 0, roll));
        Vector3 Point(float a, float b, float t) => new Vector3(x, y, z) + frame * new Vector3(w * a, h * b, d * t) * .5f;
        Vector3[] Ring(float b) => [Point(-1, b, -1), Point(1, b, -1), Point(1, b, 1), Point(-1, b, 1)];
        var bottom = Ring(-1); var top = Ring(1);
        Strip(bottom, top, c);
        Triangle(top[0], top[1], top[2], c); Triangle(top[0], top[2], top[3], c);
        Triangle(bottom[0], bottom[2], bottom[1], c); Triangle(bottom[0], bottom[3], bottom[2], c);
    }

    public ArrayMesh Done(float sheen = .61f)
    {
        _tool.SetMaterial(new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Roughness = sheen
        });
        return _tool.Commit();
    }

    public static MeshInstance3D Part(Node3D root, Mesh mesh, Vector3 p)
    {
        var node = new MeshInstance3D { Position = p, Mesh = mesh, Layers = 1u | ApronReflection.Vehicle };
        root.AddChild(node);
        return node;
    }
}
