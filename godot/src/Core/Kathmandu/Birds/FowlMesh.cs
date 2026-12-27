using System;
using System.Collections.Generic;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using static System.MathF;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>What a piece of the bird is, as bird.gdshaderinc reads it from UV2.x.</summary>
public enum Coat
{
    Contour, Shield, FoldedFlight, FoldedInner, FoldedCovert, Scapular, Skin, Primary, Secondary, Tail, TailCovert, Scale, Horn, Mouth, Eye, Lid, WingCovert, Web
}

/// <summary>A large bird's mesh, built once a level of detail: a skinned trunk, a shield of single feathers for the
/// shut wing, and another wing of coverts and flight feathers for the open one.</summary>
public sealed class FowlMesh
{
    /// <summary>Level 0 at arm's length, 1 across the river, 2 beyond.</summary>
    public FowlMesh(Fowl kind, int level)
    {
        (_k, _level) = (kind, level);
        _big = kind.Secondary / .097f;
        Trunk();
        Head();
        Rump();
        for (int side = 0; side < 2; side++)
        {
            _mirror = side == 1;
            _near = Limb.Near + side * Limb.Side;
            Shield();
            OpenWing();
            Leg();
        }
    }

    private readonly Fowl _k;
    private readonly int _level;
    // How much bigger its feathers are than a pigeon's.
    private readonly float _big;
    private bool _mirror;
    private int _near;
    private readonly Random _random = new(5);

    public List<Vector3> Points { get; } = [];
    public List<Vector3> Normals { get; } = [];
    /// <summary>Where on its feather, or on the pattern of small ones, a point is.</summary>
    public List<Vector2> Pattern { get; } = [];
    /// <summary>The <see cref="Coat"/>, and a number that tells its feathers apart.</summary>
    public List<Vector2> Kind { get; } = [];
    /// <summary>Along the bird, up from its belly, across a tract, and how open to the light.</summary>
    public List<Vector4> Zone { get; } = [];
    public List<(byte A, byte B)> Bones { get; } = [];
    public List<float> Share { get; } = [];
    public List<int> Index { get; } = [];
    public int Triangles => Index.Count / 3;

    private int Pick(int near, int middle, int far) => _level == 0 ? near : _level == 1 ? middle : far;

    private int Vertex(Vector3 at, Vector3 normal, Vector2 pattern, Coat coat, float number, Vector4 zone, int a, int b = 0, float share = 0)
    {
        if (_mirror) (at.X, normal.X) = (-at.X, -normal.X);
        Points.Add(at);
        Normals.Add(normal.LengthSquared() > 1e-16f ? Vector3.Normalize(normal) : Vector3.UnitY);
        Pattern.Add(pattern);
        Kind.Add(new((float)coat, number));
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

    // Sheets of polar patches come out inside out: turn the last one round.
    private void Flip(int nu, int nv)
    {
        for (int i = Index.Count - nu * nv * 6; i < Index.Count; i += 3) (Index[i + 1], Index[i + 2]) = (Index[i + 2], Index[i + 1]);
    }

    // Rump, breast, neck and head in one skin. The neck's rings hang between two of its bones.
    private void Trunk()
    {
        _mirror = false;
        int around = Pick(44, 22, 10), along = Pick(96, 44, 18);
        float run = 0;
        var last = _k.Ring(0);
        Span<float> length = stackalloc float[along + 1];
        for (int j = 1; j <= along; j++)
        {
            var ring = _k.Ring(Row(j));
            // Feathers are as long as they are wide, so the pattern runs slower on the stout parts.
            run += Vector3.Distance(ring.At, last.At) / (Tau * .5f * (ring.Wide + .5f * (ring.Back + ring.Front)));
            length[j] = run;
            last = ring;
        }
        for (int j = 0; j <= along; j++)
        {
            float row = Row(j), bend = (row - Fowl.NeckFrom) / (Fowl.NeckTo - Fowl.NeckFrom) * (Limb.Necks - 1);
            int a = Limb.Body, b = 0;
            float share = 0;
            if (bend >= Limb.Necks - 1) a = Limb.Head;
            else if (bend > 0) (a, b, share) = (Limb.Neck + (int)bend, Limb.Neck + (int)bend + 1, bend - (int)bend);
            for (int i = 0; i <= around; i++)
            {
                float turn = i / (float)around;
                const float e = .02f;
                var n = Vector3.Cross(Skin(row, turn + e) - Skin(row, turn - e), Skin(row + .06f, turn) - Skin(row - .06f, turn));
                if (j == 0) n = -Vector3.UnitZ;
                float up = .5f + .5f * Cos(Tau * turn), shade = Ease.Lerp(.62f, 1, Ease.Step(-.7f, .5f, n.Y / Max(1e-12f, n.Length())));
                int k = Vertex(Skin(row, turn), n, new(turn, length[j]), Coat.Contour, .5f, new(row / (_k.Rows - 1), up, 0, shade), a, b, share);
                if (i == 0 || j == 0) continue;
                Face(k - around - 2, k - around - 1, k);
                Face(k - around - 2, k, k - 1);
            }
        }

        float Row(int j) => j / (float)along * (_k.Rows - 1);

        Vector3 Skin(float row, float turn)
        {
            row = Math.Clamp(row, 0, _k.Rows - 1);
            var ring = _k.Ring(row);
            float s = Sin(Tau * turn), c = Cos(Tau * turn);
            // The eye sits in a shallow hollow under the brow, and the cheek is full below it.
            float head = Ease.Step(13.5f, 15, row) * (1 - Ease.Step(18.5f, 20, row));
            var at = _k.RingFrame(row).Point(new(s * ring.Wide, c * (c > 0 ? ring.Back : ring.Front), 0));
            if (head <= 0) return at;
            var to = at with { X = Abs(at.X) } - _k.Eye;
            float r = _k.EyeSize, brow = _k.Hooked ? .55f : .25f;
            float hollow = Exp(-to.LengthSquared() / (r * r * 3.2f)), ridge = Exp(-(to.Z * to.Z / (r * r * 7) + (to.Y - r * 1.15f) * (to.Y - r * 1.15f) / (r * r * .5f)));
            float cheek = Exp(-(to.Z * to.Z / (r * r * 9) + (to.Y + r * 2) * (to.Y + r * 2) / (r * r * 4)));
            at.X += Sign(at.X) * r * head * (-.42f * hollow + brow * ridge + .22f * cheek);
            return at;
        }
    }

    private void Head()
    {
        const int head = Limb.Head;
        float r = _k.EyeSize;
        foreach (int s in new[] { 1, -1 })
        {
            _mirror = s < 0;
            var way = Vector3.Normalize(_k.EyeWay);
            var look = Frame.Along(_k.Eye - way * (r * .5f), way, Vector3.UnitY);
            int sides = Pick(20, 10, 6), rings = Pick(8, 4, 2);
            Sheet(sides, rings, (u, v) =>
            {
                float a = Tau * u, b = v * 1.3f;
                return look.Point(new Vector3(Cos(a) * Sin(b), Sin(a) * Sin(b), Cos(b)) * r);
            }, (u, v, p, _) => Vertex(p, p - look.At, new(.5f + .5f * v * Cos(Tau * u), .5f + .5f * v * Sin(Tau * u)), Coat.Eye, v, new(0, 0, 0, 1), head));
            Flip(sides, rings);
            if (_level > 0) continue;
            // The rim of the lids.
            Sheet(20, 5, (u, v) =>
            {
                float a = Tau * u, b = PI * v, off = r * (.93f + .17f * Cos(b));
                return look.Point(new(Cos(a) * off * 1.06f, Sin(a) * off, r * (.47f + .15f * Sin(b))));
            }, (u, v, p, n) => Vertex(p, -n, new(u, v), Coat.Lid, 0, new(0, 0, 0, 1), head));
            Flip(20, 5);
        }
        _mirror = false;
        // A hook bends right down: what is above it is ahead at its end.
        var above = new Vector3(0, 1, 1);
        Tube(_k.Upper, Pick(16, 8, 5), Pick(20, 8, 4), Coat.Horn, head, 0, above: above);
        Tube(_k.Lower, Pick(14, 6, 4), Pick(12, 5, 3), Coat.Horn, Limb.Jaw, .3f, above: above);
        if (_level == 2) return;
        // The tongue and the roof of the mouth, seen when it calls or eats.
        var (from, to) = (_k.Lower[0].At, _k.Lower[^2].At);
        float wide = _k.Lower[1].Wide * .72f;
        Tube([(from + new Vector3(0, .0016f, -.004f), wide, .0010f), (Vector3.Lerp(from, to, .4f) + new Vector3(0, .0016f, 0), wide * .9f, .0012f), (Vector3.Lerp(from, to, .8f) + new Vector3(0, .0012f, 0), wide * .5f, .0008f)],
            8, 6, Coat.Mouth, Limb.Jaw, 0);
    }

    /// <summary>A smooth limb along rows of (middle, half its width, half its height).</summary>
    private void Tube(ReadOnlySpan<(Vector3 At, float Wide, float High)> rows, int around, int along, Coat coat, int bone, float number, float shade = 1, float zone = -1, Vector3? above = null)
    {
        var line = rows.ToArray();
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
            return Frame.Along(at, way, above ?? Vector3.UnitY).Point(new(Sin(Tau * u) * w, Cos(Tau * u) * h, 0));
        }
        Sheet(around, along, Skin, (u, v, p, n) => Vertex(p, n, new(u, coat == Coat.Contour ? v * total * 9 / _big : v * total), coat, number,
            new(zone < 0 ? v : zone, zone < 0 ? .5f + .5f * Cos(Tau * u) : 0, 0, shade), bone));
    }

    /// <summary>One feather, from its root to its tip on a surface given along and across it.</summary>
    private void Feather(Func<float, float, Vector3> on, int along, Coat coat, float number, int bone, float tip, Vector4 zone, float root = .45f, float cut = 0)
    {
        // How broad the vane is: a narrow base, parallel edges, perhaps a notch, a rounded or pointed end.
        float Vane(float s) => Ease.Lerp(root, 1, Ease.Step(0, .38f, s)) * (1 - cut * Ease.Step(.36f, .58f, s)) * Sqrt(Max(0, 1 - Pow(Max(0, (s - 1 + tip) / tip), 2.3f)));
        int across = _level == 0 ? 2 : 1;
        Vector3 At(float u, float v)
        {
            // Rows gather towards the round end.
            float s = 1 - Pow(1 - v, 1.35f);
            return on(s, (u * 2 - 1) * Vane(s));
        }
        Sheet(across, along, At, (u, v, p, n) =>
        {
            float s = 1 - Pow(1 - v, 1.35f);
            return Vertex(p, n, new((u * 2 - 1) * Vane(s) * .5f + .5f, s), coat, number, zone with { X = zone.X < 0 ? s : zone.X }, bone);
        });
    }

    private float Number() => _random.NextSingle() * .98f + .01f;

    // The tail, and the feathers that lie over its roots, above and below.
    private void Rump()
    {
        _mirror = false;
        float b = _big;
        for (int i = 0; i < Limb.Rectrices; i++)
        {
            int out1 = (int)(Abs(i - 5.5f));
            float far = _k.Tail[out1], wide = _k.TailWide * .5f;
            // The outer ones curve out a little and end on the slant.
            float slant = (i < 6 ? -1 : 1) * (_k.Hooked ? .16f : .05f);
            Feather((s, w) => new(-w * wide, -.0011f * b * w * w - .004f * b * s * s, s * far * (1 + slant * w * .5f * Ease.Step(.7f, 1, s))), Pick(9, 5, 3), Coat.Tail, (i + .5f) / Limb.Rectrices, Limb.Rectrix + i,
                .13f, new(-1, 1, 0, 1), .3f);
        }
        if (_level == 2) return;
        for (int r = 0; r < 2; r++)
            for (int i = 0; i < 9; i++)
            {
                float side = (i - 4) / 4f, a = side * .5f;
                var way = new Vector3(Sin(a) * .55f, -.03f, -Cos(a));
                foreach (int up in new[] { 1, -1 })
                {
                    var from = new Vector3(side * .011f, up > 0 ? .0085f - .004f * side * side : -.0105f + .004f * side * side, .024f + .020f * r) * b;
                    var frame = Frame.Along(from, way with { Y = up > 0 ? -.095f : .1f }, new(side * .5f, up, 0));
                    float wide = .0105f * b, far = (.062f + .006f * (1 - Abs(side))) * b;
                    Feather((s, w) => frame.Point(new(-w * wide, (.0012f * (1 - w * w) - .0008f * Abs(side)) * b, s * far)), Pick(5, 3, 2), Coat.TailCovert, Number(), Limb.Tail, .5f,
                        new(-1, up > 0 ? 1 : 0, r, up > 0 ? 1 : .7f));
                }
            }
    }

    private Vector3 Folded(float a, float b, float lift)
    {
        a = Math.Clamp(a, -.02f, 1.06f) * (_k.Back.Length - 1);
        float z = Ease.Through(_k.Back, a), low = Ease.Through(_k.Low, a), high = Ease.Through(_k.High, a), off = Ease.Through(_k.Off, a);
        // Out over the flank, then round on to the back.
        float round = b < .3f ? 1 - .75f * (b - .3f) * (b - .3f) : 1 - .98f * Pow(Max(0, (b - .3f) / .7f), 2.2f) * Ease.Lerp(.52f, .3f, Math.Clamp(a / 8, 0, 1));
        var p = new Vector3(off * round, Ease.Lerp(low, high, Min(b, 1)), z);
        if (b > 1) p += new Vector3(-.055f, .012f - .06f * (b - 1), 0) * (b - 1) * (_k.High[3] / .041f);
        var n = Vector3.Normalize(new Vector3(1, Ease.Lerp(-.35f, 1.5f, Math.Clamp(b, 0, 1)), .12f));
        return p + n * lift * 1.5f;
    }

    private void Shield()
    {
        int bone = _near + Limb.Folded;
        // A closed base under the feathers: seen by itself from afar, and between them near by.
        float sink = _level == 2 ? 0 : -.0016f;
        Sheet(Pick(8, 6, 4), Pick(16, 10, 6), (u, v) => Folded(Ease.Lerp(-.01f, .985f, v), 1 - u, sink - .012f * Pow(Abs(u * 2 - 1), 8)),
            (u, v, p, n) => Vertex(p, n, new(u, v), Coat.Shield, .5f, new(v, 1 - u, 0, Ease.Lerp(.75f, 1, 1 - u)), bone));
        if (_level == 2) return;
        void Lay(Coat coat, float a, float b, float far, float wide, float slope, float lift, float tip, int along, float open = 1, float number = -1)
        {
            float n = number < 0 ? Number() : number;
            Feather((s, w) =>
            {
                // The root lies under its neighbours and the tip on top of the row behind.
                float height = lift + Ease.Lerp(-.0016f, .0009f, Ease.Step(0, .8f, s)) + .0005f * (1 - w * w) - .0008f * Ease.Step(.85f, 1, s);
                return Folded(a + s * far, b + slope * s - w * wide, height);
            }, along, coat, n, bone, tip, new(Math.Clamp(a + far, 0, 1), b, 0, open));
        }
        // From the inside out: the long primaries crossed over the tail, the inner flight feathers, then the coverts.
        for (int i = 0; i < 7; i++) Lay(Coat.FoldedFlight, .5f, .3f + .045f * i, .54f - .052f * i, .2f - .008f * i, .12f, -.0012f + .00022f * i, .2f, Pick(10, 6, 2), .9f, (i + .5f) / 10);
        for (int i = 0; i < 10; i++)
        {
            float t = i / 9f;
            Lay(Coat.FoldedInner, .3f + .05f * t, .06f + .84f * t, .27f + .16f * t - .05f * t * t, .1f, .1f - .1f * t, .0006f + .00028f * i, .3f, Pick(7, 4, 2), Ease.Lerp(.82f, 1, t), t);
        }
        const int rows = 7;
        for (int r = 0; r < rows; r++)
        {
            // Bigger and longer towards the back edge, small and close at the wrist.
            float back = 1 - r / (rows - 1f);
            int n = (int)Ease.Lerp(10, 11, back);
            for (int i = 0; i < n; i++)
            {
                float t = (i + .5f * (r & 1)) / (n - .5f), far = Ease.Lerp(.075f, .18f, back);
                float tipAt = Ease.Lerp(.11f, .455f, back) + (.03f + .13f * back) * t;
                Lay(Coat.FoldedCovert, tipAt - far, .03f + .9f * t, far, Ease.Lerp(.062f, .074f, back), .02f, .0032f + .00027f * r, .5f, Pick(5, 3, 2), Ease.Lerp(.85f, 1, t),
                    r / 8f + Number() / 8.2f);
            }
        }
        // The shoulder's own feathers close the gap to the back.
        for (int r = 0; r < 6; r++)
            for (int i = 0; i < 7; i++)
                Lay(Coat.Scapular, .45f - .09f * r - .012f * i, 1.22f - .09f * i + .045f * (r & 1), .17f, .09f, -.015f, .0036f + .0004f * r - .0003f * Abs(i - 2), .55f, Pick(5, 3, 2));
    }

    // The arm's skin with its coverts, thick at the front edge and thin behind.
    private void OpenWing()
    {
        var (elbow, wrist, tip, _, _, _) = _k.Joints(0);
        float atElbow = elbow.X / tip.X, atWrist = wrist.X / tip.X, b = _k.Forearm / .056f, back = _k.Secondary * .62f;
        Vector3 Line(float t) => t < atElbow ? Vector3.Lerp(Vector3.Zero, elbow, t / atElbow) : t < atWrist ? Vector3.Lerp(elbow, wrist, (t - atElbow) / (atWrist - atElbow)) :
            Vector3.Lerp(wrist, tip, (t - atWrist) / (1 - atWrist));
        float lead = .0095f * _k.Flesh / .0068f;
        // The skin between shoulder and wrist makes the front edge nearly straight.
        float Front(float t) => t < atWrist ? Ease.Lerp(.012f * b, wrist.Z + lead, Ease.Step(-.1f, .8f, t / atWrist)) : Ease.Lerp(wrist.Z + lead, tip.Z + .004f, Pow((t - atWrist) / (1 - atWrist), 1.3f));
        float Rear(float t) => t < atWrist ? -back * (1 - .18f * t) : Ease.Lerp(-back * (1 - .18f * atWrist), tip.Z - .024f, Ease.Step(0, 1, (t - atWrist) / (1 - atWrist)));
        Vector3 Skin(float t, float v)
        {
            // v goes round from the back edge over the top to the front, and back below.
            float c = v < .5f ? 1 - v * 2 : v * 2 - 1, over = v < .5f ? 1 : -1;
            float z = Ease.Lerp(Front(t), Ease.Lerp(Rear(t), Front(t), Ease.Step(.93f, 1, t)), c), thick = Ease.Lerp(_k.Flesh, _k.Flesh * .3f, t);
            float y = over * thick * (1.6f * Sqrt(c) * (1 - c) + .1f) * (over > 0 ? 1.1f : .7f) + .006f * _big * Sin(PI * Min(1, c * 1.1f)) * (1 - .6f * t);
            float x = Line(t).X - .012f * b * (t < .05f ? 1 : 0);
            if (t > .97f) y *= .4f;
            return new(x, y, z);
        }
        int nu = Pick(26, 12, 5), nv = Pick(20, 10, 4);
        Sheet(nu, nv, Skin, (u, v, p, n) =>
        {
            var (a, d, share) = Carried(u);
            float c = v < .5f ? 1 - v * 2 : v * 2 - 1;
            return Vertex(p, -n, new(u, c), Coat.Skin, .5f, new(u, v < .5f ? 1 : 0, c, 1), a, d, share);
        });
        Flip(nu, nv);
        // Rows of coverts over the roots of the flight feathers, the hindmost first.
        for (int r = 0; r < Pick(5, 3, 0); r++)
        {
            const int n = 22;
            for (int i = 0; i < n; i++)
            {
                float t = Ease.Lerp(.02f, .985f, (i + .5f * (r & 1)) / (n - .5f)), c = .80f - .16f * r, reach = _k.Secondary * Ease.Lerp(.40f, .24f, Ease.Step(.6f, 1, t)) * (1 - .1f * r);
                var from = Skin(t, .5f - c * .5f);
                float turn = t > atWrist ? 90 - 62 * Pow((t - atWrist) / (1 - atWrist), .9f) : 90;
                var frame = Frame.Along(from, Anatomy.Out(turn) + new Vector3(0, -.08f - .07f * r, 0), Vector3.UnitY);
                var (a, d, share) = Carried(t);
                int first = Points.Count;
                float wide = tip.X / n * .92f;
                Feather((s, w) => frame.Point(new(-w * wide, (.0011f + .0009f * (1 - w * w) - .0011f * s * s) * 1.6f, s * reach)), Pick(5, 3, 2), Coat.WingCovert, r / 8f + Number() / 8.2f, a, .5f, new(t, 1, c, 1));
                for (int k = first; k < Points.Count; k++) (Bones[k], Share[k]) = (((byte)a, (byte)d), share);
            }
        }
        for (int i = 0; i < Limb.Primaries; i++)
        {
            // The outer ones are cut narrow, and stand apart when the hand is spread.
            float cut = _k.Fingers * Ease.Step(3, 5.5f, i);
            Quill(Limb.Primary + i, Coat.Primary, (i + .5f) / Limb.Primaries, _k.Primary[i], _k.PrimaryWide * (1 - .012f * i), Ease.Lerp(.30f, .34f, i / 9f), .20f, cut);
        }
        for (int i = 0; i < Limb.Secondaries; i++)
        {
            // The last few grow by the elbow, and are the longest in a duck.
            float inner = Max(0, i - 11) / 4f, far = _k.Secondary * (_k.Hooked ? 1 - .22f * inner : 1 + .10f * Sin(PI * inner));
            Quill(Limb.Secondary + i, Coat.Secondary, (i + .5f) / Limb.Secondaries, far, _k.SecondaryWide, .24f, .05f, 0);
        }

        // Bones carry the skin, each joint bending over a short stretch.
        (int A, int B, float Share) Carried(float t) => t > atElbow + .1f
            ? (_near + Limb.Forearm, _near + Limb.Hand, Ease.Step(atWrist - .09f, atWrist + .09f, t))
            : (_near + Limb.Arm, _near + Limb.Forearm, Ease.Step(atElbow - .1f, atElbow + .1f, t));

        void Quill(int bone, Coat coat, float number, float far, float wide, float end, float sweep, float cut)
        {
            float half = wide / 2;
            // The vane is broader behind the quill than before it, and the tip curves back.
            Feather((s, w) => new((w < 0 ? 1.24f : .76f) * -w * half + sweep * .03f * _big * s * s, (.0022f * (1 - w * w) * (1 - s * .6f) - .0075f * s * s) * _big, s * far),
                Pick(11, 6, 3), coat, number, _near + bone, end, new(-1, 1, 0, 1), .34f, cut);
        }
    }

    private void Leg()
    {
        // The thigh is feathered to the hock.
        float h = _k.Thigh, l = _k.Tibia, s0 = _k.Shank, t0 = _k.Tarsus;
        Tube([
            (new(0, 0, -.21f * l), .0135f * h, .0165f * h), (new(0, 0, .07f * l), .0132f * h, .0158f * h), (new(0, 0, .39f * l), .0103f * h, .0118f * h), (new(0, 0, .67f * l), .0066f * h, .0074f * h), (new(0, 0, .88f * l), .0041f * h, .0045f * h),
            (new(0, 0, .99f * l), .0031f * h, .0033f * h), (new(0, 0, 1.03f * l), .0008f, .0008f)
        ], Pick(18, 10, 5), Pick(16, 8, 3), Coat.Contour, _near + Limb.Tibia, .5f, .72f, 3.4f / (_k.Rows - 1));
        Tube([(new(0, 0, -.10f * t0), .001f, .001f), (new(0, 0, -.03f * t0), .0028f * s0, .0031f * s0), (new(0, 0, .18f * t0), .0021f * s0, .0024f * s0), (new(0, 0, .59f * t0), .0019f * s0, .0022f * s0),
            (new(0, 0, .91f * t0), .0024f * s0, .0025f * s0), (new(0, 0, 1.07f * t0), .0012f * s0, .0012f * s0)], Pick(12, 7, 4), Pick(12, 6, 2), Coat.Scale, _near + Limb.Tarsus, 0, .85f);
        float toe = _k.Toe, thick = _k.Sole / Anatomy.Sole;
        float[] yaw = _k.Webbed ? [.52f, .02f, -.46f] : [.62f, 0, -.58f], far = _k.Webbed ? [.86f * toe, toe, .90f * toe] : [.80f * toe, toe, .86f * toe];
        if (_level < 2 || !_k.Webbed) for (int i = 0; i < 3; i++) Toe(Limb.Toes, yaw[i], far[i]);
        if (_level < 2) Toe(Limb.Hallux, PI + .12f, _k.Webbed ? toe * .26f : toe * .62f);
        if (!_k.Webbed) return;
        // Skin between the three front toes, its edge hollow and hanging a little.
        for (int i = 0; i < 2; i++)
        {
            Vector3 Tip(int k) => new Vector3(Sin(yaw[k]), 0, Cos(yaw[k])) * (far[k] * .97f);
            Vector3 one = Tip(i + 1), two = Tip(i);
            Sheet(Pick(6, 4, 2), Pick(5, 3, 1), (u, v) =>
            {
                float bow = Sin(PI * u);
                return Vector3.Lerp(one, two, u) * (v * (1 - .13f * bow)) + new Vector3(0, -_k.Sole + .0021f * thick - .0009f * thick * bow, 0);
            }, (u, v, p, n) => Vertex(p, Vector3.UnitY, new(u, v), Coat.Web, i, new(v, 1, 0, 1), _near + Limb.Toes));
        }

        void Toe(int bone, float turn, float reach)
        {
            var way = new Frame(Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn), Vector3.Zero);
            Vector3 On(float s, float y) => way.Point(new(0, -_k.Sole + y * thick, s * reach));
            float w = thick;
            // Pads under each joint, and a claw bent to the ground.
            Tube([(On(-.04f, .0032f), .0018f * w, .0018f * w), (On(.12f, .0031f), .0021f * w, .002f * w), (On(.32f, .0023f), .00165f * w, .0017f * w), (On(.48f, .0022f), .00185f * w, .00195f * w), (On(.66f, .0018f), .00145f * w, .0015f * w),
                (On(.8f, .0018f), .0016f * w, .0017f * w), (On(.95f, .0017f), .0011f * w, .0012f * w), (On(1, .0016f), .0004f * w, .0005f * w)], Pick(9, 6, 4), Pick(15, 7, 3), Coat.Scale, _near + bone, turn * .1f + .5f, .9f);
            if (_level == 2) return;
            float hook = _k.Webbed ? 1 : 2.1f;
            Tube([(On(.93f, .0023f), .0009f * w, .001f * w * Sqrt(hook)), (On(1 + .06f * hook, .0016f + .0008f * hook), .00065f * w, .0008f * w * Sqrt(hook)), (On(1 + .17f * hook, .0012f), .0003f * w, .0004f * w), (On(1 + .19f * hook, .0002f), .0001f, .0001f)],
                Pick(8, 5, 4), Pick(8, 5, 3), Coat.Horn, _near + bone, .8f);
        }
    }
}
