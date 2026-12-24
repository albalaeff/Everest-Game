using System;
using System.Collections.Generic;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Kathmandu.Pigeons;

/// <summary>What a piece of the bird is, as pigeon.gdshader reads it from UV2.x.</summary>
public enum Tract
{
    Contour, Shield, FoldedFlight, FoldedInner, FoldedCovert, Scapular, Skin, Primary, Secondary, Tail, TailCovert, Scale, Horn, Cere, Eye, Lid, WingCovert
}

/// <summary>A pigeon's mesh, built once a level of detail: a skinned trunk, a shield of single feathers
/// for the shut wing, and another wing of coverts and flight feathers for the open one.</summary>
public sealed class PigeonMesh
{
    /// <summary>Level 0 at arm's length, 1 across the square, 2 beyond.</summary>
    public PigeonMesh(int level)
    {
        _level = level;
        Trunk();
        Face();
        Rump();
        for (int side = 0; side < 2; side++)
        {
            _mirror = side == 1;
            _near = Bone.Near + side * Bone.Side;
            Shield();
            OpenWing();
            Leg();
        }
    }

    private readonly int _level;
    private bool _mirror;
    private int _near;
    private readonly Random _random = new(5);

    public List<Vector3> Points { get; } = [];
    public List<Vector3> Normals { get; } = [];
    /// <summary>Where on its feather, or on the pattern of small ones, a point is.</summary>
    public List<Vector2> Pattern { get; } = [];
    /// <summary>The <see cref="Tract"/>, and a number that tells its feathers apart.</summary>
    public List<Vector2> Kind { get; } = [];
    /// <summary>Along the bird, up from its belly, across a tract, and how open to the light.</summary>
    public List<Vector4> Zone { get; } = [];
    public List<(byte A, byte B)> Bones { get; } = [];
    public List<float> Share { get; } = [];
    public List<int> Index { get; } = [];
    public int Triangles => Index.Count / 3;

    private int Pick(int near, int middle, int far) => _level == 0 ? near : _level == 1 ? middle : far;

    private int Vertex(Vector3 at, Vector3 normal, Vector2 pattern, Tract tract, float number, Vector4 zone, int a, int b = 0, float share = 0)
    {
        if (_mirror) (at.X, normal.X) = (-at.X, -normal.X);
        Points.Add(at);
        Normals.Add(normal.LengthSquared() > 1e-14f ? Vector3.Normalize(normal) : Vector3.UnitY);
        Pattern.Add(pattern);
        Kind.Add(new((float)tract, number));
        Zone.Add(Vector4.Clamp(zone, Vector4.Zero, Vector4.One));
        Bones.Add(((byte)a, (byte)b));
        Share.Add(share);
        return Points.Count - 1;
    }

    // Anticlockwise seen from outside; Godot's front faces are clockwise.
    private void Face(int a, int b, int c)
    {
        Index.Add(a);
        Index.Add(_mirror ? b : c);
        Index.Add(_mirror ? c : b);
    }

    /// <summary>A grid of points as a sheet, lit on the side of u × v.</summary>
    private void Sheet(int nu, int nv, Func<float, float, Vector3> at, Func<float, float, Vector3, Vector3, int> add)
    {
        const float e = .002f;
        for (int j = 0; j <= nv; j++)
            for (int i = 0; i <= nu; i++)
            {
                float u = (float)i / nu, v = (float)j / nv;
                float u0 = Max(0, u - e), u1 = Min(1, u + e), v0 = Max(0, v - e), v1 = Min(1, v + e);
                var n = Vector3.Cross(at(u1, v) - at(u0, v), at(u, v1) - at(u, v0));
                if (n.LengthSquared() < 1e-18f)
                {
                    float w = v < .5f ? v + .02f : v - .02f;
                    n = Vector3.Cross(at(u1, w) - at(u0, w), at(u, Min(1, w + e)) - at(u, w - e));
                }
                int k = add(u, v, at(u, v), n);
                if (i == 0 || j == 0) continue;
                Face(k - nu - 2, k - nu - 1, k);
                Face(k - nu - 2, k, k - 1);
            }
    }

    // Rump, breast, neck and head in one skin. The neck's rings hang between two of its bones.
    private void Trunk()
    {
        _mirror = false;
        int around = Pick(36, 18, 10), along = Pick(76, 32, 15);
        float run = 0;
        var last = Anatomy.Ring(0);
        Span<float> length = stackalloc float[along + 1];
        for (int j = 1; j <= along; j++)
        {
            var ring = Anatomy.Ring(Row(j));
            // Feathers are as long as they are wide, so the pattern runs slower on the stout parts.
            run += Vector3.Distance(ring.At, last.At) / (Tau * .5f * (ring.Wide + .5f * (ring.Back + ring.Front)));
            length[j] = run;
            last = ring;
        }
        for (int j = 0; j <= along; j++)
        {
            float row = Row(j);
            var ring = Anatomy.Ring(row);
            var frame = Anatomy.RingFrame(row);
            float bend = (row - Anatomy.NeckFrom) / (Anatomy.NeckTo - Anatomy.NeckFrom) * (Bone.Necks - 1);
            int a = Bone.Body, b = 0;
            float share = 0;
            if (bend >= Bone.Necks - 1) a = Bone.Head;
            else if (bend > 0) (a, b, share) = (Bone.Neck + (int)bend, Bone.Neck + (int)bend + 1, bend - (int)bend);
            for (int i = 0; i <= around; i++)
            {
                var at = Skin(row, i / (float)around);
                const float e = .02f;
                var n = Vector3.Cross(Skin(row, i / (float)around + e) - Skin(row, i / (float)around - e), Skin(row + .06f, i / (float)around) - Skin(row - .06f, i / (float)around));
                if (j == 0) n = -Vector3.UnitZ;
                float up = .5f + .5f * Cos(Tau * i / around);
                float shade = Ease.Lerp(.62f, 1, Ease.Step(-.7f, .5f, n.Y / Max(1e-12f, n.Length())));
                int k = Vertex(at, n, new(i / (float)around, length[j]), Tract.Contour, .5f, new(row / (Anatomy.Rows - 1), up, 0, shade), a, b, share);
                if (i == 0 || j == 0) continue;
                Face(k - around - 2, k - around - 1, k);
                Face(k - around - 2, k, k - 1);
            }
        }

        // The rows are closer together on the head than on the body.
        float Row(int j) => j / (float)along * (Anatomy.Rows - 1);

        Vector3 Skin(float row, float turn)
        {
            row = Math.Clamp(row, 0, Anatomy.Rows - 1);
            var ring = Anatomy.Ring(row);
            var frame = Anatomy.RingFrame(row);
            float s = Sin(Tau * turn), c = Cos(Tau * turn);
            // The eye sits in a shallow hollow under the brow, and the cheek is full below it.
            float head = Ease.Step(13.5f, 15, row) * (1 - Ease.Step(19.5f, 21, row));
            float side = Abs(s), square = 1 + .035f * head * Sin(4 * Abs(Atan2(s, c)));
            return frame.Point(new(s * ring.Wide * square * (1 - .03f * head * side), c * (c > 0 ? ring.Back : ring.Front) * square, 0));
        }
    }

    private void Face()
    {
        const int head = Bone.Head;
        foreach (int s in new[] { 1, -1 })
        {
            _mirror = s < 0;
            // The eyeball bulges out of a ring of bare skin.
            var way = Vector3.Normalize(new Vector3(1, .06f, .2f));
            var look = Frame.Along(Anatomy.Eye - way * .0021f, way, Vector3.UnitY);
            int sides = Pick(18, 8, 6);
            Sheet(sides, Pick(7, 3, 2), (u, v) =>
            {
                float a = Tau * u, b = v * 1.25f;
                return look.Point(new Vector3(Cos(a) * Sin(b), Sin(a) * Sin(b), Cos(b)) * .0043f);
            }, (u, v, p, _) => Vertex(p, p - look.At, new(.5f + .5f * v * Cos(Tau * u), .5f + .5f * v * Sin(Tau * u)), Tract.Eye, v, new(0, 0, 0, 1), head));
            Flip(sides, Pick(7, 3, 2));
            if (_level == 0)
            {
                Sheet(18, 5, (u, v) =>
                {
                    float a = Tau * u, b = PI * v;
                    float r = .00405f + .00075f * Cos(b);
                    return look.Point(new(Cos(a) * r * 1.06f, Sin(a) * r, .0021f + .00062f * Sin(b)));
                }, (u, v, p, n) => Vertex(p, -n, new(u, v), Tract.Lid, 0, new(0, 0, 0, 1), head));
                Flip(18, 5);
            }
            // The cere: two chalky swellings over the nostrils.
            Ball(Anatomy.BillRoot + new Vector3(.0017f, .0028f, .0014f), new(.0026f, .0023f, .0046f), .3f, Pick(10, 6, 4), Pick(7, 4, 3), Tract.Cere, head);
        }
        _mirror = false;
        // Two halves of a slender bill, the upper one hooked over the lower.
        Tube([
            (new(0, .1249f, .1405f), .0043f, .0039f), (new(0, .1249f, .1452f), .0036f, .0032f), (new(0, .1243f, .1495f), .0027f, .0024f), (new(0, .1237f, .1537f), .0023f, .0021f),
            (new(0, .1229f, .1573f), .002f, .002f), (new(0, .1216f, .1596f), .0013f, .0016f), (new(0, .1203f, .1604f), .0004f, .0005f)
        ], Pick(12, 6, 4), Pick(12, 6, 3), Tract.Horn, head, 0);
        Tube([(new(0, .1216f, .1405f), .0034f, .0019f), (new(0, .1213f, .147f), .0026f, .0015f), (new(0, .1214f, .1535f), .0017f, .0013f), (new(0, .1215f, .158f), .0004f, .0004f)], Pick(10, 5, 4), Pick(8, 4, 2),
            Tract.Horn, head, .3f);
    }

    // Sheets of polar patches come out inside out: turn the last one round.
    private void Flip(int nu, int nv)
    {
        for (int i = Index.Count - nu * nv * 6; i < Index.Count; i += 3) (Index[i + 1], Index[i + 2]) = (Index[i + 2], Index[i + 1]);
    }

    private void Ball(Vector3 at, Vector3 radii, float pitch, int sides, int rings, Tract tract, int bone)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch);
        Sheet(sides, rings, (u, v) => at + Vector3.Transform(new Vector3(Sin(PI * v) * Sin(Tau * u), Sin(PI * v) * Cos(Tau * u), -Cos(PI * v)) * radii, turn),
            (u, v, p, n) => Vertex(p, p - at, new(u, v), tract, 0, new(0, 0, 0, 1), bone));
        Flip(sides, rings);
    }

    /// <summary>A smooth limb along rows of (middle, half its width, half its height).</summary>
    private void Tube(ReadOnlySpan<(Vector3 At, float Wide, float High)> rows, int around, int along, Tract tract, int bone, float number, float shade = 1, float zone = -1)
    {
        var line = rows.ToArray();
        var up = Vector3.UnitY;
        float total = 0;
        for (int i = 1; i < line.Length; i++) total += Vector3.Distance(line[i].At, line[i - 1].At);
        (Vector3 At, float W, float H) On(float v)
        {
            float k = v * (line.Length - 1);
            int i = Math.Min((int)k, line.Length - 2);
            float t = k - i;
            var (p1, p2) = (line[i], line[i + 1]);
            var p0 = i > 0 ? line[i - 1].At : 2 * p1.At - p2.At;
            var p3 = i + 2 < line.Length ? line[i + 2].At : 2 * p2.At - p1.At;
            var at = p1.At + .5f * t * (p2.At - p0 + t * (2 * p0 - 5 * p1.At + 4 * p2.At - p3 + t * (3 * (p1.At - p2.At) + p3 - p0)));
            return (at, Ease.Lerp(p1.Wide, p2.Wide, t), Ease.Lerp(p1.High, p2.High, t));
        }
        Vector3 Skin(float u, float v)
        {
            var (at, w, h) = On(v);
            var way = On(Min(1, v + .01f)).At - On(Max(0, v - .01f)).At;
            var frame = Frame.Along(at, way, up);
            return frame.Point(new(Sin(Tau * u) * w, Cos(Tau * u) * h, 0));
        }
        Sheet(around, along, Skin, (u, v, p, n) => Vertex(p, n, new(u, tract == Tract.Contour ? v * total * 9 : v * total), tract, number, new(zone < 0 ? v : zone, zone < 0 ? .5f + .5f * Cos(Tau * u) : 0, 0, shade), bone));
    }

    /// <summary>One feather, from its root to its tip on a surface given along and across it.</summary>
    private void Feather(Func<float, float, Vector3> on, int along, Tract tract, float number, int bone, float tip, Vector4 zone, float root = .45f)
    {
        // How broad the vane is: a narrow base, parallel edges, a rounded or pointed end.
        float Vane(float s) => Ease.Lerp(root, 1, Ease.Step(0, .38f, s)) * Sqrt(Max(0, 1 - Pow(Max(0, (s - 1 + tip) / tip), 2.3f)));
        int across = _level == 0 ? 2 : 1;
        Vector3 At(float u, float v)
        {
            // Rows gather towards the round end.
            float s = 1 - Pow(1 - v, 1.35f), w = (u * 2 - 1) * Vane(s);
            return on(s, w);
        }
        Sheet(across, along, At, (u, v, p, n) =>
        {
            float s = 1 - Pow(1 - v, 1.35f);
            return Vertex(p, n, new((u * 2 - 1) * Vane(s) * .5f + .5f, s), tract, number, zone with { X = zone.X < 0 ? s : zone.X }, bone);
        });
    }

    private float Number() => _random.NextSingle() * .98f + .01f;

    // The feathers that lie over the roots of the tail, above and below.
    private void Rump()
    {
        if (_level == 2) { Fan(3); return; }
        Fan(Bone.Rectrices);
        for (int i = 0; i < 9; i++)
        {
            float side = (i - 4) / 4f, a = side * .5f;
            var way = new Vector3(Sin(a) * .55f, -.03f, -Cos(a));
            foreach (int up in new[] { 1, -1 })
            {
                var root = new Vector3(side * .011f, up > 0 ? .0085f - .004f * side * side : -.0105f + .004f * side * side, .024f);
                var frame = Frame.Along(root, way with { Y = up > 0 ? -.095f : .1f }, new(side * .5f, up, 0));
                float wide = .0105f, far = .062f + .006f * (1 - Abs(side));
                Feather((s, w) => frame.Point(new(-w * wide, .0012f * (1 - w * w) - .0008f * Abs(side), s * far)), Pick(5, 3, 2), Tract.TailCovert, Number(), Bone.Tail, .5f, new(-1, up > 0 ? 1 : 0, 0, up > 0 ? 1 : .7f));
            }
        }
    }

    private void Fan(int count)
    {
        for (int i = 0; i < Bone.Rectrices; i++)
        {
            if (count < Bone.Rectrices && i % 2 == 1) continue;
            float far = Anatomy.TailLength - .0009f * Abs(i - 5.5f), wide = count < Bone.Rectrices ? .019f : .0138f;
            Feather((s, w) => new(-w * wide, -.0011f * w * w - .003f * s * s, s * far), Pick(8, 4, 2), Tract.Tail, (i + .5f) / Bone.Rectrices, Bone.Rectrix + i, .16f, new(-1, 1, 0, 1), .3f);
        }
    }

    // The shut wing in side view: how far back, its lower and upper edge, how far out.
    private static readonly float[] Back = [.064f, .052f, .03f, -.004f, -.038f, -.073f, -.108f, -.143f, -.168f];
    private static readonly float[] Low = [.002f, -.0135f, -.0225f, -.0225f, -.0155f, -.004f, .0055f, .0112f, .0138f];
    private static readonly float[] High = [.0125f, .0285f, .0385f, .041f, .038f, .0315f, .0265f, .0225f, .019f];
    private static readonly float[] Off = [.0375f, .0475f, .0555f, .0572f, .0508f, .0385f, .0248f, .0148f, .0112f];

    private static Vector3 Folded(float a, float b, float lift)
    {
        a = Math.Clamp(a, -.02f, 1.06f) * (Back.Length - 1);
        float z = Ease.Through(Back, a), low = Ease.Through(Low, a), high = Ease.Through(High, a), off = Ease.Through(Off, a);
        // Out over the flank, then round on to the back.
        float round = b < .3f ? 1 - .75f * (b - .3f) * (b - .3f) : 1 - .98f * Pow(Max(0, (b - .3f) / .7f), 2.2f) * Ease.Lerp(.52f, .3f, Math.Clamp(a / 8, 0, 1));
        var p = new Vector3(off * round, Ease.Lerp(low, high, Min(b, 1)), z);
        if (b > 1) p += new Vector3(-.055f, .012f - .06f * (b - 1), 0) * (b - 1);
        var n = Vector3.Normalize(new Vector3(1, Ease.Lerp(-.35f, 1.5f, Math.Clamp(b, 0, 1)), .12f));
        return p + n * lift;
    }

    private void Shield()
    {
        int bone = _near + Bone.Folded;
        // A closed base under the feathers: seen by itself from afar, and between them near by.
        float sink = _level == 2 ? 0 : -.0016f;
        Sheet(Pick(8, 6, 4), Pick(14, 9, 6), (u, v) => Folded(Ease.Lerp(-.01f, .985f, v), 1 - u, sink - .012f * Pow(Abs(u * 2 - 1), 8)),
            (u, v, p, n) => Vertex(p, n, new(u, v), Tract.Shield, .5f, new(v, 1 - u, 0, Ease.Lerp(.75f, 1, 1 - u)), bone));
        if (_level == 2) return;
        void Lay(Tract tract, float a, float b, float far, float wide, float slope, float lift, float tip, int along, float open = 1, float number = -1)
        {
            float n = number < 0 ? Number() : number;
            Feather((s, w) =>
            {
                // The root lies under its neighbours and the tip on top of the row behind.
                float height = lift + Ease.Lerp(-.0016f, .0009f, Ease.Step(0, .8f, s)) + .0005f * (1 - w * w) - .0008f * Ease.Step(.85f, 1, s);
                return Folded(a + s * far, b + slope * s - w * wide, height);
            }, along, tract, n, bone, tip, new(Math.Clamp(a + far, 0, 1), b, 0, open));
        }
        // From the inside out: the long primaries crossed over the tail, the inner flight feathers, then the coverts.
        for (int i = 0; i < 7; i++) Lay(Tract.FoldedFlight, .5f, .3f + .045f * i, .54f - .052f * i, .2f - .008f * i, .12f, -.0012f + .00022f * i, .2f, Pick(9, 5, 2), .9f, (i + .5f) / 10);
        for (int i = 0; i < 10; i++)
        {
            float t = i / 9f;
            Lay(Tract.FoldedInner, .3f + .05f * t, .06f + .84f * t, .27f + .16f * t - .05f * t * t, .1f, .1f - .1f * t, .0006f + .00028f * i, .3f, Pick(6, 4, 2), Ease.Lerp(.82f, 1, t), t);
        }
        int rows = 6;
        for (int r = 0; r < rows; r++)
        {
            // Bigger and longer towards the back edge, small and close at the wrist.
            float back = 1 - r / (rows - 1f);
            int n = (int)Ease.Lerp(8, 9, back);
            for (int i = 0; i < n; i++)
            {
                float t = (i + .5f * (r & 1)) / (n - .5f), far = Ease.Lerp(.085f, .19f, back);
                float tipAt = Ease.Lerp(.13f, .455f, back) + (.03f + .13f * back) * t;
                Lay(Tract.FoldedCovert, tipAt - far, .03f + .9f * t, far, Ease.Lerp(.075f, .088f, back), .02f, .0032f + .0003f * r, .5f, Pick(5, 3, 2), Ease.Lerp(.85f, 1, t),
                    MathF.Floor(r) / 8 + Number() / 8.2f);
            }
        }
        // The shoulder's own feathers close the gap to the back.
        for (int r = 0; r < 5; r++)
            for (int i = 0; i < 6; i++)
                Lay(Tract.Scapular, .41f - .1f * r - .012f * i, 1.22f - .1f * i + .05f * (r & 1), .17f, .1f, -.015f, .0036f + .0005f * r - .0003f * Abs(i - 2), .55f, Pick(5, 3, 2));
    }

    // The arm's skin with its coverts, thick at the front edge and thin behind.
    private void OpenWing()
    {
        var (elbow, wrist, tip, _, _, _) = Anatomy.Joints(0);
        const float atElbow = .38f, atWrist = .72f;
        Vector3 Line(float t) => t < atElbow ? Vector3.Lerp(Vector3.Zero, elbow, t / atElbow) : t < atWrist ? Vector3.Lerp(elbow, wrist, (t - atElbow) / (atWrist - atElbow)) :
            Vector3.Lerp(wrist, tip, (t - atWrist) / (1 - atWrist));
        float Front(float t) => t < atWrist ? Ease.Lerp(.012f, wrist.Z + .0095f, Ease.Step(-.1f, .8f, t / atWrist)) : Ease.Lerp(wrist.Z + .0095f, tip.Z + .004f, Pow((t - atWrist) / (1 - atWrist), 1.3f));
        float Rear(float t) => t < atWrist ? -.064f + .012f * t : Ease.Lerp(-.0554f, tip.Z - .024f, Ease.Step(0, 1, (t - atWrist) / (1 - atWrist)));
        Vector3 Skin(float t, float v)
        {
            // v goes round from the back edge over the top to the front, and back below.
            float c = v < .5f ? 1 - v * 2 : v * 2 - 1, over = v < .5f ? 1 : -1;
            float z = Ease.Lerp(Front(t), Ease.Lerp(Rear(t), Front(t), Ease.Step(.93f, 1, t)), c), thick = Ease.Lerp(.0068f, .0022f, t);
            float y = over * thick * (1.6f * Sqrt(c) * (1 - c) + .1f) * (over > 0 ? 1.25f : .8f) + .004f * Sin(PI * Min(1, c * 1.1f)) * (1 - .6f * t);
            float x = Line(t).X - .012f * (t < .05f ? 1 : 0);
            if (t > .97f) y *= .4f;
            return new(x, y, z);
        }
        int nu = Pick(20, 9, 4), nv = Pick(18, 8, 4);
        Sheet(nu, nv, (u, v) => Skin(u, v), (u, v, p, n) =>
        {
            var (a, b, share) = Carried(u);
            float c = v < .5f ? 1 - v * 2 : v * 2 - 1;
            return Vertex(p, -n, new(u, c), Tract.Skin, .5f, new(u, v < .5f ? 1 : 0, c, 1), a, b, share);
        });
        Flip(nu, nv);
        // Rows of coverts over the roots of the flight feathers, the hindmost first.
        for (int r = 0; r < Pick(4, 2, 0); r++)
        {
            int n = 17;
            for (int i = 0; i < n; i++)
            {
                float t = Ease.Lerp(.02f, .985f, (i + .5f * (r & 1)) / (n - .5f)), c = .74f - .17f * r, reach = Ease.Lerp(.041f, .027f, Ease.Step(.6f, 1, t)) * (1 - .1f * r);
                var root = Skin(t, .5f - c * .5f);
                float turn = t > atWrist ? 90 - 62 * Pow((t - atWrist) / (1 - atWrist), .9f) : 90;
                var frame = Frame.Along(root, Anatomy.Out(turn) + new Vector3(0, -.08f - .07f * r, 0), Vector3.UnitY);
                var (a, b, share) = Carried(t);
                int from = Points.Count;
                Feather((s, w) => frame.Point(new(-w * .0105f, .0011f + .0009f * (1 - w * w) - .0011f * s * s, s * reach)), Pick(4, 3, 2), Tract.WingCovert, r / 8f + Number() / 8.2f, a, .5f, new(t, 1, c, 1));
                for (int k = from; k < Points.Count; k++) (Bones[k], Share[k]) = (((byte)a, (byte)b), share);
            }
        }
        for (int i = 0; i < Bone.Primaries; i++) Quill(Bone.Primary + i, Tract.Primary, (i + .5f) / 10, Anatomy.Primary(i), Ease.Lerp(.32f, .5f, i / 9f), .16f);
        for (int i = 0; i < Bone.Secondaries; i++) Quill(Bone.Secondary + i, Tract.Secondary, (i + .5f) / 11, Anatomy.Secondary(i), .26f, .05f);

        // Bones carry the skin, each joint bending over a short stretch.
        (int A, int B, float Share) Carried(float t) => t > atElbow + .1f
            ? (_near + Bone.Forearm, _near + Bone.Hand, Ease.Step(atWrist - .09f, atWrist + .09f, t))
            : (_near + Bone.Arm, _near + Bone.Forearm, Ease.Step(atElbow - .1f, atElbow + .1f, t));

        void Quill(int bone, Tract tract, float number, (float Long, float Wide) size, float tipLength, float sweep)
        {
            float half = size.Wide / 2;
            // The vane is broader behind the quill than before it, and the tip curves back.
            Feather((s, w) => new((w < 0 ? 1.24f : .76f) * -w * half + sweep * .03f * s * s, .0022f * (1 - w * w) * (1 - s * .6f) - .0075f * s * s, s * size.Long),
                Pick(9, 5, 2), tract, number, _near + bone, tipLength, new(-1, 1, 0, 1), .34f);
        }
    }

    private void Leg()
    {
        // The drumstick is feathered to the hock.
        Tube([
            (new(0, 0, -.012f), .0135f, .0165f), (new(0, 0, .004f), .0132f, .0158f), (new(0, 0, .022f), .0103f, .0118f), (new(0, 0, .038f), .0066f, .0074f), (new(0, 0, .05f), .0041f, .0045f),
            (new(0, 0, .0565f), .0031f, .0033f), (new(0, 0, .0585f), .0008f, .0008f)
        ], Pick(16, 9, 5), Pick(14, 7, 3), Tract.Contour, _near + Bone.Tibia, .5f, .72f, 4 / 21f);
        Tube([(new(0, 0, -.0035f), .001f, .001f), (new(0, 0, -.001f), .0028f, .0031f), (new(0, 0, .006f), .0021f, .0024f), (new(0, 0, .02f), .0019f, .0022f), (new(0, 0, .031f), .0024f, .0025f), (new(0, 0, .0365f), .0012f, .0012f)],
            Pick(10, 6, 4), Pick(10, 5, 2), Tract.Scale, _near + Bone.Tarsus, 0, .85f);
        if (_level == 2) { Toe(Bone.Toes, .02f, .026f); return; }
        Toe(Bone.Toes, .0f, .0305f);
        Toe(Bone.Toes, .62f, .0225f);
        Toe(Bone.Toes, -.58f, .0255f);
        Toe(Bone.Hallux, PI + .12f, .0135f);

        void Toe(int bone, float yaw, float far)
        {
            var way = new Frame(Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw), Vector3.Zero);
            const float floor = -Anatomy.Sole;
            Vector3 On(float s, float y) => way.Point(new(0, floor + y, s * far));
            // Pads under each joint, and a short claw bent to the ground.
            Tube([(On(-.04f, .0032f), .0018f, .0018f), (On(.12f, .0031f), .0021f, .002f), (On(.32f, .0023f), .00165f, .0017f), (On(.48f, .0022f), .00185f, .00195f), (On(.66f, .0018f), .00145f, .0015f), (On(.8f, .0018f), .0016f, .0017f),
                (On(.95f, .0017f), .0011f, .0012f), (On(1, .0016f), .0004f, .0005f)], Pick(8, 5, 4), Pick(15, 6, 3), Tract.Scale, _near + bone, yaw * .1f + .5f, .9f);
            if (_level == 0) Tube([(On(.93f, .0023f), .0009f, .001f), (On(1.06f, .0024f), .00065f, .0008f), (On(1.17f, .0012f), .0003f, .0004f), (On(1.2f, .0003f), .0001f, .0001f)], 6, 6, Tract.Horn, _near + bone, .8f);
        }
    }
}
