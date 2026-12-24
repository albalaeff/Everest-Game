using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>Lines of prayer flags in the wind, and tall flags on poles. String the lines, then call Tie once.</summary>
internal sealed class FlagLines(Kit kit, Node3D under)
{
    // Sky, air, fire, water and earth: always in this order.
    private static readonly Color[] Five = [new("2f5fb3"), new("efece2"), new("b9322c"), new("2f7d4b"), new("e3ae2c")];
    private const float Pitch = .42f, Wide = .36f, High = .44f;
    private readonly Mesh[] _cloth = [Cloth(kit, 4, 5), Cloth(kit, 1, 3), Cloth(kit, 1, 1)];
    private SurfaceTool? _ropes;

    /// <summary>A tall narrow flag down one side of a pole, from a place near its top. Colour is one of the five.</summary>
    internal void Mast(Vector3 top, int color, float phase)
    {
        var many = Sheet(_cloth[0], 7);
        for (int i = 0; i < 7; i++)
        {
            // Its own way down is out from the pole, downwind.
            var out_ = new Vector3(.908f, 0, .419f);
            var frame = new Basis(Vector3.Down * (1.02f / Wide), -out_ * (.62f / High), Vector3.Down.Cross(-out_).Normalized());
            many.SetInstanceTransform(i, new(frame, top + Vector3.Down * i * 1.02f + out_ * .05f));
            many.SetInstanceColor(i, Five[color] with { A = .5f });
            many.SetInstanceCustomData(i, new(phase, (i % 4 + .5f) / 4, 1, 0));
        }
        under.AddChild(new MultiMeshInstance3D { Name = "MastFlag" + under.GetChildCount(), Multimesh = many, VisibilityRangeEnd = 260, ExtraCullMargin = 1 });
    }

    private static MultiMesh Sheet(Mesh mesh, int count) => new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = count
    };

    /// <summary>A line from one point to another, hanging so far through in the middle. It is made in ten-metre lengths, so
    /// that each comes nearer by itself.</summary>
    internal void Line(Vector3 a, Vector3 b, float sag)
    {
        Vector3 On(float t) => a.Lerp(b, t) + Vector3.Down * sag * 4 * t * (1 - t);
        float length = a.DistanceTo(b), phase = kit.Roll(0, Tau), age = kit.Roll(.1f, .75f);
        int count = (int)(length / Pitch), first = kit.Roll(5), piece = 24;
        for (int from = 2; from < count - 1; from += piece)
        {
            int n = Math.Min(piece, count - 1 - from);
            var middle = On((from + n / 2f) / count);
            float[] reach = [26, 85, 420];
            for (int level = 0; level < 3; level++)
            {
                var many = Sheet(_cloth[level], n);
                for (int i = 0; i < n; i++)
                {
                    float t = (from + i + .5f) / count;
                    var along = (On(t + .5f / count) - On(t - .5f / count)).Normalized();
                    var side = along.Cross(Vector3.Up).Normalized();
                    int seed = from * 31 + i * 7 + first;
                    float size = .93f + .12f * Hash(seed), tear = Hash(seed + 5);
                    many.SetInstanceTransform(i, new(new Basis(along, side.Cross(along), side) * Basis.FromScale(new(1, size, 1)), On(t) - middle));
                    many.SetInstanceColor(i, Five[(first + from + i) % 5] with { A = Mathf.Clamp(age + (tear - .5f) * .25f, 0, 1) });
                    many.SetInstanceCustomData(i, new(phase, (seed % 4 + .5f) / 4, 0, t));
                }
                var node = Kit.Ranged(new MultiMeshInstance3D { Name = "Flags" + under.GetChildCount(), Multimesh = many, Position = middle, ExtraCullMargin = .8f, MaterialOverride = kit.Flag }, reach, level);
                if (level == 2) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                under.AddChild(node);
            }
        }
        if (_ropes == null) (_ropes = new()).Begin(Mesh.PrimitiveType.Triangles);
        const int parts = 48;
        for (int i = 0; i < parts; i++)
        {
            float t0 = (float)i / parts, t1 = (i + 1f) / parts;
            Vector3 p = On(t0), q = On(t1), side = (q - p).Cross(Vector3.Up).Normalized() * .007f, up = Vector3.Up * .007f;
            foreach (var (u, v) in new[] { (side + up, side - up), (side - up, -side), (-side, side + up) })
                foreach (var (at, t) in new[] { (p + u, t0), (p + v, t0), (q + v, t1), (p + u, t0), (q + v, t1), (q + u, t1) })
                {
                    _ropes.SetNormal((u + v).Normalized());
                    _ropes.SetUV2(new(phase + 100, t));
                    _ropes.SetUV(Vector2.Zero);
                    _ropes.SetColor(new("6b5f4c"));
                    _ropes.AddVertex(at);
                }
        }
    }

    /// <summary>Draws the ropes of all the lines strung so far.</summary>
    internal void Tie()
    {
        if (_ropes == null) return;
        under.AddChild(new MeshInstance3D
        {
            Name = "FlagRopes" + under.GetChildCount(), Mesh = _ropes.Commit(), MaterialOverride = kit.Flag, VisibilityRangeEnd = 160, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 1
        });
        _ropes = null;
    }

    private static float Hash(int n) => (uint)(n * 2654435761u ^ (uint)n * 40503u) % 1000 / 999f;

    // A flag hangs from its top edge: x runs along the line, y down.
    private static ArrayMesh Cloth(Kit kit, int across, int down)
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        void Corner(int i, int j)
        {
            tool.SetNormal(Vector3.Back);
            tool.SetUV(new((float)i / across, (float)j / down));
            tool.AddVertex(new(((float)i / across - .5f) * Wide, -(float)j / down * High, 0));
        }
        for (int j = 0; j < down; j++)
            for (int i = 0; i < across; i++)
            {
                Corner(i, j); Corner(i + 1, j); Corner(i + 1, j + 1);
                Corner(i, j); Corner(i + 1, j + 1); Corner(i, j + 1);
            }
        tool.Index();
        var mesh = tool.Commit();
        mesh.SurfaceSetMaterial(0, kit.Flag);
        return mesh;
    }
}
