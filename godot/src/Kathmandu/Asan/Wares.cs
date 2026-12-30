using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Everything in Asan that is drawn piece by piece: the heaps, and what people pick up.</summary>
internal enum Good
{
    Tomato, Potato, Onion, Orange, Apple, Cauliflower, Cabbage, Radish, Carrot, Greens, Banana, Chilli, Garlic, Ginger,
    Eggplant, Bean, Cucumber, Lemon, Pumpkin, Coriander, Marigold,
    Packet, Bowl, Fold, Incense, Bangle, Momo, Lid, Kettle, Glass, Ladle, Rag, Stream, Tote, Paper, Phone, Strand,
    // A market crate, two empty ones in each other, and what a full one holds. All stand on their origin.
    Crate, Empties, Tomatoes, Potatoes, Onions, Cauliflowers, Oranges, Apples,
    // At the stupa: a prayer wheel for the hand, by its handle and what turns on it, and a burning taper.
    Mani, ManiHead, Taper
}

/// <summary>One thing that can be picked up. It lies at a place of its set, or in a hand, or is gone.</summary>
internal sealed class Ware(Good good, Transform3D at, Color tint, bool gone = false)
{
    internal readonly Good Good = good;
    internal readonly Color Tint = tint;
    internal readonly Transform3D Home = at;
    internal Transform3D At = at;
    internal bool Gone = gone, Held;
    /// <summary>Metres a second, once let go over a bag. Zero at rest.</summary>
    internal float Fall, Drop;
}

/// <summary>What one person works with: the things, and the places they are moved between.</summary>
internal sealed class Kit(Ware[] wares, Transform3D[] places)
{
    internal readonly Ware[] Wares = wares;
    internal readonly Transform3D[] Places = places;
    internal float WatchedUntil;
    internal int Submitted;
}

/// <summary>The shapes of the goods, modelled whole at three levels of detail, and the thousands of pieces
/// that lie in heaps. A piece is centred on where a palm closes round it.</summary>
internal static class Wares
{
    internal const int Levels = 3;
    // Metres from the eye at which each level ends. The heaps' plain cores carry on beyond.
    internal static readonly float[] Until = [6.5f, 13, 58];
    private static readonly Dictionary<(Good, int, int, bool), ArrayMesh> Made = [];

    /// <summary>Half the height of a piece as it lies, which is also how far a palm stays off its middle.</summary>
    internal static float Radius(Good good) => good switch
    {
        Good.Tomato => .031f, Good.Potato => .03f, Good.Onion => .034f, Good.Orange => .035f, Good.Apple => .036f, Good.Cauliflower => .075f, Good.Cabbage => .085f,
        Good.Radish => .026f, Good.Carrot => .018f, Good.Greens => .05f, Good.Banana => .035f, Good.Chilli => .008f, Good.Garlic => .024f, Good.Ginger => .024f,
        Good.Eggplant => .032f, Good.Bean => .006f, Good.Cucumber => .024f, Good.Lemon => .024f, Good.Pumpkin => .1f, Good.Coriander => .04f, Good.Marigold => .026f,
        Good.Packet => .03f, Good.Bowl => .035f, Good.Fold => .024f, Good.Incense => .014f, Good.Bangle => .012f, Good.Momo => .02f, _ => .02f
    };

    // Metres between neighbours in a heap.
    internal static float Pitch(Good good) => good switch
    {
        Good.Potato or Good.Onion or Good.Orange or Good.Apple => .072f, Good.Tomato => .068f, Good.Cauliflower => .17f, Good.Cabbage => .185f, Good.Radish => .07f, Good.Carrot => .05f,
        Good.Greens => .105f, Good.Banana => .13f, Good.Chilli => .03f, Good.Garlic => .05f, Good.Ginger => .07f, Good.Eggplant => .078f, Good.Bean => .034f, Good.Cucumber => .066f,
        Good.Lemon => .049f, Good.Pumpkin => .25f, Good.Coriander => .08f, Good.Marigold => .056f, Good.Momo => .052f, _ => .08f
    };

    /// <summary>Where the pieces of a heap lie: rings from the foot up, each piece by a gap in the ring below, none quite in line.</summary>
    internal static IEnumerable<(Vector3 P, float Around)> Mound(Random random, Good good, float rx, float rz, float high)
    {
        float R(float min, float max) => float.Lerp(min, max, random.NextSingle());
        float pitch = Pitch(good), r = Radius(good), rise = high - r, arc = PI / 2 * Sqrt((rx * rz + rise * rise) / 2);
        int rings = Math.Max(1, (int)Round(arc / (pitch * .9f)));
        for (int k = 0; k <= rings; k++)
        {
            float up = PI / 2 * k / rings, wide = Cos(up);
            float ax = Max(0, rx - r) * wide, az = Max(0, rz - r) * wide;
            int n = Math.Max(1, (int)(Tau * Sqrt((ax * ax + az * az) / 2) / pitch));
            for (int i = 0; i < n; i++)
            {
                float a = (i + (k & 1) * .5f + R(-.12f, .12f)) * Tau / n;
                yield return (new Vector3(Sin(a) * ax, r * .9f + (rise - r * .4f) * Sin(up), Cos(a) * az) + new Vector3(R(-1, 1), R(-.5f, .5f), R(-1, 1)) * pitch * .07f, a);
            }
        }
    }

    internal static ArrayMesh Mesh(Good good, int level, int variant = 0, bool closeProduce = false)
    {
        var key = (good, level, variant, closeProduce);
        if (!Made.TryGetValue(key, out var mesh))
            Made[key] = mesh = Craft.Piece(17 + variant * 101 + (int)good * 7, c =>
            {
                c.CloseProduce = closeProduce;
                Model(c, good, level);
            });
        return mesh;
    }

    /// <summary>Hang the heaps in the scene, a few metres of market to each batch.</summary>
    internal static int Lay(Node3D root, ShaderMaterial material, List<(Good Good, int Variant, Transform3D At, Color Tint)> pieces)
    {
        const float cell = 4.5f;
        foreach (var batch in pieces.GroupBy(p => (p.Good, p.Variant, (int)Floor(p.At.Origin.X / cell), (int)Floor(p.At.Origin.Z / cell))))
        {
            var all = batch.ToArray();
            var centre = Vector3.Zero;
            foreach (var p in all) centre += p.At.Origin;
            centre /= all.Length;
            var buffer = new float[all.Length * 16];
            for (int i = 0; i < all.Length; i++) Put(buffer, i, all[i].At with { Origin = all[i].At.Origin - centre }, all[i].Tint);
            for (int level = 0; level < Levels; level++)
                root.AddChild(new MultiMeshInstance3D
                {
                    Name = $"Asan{batch.Key}_{level}",
                    Multimesh = new MultiMesh
                    {
                        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = Mesh(batch.Key.Good, level, batch.Key.Variant),
                        InstanceCount = all.Length, Buffer = buffer
                    },
                    MaterialOverride = material, Position = centre, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    VisibilityRangeBegin = level == 0 ? 0 : Until[level - 1], VisibilityRangeEnd = Until[level]
                });
        }
        return pieces.Count;
    }

    internal static void Put(float[] buffer, int i, Transform3D at, Color tint)
    {
        int o = i * 16;
        var (x, y, z, p) = (at.Basis.X, at.Basis.Y, at.Basis.Z, at.Origin);
        (buffer[o], buffer[o + 1], buffer[o + 2], buffer[o + 3]) = (x.X, y.X, z.X, p.X);
        (buffer[o + 4], buffer[o + 5], buffer[o + 6], buffer[o + 7]) = (x.Y, y.Y, z.Y, p.Y);
        (buffer[o + 8], buffer[o + 9], buffer[o + 10], buffer[o + 11]) = (x.Z, y.Z, z.Z, p.Z);
        (buffer[o + 12], buffer[o + 13], buffer[o + 14], buffer[o + 15]) = (tint.R, tint.G, tint.B, 1);
    }

    /// <summary>Made things that stack flat, and are sold by the piece.</summary>
    internal static bool Flat(Good good) => good is Good.Packet or Good.Bowl or Good.Fold or Good.Incense or Good.Bangle;

    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    // Rounding may take a sine a hair below nothing.
    private static float Pow(float x, float to) => MathF.Pow(Max(0, x), to);
    private static Color C(string hex) => new(hex);
    private static float Bell(float x, float w) => Exp(-x * x / (w * w));

    // A leaf or petal from a root: out along yaw, arching, with a crinkled edge and a pale rib.
    private static void Leaf(Craft c, Vector3 root, float yaw, float length, float width, float lift, float droop, Color tint, int level, float crimp = .08f)
    {
        var way = V(Sin(yaw), 0, Cos(yaw));
        var side = way.Cross(Vector3.Up);
        float phase = c.R(0, 6);
        int nu = level == 0 ? 6 : 2, nv = level == 0 ? 7 : level == 1 ? 4 : 2;
        c.Sheet((u, v) =>
        {
            float x = u * 2 - 1, wide = width * .5f * (.16f + .84f * Pow(Sin(PI * Min(1, .06f + v * .9f)), .7f));
            float rise = lift * v - droop * v * v + Abs(x) * wide * .45f + crimp * width * Abs(x) * Sin(v * 17 + phase + x * 2);
            return root + way * (length * v) + side * (x * wide) + Vector3.Up * rise;
        }, nu, nv, new(width, length), tint, Stuff.Fruit, 9);
    }

    // A round fruit: squashed, pressed in where the stalk was, a little uneven.
    private static void Fruit(Craft c, float r, float squash, float dimple, float lumps, int level, Func<float, float, Color> paint, float aux, float ribs = 0, int rib = 0)
    {
        var (sides, rings) = level == 0 ? (24, 16) : level == 1 ? (12, 8) : (7, 5);
        float seed = c.R(0, 9);
        c.Form(sides, rings, (a, t) =>
        {
            float b = PI * t, up = PI - b;
            float bump = 1 + lumps * (Sin(2 * a + seed) * Sin(b) + .6f * Sin(3 * b + seed * 2)) + ribs * (Abs(Cos(a * rib * .5f)) - .6f) * Sin(b);
            float y = -Cos(b) * squash - dimple * Bell(up, .42f) + dimple * .35f * Bell(b, .4f);
            return V(Sin(b) * Sin(a) * bump, y, Sin(b) * Cos(a) * bump) * r;
        }, new(Tau * r, PI * r), paint, Stuff.Fruit, aux);
    }

    private static void Stalk(Craft c, Vector3 from, Vector3 to, float r, Color tint, int level)
    {
        if (level == 2) return;
        c.Horn([from, from.Lerp(to, .5f) + V(r, 0, 0), to], [r * 1.5f, r, r * 1.2f], level == 0 ? 6 : 4, (_, _) => tint);
    }

    private static void Calyx(Craft c, float y, float r, int points, Color tint, int level, float curl = .2f)
    {
        if (level == 2) return;
        for (int i = 0; i < points; i++)
            Leaf(c, V(0, y, 0), i * Tau / points + c.R(-.15f, .15f), r * c.R(.85f, 1.15f), r * .42f, r * curl, r * .5f, tint, Math.Max(1, level), .02f);
    }

    // A lattice crate of bright plastic: ribs and bars one can see through, a rim to carry it by.
    private static void Lattice(Craft c, float y, int level)
    {
        var (w, h, d) = (Station.Crate.X, Station.Crate.Y, Station.Crate.Z);
        var tint = Colors.White;
        c.Box(0, y + .008f, 0, w - .02f, .012f, d - .02f, tint, Stuff.Paint);
        for (int face = 0; face < 4; face++)
            c.Within(new Transform3D(new Basis(Vector3.Up, face * PI / 2), V(0, y, 0)), () =>
            {
                bool end = face % 2 == 1;
                float wide = end ? d : w, off = (end ? w : d) / 2 - .008f;
                if (level == 2)
                {
                    c.Box(0, h / 2, off, wide, h, .012f, tint, Stuff.Crate);
                    c.Box(0, h - .011f, off + .006f, wide + .02f, .022f, .022f, tint, Stuff.Paint);
                    return;
                }
                int ribs = end ? 5 : 7;
                for (int i = 0; i < ribs; i++) c.Box((i / (ribs - 1f) - .5f) * (wide - .014f), h / 2, off, i == 0 || i == ribs - 1 ? .026f : .012f, h, .014f, tint, Stuff.Paint);
                for (int i = 0; i < 6; i++)
                {
                    float up = .014f + i * .042f;
                    // The slot for the hands is in the ends, under the rim.
                    if (end && i == 5) foreach (int s in new[] { -1, 1 }) c.Box(s * (wide / 2 - .055f), up, off, .1f, .02f, .008f, tint, Stuff.Paint);
                    else c.Box(0, up, off, wide - .01f, i == 0 ? .028f : .02f, .008f, tint, Stuff.Paint);
                }
                c.Box(0, h - .008f, off + .007f, wide + .024f, .016f, .024f, tint, Stuff.Paint);
                c.Box(0, h - .027f, off + .005f, wide + .008f, .012f, .012f, tint, Stuff.Paint);
            });
    }

    // Two layers of one crop, the upper a little proud of the rim, over a plain core that shows through the bars.
    private static void Crateful(Craft c, Good piece, int level)
    {
        float pitch = Pitch(piece), r = Radius(piece), wide = Station.Crate.X - .03f, deep = Station.Crate.Z - .03f, top = Station.Crate.Y - r * .55f;
        c.Shade = .5f;
        c.Box(0, (top - pitch * .75f) / 2 + .01f, 0, wide - .02f, top - pitch * .75f, deep - .02f, Core(piece).Darkened(.3f), Stuff.Fruit);
        c.Shade = 1;
        for (int layer = level == 2 ? 1 : 0; layer < 2; layer++)
        {
            int rows = Math.Max(2, (int)((deep - r * .6f) / (pitch * .87f))), columns = Math.Max(2, (int)((wide - r * .6f) / pitch));
            float across = (deep - r * 2) / (rows - 1), along = (wide - r * 2) / (columns - 1);
            for (int i = 0; i < rows; i++)
                for (int k = 0; k < columns - ((i + layer) & 1); k++)
                {
                    float x = (k + ((i + layer) & 1) * .5f) * along - wide / 2 + r, z = i * across - deep / 2 + r;
                    // Heaped a little to the middle.
                    float up = top - (1 - layer) * pitch * .72f + layer * .02f * (1 - 2.4f * (x * x / (wide * wide) + z * z / (deep * deep)));
                    var turn = piece == Good.Cauliflower ? new Basis(Vector3.Up, c.R(0, 6)) * new Basis(Vector3.Right, c.R(-.25f, .25f))
                        : Basis.FromEuler(new(c.R(-.9f, .9f), c.R(0, 6), c.R(-.9f, .9f)));
                    c.Shade = layer == 0 ? .7f : c.R(.86f, 1);
                    c.Within(new Transform3D(turn, V(x + c.R(-.1f, .1f) * pitch, up + c.R(-.06f, .06f) * pitch, z + c.R(-.1f, .1f) * pitch)), () => Model(c, piece, Math.Max(level, 1 - layer)));
                }
        }
        c.Shade = 1;
    }

    private static Color Core(Good good) => C(good switch
    {
        Good.Tomato => "b3240f", Good.Potato => "94703f", Good.Onion => "8a3350", Good.Cauliflower => "8f9a62", Good.Orange => "d8730f", _ => "9c2720"
    });

    /// <summary>What the crop in a crateful is.</summary>
    internal static Good Piece(Good crateful) => crateful switch
    {
        Good.Tomatoes => Good.Tomato, Good.Potatoes => Good.Potato, Good.Onions => Good.Onion, Good.Cauliflowers => Good.Cauliflower, Good.Oranges => Good.Orange, _ => Good.Apple
    };

    private static void Model(Craft c, Good good, int level)
    {
        int fine = level == 0 ? 2 : level == 1 ? 1 : 0;
        int Round(int most) => level == 0 ? most : level == 1 ? Math.Max(6, most / 2) : Math.Max(4, most / 4);
        float seed = c.R(0, 9);
        Color Mix(string a, string b, float t) => C(a).Lerp(C(b), Math.Clamp(t, 0, 1));
        switch (good)
        {
            case Good.Orange:
                Fruit(c, .037f, .93f, .1f, .012f, level, (a, t) => Mix("e8801a", "d99a2a", Bell(t - 1, .16f) + .25f * Sin(a + seed)), 4);
                if (level == 0) c.Horn([V(0, .031f, 0), V(0, .0335f, 0)], [.0045f, .003f], 6, (_, _) => C("6d7a35"));
                break;
            case Good.Lemon:
                {
                    var (sides, rings) = level == 0 ? (20, 14) : level == 1 ? (10, 8) : (6, 5);
                    c.Form(sides, rings, (a, t) =>
                    {
                        float b = PI * t, r = .024f * Pow(Sin(b), .92f) * (1 + .02f * Sin(3 * a + seed));
                        return V(Sin(a) * r, -Cos(b) * (.03f + .006f * Bell(PI - b, .3f) + .004f * Bell(b, .25f)), Cos(a) * r);
                    }, new(.15f, .09f), (a, t) => Mix("dfc833", "b9b53a", Bell(t - 1, .14f) + Bell(t, .1f)), Stuff.Fruit, 4);
                    break;
                }
            case Good.Apple:
                Fruit(c, .039f, .88f, .3f, .02f, level, (a, t) => Mix("c9b04a", "ab2219", .74f + .4f * Sin(a * 1 + seed) * Sin(PI * t) + .12f * Sin(a * 13) - 1.1f * Bell(t - 1, .1f) - .5f * Bell(t, .1f)), 5, .025f, 5);
                Stalk(c, V(0, .021f, 0), V(.004f, .043f, .002f), .0011f, C("5a4022"), level);
                break;
            case Good.Tomato:
                Fruit(c, .036f, .8f, .22f, .02f, level, (a, t) => Mix("bf2412", "d3682a", Bell(t - 1, .13f) * .8f + .12f * Sin(a * 2 + seed)), 3, .1f, 6);
                Calyx(c, .0235f, .02f, 5, C("4a7a2a"), level, .25f);
                Stalk(c, V(0, .022f, 0), V(.003f, .034f, 0), .0014f, C("4f7a30"), level);
                break;
            case Good.Potato:
                {
                    var (sides, rings) = level == 0 ? (20, 14) : level == 1 ? (11, 8) : (7, 5);
                    var eyes = Enumerable.Range(0, 9).Select(_ => V(c.R(-1, 1), c.R(-1, 1), c.R(-1, 1)).Normalized()).ToArray();
                    c.Form(sides, rings, (a, t) =>
                    {
                        float b = PI * t;
                        var way = V(Sin(b) * Sin(a), -Cos(b), Sin(b) * Cos(a));
                        float bump = 1 + .09f * Sin(way.X * 2.3f + seed) * Cos(way.Z * 2.9f - seed) + .05f * Sin(way.Y * 4 + seed * 2);
                        if (fine > 0) foreach (var eye in eyes) bump -= .05f * Bell(way.DistanceTo(eye), .16f);
                        return V(way.X * .045f, way.Y * .029f, way.Z * .035f) * bump;
                    }, new(.25f, .1f), (a, t) => Mix("ad8856", "8c6a40", .4f + .4f * Sin(a * 2 + seed) * Sin(t * 5)), Stuff.Fruit, 7);
                    break;
                }
            case Good.Onion:
            case Good.Garlic:
                {
                    bool onion = good == Good.Onion;
                    float r = onion ? .037f : .026f;
                    var (sides, rings) = level == 0 ? (onion ? 22 : 24, 18) : level == 1 ? (12, 9) : (7, 6);
                    c.Form(sides, rings, (a, t) =>
                    {
                        // Belly, shoulder, then a dry twisted neck.
                        float body = Pow(Max(0, Sin(PI * Min(1, t / .78f))), .62f), neck = t < .55f ? 0 : .15f * Mathf.SmoothStep(.55f, .7f, t) * (1 + .6f * Mathf.SmoothStep(.86f, 1, t));
                        float w = r * Max(t < .02f ? 0 : body * (t > .55f ? 1 - Mathf.SmoothStep(.5f, .78f, t) * .75f : 1), neck);
                        if (!onion) w *= 1 + .1f * (Abs(Cos(a * 3.5f + seed)) - .5f) * Mathf.SmoothStep(0, .2f, t) * (1 - Mathf.SmoothStep(.5f, .75f, t));
                        if (t >= 1) w = 0;
                        float y = r * (t < .7f ? -.82f + t * 2.15f : .685f + (t - .7f) * (onion ? 2 : 3.2f));
                        return V(Sin(a) * w + (t > .7f ? (t - .7f) * r * .6f : 0), y, Cos(a) * w);
                    }, new(Tau * r, r * 2.4f), (a, t) => onion ? Mix("8f2f4e", "c98a6a", .22f + .2f * Sin(a * 11 + seed) + Mathf.SmoothStep(.7f, .95f, t) + .7f * Bell(t, .08f))
                        : Mix("ebe3d4", "b98fa0", .16f + .22f * Sin(a * 7) * Sin(PI * t) + .25f * Bell(t, .1f)), Stuff.Fruit, onion ? 6 : 8);
                    if (level == 0)
                        for (int i = 0; i < 7; i++) c.Horn([V(0, -r * .8f, 0), V(Sin(i * .9f) * r * .3f, -r * .96f, Cos(i * .9f) * r * .3f)], [.0006f, .0003f], 3, (_, _) => C("bfa680"));
                    break;
                }
            case Good.Ginger:
                {
                    int n = level == 2 ? 3 : 6;
                    for (int i = 0; i < n; i++)
                    {
                        float yaw = i switch { 0 => 0, 1 => .5f, 2 => 2.7f, 3 => -1.1f, 4 => 1.6f, _ => -2.4f } + c.R(-.2f, .2f);
                        var from = i < 1 ? V(-.035f, 0, 0) : V(c.R(-.02f, .02f), 0, 0);
                        var way = i == 0 ? Vector3.Right : V(Cos(yaw), c.R(-.1f, .3f), Sin(yaw));
                        float l = i == 0 ? .075f : c.R(.032f, .05f), r = i == 0 ? .0165f : c.R(.011f, .015f);
                        int k = level == 0 ? 9 : 4;
                        var line = new Vector3[k];
                        var size = new float[k];
                        for (int j = 0; j < k; j++)
                        {
                            float t = j / (k - 1f);
                            line[j] = from + way * (l * t) + Vector3.Up * .004f * Sin(t * 3 + i);
                            size[j] = r * Sqrt(Max(0, 1 - Pow(Abs(t * 2 - 1), 5))) * (1 + .07f * Sin(t * 22));
                        }
                        c.Horn(line, size, Round(12), (a, t) => Mix("c4a26c", "8d6a3c", .3f + .35f * Sin(t * 30 + i)), Stuff.Fruit, 7);
                    }
                    break;
                }
            case Good.Cauliflower:
                {
                    // Curds: small domes over one big one, in a collar of ribbed leaves.
                    int florets = level == 0 ? 44 : 20;
                    var tips = Enumerable.Range(0, florets).Select(i =>
                    {
                        float y = 1 - (i + .5f) / florets * 1.05f, a = i * 2.39996f, w = Sqrt(Max(0, 1 - y * y));
                        return V(Sin(a) * w, y, Cos(a) * w);
                    }).ToArray();
                    var (sides, rings) = level == 0 ? (44, 24) : level == 1 ? (20, 11) : (9, 5);
                    float Bump(Vector3 way) { float near = 9; foreach (var t in tips) near = Min(near, way.DistanceTo(t)); return Sqrt(Max(0, 1 - Pow(near / .34f, 2))); }
                    Vector3 Way(float a, float t) { float b = PI * (.42f + .58f * t); return V(Sin(b) * Sin(a), -Cos(b), Sin(b) * Cos(a)); }
                    c.Form(sides, rings, (a, t) => { var w = Way(a, t); return w * V(.082f, .064f, .082f) * (level == 2 ? 1 : .87f + .15f * Bump(w)); }, new(.5f, .15f),
                        (a, t) => Mix("a99f76", "efe8cf", level == 2 ? .8f : .25f + Bump(Way(a, t))), Stuff.Fruit, 2);
                    for (int i = 0; i < (level == 2 ? 5 : 9); i++) Leaf(c, V(0, -.045f, 0), i * .698f + c.R(-.15f, .15f), .115f * c.R(.9f, 1.15f), .085f, .13f, .02f, Mix("55833a", "8fae62", c.R(0, .6f)), level);
                    break;
                }
            case Good.Cabbage:
                {
                    var (sides, rings) = level == 0 ? (30, 18) : level == 1 ? (14, 9) : (8, 5);
                    c.Form(sides, rings, (a, t) =>
                    {
                        // Wrapped leaves end in soft ridges that wind over the head.
                        float b = PI * t, fold = Mathf.PosMod(a / Tau * 3 + t * 1.7f + seed, 1);
                        float r = .092f * (1 + .035f * (1 - fold) * Sin(b) + .01f * Sin(a * 9 + t * 8));
                        return V(Sin(b) * Sin(a) * r, -Cos(b) * r * .86f, Sin(b) * Cos(a) * r);
                    }, new(.58f, .27f), (a, t) => Mix("a9c26f", "7fa24e", Mathf.PosMod(a / Tau * 3 + t * 1.7f + seed, 1) * .8f), Stuff.Fruit, 1);
                    for (int i = 0; i < (level == 2 ? 3 : 6); i++) Leaf(c, V(0, -.07f, 0), i * 1.05f, .15f, .15f, .15f, .045f, Mix("6d9443", "8fb05a", c.R(0, 1)), level, .1f);
                    break;
                }
            case Good.Pumpkin:
                Fruit(c, .13f, .72f, .16f, .02f, level, (a, t) => Mix("bd7430", "7c8a3c", .25f + .3f * Cos(a * 9)), 1, .13f, 9);
                Stalk(c, V(0, .07f, 0), V(.02f, .115f, 0), .011f, C("6d6a3a"), level);
                break;
            case Good.Radish:
            case Good.Carrot:
                {
                    bool white = good == Good.Radish;
                    float l = white ? .27f : .16f, r = white ? .026f : .0175f;
                    int n = level == 0 ? 16 : level == 1 ? 8 : 5;
                    var line = new Vector3[n];
                    var size = new float[n];
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (n - 1f);
                        line[i] = V(.012f * Sin(t * 3 + seed), 0, l * (.5f - t));
                        size[i] = r * (i == 0 ? .35f : Pow(1 - Pow(t, white ? 2.6f : 2.1f), .8f) * (1 + .025f * Sin(t * 40 + seed)) + .02f) * (i == n - 1 ? .1f : 1);
                    }
                    c.Horn(line, size, Round(16), (a, t) => white ? Mix("eee9dc", "a9bf78", Bell(t, .13f)) : Mix("dd6a1c", "8f8a3a", Bell(t, .05f) + .15f * Sin(t * 60)), Stuff.Fruit, 8);
                    for (int i = 0; i < (level == 2 ? 2 : 6); i++) Leaf(c, V(0, 0, l * .49f), (i - 2.5f) * .22f, c.R(.12f, .19f), white ? .042f : .026f, .05f, .07f, Mix("4b7a2c", "7a9c44", c.R(0, 1)), level, .16f);
                    break;
                }
            case Good.Greens:
            case Good.Coriander:
                {
                    // A tied bunch: pale stalks at one end, crinkled leaves at the other.
                    bool broad = good == Good.Greens;
                    int n = level == 2 ? 5 : broad ? 9 : 14;
                    for (int i = 0; i < n; i++)
                    {
                        float yaw = c.R(-.42f, .42f), high = c.R(-.012f, .022f);
                        var tie = V(c.R(-.014f, .014f), high * .5f, -.06f);
                        var way = V(Sin(yaw), .12f, Cos(yaw));
                        var neck = tie + way * (broad ? .07f : .1f);
                        if (level < 2) c.Horn([tie + V(c.R(-.012f, .012f), 0, -.07f), tie, neck], broad ? [.0045f, .0045f, .003f] : [.0014f, .0014f, .001f], level == 0 ? 6 : 3, (_, _) => Mix("b9c98a", "8fae58", c.R(0, 1)));
                        if (broad) Leaf(c, neck, yaw, c.R(.13f, .19f), c.R(.075f, .1f), .05f, .05f, Mix("356626", "5c8a38", c.R(0, 1)), level, .13f);
                        else for (int k = 0; k < (level == 0 ? 5 : 2); k++) Leaf(c, neck + V(c.R(-.012f, .012f), c.R(0, .012f), c.R(-.02f, .03f)), yaw + (k - 2) * .6f, c.R(.03f, .05f), .032f, .012f, .012f, Mix("4d8a2e", "72a848", c.R(0, 1)), level, .3f);
                    }
                    c.Turn(new Transform3D(new Basis(Vector3.Right, PI / 2), V(0, .003f, -.064f)), Round(12), C("c9b48a"), Stuff.Jute, 0, (.021f, 0), (.022f, .008f), (.021f, .014f));
                    break;
                }
            case Good.Banana:
                {
                    // A hand of seven, joined at the crown.
                    int fingers = level == 2 ? 4 : 7, n = level == 0 ? 11 : level == 1 ? 6 : 4;
                    for (int k = 0; k < fingers; k++)
                    {
                        float s = (k - (fingers - 1) / 2f) / fingers * 2, bend = .055f + .01f * (k % 2);
                        var line = new Vector3[n];
                        var size = new float[n];
                        for (int i = 0; i < n; i++)
                        {
                            float t = i / (n - 1f);
                            line[i] = V(s * (.03f + .085f * t) + .01f * s * Sin(t * 3), bend * Sin(PI * Min(1, t * .92f)) - .012f + .012f * (k % 2), .085f - .175f * t);
                            size[i] = .0165f * (t < .12f ? .45f : t > .93f ? .22f : Pow(Sin(PI * (.2f + .72f * t)), .4f));
                        }
                        float own = c.R(0, .3f);
                        c.Horn(line, size, level == 0 ? 10 : level == 1 ? 6 : 4, (a, t) => Mix(t > .95f ? "3a2a18" : t < .13f ? "9aa040" : "e0bb30", "6b4a1c", own * Max(0, Sin(a * 5 + t * 9)) + .5f * Bell(t - 1, .07f)), Stuff.Fruit, 5);
                    }
                    c.Horn([V(-.028f, -.004f, .088f), V(0, .002f, .096f), V(.028f, -.004f, .088f)], [.008f, .012f, .008f], Round(10), (_, _) => C("7a7a35"));
                    break;
                }
            case Good.Eggplant:
            case Good.Cucumber:
                {
                    bool egg = good == Good.Eggplant;
                    float l = egg ? .15f : .2f, r = egg ? .033f : .024f;
                    int n = level == 0 ? 16 : level == 1 ? 8 : 5;
                    var line = new Vector3[n];
                    var size = new float[n];
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (n - 1f);
                        line[i] = V(.016f * Sin(PI * t), 0, l * (.5f - t));
                        size[i] = r * Pow(Max(0, Sin(PI * (egg ? .04f + .96f * Pow(t, .7f) : .03f + .94f * t))), egg ? .75f : .4f) * (1 + (egg ? 0 : .02f * Sin(t * 50 + seed)));
                    }
                    size[^1] *= .3f;
                    c.Horn(line, size, Round(18), (a, t) => egg ? Mix("2c1430", "5c2a5e", .25f + .2f * Sin(a + seed)) : Mix("35602a", "a9b96a", .15f + .25f * Cos(a * 8) + .4f * Bell(t - 1, .2f)), Stuff.Fruit, egg ? 3 : 8);
                    if (egg)
                    {
                        for (int i = 0; i < (level == 2 ? 0 : 5); i++)
                        {
                            float a = i * Tau / 5;
                            c.Horn([V(0, 0, l * .5f), V(Sin(a) * .015f, Cos(a) * .015f, l * .43f), V(Sin(a) * .025f + .004f, Cos(a) * .025f, l * .33f)], [.006f, .005f, .0008f], 5, (_, _) => C("5f7a3a"));
                        }
                        Stalk(c, V(0, 0, l * .47f), V(.006f, .006f, l * .68f), .004f, C("64803e"), level);
                    }
                    break;
                }
            case Good.Chilli:
            case Good.Bean:
                {
                    bool hot = good == Good.Chilli;
                    float l = hot ? .075f : .15f, r = hot ? .0075f : .0052f, bow = c.R(.006f, .02f);
                    int n = level == 0 ? 10 : level == 1 ? 6 : 4;
                    var line = new Vector3[n];
                    var size = new float[n];
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (n - 1f);
                        line[i] = V(bow * Sin(PI * t), 0, l * (.5f - t));
                        size[i] = hot ? r * Pow(Max(.004f, 1 - t), .55f) * (i == 0 ? .6f : 1) : r * (i == 0 || i == n - 1 ? .25f : 1 + .16f * Sin(t * 38));
                    }
                    c.Horn(line, size, level == 0 ? 9 : level == 1 ? 5 : 4, (a, t) => hot ? Mix("b3150c", "d8431c", .3f + .3f * Sin(a)) : Mix("5c9038", "86b054", .4f + .4f * Sin(t * 38)), Stuff.Fruit, 3);
                    if (hot) Stalk(c, V(0, 0, l * .5f), V(.004f, .004f, l * .5f + .022f), .0016f, C("5a7f34"), level);
                    break;
                }
            case Good.Marigold:
                {
                    // Ruffled petals, tier over tier, close to a dome.
                    int tiers = level == 0 ? 5 : level == 1 ? 3 : 2, sides = level == 0 ? 20 : level == 1 ? 11 : 7;
                    for (int k = 0; k < tiers; k++)
                    {
                        float lie = PI / 2 * (1 - k / (tiers - .4f)), r = .034f * Sin(lie), high = -.01f + .028f * Cos(lie);
                        c.Form(sides, level == 0 ? 3 : 2, (a, v) =>
                        {
                            float frill = level == 2 ? 0 : .1f * Sin(a * 9 + k * 2) + .05f * Sin(a * 5 + seed + k);
                            float w = r * (.3f + .7f * Sin(PI * .5f * v) + frill * v);
                            return V(Sin(a) * w, high - .011f * (1 - v) + (frill * .05f + (k == 0 ? -.004f : 0)) * v * v, Cos(a) * w);
                        }, new(.2f, .03f), (a, v) => Mix("d9620a", "f7b52a", .15f + v * .7f + .2f * Sin(a * 9 + k)), Stuff.Fruit, 9);
                    }
                    // A last tuft closes the middle.
                    c.Form(level == 0 ? 10 : 6, 3, (a, v) => V(Sin(a) * .013f * Cos(v * PI / 2), .012f + .009f * Sin(v * PI / 2), Cos(a) * .013f * Cos(v * PI / 2)), new(.05f, .02f), (_, _) => C("e8820f"));
                    break;
                }
            case Good.Packet:
                {
                    // A printed box with a paler band and a round badge.
                    c.Box(Transform3D.Identity, V(.1f, .06f, .15f), Colors.White, Stuff.Paint);
                    if (level == 2) break;
                    c.Box(0, .0304f, .03f, .1004f, .0012f, .04f, C("efe4c4"), Stuff.Paper);
                    c.Box(0, 0, .0754f, .1f, .022f, .0012f, C("efe4c4"), Stuff.Paper);
                    c.Turn(V(0, .0302f, -.035f), Round(20), C("e8b52c"), Stuff.Paper, (.026f, 0), (.026f, .0012f), (0, .0014f));
                    break;
                }
            case Good.Incense:
                c.Box(Transform3D.Identity, V(.045f, .028f, .23f), Colors.White, Stuff.Paper);
                if (level < 2) c.Box(0, .0145f, .02f, .0454f, .0012f, .09f, C("e6b43a"), Stuff.Paper);
                break;
            case Good.Bowl:
                c.Turn(new Transform3D(Basis.Identity, V(0, -.035f, 0)), Round(36), Colors.White, Stuff.Metal, 1, (.032f, 0), (.034f, .006f), (.03f, .009f), (.052f, .018f), (.068f, .036f), (.074f, .058f), (.079f, .069f),
                    (.081f, .071f), (.078f, .071f), (.071f, .058f), (.064f, .036f), (.046f, .02f), (0, .014f));
                break;
            case Good.Fold:
                // A shawl folded in six, its woven border showing.
                for (int k = 0; k < (level == 2 ? 1 : 3); k++)
                {
                    float y = level == 2 ? 0 : -.016f + k * .016f, thick = level == 2 ? .024f : .0088f, turn = c.R(-.03f, .03f);
                    c.Form(level == 0 ? 28 : 12, level == 0 ? 8 : 4, (a, t) =>
                    {
                        float b = PI * t;
                        float S(float x, float e) => Sign(x) * Pow(Abs(x), e);
                        var p = V(S(Sin(a), .22f) * Pow(Sin(b), .22f) * .085f, -Cos(b) * thick + y, S(Cos(a), .22f) * Pow(Sin(b), .22f) * .11f);
                        p.Y += .0018f * Sin(p.X * 60 + seed) * Sin(p.Z * 40);
                        return p.Rotated(Vector3.Up, turn);
                    }, new(.9f, .1f), (_, _) => Colors.White, Stuff.Cloth, 0);
                }
                if (level < 2) c.Sheet((u, v) => V((u - .5f) * .16f, .0262f + .0014f * Sin(u * 14), .05f - v * .04f), 8, 2, new(.16f, .04f), C("d8b45a"), Stuff.Cloth, 3);
                break;
            case Good.Bangle:
                {
                    int n = level == 0 ? 33 : level == 1 ? 17 : 9;
                    for (int k = 0; k < (level == 2 ? 1 : 3); k++)
                    {
                        var ring = new Vector3[n];
                        for (int i = 0; i < n; i++) ring[i] = V(Sin(Tau * i / (n - 1)) * .034f, (k - 1) * .0055f, Cos(Tau * i / (n - 1)) * .034f);
                        c.Tube(ring, .0026f, level == 0 ? 8 : 4, k == 1 ? C("e8c560") : Colors.White, k == 1 ? Stuff.Metal : Stuff.Fruit, 3);
                    }
                    break;
                }
            case Good.Momo:
                {
                    // A pleated dumpling gathered to a twist.
                    var (sides, rings) = level == 0 ? (28, 9) : level == 1 ? (12, 6) : (7, 4);
                    c.Form(sides, rings, (a, t) =>
                    {
                        float w = .027f * Pow(Sin(PI * Min(.5f + .5f * t, .97f - .02f * t) * 1), .8f) * (t <= 0 ? .75f : 1), pleat = 1 + .09f * Sin(a * 9 + t * 5) * t;
                        if (t >= 1) w = 0;
                        return V(Sin(a) * w * pleat, -.02f + .038f * t, Cos(a) * w * pleat);
                    }, new(.17f, .04f), (a, t) => Mix("efe5cf", "cdbb98", .3f + .4f * Sin(a * 9 + t * 5) * t), Stuff.Fruit, 0);
                    break;
                }
            case Good.Lid: // Origin at the knob
                c.Turn(new Transform3D(Basis.Identity, V(0, -.115f, 0)), Round(40), C("c3c6c6"), Stuff.Metal, 0, (.238f, 0), (.246f, .004f), (.246f, .018f), (.236f, .022f), (.2f, .05f), (.13f, .075f), (.05f, .086f), (.018f, .09f),
                    (.014f, .1f), (.028f, .108f), (.03f, .118f), (.02f, .127f), (0, .129f));
                c.Turn(new Transform3D(Basis.Identity, V(0, -.117f, 0)), Round(40), C("85898a"), Stuff.Metal, 0, (0, .08f), (.12f, .07f), (.2f, .045f), (.236f, .002f));
                break;
            case Good.Kettle: // Origin at the top of the bail, spout to +x
                {
                    var tin = C("a9adad");
                    c.Turn(new Transform3D(Basis.Identity, V(0, -.29f, 0)), Round(36), tin, Stuff.Metal, 0, (.1f, 0), (.118f, .008f), (.13f, .03f), (.134f, .07f), (.125f, .115f), (.1f, .15f), (.074f, .17f), (.072f, .178f), (.076f, .182f),
                        (.055f, .196f), (.018f, .204f), (.012f, .214f), (.018f, .224f), (.012f, .232f), (0, .234f));
                    c.Horn([V(.115f, -.235f, 0), V(.155f, -.205f, 0), V(.178f, -.16f, 0), V(.2f, -.105f, 0), V(.21f, -.1f, 0)], [.022f, .018f, .014f, .011f, .01f], Round(14), (_, _) => tin, Stuff.Metal);
                    var bail = new Vector3[level == 0 ? 17 : 9];
                    for (int i = 0; i < bail.Length; i++)
                    {
                        float a = PI * i / (bail.Length - 1);
                        bail[i] = V(Cos(a) * .1f, -.13f + .13f * Pow(Sin(a), .7f), 0);
                    }
                    c.Tube(bail, .0055f, Round(10), C("33312f"), Stuff.Metal);
                    c.Horn([V(-.045f, .002f, 0), V(0, .004f, 0), V(.045f, .002f, 0)], [.0105f, .012f, .0105f], Round(12), (_, _) => C("5a3420"), Stuff.Timber);
                    break;
                }
            case Good.Glass: // Milk tea, held by the rim
                c.Turn(new Transform3D(Basis.Identity, V(0, -.045f, 0)), Round(24), C("a06a3a"), Stuff.Fruit, 3, (.019f, .004f), (.0245f, .062f), (0, .062f));
                c.Turn(new Transform3D(Basis.Identity, V(0, -.045f, 0)), Round(24), C("cfd8da"), Stuff.Glass, 0, (.021f, 0), (.0215f, .003f), (.0275f, .083f), (.0285f, .085f), (.027f, .085f), (.0262f, .064f));
                break;
            case Good.Ladle: // Origin at the grip, the disc below and ahead
                {
                    var disc = V(0, -.115f, .27f);
                    c.Tube([V(0, .035f, -.075f), V(0, 0, 0), disc + V(0, .01f, -.04f), disc], .0045f, Round(10), C("9b9890"), Stuff.Metal);
                    c.Turn(disc, Round(28), C("a5a39b"), Stuff.Metal, (.02f, -.003f), (.055f, .003f), (.057f, .006f), (.02f, .001f), (0, 0));
                    break;
                }
            case Good.Rag:
                c.Form(level == 0 ? 18 : 8, level == 0 ? 9 : 5, (a, t) =>
                {
                    float b = PI * t, w = 1 + .2f * Sin(a * 3 + seed) + .1f * Sin(a * 7 + t * 5);
                    return V(Sin(b) * Sin(a) * .055f * w, -Cos(b) * .013f + .006f * Sin(a * 4 + t * 9), Sin(b) * Cos(a) * .045f * w);
                }, new(.3f, .1f), (_, _) => Colors.White, Stuff.Cloth);
                break;
            case Good.Tote: // A cloth shopping bag, hung from its straps at the origin
                {
                    Vector3 Skin(float a, float t, float inset)
                    {
                        // Oval at the rim, drawn to a long seam at the foot, with soft folds.
                        float w = .15f * (.9f + .16f * Sin(PI * Min(1, t * 1.15f))) - inset, d = (.012f + .062f * Pow(Min(1, t * 1.6f), .7f)) - inset;
                        float fold = 1 + .05f * Sin(a * 5 + t * 4 + seed) * (1 - .5f * t);
                        return V(Sin(a) * w * fold, -.42f + .25f * t, Cos(a) * Max(.004f, d) * fold);
                    }
                    var (sides, rings) = level == 0 ? (32, 12) : level == 1 ? (16, 6) : (10, 3);
                    c.Sheet((u, v) => Skin(u * Tau, v, 0), sides, rings, new(.6f, .27f), Colors.White, Stuff.Cloth, 6);
                    c.Shade = .45f;
                    c.Sheet((u, v) => Skin(-u * Tau, v, .004f), sides, rings, new(.6f, .27f), Colors.White, Stuff.Cloth, 6);
                    c.Shade = 1;
                    if (level < 2) foreach (var (x, y, r) in new[] { (-.05f, -.21f, .03f), (.03f, -.215f, .034f), (.085f, -.21f, .026f) }) c.Form(10, 6, (a, t) => V(x + Sin(a) * Sin(PI * t) * r, y - .05f - Cos(PI * t) * r, Cos(a) * Sin(PI * t) * r), new(.2f, .1f), (_, _) => Mix("5c8a38", "c84a22", x * 9));
                    foreach (int s in new[] { -1, 1 })
                    {
                        var strap = new Vector3[level == 0 ? 13 : 7];
                        for (int i = 0; i < strap.Length; i++)
                        {
                            float t = i / (strap.Length - 1f) * 2 - 1, up = 1 - Pow(Abs(t), 2.4f);
                            strap[i] = V(t * .075f * (.45f + .55f * Abs(t)), -.185f + .19f * up, s * (.066f * (1 - up) + .006f));
                        }
                        c.Tube(strap, .0055f, level == 0 ? 7 : 4, new("d8cba8"), Stuff.Jute);
                    }
                    break;
                }
            case Good.Paper: // An open paper bag, its rim at the origin's height
                foreach (bool inside in new[] { false, true })
                {
                    c.Shade = inside ? .55f : 1;
                    c.Sheet((u, v) =>
                    {
                        float a = (inside ? -u : u) * Tau, k = Pow(Pow(Abs(Sin(a)), 4) + Pow(Abs(Cos(a)), 4), -.25f), w = (inside ? .053f : .055f) * (.95f + .1f * v);
                        return V(Sin(a) * k * w, -.2f + .2f * v + .004f * Sin(a * 4 + seed) * v, Cos(a) * k * w * .8f + .002f * Sin(v * 30 + a * 3));
                    }, level == 0 ? 32 : 12, level == 0 ? 8 : 3, new(.4f, .2f), C("b98f5c"), Stuff.Paper);
                }
                c.Shade = .5f;
                c.Box(0, -.198f, 0, .1f, .003f, .08f, C("b98f5c"), Stuff.Paper);
                c.Shade = 1;
                break;
            case Good.Phone:
                c.Box(0, 0, 0, .15f, .073f, .008f, C("16181c"), Stuff.Paint);
                c.Box(0, 0, .0042f, .14f, .066f, .0006f, C("3a4a5c"), Stuff.Glass);
                break;
            case Good.Mani: // Held at the origin, upright
                c.Turn(new Vector3(0, -.075f, 0), level == 0 ? 12 : 6, C("5a3418"), Stuff.Timber, (0, 0), (.0085f, .002f), (.0105f, .012f), (.0075f, .03f), (.0095f, .07f), (.0075f, .115f), (.0105f, .124f), (.006f, .132f), (.0035f, .138f));
                if (level < 2) c.Turn(new Vector3(0, .062f, 0), 8, C("cfc8b8"), Stuff.Metal, (.0035f, 0), (.0035f, .092f));
                break;
            case Good.ManiHead: // The drum with the prayer in it, and the weight on its chain that keeps it going
                {
                    int sides = level == 0 ? 24 : level == 1 ? 12 : 7;
                    c.Turn(new Vector3(0, .066f, 0), sides, C("b8703a"), Stuff.Metal, (0, .002f), (.03f, 0), (.0345f, .003f), (.0345f, .008f), (.0325f, .01f), (.0325f, .052f), (.0345f, .054f), (.0345f, .06f), (.028f, .067f), (.012f, .076f), (.0055f, .08f), (.0075f, .086f), (.004f, .092f), (0, .097f));
                    if (level < 2)
                    {
                        // Silver bands and the raised signs between them.
                        foreach (float y in new[] { .071f, .123f }) c.Turn(new Vector3(0, y, 0), sides, C("d6d2c6"), Stuff.Metal, (.0335f, -.0022f), (.0356f, 0), (.0335f, .0022f));
                        for (int i = 0; i < 6; i++) c.Box(new Transform3D(new Basis(Vector3.Up, Tau * i / 6), Vector3.Zero) * new Transform3D(Basis.Identity, V(0, .097f, .0335f)), V(.014f, .022f, .0035f), C("d6b25a"), Stuff.Metal);
                    }
                    c.Tube([V(.034f, .1f, 0), V(.058f, .099f, .002f), V(.082f, .094f, .003f)], .0014f, level == 0 ? 6 : 3, C("cfc8b8"), Stuff.Metal);
                    c.Blob(new Transform3D(Basis.Identity, V(.088f, .092f, .003f)), V(.0085f, .0085f, .0085f), level == 0 ? 10 : 5, level == 0 ? 6 : 4, 0, C("c9a24a"), Stuff.Metal);
                    break;
                }
            case Good.Taper: // Ahead and down from between the fingers, its flame at the tip
                {
                    var tip = Station.Taper;
                    c.Tube([-tip * .22f, tip], .0021f, level == 0 ? 6 : 3, C("d9b46a"), Stuff.Timber);
                    c.Turn(tip + Vector3.Down * .002f, level == 0 ? 8 : 5, new("ffb040"), Stuff.Glow, (.001f, 0), (.0042f, .006f), (.0024f, .015f), (0, .024f));
                    break;
                }
            case Good.Strand: // A garland in the making, hanging from the thread in somebody's fingers
                c.Tube([V(0, .05f, 0), V(0, -.02f, 0)], .0012f, 4, C("ece4d2"), Stuff.Jute);
                for (int i = 0; i < 9; i++)
                {
                    float y = -.035f - i * .031f;
                    c.Form(level == 0 ? 18 : 9, level == 0 ? 6 : 4, (a, t) =>
                    {
                        float w = .031f * Sin(PI * t) * (1 + .1f * Sin(a * 9 + i) + .05f * Sin(a * 5 + i * 3));
                        return V(Sin(a) * w + .006f * Sin(i * 2.1f), y - .018f * Cos(PI * t), Cos(a) * w + .006f * Cos(i * 1.7f));
                    }, new(.2f, .05f), (a, t) => Mix("e8760c", "f7b52a", .4f + .4f * Sin(a * 9 + i)), Stuff.Fruit, 9);
                }
                break;
            case Good.Crate:
                Lattice(c, 0, level);
                break;
            case Good.Empties:
                Lattice(c, 0, level);
                Lattice(c, .055f, level);
                break;
            case Good.Tomatoes or Good.Potatoes or Good.Onions or Good.Cauliflowers or Good.Oranges or Good.Apples:
                Crateful(c, Piece(good), level);
                break;
            case Good.Stream: // A metre of tea, stretched to fit
                c.Turn(new Transform3D(Basis.Identity, Vector3.Zero), Round(12), C("a0682f"), Stuff.Glass, 0, (.0032f, 0), (.0036f, .5f), (.0044f, 1));
                break;
        }
    }
}
