using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Swayambhu;
using Everest.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

/// <summary>The hilltop itself: its paving, the wall that holds it up with the toothed balustrade, and the brick houses at its edge.</summary>
internal sealed partial class Grounds
{
    /// <summary>The top of the balustrade round the platform, and how far in from the edge its flat part lies.</summary>
    private const float ParapetHigh = .66f, ParapetIn = .20f;

    private static readonly Vector2[] Rim = [.. HillPlan.Platform.Select(V)];

    // The stair's own ground, cut out of the paving.
    private static Vector2[] StairHead()
    {
        float a = HillPlan.Length - 4;
        Vector2 P(float s, float left) { var (at, _, square) = HillPlan.Line(s); return V(at + square * left); }
        return [P(a, -Half), P(a, Half), P(HillPlan.Length, Half), P(HillPlan.Length, -Half)];
    }

    private void Paved()
    {
        const float cell = 1.4f;
        var whole = Geometry2D.ClipPolygons(Rim, StairHead()).Where(p => !Geometry2D.IsPolygonClockwise(p)).OrderByDescending(p => p.Length).First();
        var taken = _taken.Select(t => (Line: (System.Numerics.Vector2[])[.. t.Select(N)], Box: Bounds(t).Grow(1))).ToList();
        float Open(Vector2 p)
        {
            float near = 9;
            foreach (var (line, box) in taken)
                if (box.HasPoint(p)) near = Min(near, HillPlan.Outside(line, N(p)));
            near = Min(near, -HillPlan.Outside(HillPlan.Platform, N(p)) - .35f);
            return Mathf.Lerp(.42f, 1, Mathf.SmoothStep(-.1f, .85f, near));
        }
        var seen = new Dictionary<Vector2, float>();
        Color Shade(Vector2 p)
        {
            var key = p.Snapped(.01f);
            if (!seen.TryGetValue(key, out float open)) seen[key] = open = Open(p);
            // The ring round the dome is walked on most and swept each morning.
            float kora = Mathf.SmoothStep(3.4f, 1.2f, Abs(p.DistanceTo(Centre) - (HillPlan.KoraInner + HillPlan.KoraOuter) / 2));
            return new Color(1, 1, 1) with { R = .92f + .12f * kora, G = .92f + .11f * kora, B = .92f + .09f * kora, A = open };
        }
        var around = Bounds(Rim);
        var head = V(HillPlan.Way[^1]);
        for (float x = around.Position.X; x < around.End.X; x += cell)
            for (float z = around.Position.Y; z < around.End.Y; z += cell)
            {
                Vector2[] square = [new(x, z), new(x + cell, z), new(x + cell, z + cell), new(x, z + cell)];
                float deep = HillPlan.Outside(HillPlan.Platform, N(square[0] + new Vector2(cell, cell) / 2));
                if (deep > cell) continue;
                if (square[0].DistanceTo(Centre) < 10) continue;
                bool inner = deep < -cell && square[0].DistanceTo(head) > 8;
                var pieces = inner ? [square] : Geometry2D.IntersectPolygons(square, whole);
                foreach (var piece in pieces)
                {
                    var index = Geometry2D.TriangulatePolygon(piece);
                    for (int i = 0; i < index.Length; i += 3)
                    {
                        Vector2 a = piece[index[i]], b = piece[index[i + 1]], c = piece[index[i + 2]];
                        _f.Tri(Stuff.Paving, new(a.X, 0, a.Y), new(b.X, 0, b.Y), new(c.X, 0, c.Y), Vector3.Up, Vector3.Up, Vector3.Up, a, b, c, Shade(a), Shade(b), Shade(c));
                    }
                }
            }
    }

    private static Rect2 Bounds(IEnumerable<Vector2> outline)
    {
        var all = outline.ToArray();
        var box = new Rect2(all[0], Vector2.Zero);
        foreach (var p in all) box = box.Expand(p);
        return box;
    }

    /// <summary>Points along a line of corners, no further apart than a step, and the way out at each, mitred at the corners.
    /// Out is to the right of the way along.</summary>
    private static List<(Vector2 At, Vector2 Out)> Along(IReadOnlyList<Vector2> corners, float step)
    {
        var all = new List<(Vector2, Vector2)>();
        Vector2 Right(int i) { var d = (corners[i + 1] - corners[i]).Normalized(); return new(-d.Y, d.X); }
        for (int i = 0; i + 1 < corners.Count; i++)
        {
            int n = Math.Max(1, (int)Ceiling(corners[i].DistanceTo(corners[i + 1]) / step));
            for (int k = 0; k < n; k++)
            {
                var o = Right(i);
                if (k == 0 && i > 0)
                {
                    var both = (o + Right(i - 1)).Normalized();
                    o = both / Max(.5f, both.Dot(o));
                }
                all.Add((corners[i].Lerp(corners[i + 1], (float)k / n), o));
            }
        }
        all.Add((corners[^1], Right(corners.Count - 2)));
        return all;
    }

    /// <summary>A long thing with one section all the way. The section's points go round it, each so far out and up.</summary>
    private void Run(Stuff stuff, List<(Vector2 At, Vector2 Out)> way, Func<int, Vector2[]> section, float foot = 1)
    {
        for (int i = 0; i + 1 < way.Count; i++)
        {
            Vector2[] a = section(i), b = section(i + 1);
            for (int k = 0; k + 1 < a.Length; k++)
            {
                Vector3 P(int j, Vector2 s) => new(way[j].At.X + way[j].Out.X * s.X, s.Y, way[j].At.Y + way[j].Out.Y * s.X);
                var o = way[i].Out;
                // Going round the section, its outer side is on the left of the way.
                var d = a[k + 1] - a[k];
                var facing = new Vector3(o.X * d.Y, -d.X, o.Y * d.Y);
                _f.Quad(stuff, P(i, a[k]), P(i + 1, b[k]), P(i + 1, b[k + 1]), P(i, a[k + 1]), facing, foot);
            }
        }
    }

    // A wall of rough stone up to six metres high holds the platform. On it stands a balustrade with white teeth, where the
    // monkeys sit in rows to watch who comes up.
    private void Edge()
    {
        // Out is away from the hill when one goes round it the other way about.
        Vector2[] corners = [.. Rim.Reverse()];
        bool right = HillPlan.Outside(HillPlan.Platform, N(corners[3].Lerp(corners[4], .5f) + Along([corners[3], corners[4]], 99)[0].Out)) > 0;
        if (!right) corners = Rim;
        var way = Along(corners, 1.5f);
        float Low(int i) => HillPlan.Ground(N(way[i].At + way[i].Out * .9f)) - .7f;
        Run(Stuff.Masonry, way, i => [new(.42f, Low(i)), new(.06f, -.26f)], .7f);
        Run(Stuff.Hewn, way, _ => [new(.06f, -.26f), new(.15f, -.26f), new(.15f, -.04f), new(.12f, 0), new(.03f, 0)]);
        Run(Stuff.Lime, way, _ => [new(.03f, 0), new(.03f, ParapetHigh - .09f)], .6f);
        Run(Stuff.Hewn, way, _ => [new(.03f, ParapetHigh - .09f), new(.07f, ParapetHigh - .09f), new(.07f, ParapetHigh - .015f), new(.055f, ParapetHigh), new(-.375f, ParapetHigh), new(-.39f, ParapetHigh - .015f), new(-.39f, ParapetHigh - .09f), new(-.35f, ParapetHigh - .09f)]);
        Run(Stuff.Lime, way, _ => [new(-.35f, ParapetHigh - .09f), new(-.35f, 0)], .6f);
        var tooth = _f.Once(() =>
        {
            const float w = .165f, h = .24f, d = .055f;
            Vector3[] near = [new(-w, 0, d), new(w, 0, d), new(0, h, d * .7f)], far = [new(-w, 0, -d), new(w, 0, -d), new(0, h, -d * .7f)];
            _f.Quad(Stuff.Lime, near[0], near[1], near[2], near[2], Vector3.Back, .8f);
            _f.Quad(Stuff.Lime, far[0], far[1], far[2], far[2], Vector3.Forward, .8f);
            _f.Quad(Stuff.Lime, near[1], far[1], far[2], near[2], new(1, .7f, 0), .8f);
            _f.Quad(Stuff.Lime, near[0], far[0], far[2], near[2], new(-1, .7f, 0), .8f);
        });
        var teeth = new List<Transform3D>();
        for (int i = 0; i + 1 < corners.Length; i++)
        {
            Vector2 a = corners[i], b = corners[i + 1], d = (b - a).Normalized(), o = new(-d.Y, d.X);
            float length = a.DistanceTo(b);
            int n = (int)((length - .1f) / .36f);
            for (int k = 0; k < n; k++)
            {
                var p = a + d * (length * (k + .5f) / n) - o * .015f;
                teeth.Add(new(new Basis(Vector3.Up, Atan2(o.X, o.Y) + Roll(-.03f, .03f)) * Basis.FromScale(new(1, Roll(.92f, 1.06f), 1)), new(p.X, ParapetHigh - .004f, p.Y)));
            }
            // Something that holds a hand or a foot where the teeth are.
            Vector3 q0 = new(a.X - o.X * .015f, ParapetHigh, a.Y - o.Y * .015f), q1 = new(b.X - o.X * .015f, ParapetHigh, b.Y - o.Y * .015f);
            _f.Hull(q0, q1, q1 + Vector3.Up * .12f);
            _f.Hull(q0, q1 + Vector3.Up * .12f, q0 + Vector3.Up * .12f);
        }
        _f.Many(tooth, teeth, 150);
        Lines.Add(new(LineKind.Ledge, [.. way.Select(w => new Vector3(w.At.X - w.Out.X * ParapetIn, ParapetHigh, w.At.Y - w.Out.Y * ParapetIn))], .15f));
        // Two stout pillars where the stair comes up, and two at its foot.
        foreach (float along in new[] { HillPlan.Length + .15f, HillPlan.Flights[0].From - .8f })
            foreach (int side in new[] { -1, 1 })
            {
                var p = On(along, side * (Half + .36f));
                p.Y = along > 9 ? 0 : HillPlan.Foot;
                var (_, up, _) = HillPlan.Line(along);
                _f.In(Forge.At(p.X, p.Y, p.Z, Atan2(up.X, up.Y)), () =>
                {
                    _f.Stone(Stuff.Hewn, new(0, -.3f, 0), new(.86f, .52f, .86f));
                    _f.Box(Stuff.Lime, new(0, .72f, 0), new(.66f, 1.0f, .66f), "yY", .7f);
                    _f.Stone(Stuff.Hewn, new(0, 1.22f, 0), new(.84f, .13f, .84f));
                });
                Perches.Add((p + Vector3.Up * 1.35f, Atan2(-up.X, -up.Y)));
                Pillars.Add((p + Vector3.Up * 1.35f, Atan2(-up.X, -up.Y)));
            }
    }

    /// <summary>The tops of the stair's four end pillars, and the way down from there.</summary>
    internal readonly List<(Vector3 At, float Yaw)> Pillars = [];

    // Families of keepers live on the hill in tall brick houses, with stalls of masks, bowls and beads below.
    private void Houses()
    {
        var mesh = new StreetMesh(_root, 60);
        var parts = new HouseParts(_root, 90, mesh.Grain);
        void House(float x, float z, float yaw, float wide, float deep, int storeys, int seed)
        {
            // The front is at (x, z) and looks along yaw.
            var back = new Vector2(-Sin(yaw), -Cos(yaw)) * deep / 2;
            Take(x + back.X, z + back.Y, wide + .2f, deep + .2f, yaw);
            string[] brick = ["a85c42", "b0674b", "95503a", "9d4937"], dark = ["4b2b23", "3a231c", "432219"];
            var plan = CityArchitecture.Plan(District.Swayambhu, seed, (int)z, wide) with { Wall = brick[seed % 4], Frame = dark[seed % 3], Style = Facade.Lattice, Top = Everest.Core.Kathmandu.Roof.Tile, Storeys = storeys, Bays = Math.Max(2, (int)(wide / 1.9f)), Recess = 0, Course = 2.45f, Opening = Opening.Lattice };
            new HouseKit(parts, mesh, plan, new(x, 0, z), wide, deep, yaw, false).Build(false);
        }
        // North of the great stupa, along the lane to the museum and the monasteries.
        House(5.6f, -30.6f, 0, 6.6f, 5.2f, 3, 11);
        House(12.3f, -30.6f, 0, 6.6f, 5.2f, 3, 12);
        House(18.9f, -29.8f, -.12f, 6.2f, 5.2f, 2, 13);
        House(-1.2f, -39.5f, 0, 6.4f, 5.6f, 3, 14);
        House(5.4f, -39.5f, 0, 6.4f, 5.6f, 4, 15);
        House(12, -39.5f, 0, 6.4f, 5.6f, 3, 16);
        House(12.4f, -51, PI, 6.6f, 5.6f, 3, 17);
        House(5.6f, -51, PI, 6.6f, 5.6f, 3, 18);
        House(-1.2f, -51, PI, 6.6f, 5.6f, 2, 19);
        House(-20.5f, -49.5f, PI / 2, 7, 5.6f, 3, 20);
        House(-20.5f, -57, PI / 2, 7, 5.6f, 3, 21);
        // South of it, over the view of the city.
        House(-8.6f, 30.6f, PI, 5.6f, 3.6f, 2, 22);
        parts.Flush();
        mesh.Flush();
        Stall(5.2f, -28.6f, 0, 0);
        Stall(9.4f, -28.6f, 0, 1);
        Stall(13.6f, -28.6f, 0, 2);
        Stall(18.4f, -27.9f, -.12f, 3);
        Stall(17.2f, 21.2f, -2.55f, 4);
        Stall(-1.2f, 28.8f, PI - .1f, 5);
    }

    // A souvenir stall: a table of brass bowls, malas and masks under a tarpaulin on four poles.
    private void Stall(float x, float z, float yaw, int kind)
    {
        Take(x, z, 3.3f, 1.5f, yaw);
        Color[] cloths = [new("2f5b86"), new("8d3a2c"), new("3f6b4a"), new("b48a3a"), new("6b3f6a"), new("4b5d6e")];
        _f.In(Forge.At(x, 0, z, yaw), () =>
        {
            _f.With(() => { foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) _f.Tube(Stuff.Wood, [new(sx * 1.55f, 0, sz * .7f), new(sx * 1.55f, sz > 0 ? 2.12f : 2.34f, sz * .7f)], .03f, 7); });
            _f.With(() =>
            {
                // The sheet sags between its poles and hangs over a little in front.
                const int n = 10;
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 P(int a, int b)
                        {
                            float u = a / (float)n * 2 - 1, v = b / 6f;
                            return new(u * 1.72f, Mathf.Lerp(2.36f, 2.10f, v) - .16f * (1 - u * u) * Sin(PI * Min(1, v * 1.1f)) - (v > .95f ? .12f + .03f * (a % 2) : 0), Mathf.Lerp(-.82f, .98f, v));
                        }
                        _f.Quad(Stuff.Cloth, P(i, k), P(i + 1, k), P(i + 1, k + 1), P(i, k + 1), new(0, 1, .2f));
                        _f.Quad(Stuff.Cloth, P(i, k) + Vector3.Down * .012f, P(i + 1, k) + Vector3.Down * .012f, P(i + 1, k + 1) + Vector3.Down * .012f, P(i, k + 1) + Vector3.Down * .012f, new(0, -1, -.2f));
                    }
            }, tint: cloths[kind]);
            _f.With(() => _f.Box(Stuff.Cloth, new(0, .40f, 0), new(2.9f, .80f, 1.0f), "y", .6f), tint: cloths[(kind + 2) % 6].Darkened(.15f));
            var dice = new Random(kind * 17 + 5);
            float R(float a, float b) => a + (b - a) * dice.NextSingle();
            _f.With(() =>
            {
                for (int i = 0; i < 26; i++)
                {
                    float px = -1.32f + i % 9 * .33f + R(-.05f, .05f), pz = -.34f + i / 9 * .32f + R(-.04f, .04f), s = R(.05f, .105f);
                    if ((i + kind) % 4 == 0)
                    {
                        // A little stupa or a covered pot in brass.
                        _f.Turn(Stuff.Gilt, new(px, .80f, pz), [new(s, 0), new(s * 1.05f, s * .3f), new(s * .9f, s * .9f), new(s * .35f, s * 1.3f), new(s * .3f, s * 1.6f), new(.002f, s * 2.5f)], 12, band: Band.Plain);
                    }
                    else
                    {
                        // A singing bowl.
                        _f.Turn(Stuff.Gilt, new(px, .80f, pz), [new(s * .55f, 0), new(s * .95f, s * .35f), new(s * 1.1f, s * .95f), new(s * 1.02f, s * .95f), new(s * .88f, s * .38f), new(.002f, s * .12f)], 14, band: Band.Plain);
                    }
                }
            }, solid: false, reach: 38);
            // Strings of beads and painted masks on the bar behind.
            _f.With(() =>
            {
                Color[] beads = [new("7a2b1f"), new("d9a53a"), new("2f6d74"), new("e8dcc0"), new("3b2a22"), new("a0402f")];
                for (int i = 0; i < 16; i++)
                {
                    float px = -1.4f + i * .187f, down = R(.42f, .62f);
                    int c = dice.Next(6);
                    _f.With(() => _f.Tube(Stuff.Paint, [new(px - .02f, 2.12f, -.62f), new(px - .06f, 2.12f - down * .6f, -.61f), new(px, 2.12f - down, -.60f), new(px + .06f, 2.12f - down * .6f, -.61f), new(px + .02f, 2.12f, -.62f)], .008f, 5), tint: beads[c]);
                }
                _f.Tube(Stuff.Wood, [new(-1.55f, 2.13f, -.64f), new(1.55f, 2.13f, -.64f)], .016f, 6);
            }, solid: false, reach: 38);
        });
        Counters.Add(Forge.At(x, .8f, z, yaw));
    }

    /// <summary>The tables of the souvenir stalls.</summary>
    internal readonly List<Transform3D> Counters = [];
}
