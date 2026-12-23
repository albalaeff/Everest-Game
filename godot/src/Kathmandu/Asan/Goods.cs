using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal enum Crop
{
    Tomato, Potato, Onion, Orange, Apple, Cauliflower, Cabbage, Radish, Carrot, Greens, Banana, Chilli, Garlic, Ginger,
    Eggplant, Bean, Cucumber, Lemon, Pumpkin, Coriander
}

/// <summary>What Asan sells, piece by piece. Everything stands on the local ground, y up.</summary>
internal sealed partial class Tole
{
    private static Transform3D At(float x, float y, float z, float yaw = 0, float pitch = 0, float roll = 0) =>
        new(Basis.FromEuler(new(pitch, yaw, roll)), new(x, y, z));

    private Transform3D Tumbled(Vector3 at) =>
        new(Basis.FromEuler(new(_c.R(0, 6), _c.R(0, 6), _c.R(0, 6))), at);

    private Color Near(string hex, float spread = .1f)
    {
        var c = new Color(hex);
        float d = _c.R(-spread, spread);
        return d > 0 ? c.Lightened(d) : c.Darkened(-d);
    }

    /// <summary>A mound of one crop: a lumpy core at a distance, every piece of its skin up close.</summary>
    private void Heap(Crop crop, float x, float y, float z, float rx, float rz, float high)
    {
        var (size, core) = crop switch
        {
            Crop.Tomato => (.036f, "c22a16"), Crop.Potato => (.036f, "a07a4c"), Crop.Onion => (.036f, "8d3550"),
            Crop.Orange => (.038f, "e07a12"), Crop.Apple => (.04f, "b02a24"), Crop.Cauliflower => (.085f, "d9d2b4"),
            Crop.Cabbage => (.1f, "8fae5c"), Crop.Radish => (.03f, "e8e2d2"), Crop.Carrot => (.024f, "d9601a"),
            Crop.Greens => (.09f, "3f6a26"), Crop.Banana => (.05f, "d9b22c"), Crop.Chilli => (.02f, "b01c12"),
            Crop.Garlic => (.024f, "e4dccb"), Crop.Ginger => (.034f, "b8935c"), Crop.Eggplant => (.036f, "3a1a3c"),
            Crop.Bean => (.016f, "5c8a34"), Crop.Cucumber => (.03f, "4b7a34"), Crop.Lemon => (.026f, "d8c02a"),
            Crop.Pumpkin => (.13f, "b8702a"), _ => (.07f, "4b8030")
        };
        float r = Min(rx, rz);
        _c.Shade = .5f;
        _c.Blob(At(x, y, z), new(rx * .93f, high * .84f, rz * .93f), 10, 5, .05f, new Color(core).Darkened(.18f), Stuff.Fruit,
            crop is Crop.Greens or Crop.Coriander ? 1 : 0);
        _c.Shade = 1;
        _c.Fine(() =>
        {
            // Fibonacci spacing over the dome, jittered: no two neighbours sit alike.
            float slant = Sqrt(rx * rz + high * high * .9f);
            int n = Math.Clamp((int)(slant * slant * 2.7f / (size * size * 3.6f)), 5, crop is Crop.Chilli or Crop.Bean ? 74 : 90);
            for (int i = 0; i < n; i++)
            {
                float t = (i + .5f) / n, a = i * 2.39996f, d = Sqrt(t);
                var p = new Vector3(x + Cos(a) * d * (rx - size * .4f), y + high * Sqrt(Max(0, 1 - d * d * .97f)) + size * .3f, z + Sin(a) * d * (rz - size * .4f));
                p += new Vector3(_c.R(-1, 1), _c.R(-.4f, .6f), _c.R(-1, 1)) * size * .28f;
                Piece(crop, p, size, a);
            }
        });
        _ = r;
    }

    private void Piece(Crop crop, Vector3 p, float s, float a)
    {
        s *= _c.R(.84f, 1.16f);
        var turn = Tumbled(p);
        switch (crop)
        {
            case Crop.Tomato:
                _c.Blob(turn, new(s, s * .82f, s), 8, 5, .05f, Near("c8301a", .16f), Stuff.Fruit, 3);
                break;
            case Crop.Orange:
            case Crop.Lemon:
            case Crop.Apple:
                _c.Blob(turn, new(s, s * .92f, s), 8, 5, .03f, Near(crop == Crop.Orange ? "e8821a" : crop == Crop.Lemon ? "dcc634" : _c.Pick("b4281f", "c4472a", "a8b04a"), .12f),
                    Stuff.Fruit, crop == Crop.Apple ? 3 : 0);
                break;
            case Crop.Potato:
            case Crop.Ginger:
                _c.Blob(turn, new(s * 1.25f, s * .82f, s), 7, 5, crop == Crop.Ginger ? .4f : .16f, Near(crop == Crop.Ginger ? "c2a06a" : "b08a58", .14f));
                break;
            case Crop.Onion:
            case Crop.Garlic:
                _c.Turn(turn, 8, Near(crop == Crop.Onion ? "9a3c58" : "ece4d6", .13f), Stuff.Fruit, crop == Crop.Onion ? 3 : 0,
                    (.1f * s, -.8f * s), (.8f * s, -.45f * s), (s, .05f * s), (.6f * s, .6f * s), (.14f * s, .95f * s), (.06f * s, 1.4f * s));
                break;
            case Crop.Cauliflower:
                _c.Blob(At(p.X, p.Y + s * .2f, p.Z, a), new(s, s * .68f, s), 10, 6, .16f, Near("e6dfc4", .06f), Stuff.Fruit, 2);
                for (int k = 0; k < 6; k++) Leaf(p + Vector3.Down * s * .3f, a + k * 1.05f, s * 1.7f, s * .9f, .75f, Near("5d8a3a", .15f));
                break;
            case Crop.Cabbage:
                _c.Blob(At(p.X, p.Y, p.Z, a), new(s, s * .86f, s), 9, 6, .06f, Near("a3bd6d", .1f), Stuff.Fruit, 1);
                for (int k = 0; k < 4; k++) Leaf(p + Vector3.Down * s * .5f, a + k * 1.57f, s * 1.5f, s * 1.2f, 1.05f, Near("7fa04c", .12f));
                break;
            case Crop.Radish:
            case Crop.Carrot:
                {
                    // Laid like spokes with the greens outwards.
                    float length = crop == Crop.Radish ? _c.R(.24f, .34f) : _c.R(.15f, .21f);
                    var lie = At(p.X, p.Y, p.Z, -a + _c.R(-.3f, .3f), _c.R(-.1f, .1f), PI / 2 + _c.R(-.12f, .12f));
                    _c.Turn(lie, 7, Near(crop == Crop.Radish ? "ece7da" : "de6a20", .07f), Stuff.Fruit, 3,
                        (.1f * s, length * .5f), (.55f * s, length * .3f), (s, -length * .2f), (.9f * s, -length * .46f), (.2f * s, -length * .5f));
                    var end = lie * new Vector3(0, -length * .5f, 0);
                    for (int k = 0; k < 3; k++) Leaf(end, PI / 2 - a + k * .5f - .5f, .16f, .035f, .25f, Near("4f7d30", .16f));
                    break;
                }
            case Crop.Greens:
            case Crop.Coriander:
                for (int k = 0; k < 5; k++)
                    Leaf(p, a + k * 1.26f + _c.R(-.3f, .3f), s * _c.R(1.5f, 2.3f), s * (crop == Crop.Greens ? .62f : .3f), _c.R(.35f, 1.1f),
                        Near(crop == Crop.Greens ? "3f7028" : "5b9438", .2f));
                break;
            case Crop.Banana:
                {
                    float yaw = _c.R(0, 6);
                    Span<Vector3> line = stackalloc Vector3[5];
                    for (int k = 0; k < 6; k++)
                    {
                        float side = (k - 2.5f) * .03f;
                        var basis = new Basis(Vector3.Up, yaw);
                        for (int j = 0; j < 5; j++)
                        {
                            float t = j / 4f;
                            line[j] = p + basis * new Vector3(side * (1 + t), .055f * Sin(PI * t) + .01f, (t - .3f) * .17f);
                        }
                        _c.Tube(line, .0165f, 6, Near("dcb934", .1f), Stuff.Fruit, 3);
                    }
                    break;
                }
            case Crop.Eggplant:
            case Crop.Cucumber:
                {
                    float l = crop == Crop.Eggplant ? .15f : .19f;
                    var lie = At(p.X, p.Y, p.Z, _c.R(0, 6), 0, PI / 2 + _c.R(-.2f, .2f));
                    _c.Turn(lie, 7, Near(crop == Crop.Eggplant ? "42204a" : "557f38", .1f), Stuff.Fruit, 3,
                        (.1f * s, -l / 2), (.9f * s, -l * .38f), (s, -l * .1f), (.7f * s, l * .28f), (.25f * s, l * .46f), (.18f * s, l * .55f));
                    break;
                }
            case Crop.Chilli:
            case Crop.Bean:
                {
                    float l = crop == Crop.Chilli ? .07f : .15f, yaw = _c.R(0, 6);
                    var way = new Vector3(Cos(yaw), _c.R(-.15f, .15f), Sin(yaw));
                    Span<Vector3> line = [p - way * l / 2, p + Vector3.Up * .012f, p + way * l / 2];
                    _c.Tube(line, crop == Crop.Chilli ? .0085f : .006f, 4, Near(crop == Crop.Chilli ? _c.Pick("b81e12", "c42a14", "4f7a26") : "5f9038", .14f), Stuff.Fruit, 3);
                    break;
                }
            default:
                _c.Blob(At(p.X, p.Y, p.Z, a), new(s, s * .72f, s), 14, 6, .03f, Near("bf7a34", .1f), Stuff.Fruit, 1);
                break;
        }
    }

    private void Leaf(Vector3 root, float yaw, float length, float width, float lift, Color tint)
    {
        var way = new Vector3(Sin(yaw), 0, Cos(yaw));
        var side = way.Cross(Vector3.Up);
        _c.Sheet((u, v) => root + way * (length * v * Cos(lift * (1 - .6f * v))) + Vector3.Up * (length * Sin(lift) * v * (1.1f - .6f * v))
            + side * ((u - .5f) * width * Sin(PI * Min(1, .12f + v * .88f)) * 1.2f) + Vector3.Up * (Abs(u - .5f) * width * .5f),
            2, 3, new(width, length), tint, Stuff.Fruit, 1);
    }

    /// <summary>A nanglo: the round, shallow bamboo tray most of Asan is sold from.</summary>
    private void Tray(float x, float y, float z, float r)
    {
        _c.Turn(new Vector3(x, y, z), 16, Near("b08a52", .1f), Stuff.Jute, (0, .012f), (r * .94f, .012f), (r, .055f), (r * 1.03f, .055f), (r * .98f, 0));
    }

    private void Basket(float x, float y, float z, float r, float h, Color? tint = null)
    {
        _c.Turn(new Vector3(x, y, z), 14, tint ?? Near("9a7443", .1f), Stuff.Jute, (r * .72f, 0), (r * .86f, h * .35f), (r, h), (r * 1.05f, h), (r * 1.05f, h * .93f));
        _c.Shade = .35f;
        _c.Turn(new Vector3(x, y, z), 14, new("5a4226"), Stuff.Jute, (0, h * .75f), (r * .95f, h * .75f), (r * .98f, h));
        _c.Shade = 1;
    }

    private static readonly (string Tint, int Form)[] Grains =
    [
        ("d8b04a", 0), ("b8502c", 0), ("efe6cf", 1), ("6b7a34", 0), ("c9843a", 0), ("2a2320", 0), ("e4cf9c", 1), ("8a5a34", 0),
        ("7a2f22", 0), ("d9c9a0", 0), ("a89a4c", 1), ("c96a1e", 2), ("4a3020", 1), ("e0a52a", 2)
    ];

    /// <summary>An open sack, rolled down at the mouth and heaped with grain, dal, leaf or spice.</summary>
    private void Sack(float x, float z, float r, float h, int grain, bool white = false, float y = 0)
    {
        var (tint, form) = Grains[grain % Grains.Length];
        var skin = white ? Near("d9dad4", .05f) : Near("ab8b5b", .08f);
        float squash = _c.R(.92f, 1.08f);
        var at = new Transform3D(Basis.FromScale(new(squash, 1, 1 / squash)).Rotated(Vector3.Up, _c.R(0, 3)), new(x, y, z));
        _c.Turn(at, 14, skin, Stuff.Jute, white ? 1 : 0, (r * .8f, 0), (r * 1.03f, h * .14f), (r * 1.06f, h * .5f), (r * .97f, h * .86f), (r * 1.06f, h * .9f),
            (r * 1.1f, h * .97f), (r * 1.02f, h * 1.02f), (r * .9f, h * .98f));
        _c.Turn(at, 14, new Color(tint), Stuff.Grain, form, (r * .95f, h * .95f), (r * .7f, h * .95f + r * .22f), (r * .32f, h * .95f + r * .4f), (0, h * .95f + r * .47f));
        if (_c.Random.Next(2) == 0)
            _c.Fine(() =>
            {
                // A tin measure left standing in the heap.
                _c.Turn(At(x + r * .2f, y + h + r * .22f, z + r * .15f, 0, .5f, .3f), 10, Steel, Stuff.Metal, 0, (.045f, 0), (.045f, .1f), (.042f, .1f), (.041f, .01f), (0, .01f));
            });
    }

    /// <summary>Powder heaped to a cone in a steel bowl or on paper.</summary>
    private void Cone(float x, float y, float z, float r, string tint, float steep = 1.05f)
    {
        _c.Turn(new Vector3(x, y, z), 14, Steel, Stuff.Metal, (r * .7f, 0), (r * 1.02f, r * .34f), (r * 1.07f, r * .34f), (r * .98f, r * .3f));
        _c.Turn(new Transform3D(Basis.Identity, new(x, y, z)), 16, new Color(tint), Stuff.Grain, 2, (r * .99f, r * .3f), (r * .66f, r * (.32f + steep * .34f)),
            (r * .3f, r * (.32f + steep * .72f)), (.004f, r * (.32f + steep)));
    }

    private static readonly string[] Powders = ["d99a16", "a8240f", "7a3a16", "c8641a", "5b4a22", "cfa14a", "8f1d14", "3f5a24", "b88a4a", "e0c27a"];

    private void Crate(float x, float y, float z, float yaw, string tint)
    {
        _c.Within(At(x, y, z, yaw), () =>
        {
            var c = new Color(tint);
            const float w = .52f, d = .36f, h = .3f;
            _c.Box(0, h / 2, d / 2, w, h, .018f, c, Stuff.Crate);
            _c.Box(At(0, h / 2, -d / 2, PI), new(w, h, .018f), c, Stuff.Crate);
            _c.Box(At(w / 2, h / 2, 0, PI / 2), new(d, h, .018f), c, Stuff.Crate);
            _c.Box(At(-w / 2, h / 2, 0, -PI / 2), new(d, h, .018f), c, Stuff.Crate);
            _c.Box(0, .01f, 0, w, .02f, d, c, Stuff.Paint);
            foreach (float s in new[] { -1f, 1f })
            {
                _c.Box(0, h, s * d / 2, w + .03f, .03f, .035f, c, Stuff.Paint);
                _c.Box(s * w / 2, h, 0, .035f, .03f, d + .03f, c, Stuff.Paint);
            }
        });
    }

    private void Tag(float x, float y, float z, int slot = -1, float yaw = 0)
    {
        int k = slot < 0 ? _c.Random.Next(32) : slot;
        _c.Within(At(x, y, z, yaw + _c.R(-.2f, .2f), -.18f, _c.R(-.08f, .08f)), () =>
        {
            var map = new Rect2(k % 8 / 8f + .002f, .75f + k / 8 * .0625f + .002f, .121f, .0585f);
            _c.Quad(new(-.105f, 0, 0), new(.105f, 0, 0), new(.105f, .105f, 0), new(-.105f, .105f, 0), Colors.White, Stuff.Sign, 0, map);
            _c.Quad(new(.105f, 0, -.004f), new(-.105f, 0, -.004f), new(-.105f, .105f, -.004f), new(.105f, .105f, -.004f), new("a98f62"), Stuff.Paper);
            _c.Beam(new(0, -.16f, -.006f), new(0, .02f, -.006f), .012f, .008f, Fresh);
        });
    }

    private void Board(float x, float y, float z, float w, float h, int slot, float tilt = 0)
    {
        _c.Within(At(x, y, z, 0, tilt), () =>
        {
            _c.Box(0, 0, -.03f, w + .08f, h + .08f, .05f, Iron, Stuff.Paint);
            var map = new Rect2(slot % 2 * .5f + .002f, slot / 2 * .046875f + .001f, .496f, .0448f);
            _c.Quad(new(-w / 2, -h / 2, 0), new(w / 2, -h / 2, 0), new(w / 2, h / 2, 0), new(-w / 2, h / 2, 0), Colors.White, Stuff.Sign, 0, map);
        });
    }

    /// <summary>A beam balance on its stand, one pan with weights and one with goods.</summary>
    private void Balance(float x, float y, float z, float yaw = 0) => _c.Within(At(x, y, z, yaw), () => _c.Fine(() =>
    {
        _c.Box(0, .015f, 0, .2f, .03f, .14f, Iron, Stuff.Metal);
        _c.Beam(new(0, .02f, 0), new(0, .42f, 0), .022f, .022f, Brass, Stuff.Metal);
        _c.Beam(new(-.24f, .4f, 0), new(.24f, .42f, 0), .016f, .022f, Iron, Stuff.Metal);
        foreach (int s in new[] { -1, 1 })
        {
            var hook = new Vector3(s * .235f, .41f + s * .01f, 0);
            var pan = hook + Vector3.Down * .27f;
            for (int i = 0; i < 3; i++)
            {
                float a = i * Tau / 3;
                _c.Beam(hook, pan + new Vector3(Cos(a) * .1f, .01f, Sin(a) * .1f), .004f, .004f, Iron, Stuff.Metal);
            }
            _c.Turn(pan, 12, Brass, Stuff.Metal, (0, -.015f), (.08f, -.008f), (.115f, .014f), (.11f, .014f), (.07f, -.002f), (0, -.006f));
            if (s < 0) for (int i = 0; i < 3; i++) _c.Turn(pan + new Vector3(i * .045f - .045f, 0, 0), 6, Iron, Stuff.Metal, (.024f, 0), (.024f, .04f - i * .009f), (0, .04f - i * .009f));
        }
    }));

    /// <summary>A brass gagri, karuwa, lota or lamp: one silhouette per kind.</summary>
    private void Vessel(float x, float y, float z, int kind, float s, Color? tint = null)
    {
        var at = new Vector3(x, y, z);
        var c = tint ?? _c.Pick(new Color("d6a044"), new Color("c98f3a"), new Color("b8693a"), new Color("dcae56"));
        switch (kind % 6)
        {
            case 0:
                _c.Turn(new Transform3D(Basis.Identity, at), 16, c, Stuff.Metal, 1, (.4f * s, 0), (.46f * s, .03f * s), (.86f * s, .35f * s), (s, .72f * s), (.88f * s, 1.05f * s),
                    (.45f * s, 1.32f * s), (.36f * s, 1.46f * s), (.42f * s, 1.62f * s), (.58f * s, 1.7f * s), (.56f * s, 1.72f * s), (.34f * s, 1.5f * s));
                break;
            case 1:
                _c.Turn(new Transform3D(Basis.Identity, at), 14, c, Stuff.Metal, 1, (.5f * s, 0), (.78f * s, .3f * s), (.8f * s, .6f * s), (.5f * s, .88f * s), (.46f * s, 1.02f * s),
                    (.66f * s, 1.12f * s), (.62f * s, 1.12f * s), (.4f * s, .98f * s));
                break;
            case 2:
                _c.Turn(new Transform3D(Basis.Identity, at), 18, c, Stuff.Metal, 0, (.6f * s, 0), (s * 1.1f, .24f * s), (1.24f * s, .56f * s), (1.32f * s, .58f * s), (1.2f * s, .54f * s),
                    (1.02f * s, .2f * s), (0, .06f * s));
                break;
            case 3: // Stacked plates
                for (int i = 0; i < 6; i++)
                    _c.Turn(at + Vector3.Up * (i * .075f * s), 16, c, Stuff.Metal, (.7f * s, 0), (1.16f * s, .1f * s), (1.2f * s, .1f * s), (.72f * s, .02f * s));
                break;
            case 4: // Panas, the standing oil lamp
                _c.Turn(at, 12, c, Stuff.Metal, (.62f * s, 0), (.6f * s, .1f * s), (.16f * s, .26f * s), (.12f * s, .8f * s), (.2f * s, .88f * s), (.1f * s, .98f * s), (.12f * s, 1.5f * s),
                    (.5f * s, 1.68f * s), (.52f * s, 1.74f * s), (.12f * s, 1.66f * s), (.1f * s, 2 * s), (0, 2.2f * s));
                break;
            default: // Bell
                _c.Turn(at, 14, c, Stuff.Metal, (.7f * s, 0), (.62f * s, .1f * s), (.44f * s, .5f * s), (.36f * s, .86f * s), (.12f * s, 1.02f * s), (.1f * s, 1.2f * s), (0, 1.24f * s));
                break;
        }
    }

    /// <summary>A big sun umbrella on a pole, tilted to the light.</summary>
    private void Umbrella(float x, float z, float r, int pattern, Color dye, float high = 2.25f, float tilt = .12f)
    {
        _c.Level = 0;
        _c.Within(At(x, 0, z, _c.R(0, 6)), () =>
        {
            _c.Beam(new(0, 0, 0), new(tilt * high * .5f, high, 0), .04f, .04f, new("b9bcc0"), Stuff.Metal);
            _c.Turn(Vector3.Zero, 10, Cement, Stuff.Stone, (.2f, 0), (.2f, .12f), (.05f, .15f));
            _c.Within(At(tilt * high * .5f, high, 0, 0, 0, -tilt), () =>
            {
                const int ribs = 8;
                Vector3 Skin(float u, float v)
                {
                    float a = -Tau * u, rib = Abs(Sin(a * ribs / 2));
                    float d = r * v * (1 - .07f * rib * v);
                    return new(Cos(a) * d, .42f * r * (1 - v * v) - .03f * rib * v, Sin(a) * d);
                }
                _c.Sheet((u, v) => Skin(u, 1 - v), 24, 4, new(1, r), dye, Stuff.Cloth, pattern);
                for (int i = 0; i < ribs; i++)
                {
                    float a = Tau * i / ribs;
                    _c.Beam(new(0, .1f, 0), new(Cos(a) * r * .55f, .27f * r, Sin(a) * r * .55f), .012f, .012f, Iron, Stuff.Metal);
                }
            });
        });
        _c.Level = 1;
    }

    /// <summary>A tarp or awning stretched between four points, sagging, roped at the corners.</summary>
    private void Canopy(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float sag, Color dye, int pattern)
    {
        _c.Sheet((u, v) =>
        {
            var p = a.Lerp(b, u).Lerp(d.Lerp(c, u), v);
            return p + Vector3.Down * (sag * 4 * (u * (1 - u) + v * (1 - v)) * .5f + .03f * Sin(u * 17) * Sin(v * 11));
        }, 9, 7, new(a.DistanceTo(b), a.DistanceTo(d)), dye, Stuff.Cloth, pattern, (_, _) => .92f);
    }

    /// <summary>A garland: marigolds threaded on a string between two points.</summary>
    private void Garland(Vector3 a, Vector3 b, float sag, float size = .028f, string? tint = null)
    {
        int n = Math.Max(3, (int)((a.DistanceTo(b) + sag * 1.6f) / (size * 1.5f)));
        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n;
            var p = a.Lerp(b, t) + Vector3.Down * (4 * sag * t * (1 - t));
            _c.Blob(Tumbled(p), new(size, size * .72f, size), 6, 4, .14f, Near(tint ?? (i % 9 < 6 ? "ee8a12" : "f2bd1e"), .1f));
        }
    }

    /// <summary>Glass beads: a hank of strings that hangs from a peg.</summary>
    private void Beads(float x, float y, float z, float drop, Color tint, float w = .05f)
    {
        _c.Sheet((u, v) => new(x + (u - .5f) * w * (.5f + .5f * Sin(PI * (1 - v))) * 1.6f, y - drop * (1 - v), z + .012f * Sin(PI * u)), 3, 4, new(.03f, drop * 6), tint, Stuff.Grain, 1);
    }

    private void Steamer(float x, float y, float z)
    {
        // Aluminium momo tiers over a kerosene stove.
        var tin = new Color("c3c6c6");
        _c.Turn(new Vector3(x, y, z), 16, Iron, Stuff.Metal, (.2f, 0), (.2f, .16f), (.14f, .18f));
        _c.Turn(new Vector3(x, y + .18f, z), 18, tin, Stuff.Metal, (.2f, 0), (.25f, .08f), (.25f, .2f), (.27f, .21f));
        for (int i = 0; i < 3; i++)
            _c.Turn(new Vector3(x, y + .39f + i * .13f, z), 18, tin, Stuff.Metal, (.255f, 0), (.255f, .11f), (.275f, .115f), (.275f, .13f));
        _c.Turn(new Vector3(x + .03f, y + .78f, z), 18, tin, Stuff.Metal, (.27f, 0), (.24f, .07f), (.1f, .13f), (.03f, .135f), (.03f, .17f), (0, .18f));
        _steam.Add((_c.Frame * new Vector3(x, y + .95f, z), 1f));
    }

    private void Kettle(float x, float y, float z, float s = 1)
    {
        var tin = new Color("a9adad");
        _c.Turn(new Vector3(x, y, z), 14, tin, Stuff.Metal, (.13f * s, 0), (.16f * s, .04f * s), (.15f * s, .15f * s), (.09f * s, .21f * s), (.085f * s, .225f * s), (.03f * s, .24f * s), (.02f * s, .27f * s), (0, .275f * s));
        Span<Vector3> spout = [new(x + .13f * s, y + .07f * s, z), new(x + .2f * s, y + .13f * s, z), new(x + .235f * s, y + .22f * s, z)];
        _c.Tube(spout, .017f * s, 6, tin, Stuff.Metal);
        Span<Vector3> bail = stackalloc Vector3[7];
        for (int i = 0; i < 7; i++) bail[i] = new(x + Cos(PI * i / 6) * .12f * s, y + (.17f + .17f * Sin(PI * i / 6)) * s, z);
        _c.Tube(bail, .007f * s, 5, Iron, Stuff.Metal);
    }

    private void Stove(float x, float y, float z)
    {
        _c.Turn(new Vector3(x, y, z), 14, new("7a4a34"), Stuff.Brick, (.19f, 0), (.21f, .22f), (.15f, .24f), (.14f, .1f));
        _c.Turn(new Vector3(x, y + .12f, z), 10, new("ff7a22"), Stuff.Glow, (.13f, 0), (0, .03f));
        for (int i = 0; i < 4; i++) _c.Box(At(x + .15f * Cos(i * 1.57f), y + .25f, z + .15f * Sin(i * 1.57f), -i * 1.57f), new(.07f, .04f, .03f), Iron, Stuff.Metal);
    }

    private void Glasses(float x, float y, float z, int n)
    {
        _c.Turn(new Vector3(x, y, z), 16, Steel, Stuff.Metal, (0, .004f), (.17f, .004f), (.18f, .022f), (.175f, 0));
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.4f, d = .045f * Sqrt(i + .3f);
            _c.Turn(new Vector3(x + Cos(a) * d, y + .006f, z + Sin(a) * d), 8, new("8a4a1e"), Stuff.Fruit, (.02f, 0), (.026f, .062f), (0, .062f));
            _c.Turn(new Vector3(x + Cos(a) * d, y + .006f, z + Sin(a) * d), 8, new("cfd8da"), Stuff.Glass, (.021f, .062f), (.028f, .085f));
        }
    }

    private void DrinkCans(float x, float y, float z, int n)
    {
        for (int i = 0; i < n; i++)
            _c.Turn(new Vector3(x + i * .09f, y, z), 8, Dye(), Stuff.Paint, (.034f, 0), (.036f, .02f), (.036f, .17f), (.016f, .21f), (.016f, .24f));
    }

    /// <summary>A butter lamp in a clay dish, burning.</summary>
    private void Diyo(float x, float y, float z, bool lit = true)
    {
        _c.Turn(new Vector3(x, y, z), 8, new("8f4a2a"), Stuff.Stone, (.02f, 0), (.038f, .02f), (.034f, .02f), (0, .009f));
        if (lit) _c.Turn(new Transform3D(Basis.Identity, new(x + .02f, y + .016f, z)), 5, new("ffb040"), Stuff.Glow, 1, (.002f, 0), (.008f, .012f), (.004f, .028f), (0, .04f));
    }

    private void Incense(float x, float y, float z)
    {
        _c.Turn(new Vector3(x, y, z), 8, Brass, Stuff.Metal, (.04f, 0), (.05f, .05f), (0, .05f));
        for (int i = 0; i < 5; i++) _c.Beam(new(x, y + .04f, z), new(x + _c.R(-.05f, .05f), y + .25f, z + _c.R(-.05f, .05f)), .004f, .004f, new("5a2c1c"), Stuff.Timber);
        _smoke.Add(_c.Frame * new Vector3(x, y + .26f, z));
    }
}
