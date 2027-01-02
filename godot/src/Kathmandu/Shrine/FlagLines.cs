using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>Lines of prayer flags in the wind, and tall flags on poles. String the lines, then call Tie once.</summary>
internal sealed class FlagLines(Kit kit, Node3D under)
{
    // Sky, air, fire, water and earth: always in this order.
    private static readonly Color[] Five = [new("2f5fb3"), new("efece2"), new("b9322c"), new("2f7d4b"), new("e3ae2c")];
    private const float Pitch = .42f, Wide = .36f, High = .44f;
    // What a flag's own number, nought to one, is multiplied by: a half and more means a flag on a pole.
    private const float Own = .45f;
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

    /// <summary>One string of flags: where its ends are tied, how far it hangs through, and what sets it apart from the next.</summary>
    internal readonly record struct String(Vector3 A, Vector3 B, float Sag, float Phase, float Age, int First)
    {
        /// <summary>Where it hangs, from nought at its one end to one at the other.</summary>
        internal Vector3 On(float t) => A.Lerp(B, t) + Vector3.Down * Sag * 4 * t * (1 - t);
    }

    /// <summary>The first string of every line.</summary>
    internal List<String> Lines { get; } = [];

    /// <summary>A line from one point to another, hanging so far through in the middle. Several strings may be tied together
    /// at its ends, none as long as the next. It is made in ten-metre lengths, so that each comes nearer by itself. Up where a
    /// line passes the tower only its first string casts a shade: the eyes stay as clear as under a single one.</summary>
    internal void Line(Vector3 a, Vector3 b, float sag, int strings = 1)
    {
        var aside = (b - a).Cross(Vector3.Up).Normalized();
        var dice = new Random((int)(b.X * 40) * 131 + (int)(b.Z * 40));
        float Roll(float from, float to) => from + (to - from) * dice.NextSingle();
        Span<String> hung = stackalloc String[strings];
        for (int s = 0; s < strings; s++)
            hung[s] = s == 0 ? new(a, b, sag, kit.Roll(0, Tau), kit.Roll(.1f, .75f), kit.Roll(5))
                : new(a + Vector3.Down * .05f * s, b + aside * Roll(-.34f, .34f) + Vector3.Down * Roll(0, .24f), sag + Roll(-.45f, .75f), Roll(0, Tau), Roll(.1f, .75f), dice.Next(5));
        Lines.Add(hung[0]);
        int count = (int)(a.DistanceTo(b) / Pitch), piece = 24;
        for (int from = 2; from < count - 1; from += piece)
        {
            int n = Math.Min(piece, count - 1 - from);
            var middle = hung[0].On((from + n / 2f) / count);
            bool high = strings > 1 && from + n / 2 < count / 2;
            float[] reach = [26, 85, 420];
            for (int level = 0; level < 3; level++)
            {
                var many = Sheet(_cloth[level], n * strings);
                for (int s = 0; s < strings; s++)
                    for (int i = 0; i < n; i++)
                    {
                        ref readonly var string_ = ref hung[s];
                        float t = (from + i + .5f) / count;
                        var along = (string_.On(t + .5f / count) - string_.On(t - .5f / count)).Normalized();
                        var side = along.Cross(Vector3.Up).Normalized();
                        int seed = from * 31 + i * 7 + string_.First + s * 977, at = s * n + i;
                        float size = .93f + .12f * Hash(seed), tear = Hash(seed + 5);
                        many.SetInstanceTransform(at, new(new Basis(along, side.Cross(along), side) * Basis.FromScale(new(1, size, 1)), string_.On(t) - middle));
                        many.SetInstanceColor(at, Five[(string_.First + from + i) % 5] with { A = Mathf.Clamp(string_.Age + (tear - .5f) * .25f, 0, 1) });
                        many.SetInstanceCustomData(at, new(string_.Phase, (seed % 4 + .5f) / 4, Own * Hash(seed + 11), t));
                    }
                var node = Kit.Ranged(new MultiMeshInstance3D { Name = "Flags" + under.GetChildCount(), Multimesh = many, Position = middle, ExtraCullMargin = .8f, MaterialOverride = kit.Flag }, reach, level);
                if (level > 0 || high) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                under.AddChild(node);
            }
            Kit.Align(under, reach.Length);
            under.AddChild(Shade(high ? hung[..1] : hung, (float)from / count, (float)(from + n) / count, middle, high ? 0 : reach[0]));
        }
        if (_ropes == null) (_ropes = new()).Begin(Mesh.PrimitiveType.Triangles);
        const int parts = 48;
        foreach (ref readonly var one in hung)
            for (int i = 0; i < parts; i++)
            {
                float t0 = (float)i / parts, t1 = (i + 1f) / parts;
                Vector3 p = one.On(t0), q = one.On(t1), side = (q - p).Cross(Vector3.Up).Normalized() * .007f, up = Vector3.Up * .007f;
                foreach (var (u, v) in new[] { (side + up, side - up), (side - up, -side), (-side, side + up) })
                    foreach (var (at, t) in new[] { (p + u, t0), (p + v, t0), (q + v, t1), (p + u, t0), (q + v, t1), (q + u, t1) })
                        Rope(_ropes, at, (u + v).Normalized(), one.Phase, t);
            }
    }

    private static void Rope(SurfaceTool to, Vector3 at, Vector3 normal, float phase, float t)
    {
        to.SetNormal(normal);
        to.SetUV2(new(phase + 100, t));
        to.SetUV(Vector2.Zero);
        to.SetColor(new("6b5f4c"));
        to.AddVertex(at);
    }

    // The sun is wider than a flag looks from the dome: from further off a string's shade is one thin soft line, not a row of
    // squares. Two narrow bands cast it.
    private MeshInstance3D Shade(ReadOnlySpan<String> hung, float from, float to, Vector3 middle, float begin)
    {
        const int parts = 8;
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        foreach (ref readonly var one in hung)
            for (int i = 0; i < parts; i++)
            {
                float t0 = Mathf.Lerp(from, to, (float)i / parts), t1 = Mathf.Lerp(from, to, (i + 1f) / parts);
                Vector3 p = one.On(t0) - middle, q = one.On(t1) - middle;
                foreach (float down in new[] { .03f, .19f })
                {
                    Vector3 top = Vector3.Down * down, foot = Vector3.Down * (down + .075f);
                    foreach (var (at, t) in new[] { (p + top, t0), (p + foot, t0), (q + foot, t1), (p + top, t0), (q + foot, t1), (q + top, t1) }) Rope(tool, at, Vector3.Back, one.Phase, t);
                }
            }
        tool.Index();
        return new()
        {
            Name = "FlagShade" + under.GetChildCount(), Mesh = tool.Commit(), Position = middle, MaterialOverride = kit.Flag, VisibilityRangeBegin = begin, VisibilityRangeEnd = 160,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, ExtraCullMargin = .8f
        };
    }

    /// <summary>Draws the ropes of all the lines strung so far.</summary>
    internal void Tie()
    {
        if (_ropes == null) return;
        // Adjacent faces with different normals or wind phases keep separate vertices.
        _ropes.Index();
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
