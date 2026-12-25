using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Swayambhu;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

/// <summary>A tree to climb: its trunk from the ground up, and the boughs one can walk out on, all in world places.</summary>
internal sealed record Tree(Vector3[] Trunk, float Radius, Vector3[][] Boughs, float BoughRadius);

/// <summary>The wooded slopes round the platform and beside the stair.</summary>
internal sealed partial class Grounds
{
    internal readonly List<Tree> Trees = [];
    /// <summary>The middle and the radius of the disc of ground that is made here; beyond it lies the valley (Panorama).</summary>
    internal static readonly Vector2 HillMiddle = new(85, -10);
    internal const float HillReach = 340;

    private static float Mix(float x, float z) => (Sin(x * .137f + 2 * Sin(z * .071f)) + Sin(z * .113f + 1.7f * Sin(x * .059f) + 1)) * .25f + .5f;

    private static float Clear(Vector2 p) => Min(Min(Abs(HillPlan.Beside(N(p)).Off) - Half, HillPlan.Outside(HillPlan.Platform, N(p))), HillPlan.Terrace(N(p)));

    private void Slopes()
    {
        const float coarse = 8;
        const int fine = 4;
        int first = Mathf.FloorToInt((HillMiddle.X - HillReach) / coarse), firstZ = Mathf.FloorToInt((HillMiddle.Y - HillReach) / coarse), n = (int)(2 * HillReach / coarse) + 2;
        bool Inside(int i, int k) => (new Vector2(first + i + .5f, firstZ + k + .5f) * coarse).DistanceTo(HillMiddle) < HillReach;
        bool Fine(int i, int k) => Clear(new Vector2(first + i + .5f, firstZ + k + .5f) * coarse) is < 24 and > -14;
        var heights = new Dictionary<(int, int), float>();
        // Heights are kept by fine steps, and each corner is worked out once.
        float High(int x, int z)
        {
            if (heights.TryGetValue((x, z), out float y)) return y;
            var p = new Vector2(x, z) * (coarse / fine);
            y = HillPlan.Ground(N(p));
            if (Abs(HillPlan.Beside(N(p)).Off) < Half - .4f && HillPlan.Outside(HillPlan.Platform, N(p)) > 0) y -= .9f;
            return heights[(x, z)] = y;
        }
        Vector3 Normal(float x, float z)
        {
            const float e = 1.6f;
            float G(float a, float b) => HillPlan.Ground(new(a, b));
            return new Vector3(G(x - e, z) - G(x + e, z), 2 * e, G(x, z - e) - G(x, z + e)).Normalized();
        }
        var normals = new Dictionary<(int, int), Vector3>();
        for (int i = 0; i < n; i++)
            for (int k = 0; k < n; k++)
            {
                if (!Inside(i, k)) continue;
                var middle = new Vector2(first + i + .5f, firstZ + k + .5f) * coarse;
                if (HillPlan.Outside(HillPlan.Platform, N(middle)) < -14) continue;
                bool small = Fine(i, k);
                int step = small ? 1 : fine, x0 = (first + i) * fine, z0 = (firstZ + k) * fine;
                // Beside a coarse square the fine edge keeps to the coarse one's straight line, so that no crack opens.
                bool west = small && !Fine(i - 1, k), east = small && !Fine(i + 1, k), north = small && !Fine(i, k - 1), south = small && !Fine(i, k + 1);
                (Vector3 P, Vector3 Out, Color Tint) Corner(int a, int b)
                {
                    int x = x0 + a, z = z0 + b;
                    float y = High(x, z);
                    if ((a == 0 && west || a == fine && east) && b is > 0 and < fine) y = Mathf.Lerp(High(x, z0), High(x, z0 + fine), (float)b / fine);
                    if ((b == 0 && north || b == fine && south) && a is > 0 and < fine) y = Mathf.Lerp(High(x0, z), High(x0 + fine, z), (float)a / fine);
                    var p = new Vector2(x, z) * (coarse / fine);
                    if (!normals.TryGetValue((x, z), out var o)) normals[(x, z)] = o = Normal(p.X, p.Y);
                    float clear = Clear(p), green = Mix(p.X, p.Y);
                    // Worn bare beside the stair and the walls, dark with leaf mould under the trees.
                    float dark = Mathf.SmoothStep(1, 9, clear);
                    return (new(p.X, y, p.Y), o, new(Mathf.Lerp(1.06f, .78f + .1f * green, dark), Mathf.Lerp(1, .82f + .12f * green, dark), Mathf.Lerp(.95f, .72f, dark), Mathf.Lerp(1, .66f, dark)));
                }
                _f.With(() =>
                {
                    for (int a = 0; a < fine; a += step)
                        for (int b = 0; b < fine; b += step)
                        {
                            var (p, np, tp) = Corner(a, b);
                            var (q, nq, tq) = Corner(a + step, b);
                            var (r, nr, tr) = Corner(a + step, b + step);
                            var (s, ns, ts) = Corner(a, b + step);
                            static Vector2 U(Vector3 v) => new(v.X, v.Z);
                            _f.Tri(Stuff.Earth, p, q, r, np, nq, nr, U(p), U(q), U(r), tp, tq, tr);
                            _f.Tri(Stuff.Earth, p, r, s, np, nr, ns, U(p), U(r), U(s), tp, tr, ts);
                        }
                }, solid: small);
            }
        Wood();
    }

    // How a kind of tree grows: its height, how far its crown spreads, how thick the trunk is, how many boughs, which sprig it wears.
    private readonly record struct Growth(float High, float Spread, float Thick, int Boughs, int Sprig, string Leaf, float Bare);
    private static readonly Growth[] Kinds =
    [
        new(12.5f, 4.3f, .30f, 8, 0, "a9b592", .34f), new(9.8f, 5.6f, .46f, 9, 1, "b1b893", .22f), new(14.5f, 3.5f, .25f, 9, 2, "9dab8a", .40f), new(10.8f, 3.9f, .26f, 7, 2, "b0b48e", .28f), new(4.2f, 1.9f, .09f, 6, 0, "adb78f", .18f)
    ];

    private void Wood()
    {
        const int near = 60, middle = 170;
        var places = new List<Transform3D>[Kinds.Length];
        var grown = new (Vector3[] Trunk, Vector3[][] Boughs)[Kinds.Length];
        for (int i = 0; i < places.Length; i++) { places[i] = []; grown[i] = Grow(i); }
        var dice = new Random(27714);
        float R(float a, float b) => a + (b - a) * dice.NextSingle();
        // A jittered grid, closer beside the stair.
        void Plant(float cell, Func<float, bool> here)
        {
            for (float x = HillMiddle.X - HillReach; x < HillMiddle.X + HillReach; x += cell)
                for (float z = HillMiddle.Y - HillReach; z < HillMiddle.Y + HillReach; z += cell)
                {
                    var p = new Vector2(x + R(0, cell), z + R(0, cell));
                    float clear = Clear(p), roll = R(0, 1), size = R(.78f, 1.18f), turn = R(0, Tau);
                    int kind = dice.Next(10) switch { < 3 => 0, < 5 => 1, < 7 => 2, < 9 => 3, _ => 4 };
                    if (p.DistanceTo(HillMiddle) > HillReach - 4 || !here(clear) || p.X > 288 && p.X < 420) continue;
                    if (clear < 5.5f) kind = 4;
                    if (clear < 2.2f || roll > .72f + .5f * Mix(p.X * 1.7f, p.Y * 1.7f)) continue;
                    float y = HillPlan.Ground(N(p)) - .12f;
                    var pose = new Transform3D(new Basis(Vector3.Up, turn) * Basis.FromScale(Vector3.One * size), new(p.X, y, p.Y));
                    places[kind].Add(pose);
                    if (kind == 4 || clear > 13) continue;
                    var (trunk, boughs) = grown[kind];
                    float thick = Kinds[kind].Thick * size;
                    _f.In(pose, () =>
                    {
                        // The trunk stops a walker and can be climbed.
                        for (int i = 0; i + 1 < trunk.Length; i++)
                            for (int k = 0; k < 8; k++)
                            {
                                Vector3 C(int at, int s) => trunk[at] + new Vector3(Sin(s * Tau / 8), 0, Cos(s * Tau / 8)) * Thick(kind, at / (trunk.Length - 1f));
                                _f.Hull(C(i, k), C(i, k + 1), C(i + 1, k + 1));
                                _f.Hull(C(i, k), C(i + 1, k + 1), C(i + 1, k));
                            }
                    });
                    Trees.Add(new([.. trunk.Select(v => pose * v)], thick, [.. boughs.Select(b => (Vector3[])[.. b.Select(v => pose * v)])], thick * .30f));
                }
        }
        Plant(6.6f, c => c < 30);
        Plant(8.6f, c => c >= 30);
        for (int kind = 0; kind < Kinds.Length; kind++)
        {
            int k = kind;
            _f.Many(_f.Once(() => Bole(k, 9, true)), places[k], near);
            _f.Many(_f.Once(() => Canopy(k, 1)), places[k], near);
            _f.Many(_f.Once(() => { Bole(k, 5, false); Canopy(k, 2.1f); }), places[k], middle, from: near);
            _f.Many(_f.Once(() => Canopy(k, 3.9f)), places[k], 0, false, middle);
        }
        // Ferns and seedlings where the light reaches the ground.
        var fern = _f.Once(() => { _f.Solid = false; Fern(); });
        var ferns = new List<Transform3D>();
        for (int i = 0; i < 9000; i++)
        {
            float along = R(4, HillPlan.Length - 2), off = (Half + Wall + .35f + 9 * Pow(R(0, 1), 1.8f)) * (dice.Next(2) * 2 - 1), size = R(.45f, 1.15f), turn = R(0, Tau), roll = R(0, 1);
            var (at, _, square) = HillPlan.Line(along);
            var p = V(at + square * off);
            if (HillPlan.Outside(HillPlan.Platform, N(p)) < 1 || HillPlan.Terrace(N(p)) < .6f || p.X > 286 || roll > .25f + .7f * Mix(p.X * 2.6f, p.Y * 2.6f)) continue;
            ferns.Add(new(new Basis(Vector3.Up, turn) * Basis.FromScale(Vector3.One * size), new(p.X, HillPlan.Ground(N(p)) - .03f, p.Y)));
        }
        _f.Many(fern, ferns, 46, false);
    }

    private static float Thick(int kind, float t) => Kinds[kind].Thick * (1 - .72f * t) * (1 + .7f * Exp(-t * 26));

    // Where the trunk and the boughs of a kind go. Every tree of the kind shares them, turned and scaled.
    private static (Vector3[] Trunk, Vector3[][] Boughs) Grow(int kind)
    {
        var g = Kinds[kind];
        var dice = new Random(kind * 97 + 3);
        float R(float a, float b) => a + (b - a) * dice.NextSingle();
        const int parts = 9;
        float bend = R(0, Tau), lean = R(.03f, .07f) * g.High;
        var trunk = new Vector3[parts + 1];
        for (int i = 0; i <= parts; i++)
        {
            float t = i / (float)parts;
            trunk[i] = new(Sin(bend) * lean * t * t + .12f * Sin(t * 7 + bend), t * g.High * .86f, Cos(bend) * lean * t * t + .10f * Sin(t * 5.3f));
        }
        Vector3 On(float t) { float f = Min(t * parts, parts - .001f); return trunk[(int)f].Lerp(trunk[(int)f + 1], f - (int)f); }
        var boughs = new Vector3[g.Boughs][];
        for (int i = 0; i < g.Boughs; i++)
        {
            float t = Mathf.Lerp(g.Bare + .04f, .93f, i / (g.Boughs - 1f)), way = i * 2.4f + R(-.3f, .3f) + bend;
            // The widest boughs start a third of the way up the crown.
            float reach = g.Spread * R(.82f, 1.05f) * (1 - .62f * Pow(Max(0, (t - g.Bare) / (1 - g.Bare) - .22f) / .78f, 1.6f)), rise = reach * R(.28f, .52f);
            var from = On(t);
            var line = new Vector3[7];
            for (int k = 0; k < 7; k++)
            {
                float s = k / 6f;
                line[k] = from + new Vector3(Sin(way + .22f * s) * reach * s, rise * (1.35f * s - .5f * s * s), Cos(way + .22f * s) * reach * s);
            }
            boughs[i] = line;
        }
        return (trunk, boughs);
    }

    private void Bole(int kind, int sides, bool twigs)
    {
        var g = Kinds[kind];
        var (trunk, boughs) = Grow(kind);
        _f.Tint = new Color(.92f, .90f, .86f);
        for (int i = 0; i + 1 < trunk.Length; i++)
        {
            float t0 = i / (trunk.Length - 1f), t1 = (i + 1) / (trunk.Length - 1f);
            for (int k = 0; k < sides; k++)
            {
                // Buttresses at the foot make the trunk uneven.
                Vector3 Way(int s) { float a = Tau * s / sides; return new(Sin(a), 0, Cos(a)); }
                Vector3 C(int at, float t, int s) => trunk[at] + Way(s) * Thick(kind, t) * (1 + .16f * Sin(3 * Tau * s / sides + 1) * Exp(-t * 9));
                float round = Tau * Kinds[kind].Thick;
                Vector2 U(int s, float y) => new(s * round / sides, -y);
                _f.Tri(Stuff.Bark, C(i, t0, k), C(i, t0, k + 1), C(i + 1, t1, k + 1), Way(k), Way(k + 1), Way(k + 1), U(k, trunk[i].Y), U(k + 1, trunk[i].Y), U(k + 1, trunk[i + 1].Y), Colors.White, Colors.White, Colors.White);
                _f.Tri(Stuff.Bark, C(i, t0, k), C(i + 1, t1, k + 1), C(i + 1, t1, k), Way(k), Way(k + 1), Way(k), U(k, trunk[i].Y), U(k + 1, trunk[i + 1].Y), U(k, trunk[i + 1].Y), Colors.White, Colors.White, Colors.White);
            }
        }
        foreach (var b in boughs)
        {
            _f.Tube(Stuff.Bark, twigs ? b : [b[0], b[3], b[6]], g.Thick * .34f, twigs ? 6 : 4, .012f);
            if (!twigs) continue;
            for (int i = 2; i < 6; i++)
                foreach (int s in new[] { -1, 1 })
                {
                    var d = (b[i + 1] - b[i]).Normalized();
                    var side = d.Cross(Vector3.Up).Normalized() * s;
                    float l = g.Spread * .24f * (1 - i * .08f);
                    _f.Tube(Stuff.Bark, [b[i], b[i] + (d * .6f + side * .8f + Vector3.Up * .22f) * l * .5f, b[i] + (d * .7f + side + Vector3.Up * .5f) * l], g.Thick * .11f, 4, .006f);
                }
        }
    }

    // Leaf cards in clumps along the outer part of the boughs. Fewer and larger for the far trees, over the same crown.
    private void Canopy(int kind, float card)
    {
        var g = Kinds[kind];
        var (_, boughs) = Grow(kind);
        var dice = new Random(kind * 31 + 8);
        float R(float a, float b) => a + (b - a) * dice.NextSingle();
        var clumps = new List<(Vector3 At, float Size)>();
        foreach (var b in boughs)
            foreach (var (t, size) in new[] { (2.6f, .26f), (3.7f, .33f), (4.9f, .34f), (6f, .30f) })
                foreach (int s in new[] { -1, 0, 1 })
                {
                    int i = Math.Min(5, (int)t);
                    var d = (b[i + 1] - b[i]).Normalized();
                    clumps.Add((b[i].Lerp(b[i + 1], t - i) + d.Cross(Vector3.Up).Normalized() * s * g.Spread * .24f + Vector3.Up * (s == 0 ? .25f : .1f) * g.Spread * .4f, g.Spread * size * .72f));
                }
        var middle = Vector3.Zero;
        foreach (var (at, _) in clumps) middle += at / clumps.Count;
        float far = clumps.Max(c => c.At.DistanceTo(middle));
        float wide = card * (kind == 4 ? .48f : .72f);
        int each = card < 1.5f ? 11 : card < 3 ? 3 : 1;
        if (card > 3) clumps = [.. clumps.Where((_, i) => i % 3 == 1)];
        var tint = new Color(g.Leaf);
        foreach (var (at, size) in clumps)
            for (int i = 0; i < each; i++)
            {
                var way = new Vector3(R(-1, 1), R(-.7f, 1), R(-1, 1)).Normalized();
                var p = at + way * size * R(.35f, 1);
                var out_ = ((p - middle).Normalized() * 1.2f + way * .55f + Vector3.Up * .45f).Normalized();
                // A card lies across the way out, its stem inward, tilted at random.
                var y = (way + Vector3.Up * R(-.2f, .7f) + new Vector3(R(-.5f, .5f), 0, R(-.5f, .5f))).Normalized();
                var x = y.Cross(out_ + new Vector3(R(-.6f, .6f), R(-.6f, .6f), R(-.6f, .6f))).Normalized();
                float w = wide * R(.75f, 1.15f), deep = Mathf.SmoothStep(.25f, 1, p.DistanceTo(middle) / far) * Mathf.Lerp(.55f, 1, Mathf.SmoothStep(-.5f, .5f, (p.Y - middle.Y) / far));
                float tone = R(.82f, 1.14f);
                Color c = new(tint.R * tone * R(.95f, 1.08f), tint.G * tone, tint.B * tone * R(.85f, 1), Mathf.Lerp(.35f, 1, deep));
                Card(p, x, y, w, g.Sprig, out_, c, dice.Next(2) == 0);
            }
    }

    private void Card(Vector3 stem, Vector3 x, Vector3 y, float size, int sprig, Vector3 out_, Color tint, bool flip)
    {
        float u = sprig % 2 * .5f, v = sprig / 2 * .5f, s = size / 2;
        Vector3 a = stem - x * s - y * s * .4f, b = stem + x * s - y * s * .4f, c = b + y * size, d = a + y * size;
        float l = flip ? u + .497f : u + .003f, r = flip ? u + .003f : u + .497f;
        Vector2 ua = new(l, v + .497f), ub = new(r, v + .497f), uc = new(r, v + .003f), ud = new(l, v + .003f);
        _f.Tri(Stuff.Leaf, a, b, c, out_, out_, out_, ua, ub, uc, tint, tint, tint);
        _f.Tri(Stuff.Leaf, a, c, d, out_, out_, out_, ua, uc, ud, tint, tint, tint);
    }

    // Nine fronds from one root, each a card bent once.
    private void Fern()
    {
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.4f, tip = .55f + i % 3 * .12f;
            Vector3 out_ = new(Sin(a), 0, Cos(a)), x = new Vector3(Cos(a), 0, -Sin(a)) * .17f;
            Vector3 p0 = out_ * .03f, p1 = out_ * tip * .5f + Vector3.Up * (.42f - i * .02f), p2 = out_ * tip + Vector3.Up * (.36f - i * .03f);
            Color dark = new(.55f, .60f, .42f, .35f), light = new(.70f, .76f, .52f, 1);
            Vector3 n0 = (out_ + Vector3.Up * 1.5f).Normalized();
            void Leaf(Vector3 q0, Vector3 q1, float v0, float v1, Color c0, Color c1)
            {
                Vector2 U(float s, float v) => new(.5f + .25f + s * .245f, .5f + .5f * v);
                _f.Tri(Stuff.Leaf, q0 - x, q0 + x, q1 + x, n0, n0, n0, U(-1, v0), U(1, v0), U(1, v1), c0, c0, c1);
                _f.Tri(Stuff.Leaf, q0 - x, q1 + x, q1 - x, n0, n0, n0, U(-1, v0), U(1, v1), U(-1, v1), c0, c1, c1);
            }
            Leaf(p0, p1, .99f, .5f, dark, light);
            Leaf(p1, p2, .5f, .01f, light, light);
        }
    }
}
