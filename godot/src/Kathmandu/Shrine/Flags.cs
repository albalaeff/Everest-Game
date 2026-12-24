using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>Lines of prayer flags from under the parasol to the corners of the terraces and the wall.</summary>
internal sealed partial class Precinct
{
    private readonly ShaderMaterial _flag = Finish("boudha_flag");
    // Sky, air, fire, water and earth: always in this order.
    private static readonly Color[] Five = [new("2f5fb3"), new("efece2"), new("b9322c"), new("2f7d4b"), new("e3ae2c")];
    private const float Pitch = .42f, Wide = .36f, High = .44f;

    private void Flags()
    {
        Mesh[] cloth = [Cloth(4, 5), Cloth(1, 3), Cloth(1, 1)];
        var ropes = new SurfaceTool();
        ropes.Begin(Mesh.PrimitiveType.Triangles);
        for (int q = 0; q < 4; q++)
        {
            float mid = Tau / 8 + q * Tau / 4;
            var ends = new List<Vector3>();
            foreach (float off in new[] { -1.5f, -.5f, .5f, 1.5f })
                ends.Add(Way(mid + off * Tau / BoudhaPlan.Sides) * 47.84f + Vector3.Up * 2.95f);
            var turn = new Basis(Vector3.Up, q * Tau / 4);
            float terrace = BoudhaPlan.Plinths[0].Top;
            ends.Add(turn * new Vector3(17.4f, terrace + 2.9f, 37.2f));
            ends.Add(turn * new Vector3(37.2f, terrace + 2.9f, 17.4f));
            ends.Add(turn * new Vector3(30.2f, terrace + 8.6f, 30.2f));
            for (int i = 0; i < ends.Count; i++)
            {
                float lean = (i - 3) * .07f;
                Line(cloth, ropes, Way(mid + lean) * 1.98f + Vector3.Up * (32.18f - .03f * i), ends[i], i == 6 ? 1.6f : Roll(2.1f, 3.1f));
            }
        }
        _root.AddChild(new MeshInstance3D
        {
            Name = "FlagRopes", Mesh = ropes.Commit(), MaterialOverride = _flag, VisibilityRangeEnd = 160, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 1
        });
        // The tall flags on the terrace's four poles: one long strip each, tied down the pole.
        for (int q = 0; q < 4; q++)
        {
            var pole = new Basis(Vector3.Up, q * Tau / 4) * new Vector3(30.2f, BoudhaPlan.Plinths[0].Top, 30.2f);
            var many = Sheet(cloth[0], 7);
            for (int i = 0; i < 7; i++)
            {
                // Its own way down is out from the pole, downwind.
                var out_ = new Vector3(.908f, 0, .419f);
                var frame = new Basis(Vector3.Down * (1.02f / Wide), -out_ * (.62f / High), Vector3.Down.Cross(-out_).Normalized());
                many.SetInstanceTransform(i, new(frame, pole + Vector3.Up * (8.3f - i * 1.02f) + out_ * .05f));
                many.SetInstanceColor(i, Five[q == 1 ? 1 : q] with { A = .5f });
                many.SetInstanceCustomData(i, new(q * .7f, (i % 4 + .5f) / 4, 1, 0));
            }
            _root.AddChild(new MultiMeshInstance3D { Name = "MastFlag" + q, Multimesh = many, VisibilityRangeEnd = 260, ExtraCullMargin = 1 });
        }
    }

    private static MultiMesh Sheet(Mesh mesh, int count) => new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = count
    };

    // In ten-metre lengths, so each comes nearer by itself.
    private void Line(Mesh[] cloth, SurfaceTool ropes, Vector3 a, Vector3 b, float sag)
    {
        Vector3 On(float t) => a.Lerp(b, t) + Vector3.Down * sag * 4 * t * (1 - t);
        float length = a.DistanceTo(b), phase = Roll(0, Tau), age = Roll(.1f, .75f);
        int count = (int)(length / Pitch), first = _dice.Next(5), piece = 24;
        for (int from = 2; from < count - 1; from += piece)
        {
            int n = Math.Min(piece, count - 1 - from);
            var middle = On((from + n / 2f) / count);
            float[] reach = [26, 85, 420];
            for (int level = 0; level < 3; level++)
            {
                var many = Sheet(cloth[level], n);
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
                var node = Ranged(new MultiMeshInstance3D { Name = "Flags" + _root.GetChildCount(), Multimesh = many, Position = middle, ExtraCullMargin = .8f, MaterialOverride = _flag }, reach, level);
                if (level == 2) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                _root.AddChild(node);
            }
        }
        const int parts = 48;
        for (int i = 0; i < parts; i++)
        {
            float t0 = (float)i / parts, t1 = (i + 1f) / parts;
            Vector3 p = On(t0), q = On(t1), side = (q - p).Cross(Vector3.Up).Normalized() * .007f, up = Vector3.Up * .007f;
            foreach (var (u, v) in new[] { (side + up, side - up), (side - up, -side), (-side, side + up) })
                foreach (var (at, t) in new[] { (p + u, t0), (p + v, t0), (q + v, t1), (p + u, t0), (q + v, t1), (q + u, t1) })
                {
                    ropes.SetNormal((u + v).Normalized());
                    ropes.SetUV2(new(phase + 100, t));
                    ropes.SetUV(Vector2.Zero);
                    ropes.SetColor(new("6b5f4c"));
                    ropes.AddVertex(at);
                }
        }
    }

    private static float Hash(int n) => (uint)(n * 2654435761u ^ (uint)n * 40503u) % 1000 / 999f;

    // A flag hangs from its top edge: x runs along the line, y down.
    private ArrayMesh Cloth(int across, int down)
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
        mesh.SurfaceSetMaterial(0, _flag);
        return mesh;
    }
}
