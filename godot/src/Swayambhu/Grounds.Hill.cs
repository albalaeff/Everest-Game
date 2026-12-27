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

    // Preserve the order and dimensions of the climbing trees. Their trunks and primary
    // boughs are also the troop's map. The smaller chilaune grows along the stair.
    private readonly record struct Growth(float High, float Spread, float Thick, int Boughs, float Bare,
        Stuff Sprig, string Leaf, string Bark, float Lift, int Tile = 0);
    private static readonly Growth[] Kinds =
    [
        new(12.5f, 4.3f, .30f, 8, .34f, Stuff.Leaf, "b0bf9b", "d6c3b9", .58f, 2), // Chilaune (Schima wallichii)
        new(9.8f, 5.6f, .46f, 9, .22f, Stuff.Pipal, "c4ccad", "eff5ff", -.26f), // Pipal (Ficus religiosa)
        new(14.5f, 3.5f, .25f, 9, .40f, Stuff.Chir, "b1c6ae", "d3a48b", .06f), // Chir pine (Pinus roxburghii)
        new(10.8f, 3.9f, .26f, 7, .28f, Stuff.Leaf, "b6beaa", "d7d3c9", .24f), // Katus (Castanopsis indica)
        new(4.2f, 1.9f, .09f, 6, .18f, Stuff.Leaf, "c9cb9b", "dbcec3", .72f, 2)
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
            _f.Many(_f.Once(() => Bole(k, 12, true)), places[k], near);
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

    // Alternating side shoots. Both the wood and the leaves use these same joints,
    // including when the narrow twigs drop out at middle distance.
    private static (Vector3 Joint, Vector3 Tip) Shoot(Growth g, Vector3[] b, int i, int side)
    {
        var outwards = (b[i + 1] - b[i]).Normalized();
        var across = outwards.Cross(Vector3.Up).Normalized() * side;
        float variation = Sin(b[i].X * 3 + b[i].Z + side * 1.7f);
        float length = g.Spread * (.29f - .028f * i) * (1 + .19f * variation);
        var joint = b[i] + (outwards * .32f + across * .56f + Vector3.Up * (.10f + .21f * variation)) * length;
        var tip = joint + (outwards * .42f + across * .47f + Vector3.Up * (.15f + .55f * g.Lift)) * length;
        return (joint, tip);
    }

    private void Bole(int kind, int sides, bool twigs)
    {
        var g = Kinds[kind];
        var (trunk, boughs) = Grow(kind);
        var old = _f.Tint;
        _f.Tint = new Color(g.Bark);
        // Continue the fluted root collar beneath the downhill edge. This is a
        // skirt on the instanced mesh only, never an extra solid beside the stair.
        for (int i = -1; i + 1 < trunk.Length; i++)
        {
            float t0 = Max(0, i) / (trunk.Length - 1f), t1 = (i + 1) / (trunk.Length - 1f);
            for (int k = 0; k < sides; k++)
            {
                (Vector3 P, Vector3 N, Vector2 U, Color C) Ring(int at, float t, int s)
                {
                    float angle = Tau * s / sides, fold = Sin(5 * angle + kind) * .12f + Sin(3 * angle + 1) * .09f;
                    var centre = at < 0 ? trunk[0] - Vector3.Up * 1.3f : trunk[at];
                    var normal = new Vector3(Sin(angle), 0, Cos(angle));
                    var p = centre + normal * Thick(kind, t) * (1 + fold * Exp(-t * 11));
                    float light = 1 - (.23f - fold * .6f) * Exp(-t * 12);
                    return (p, normal, new(angle * g.Thick, -p.Y), new(light, light, light, light));
                }
                var a = Ring(i, t0, k);
                var b = Ring(i, t0, k + 1);
                var c = Ring(i + 1, t1, k + 1);
                var d = Ring(i + 1, t1, k);
                _f.Tri(Stuff.Bark, a.P, b.P, c.P, a.N, b.N, c.N, a.U, b.U, c.U, a.C, b.C, c.C);
                _f.Tri(Stuff.Bark, a.P, c.P, d.P, a.N, c.N, d.N, a.U, c.U, d.U, a.C, c.C, d.C);
            }
        }
        foreach (var b in boughs)
        {
            _f.Tube(Stuff.Bark, twigs ? b : [b[0], b[3], b[6]], g.Thick * .34f, twigs ? 6 : 4, .012f);
            if (!twigs) continue;
            for (int i = 2; i < 6; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    var (joint, tip) = Shoot(g, b, i, s);
                    _f.Tube(Stuff.Bark, [b[i], joint, tip], g.Thick * (.15f - .017f * i), 4, .004f);
                }
        }
        _f.Tint = old;
    }

    // Use the same forks at all three distances. Only the near sprays need the
    // individual attachment points, curved tips and fine shadows between shoots.
    private void Canopy(int kind, float card)
    {
        var g = Kinds[kind];
        var (trunk, boughs) = Grow(kind);
        var dice = new Random(kind * 31 + 8);
        float R(float a, float b) => a + (b - a) * dice.NextSingle();
        var tint = new Color(g.Leaf);
        var middle = trunk[6];
        bool near = card < 1.5f, distant = card > 3;
        float width = (kind == 4 ? .47f : .76f) * card;
        // Broad groups at a distance straddle the same point as the smaller shoots.
        void Fan(Vector3 joint, Vector3 tip, bool lateral)
        {
            var axis = (tip - joint).Normalized();
            var side = axis.Cross(Vector3.Up).Normalized();
            if (side.LengthSquared() < .1f) side = Vector3.Right;
            var rise = side.Cross(axis);
            float angle = R(0, Tau);
            int count = distant ? 1 : !near ? 3 : lateral ? 10 : 6;
            for (int j = 0; j < count; j++)
            {
                float a = angle + j * 2.4f;
                var away = side * Cos(a) + rise * Sin(a);
                float span = j == 0 ? .1f : R(.67f, 1.42f);
                var aim = (axis * .69f + away * span + Vector3.Up * g.Lift).Normalized();
                // Pine tips rise from flatter shelves, fig leaves hang below a spreading limb.
                if (g.Sprig == Stuff.Chir)
                    aim = new Vector3(aim.X, .38f * aim.Y + .16f, aim.Z).Normalized();
                var across = aim.Cross(away + side * R(-.65f, .65f) + rise * R(-.65f, .65f)).Normalized();
                var stem = joint.Lerp(tip, j < 3 ? 1 : R(.06f, .94f));
                float length = width * R(.80f, 1.15f);
                if (!near) stem -= aim * length * .36f;
                var radial = stem + aim * length * .55f - middle;
                var normal = (radial.Normalized() + aim * .32f + Vector3.Up * .46f).Normalized();
                float open = Mathf.SmoothStep(.12f, 1, radial.Length() / g.Spread)
                    * Mathf.Lerp(.50f, 1, Mathf.SmoothStep(-.3f, .5f, radial.Y / g.Spread));
                float tone = R(.85f, 1.12f);
                Color c = new(tint.R * tone * R(.94f, 1.10f), tint.G * tone, tint.B * tone * R(.88f, 1), .4f + .6f * open);
                Card(g, stem, across * length * .5f, aim * length, normal, c, dice.Next(2) == 0, near && j == 0);
            }
        }
        foreach (var b in boughs)
            for (int i = 2; i < 6; i++)
            {
                Fan(b[i], b[i + 1], false);
                if (distant) continue;
                for (int s = -1; s <= 1; s += 2)
                {
                    var (joint, tip) = Shoot(g, b, i, s);
                    Fan(joint, tip, true);
                }
            }
        Fan(trunk[^2], trunk[^1], true);
    }

    private void Card(Growth g, Vector3 stem, Vector3 across, Vector3 reach, Vector3 normal, Color tint, bool flip, bool curve)
    {
        // Atlas sprigs are painted from the bottom up, generated sprigs from V=0.
        Vector2 U(float x, float y) => g.Sprig == Stuff.Leaf
            ? new(g.Tile % 2 * .5f + .003f + .494f * x, g.Tile / 2 * .5f + .497f - .494f * y)
            : new(x, y);
        if (flip) across = -across;
        void Strip(Vector3 a, Vector3 b, float low, float high)
        {
            var left = (normal - across * .42f).Normalized();
            var right = (normal + across * .42f).Normalized();
            _f.Tri(g.Sprig, a - across, a + across, b + across, left, right, right,
                U(0, low), U(1, low), U(1, high), tint, tint, tint);
            _f.Tri(g.Sprig, a - across, b + across, b - across, left, right, left,
                U(0, low), U(1, high), U(0, high), tint, tint, tint);
        }
        if (!curve) Strip(stem, stem + reach, 0, 1);
        else
        {
            var shoulder = stem + reach * .55f + Vector3.Up * reach.Length() * .105f;
            Strip(stem, shoulder, 0, .55f);
            Strip(shoulder, stem + reach, .55f, 1);
        }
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
