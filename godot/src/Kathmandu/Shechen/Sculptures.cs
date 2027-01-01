using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

/// <summary>Three seated images inside the main shrine. See docs/shechen-sculpture.md
/// for the sight lines, evidence and parts hidden by offerings and glass.</summary>
internal sealed partial class Sculptures
{
    private enum Seat { LotusHat, Centre, Right }
    private Seat _seat;
    private bool _fine;
    private readonly Carving _metal = new(.58f, .32f), _paint = new(.09f, .59f);
    private static readonly Color Gold = new("fac55f"), Leaf = new("ffdf86"), Ochre = new("da8d31"),
        Copper = new("a34e21"), Red = new("922f24"), Hair = new("152246"), Jade = new("23958b"),
        Ink = new("25181d"), Ivory = new("fff4cf"), Coral = new("df4831");

    internal Sculptures(Node3D root)
    {
        foreach (var seat in new[] { Seat.Centre, Seat.LotusHat, Seat.Right })
        {
            _seat = seat;
            float size = seat == Seat.Centre ? 1.045f : .91f;
            float x = seat switch { Seat.LotusHat => -4.6f, Seat.Right => 4.6f, _ => 0 };
            foreach (bool near in new[] { true, false })
            {
                _fine = near;
                Lotus();
                Aureole();
                Robes();
                Hands();
                Head();
                // Both distance tests need the same centre, including when
                // the tiny silhouette beads and individual curls disappear.
                var mesh = new ArrayMesh { CustomAabb = new(new(-2.35f, -.05f, -1.5f), new(4.7f, 5.9f, 3.1f)) };
                _metal.Bake(mesh);
                _paint.Bake(mesh);
                root.AddChild(new MeshInstance3D
                {
                    Name = $"{seat}Carving{(near ? "Close" : "AcrossHall")}", Mesh = mesh,
                    Position = new(x, 1.5f, -19.5f), Scale = Vector3.One * size,
                    VisibilityRangeBegin = near ? 0 : 12, VisibilityRangeEnd = near ? 12 : 85
                });
            }
        }
    }

    /// <summary>One indexed surface per finish. Grid seams share normals even
    /// where an inlay or a different finish needs a second row of vertices.</summary>
    private sealed class Carving(float metal, float rough)
    {
        private readonly List<Vector3> _points = [], _normals = [];
        private readonly List<Color> _colors = [];
        private readonly List<int> _indices = [];
        private readonly StandardMaterial3D _material = new()
        {
            VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
            Metallic = metal, Roughness = rough
        };

        internal void Grid(Color tint, int around, int along, Func<float, float, Vector3> at, bool wrap)
        {
            int first = _points.Count, cols = wrap ? around : around + 1;
            for (int j = 0; j <= along; j++)
                for (int i = 0; i < cols; i++)
                    _points.Add(at((float)i / around, (float)j / along));
            for (int j = 0; j <= along; j++)
                for (int i = 0; i < cols; i++)
                {
                    int a = first + j * cols + i;
                    int b = i + 1 < cols ? a + 1 : wrap ? a + 1 - cols : a;
                    int before = i > 0 ? a - 1 : wrap ? a + cols - 1 : a;
                    var du = _points[b] - _points[before];
                    var dv = _points[j == along ? a : a + cols] - _points[j == 0 ? a : a - cols];
                    var n = du.Cross(dv).Normalized();
                    _normals.Add(n == Vector3.Zero ? Vector3.Up : n);
                    _colors.Add(tint);
                    if (j == along || i == around) continue;
                    _indices.Add(a); _indices.Add(a + cols); _indices.Add(b);
                    _indices.Add(b); _indices.Add(a + cols); _indices.Add(b + cols);
                }
        }

        internal void Bake(ArrayMesh mesh)
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, _material);
            _points.Clear();
            _normals.Clear();
            _indices.Clear();
            _colors.Clear();
        }
    }

    private int Count(int n) => _fine ? n : Math.Max(3, (n + 1) / 2);
    private Carving Medium(Color c) => c == Gold || c == Leaf || c == Ochre || c == Copper ? _metal : _paint;
    private static Vector3 Circle(float t) => new(Sin(Tau * t), 0, Cos(Tau * t));
    private static float Bell(float x) => Exp(-x * x);
    private static float Mix(float a, float b, float t) => a + (b - a) * t;

    private void Oval(Color c, Vector3 at, Vector3 extent, int n = 14)
    {
        Medium(c).Grid(c, Count(n), Count(n / 2), (u, v) =>
        {
            float a = (v - .5f) * (PI - .0002f);
            return at + extent * (Circle(u) * Cos(a) + Vector3.Up * Sin(a));
        }, true);
    }

    // Choose an axis transverse to the whole path. A horizontal band uses Up
    // so that its section cannot collapse at either side on the return.
    private void Sweep(Color c, Func<float, Vector3> path, Vector3 axis,
        Func<float, Vector2> width, int links, int sides)
    {
        Vector3 centre = default, x = default, z = default;
        Medium(c).Grid(c, Count(sides), Count(links), (u, v) =>
        {
            if (u == 0)
            {
                centre = path(v);
                var t = (path(Min(1, v + .001f)) - path(Max(0, v - .001f))).Normalized();
                z = axis.Cross(t).Normalized();
                x = t.Cross(z);
            }
            var w = width(v);
            return centre + x * (w.X * Sin(Tau * u)) + z * (w.Y * Cos(Tau * u));
        }, true);
    }

    private void Line(Color c, float r, Func<float, Vector3> path, int links = 16, int sides = 8) =>
        Sweep(c, path, Vector3.Back, _ => new(r, r), links, sides);

    private void Band(Color c, float r, Func<float, Vector3> path, int links) =>
        Sweep(c, path, Vector3.Up, _ => new(r, r), links, 8);

    private static Vector3 Arc(Vector3 a, Vector3 b, Vector3 c, float t) =>
        a.Lerp(b, t).Lerp(b.Lerp(c, t), t);
}
