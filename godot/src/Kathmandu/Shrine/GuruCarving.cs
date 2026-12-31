using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;
using static Everest.Kathmandu.Shrine.GuruJoinery;

namespace Everest.Kathmandu.Shrine;

// Sweep the small raised details as a continuous surface with shared normals.
// Static batches keep the painted curls and chased bronze out of the draw list
// once the individual details are too small to read.
internal sealed class GuruCarving
{
    private readonly List<Vector3> _positions = [], _normals = [];
    private readonly List<int> _indices = [];
    private readonly List<Color> _paint = [];

    private void Vertex(Vector3 point, Vector3 normal, Color tint)
    {
        _positions.Add(point);
        _normals.Add(normal);
        _paint.Add(tint);
    }

    private void Patch(int a, int b, int c, int d)
    {
        _indices.Add(a); _indices.Add(c); _indices.Add(b);
        _indices.Add(a); _indices.Add(d); _indices.Add(c);
    }

    internal void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string tint)
    {
        int i = _positions.Count;
        var n = (b - a).Cross(d - a).Normalized();
        var colour = new Color(tint);
        Vertex(a, n, colour); Vertex(b, n, colour); Vertex(c, n, colour); Vertex(d, n, colour);
        Patch(i, i + 1, i + 2, i + 3);
    }

    // A strip cut out between two contours. The front looks out along local +Z.
    internal void Board(Func<float, Vector3> top, Func<float, Vector3> bottom, float thickness, int count, string colour)
    {
        var back = Vector3.Forward * thickness;
        var a = bottom(0);
        var b = top(0);
        Face(a + back, a, b, b + back, colour);
        for (int i = 1; i <= count; i++)
        {
            float u = (float)i / count;
            var c = top(u);
            var d = bottom(u);
            Face(a, d, c, b, colour);
            Face(d + back, a + back, b + back, c + back, colour);
            Face(d, a, a + back, d + back, colour);
            Face(b, c, c + back, b + back, colour);
            (a, b) = (d, c);
        }
        Face(b + back, b, a, a + back, colour);
    }

    // Leaf stems, beads, lips and embossed scrolls. Paths lie in the front
    // plane. Fade both ends into the carved surface rather than leaving open cuts.
    internal void Stroke(Func<float, Vector3> curve, float radius, string colour, int count = 12, bool tapered = true)
    {
        const int sides = 8;
        var tint = new Color(colour);
        for (int i = 0; i <= count; i++)
        {
            float u = (float)i / count;
            var axis = (curve(Min(1, u + .001f)) - curve(Max(0, u - .001f))).Normalized();
            var up = Vector3.Back.Cross(axis).Normalized();
            var outwards = axis.Cross(up);
            float r = radius * (tapered ? .08f + .92f * Sin(PI * u) : 1);
            var centre = curve(u);
            int start = _positions.Count;
            for (int j = 0; j < sides; j++)
            {
                float angle = Tau * j / sides;
                var n = Cos(angle) * up + Sin(angle) * outwards;
                Vertex(centre + n * r, n, tint);
                if (i == 0) continue;
                int a = start + j, b = start + (j + 1) % sides;
                Patch(a - sides, b - sides, b, a);
            }
        }
    }

    // A section from the top down the outside and back up the inner wall.
    // Paired radii in the profile preserve the crisp breaks at the bell lip.
    internal void Spin(Vector3 centre, ReadOnlySpan<Vector2> profile, string colour, int facets)
    {
        var tint = new Color(colour);
        for (int i = 0; i < profile.Length; i++)
        {
            var delta = (profile[Min(i + 1, profile.Length - 1)] - profile[Max(i - 1, 0)]).Normalized();
            var p = profile[i];
            int start = _positions.Count;
            for (int j = 0; j < facets; j++)
            {
                float t = Tau * j / facets;
                var dir = new Vector3(Cos(t), 0, Sin(t));
                var n = dir * -delta.Y + Vector3.Up * delta.X;
                Vertex(centre + p.X * dir + p.Y * Vector3.Up, n, tint);
                if (i == 0) continue;
                int a = start + j, b = start + (j + 1) % facets;
                Patch(a - facets, b - facets, b, a);
            }
        }
    }

    private ArrayMesh MeshData()
    {
        using var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = _positions.ToArray();
        data[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        data[(int)Mesh.ArrayType.Color] = _paint.ToArray();
        data[(int)Mesh.ArrayType.Index] = _indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
        return mesh;
    }

    internal void Mount(Node3D room, string name, GuruJoinery kit, Finish finish, float range)
    {
        if (_indices.Count == 0) return;
        room.AddChild(new MeshInstance3D
        {
            Name = name, Mesh = MeshData(), MaterialOverride = kit.Surface(finish),
            VisibilityRangeEnd = range, VisibilityRangeEndMargin = 1
        });
    }

    // Three bands connect the flat face of a moulding to its next face.
    // The tiny bevel picks up a narrow highlight even on a painted edge.
    internal static ArrayMesh Moulding()
    {
        const float flat = .467f;
        var part = new GuruCarving();
        foreach (var n in new[] { Vector3.Up, Vector3.Down, Vector3.Left, Vector3.Right, Vector3.Back, Vector3.Forward })
        {
            var a = n.Cross(n.Y == 0 ? Vector3.Up : Vector3.Right);
            var b = n.Cross(a);
            for (int edge = 0; edge < 4; edge++)
            {
                Vector3 Point(float x, float y) => a * x + b * y + n * .5f;
                if (edge == 0)
                    part.Face(Point(-flat, -flat), Point(flat, -flat), Point(flat, flat), Point(-flat, flat), "ffffff");
                int k = part._positions.Count;
                foreach (float side in new[] { -1f, 1f })
                {
                    var corner = (n + a + b * side) * flat;
                    part.Vertex(corner + n * (.5f - flat), n, Colors.White);
                    part.Vertex(corner + (n + a + b * side) * ((.5f - flat) * .71f), (n + a + b * side).Normalized(), Colors.White);
                }
                part.Patch(k, k + 1, k + 3, k + 2);
                (a, b) = (b, -a);
            }
        }
        return part.MeshData();
    }
}
