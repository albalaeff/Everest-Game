using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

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

    private readonly List<(Good Good, int Variant, Transform3D At, Color Tint)> _pieces = [];

    // Colours vary from fruit to fruit about the one its shape was painted in.
    private Color Ripe(Good good)
    {
        float d = _c.R(.8f, 1.06f), warm = _c.R(-.05f, .05f);
        if (good == Good.Bowl) return _c.Pick(new Color("d6a044"), new Color("c98f3a"), new Color("b8693a"));
        if (good is Good.Packet or Good.Incense or Good.Fold or Good.Bangle) return Dye();
        if (good == Good.Marigold) return _c.Random.Next(5) == 0 ? new(1, .62f, .5f) : new(d, d, d);
        if (good == Good.Apple && _c.Random.Next(6) == 0) return new(.92f, 1.3f, .7f);
        return new(d + warm, d, d - warm);
    }

    private void Lay(Good good, Transform3D at, Color? tint = null) => _pieces.Add((good, _c.Random.Next(3), _c.Frame * at, tint ?? Ripe(good)));

    /// <summary>How a piece comes to rest: round ones any way up, long ones on their sides, bunches leaves outward.</summary>
    private Transform3D Rest(Good good, Vector3 p, float outward) => good switch
    {
        Good.Carrot or Good.Radish => At(p.X, p.Y, p.Z, outward + _c.R(-.2f, .2f), _c.R(-.08f, .08f), _c.R(0, 6)),
        Good.Greens or Good.Coriander => At(p.X, p.Y, p.Z, outward + _c.R(-.45f, .45f), _c.R(-.25f, .05f), _c.R(-.3f, .3f)),
        Good.Cucumber or Good.Eggplant => At(p.X, p.Y, p.Z, _c.R(-.35f, .35f) + (_c.Random.Next(2) == 0 ? 0 : PI), _c.R(-.12f, .12f), _c.R(0, 6)),
        Good.Chilli or Good.Bean => At(p.X, p.Y, p.Z, _c.R(0, 6), _c.R(-.3f, .3f), _c.R(0, 6)),
        Good.Banana => At(p.X, p.Y, p.Z, outward + _c.R(-.4f, .4f), _c.R(-.15f, .15f)),
        Good.Cauliflower or Good.Cabbage or Good.Pumpkin => At(p.X, p.Y, p.Z, _c.R(0, 6), _c.R(-.3f, .3f), _c.R(-.3f, .3f)),
        Good.Ginger or Good.Marigold => At(p.X, p.Y, p.Z, _c.R(0, 6), _c.R(-.4f, .4f), _c.R(-.4f, .4f)),
        // Stalks mostly up or a little over, as fruit is set out by hand.
        Good.Apple or Good.Tomato or Good.Orange => At(p.X, p.Y, p.Z, _c.R(0, 6), _c.R(-.9f, .9f), _c.R(-.9f, .9f)),
        Good.Onion or Good.Garlic => At(p.X, p.Y, p.Z, _c.R(0, 6), _c.R(-1.3f, 1.3f), _c.R(-1.3f, 1.3f)),
        _ => Tumbled(p)
    };

    /// <summary>A mound of one crop: every piece of its skin whole, over a plain core that stands in for it far off.
    /// Pieces that would touch one of <paramref name="clear"/> are left out: those lie loose, for hands to take.</summary>
    private void Heap(Good crop, float x, float y, float z, float rx, float rz, float high, params ReadOnlySpan<Vector3> clear)
    {
        string core = crop switch
        {
            Good.Tomato => "c22a16", Good.Potato => "a07a4c", Good.Onion => "8d3550", Good.Orange => "e07a12", Good.Apple => "b02a24", Good.Cauliflower => "b9b48c",
            Good.Cabbage => "8fae5c", Good.Radish => "d8d8c2", Good.Carrot => "d9601a", Good.Greens => "3f6a26", Good.Banana => "d9b22c", Good.Chilli => "b01c12",
            Good.Garlic => "e4dccb", Good.Ginger => "b8935c", Good.Eggplant => "3a1a3c", Good.Bean => "5c8a34", Good.Cucumber => "4b7a34", Good.Lemon => "d8c02a",
            Good.Pumpkin => "b8702a", Good.Marigold => "e8860f", Good.Momo => "d8ccb0", _ => "4b8030"
        };
        float pitch = Wares.Pitch(crop), r = Wares.Radius(crop);
        _c.Shade = .55f;
        float under = high - r * 1.5f;
        foreach (var c in clear) under = Min(under, c.Y - y + Station.Grip - r * 2 - pitch * .9f);
        _c.Blob(At(x, y, z), new(rx - r * 1.3f, Max(.02f, under), rz - r * 1.3f), 18, 9, .04f, new Color(core).Darkened(.22f), Stuff.Fruit, crop is Good.Greens or Good.Coriander ? 1 : 0);
        _c.Shade = 1;
        Shell(rx, rz, high, clear);
        // Where hands go in there is another layer to be seen.
        if (clear.Length > 0 && high > pitch * 1.6f) Shell(rx - pitch * .75f, rz - pitch * .75f, high - pitch * .85f, clear);

        void Shell(float wide, float deep, float up, ReadOnlySpan<Vector3> clear)
        {
            foreach (var (p, around) in Wares.Mound(_c.Random, crop, wide, deep, up))
            {
                var at = p + new Vector3(x, y, z);
                // Under a loose piece the rest lie lower, just touching it.
                foreach (var c in clear)
                {
                    float d = V2(at.X - c.X, at.Z - c.Z), top = c.Y + Station.Grip - r;
                    if (d < pitch) at.Y = Min(at.Y, top - Sqrt(pitch * pitch - d * d));
                }
                if (at.Y > y + r * .6f) Lay(crop, Rest(crop, at, around));
            }
        }

        static float V2(float a, float b) => Sqrt(a * a + b * b);
    }

    /// <summary>Things that stack flat, on a cloth-covered box, their tops at one height.</summary>
    private void Display(Good good, float x, float y, float z, float rx, float rz, params ReadOnlySpan<Vector3> clear)
    {
        float r = Wares.Radius(good), top = y + Station.Rise + Station.Grip - r * 2;
        _c.Box(x, (y + top) / 2, z, rx * 2, top - y, rz * 2, good == Good.Bowl ? new("6d1f26") : good == Good.Fold ? Bone : new("30415e"), Stuff.Cloth);
        var (w, d) = good switch { Good.Bowl => (.17f, .17f), Good.Fold => (.19f, .24f), Good.Incense => (.055f, .25f), Good.Bangle => (.078f, .078f), _ => (.115f, .17f) };
        // Rows run through the places where loose ones lie.
        Vector3 one = clear[0], two = clear[1];
        float span = two.X - one.X, slant = (two.Z - one.Z) / span;
        w = span / Max(1, Round(span / w));
        for (int i = (int)Ceiling((x - rx + w * .4f - one.X) / w); one.X + i * w < x + rx - w * .4f; i++)
            for (int k = (int)Ceiling((z - rz + d * .45f - one.Z) / d); one.Z + k * d < z + rz - d * .45f; k++)
            {
                var p = new Vector3(one.X + i * w, top + r, one.Z + k * d + i * w * slant);
                if (k == 0 && (i == 0 || Abs(p.X - two.X) < w * .5f)) continue;
                Lay(good, At(p.X, p.Y, p.Z, _c.R(-.05f, .05f)));
                // A second layer further off, where nobody reaches.
                if (k > 0 && good != Good.Bowl) Lay(good, At(p.X, p.Y + r * 2, p.Z, _c.R(-.07f, .07f)));
            }
    }

    // A loose piece at a place where a palm will close on it.
    private Transform3D Loose(Good good, Vector3 at)
    {
        var p = at + Vector3.Up * (Station.Grip - Wares.Radius(good));
        return good switch
        {
            Good.Carrot or Good.Radish or Good.Cucumber or Good.Eggplant => At(p.X, p.Y, p.Z, PI / 2 + _c.R(-.25f, .25f)),
            _ when Wares.Flat(good) => At(p.X, p.Y, p.Z, _c.R(-.05f, .05f)),
            _ => At(p.X, p.Y, p.Z, _c.R(0, 6), _c.R(-.3f, .3f), _c.R(-.3f, .3f))
        };
    }

    private Ware Thing(Good good, Transform3D at, Color? tint = null, bool gone = false) => new(good, _c.Frame * at, tint ?? Ripe(good), gone);

    /// <summary>A customer's side of a stall: a heap, and on it two pieces that can be picked up.
    /// Local axes are the customer's own.</summary>
    private Kit Offered(Good good, bool low, float rx = .23f, float rz = .2f)
    {
        var heap = Station.BuyerHeap(low);
        Vector3 a = Station.Buy(low, 0), b = Station.Buy(low, 1);
        if (Wares.Flat(good)) Display(good, heap.X, heap.Y, heap.Z, rx, rz, a, b);
        else
        {
            Tray(heap.X, heap.Y - .012f, heap.Z, Max(rx, rz) * 1.04f);
            Heap(good, heap.X, heap.Y, heap.Z, rx, rz, .185f, a, b);
        }
        Transform3D[] places = [Loose(good, a), Loose(good, b)];
        return new([Thing(good, places[0]), Thing(good, places[1])], [.. places.Select(p => _c.Frame * p)]);
    }

    /// <summary>A seller's side: the heap being built up, a basket of more, a counter scale and a paper bag.</summary>
    private Kit Tended(Good good, bool low)
    {
        var heap = Station.SellerHeap(low);
        Vector3 a = Station.Sell(low, 0), b = Station.Sell(low, 1), basket = Station.Basket(low), scale = Station.Scale(low);
        if (Wares.Flat(good)) Display(good, heap.X, heap.Y, heap.Z, .2f, .19f, a, b);
        else
        {
            Tray(heap.X, heap.Y - .012f, heap.Z, .215f);
            Heap(good, heap.X, heap.Y, heap.Z, .2f, .2f, .185f, a, b);
        }
        Basket(basket.X, basket.Y, basket.Z, good == Good.Fold ? .185f : .15f, Station.BasketHigh);
        float r = Wares.Radius(good), pitch = Wares.Pitch(good);
        // Folded and packed things lie one on another, a little askew.
        if (Wares.Flat(good)) for (int i = 0; i < 2; i++) Lay(good, At(basket.X, basket.Y + Station.BasketFill - r - i * r * 2, basket.Z, _c.R(-.35f, .35f)));
        else for (float d = 0; d < .135f - r * .5f; d += pitch * .9f)
        {
            int n = d == 0 ? 1 : (int)(Tau * d / pitch);
            for (int i = 0; i < n; i++)
            {
                var p = basket + new Vector3(Sin(i * Tau / n) * d, Station.BasketFill - r * .5f + _c.R(-.006f, .006f), Cos(i * Tau / n) * d);
                Lay(good, Rest(good, p, i));
            }
        }
        Counterscale(scale);
        Transform3D[] places = [Loose(good, a), Loose(good, b), Loose(good, Station.Weighed(low, 0)), Loose(good, Station.Weighed(low, 1)), new(Basis.Identity, Station.Paper(low))];
        return new([Thing(good, places[0]), Thing(good, places[1]), Thing(Good.Paper, places[4], Colors.White)], [.. places.Select(p => _c.Frame * p)]);
    }

    /// <summary>A shopkeeper's beam scale: two brass pans on posts over an iron box, weights in the far one.</summary>
    private void Counterscale(Vector3 at)
    {
        float far = -.25f;
        _c.Box(at.X + far / 2, at.Y + .035f, at.Z, .34f, .05f, .12f, new("2f4a3c"), Stuff.Paint);
        _c.Box(at.X + far / 2, at.Y + .008f, at.Z, .37f, .016f, .15f, Iron, Stuff.Metal);
        _c.Fine(() =>
        {
            _c.Beam(new(at.X, at.Y + .075f, at.Z), new(at.X + far, at.Y + .085f, at.Z), .012f, .022f, Iron, Stuff.Metal);
            _c.Beam(new(at.X + far / 2, at.Y + .06f, at.Z), new(at.X + far / 2, at.Y + .12f, at.Z), .012f, .012f, Brass, Stuff.Metal);
        });
        for (int s = 0; s < 2; s++)
        {
            var p = at + new Vector3(s * far, s * .01f, 0);
            _c.Beam(p + Vector3.Up * .06f, p + Vector3.Up * Station.Pan, .014f, .014f, Iron, Stuff.Metal);
            _c.Turn(new Transform3D(Basis.Identity, p + Vector3.Up * Station.Pan), 26, Brass, Stuff.Metal, 1, (0, -.006f), (.07f, -.004f), (.105f, .012f), (.108f, .013f), (.104f, .016f), (.07f, .002f), (0, 0));
        }
        var w = at + new Vector3(far, Station.Pan + .01f, 0);
        foreach (var (x, z, r, h) in new[] { (-.02f, .01f, .03f, .045f), (.045f, -.02f, .02f, .028f), (.035f, .04f, .015f, .02f) })
            _c.Turn(new Transform3D(Basis.Identity, w + new Vector3(x, 0, z)), 6, Iron, Stuff.Metal, 0, (r * .94f, 0), (r, .003f), (r, h - .004f), (r * .85f, h), (0, h));
    }

    /// <summary>A trestle table, its top at <paramref name="top"/>.</summary>
    private void Trestle(float x, float z, float w, float d, float top)
    {
        _c.Box(x, top - .02f, z, w, .035f, d, Fresh, Stuff.Timber, 3);
        foreach (int s in new[] { -1, 1 })
        {
            foreach (int e in new[] { -1, 1 }) _c.Beam(new(x + s * (w / 2 - .05f), 0, z + e * (d / 2 - .03f)), new(x + s * (w / 2 - .06f), top - .03f, z + e * (d / 2 - .1f)), .04f, .035f, Old);
            _c.Beam(new(x + s * (w / 2 - .055f), top * .4f, z - d / 2 + .06f), new(x + s * (w / 2 - .055f), top * .4f, z + d / 2 - .06f), .025f, .03f, Old);
        }
    }

    /// <summary>A nanglo: the round, shallow bamboo tray most of Asan is sold from.</summary>
    private void Tray(float x, float y, float z, float r)
    {
        _c.Turn(new Vector3(x, y, z), 32, Near("b08a52", .1f), Stuff.Jute, (r * .9f, 0), (r * .99f, .012f), (r * 1.035f, .05f), (r * 1.04f, .058f), (r * 1.015f, .062f), (r * .99f, .056f), (r * .94f, .016f), (0, .012f));
    }

    private void Basket(float x, float y, float z, float r, float h, Color? tint = null)
    {
        _c.Turn(new Vector3(x, y, z), 28, tint ?? Near("9a7443", .1f), Stuff.Jute, (r * .72f, 0), (r * .86f, h * .35f), (r * .99f, h * .92f), (r * 1.05f, h * .93f), (r * 1.07f, h * .97f), (r * 1.04f, h * 1.01f), (r * .98f, h), (r * .95f, h * .92f));
        _c.Shade = .4f;
        _c.Turn(new Vector3(x, y, z), 28, new("5a4226"), Stuff.Jute, (r * .95f, h * .95f), (r * .84f, h * .35f), (0, h * .33f));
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
        _c.Turn(at, 24, skin, Stuff.Jute, white ? 1 : 0, (r * .8f, 0), (r * 1.03f, h * .14f), (r * 1.06f, h * .5f), (r * .97f, h * .86f), (r * 1.06f, h * .9f),
            (r * 1.1f, h * .97f), (r * 1.02f, h * 1.02f), (r * .9f, h * .98f));
        _c.Turn(at, 24, new Color(tint), Stuff.Grain, form, (r * .95f, h * .95f), (r * .7f, h * .95f + r * .22f), (r * .32f, h * .95f + r * .4f), (0, h * .95f + r * .47f));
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
        _c.Turn(new Vector3(x, y, z), 24, Steel, Stuff.Metal, (r * .7f, 0), (r * 1.02f, r * .34f), (r * 1.07f, r * .34f), (r * .98f, r * .3f));
        _c.Turn(new Transform3D(Basis.Identity, new(x, y, z)), 24, new Color(tint), Stuff.Grain, 2, (r * .99f, r * .3f), (r * .66f, r * (.32f + steep * .34f)),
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

    /// <summary>A brass gagri, karuwa, lota or lamp: one silhouette per kind.</summary>
    private void Vessel(float x, float y, float z, int kind, float s, Color? tint = null)
    {
        var at = new Vector3(x, y, z);
        var c = tint ?? _c.Pick(new Color("d6a044"), new Color("c98f3a"), new Color("b8693a"), new Color("dcae56"));
        switch (kind % 6)
        {
            case 0:
                _c.Turn(new Transform3D(Basis.Identity, at), 28, c, Stuff.Metal, 1, (.4f * s, 0), (.46f * s, .03f * s), (.86f * s, .35f * s), (s, .72f * s), (.88f * s, 1.05f * s),
                    (.45f * s, 1.32f * s), (.36f * s, 1.46f * s), (.42f * s, 1.62f * s), (.58f * s, 1.7f * s), (.56f * s, 1.72f * s), (.34f * s, 1.5f * s));
                break;
            case 1:
                _c.Turn(new Transform3D(Basis.Identity, at), 28, c, Stuff.Metal, 1, (.5f * s, 0), (.78f * s, .3f * s), (.8f * s, .6f * s), (.5f * s, .88f * s), (.46f * s, 1.02f * s),
                    (.66f * s, 1.12f * s), (.62f * s, 1.12f * s), (.4f * s, .98f * s));
                break;
            case 2:
                _c.Turn(new Transform3D(Basis.Identity, at), 28, c, Stuff.Metal, 0, (.6f * s, 0), (s * 1.1f, .24f * s), (1.24f * s, .56f * s), (1.32f * s, .58f * s), (1.2f * s, .54f * s),
                    (1.02f * s, .2f * s), (0, .06f * s));
                break;
            case 3: // Stacked plates
                for (int i = 0; i < 6; i++)
                    _c.Turn(at + Vector3.Up * (i * .075f * s), 26, c, Stuff.Metal, (.7f * s, 0), (1.16f * s, .1f * s), (1.2f * s, .1f * s), (.72f * s, .02f * s));
                break;
            case 4: // Panas, the standing oil lamp
                _c.Turn(at, 26, c, Stuff.Metal, (.62f * s, 0), (.6f * s, .1f * s), (.16f * s, .26f * s), (.12f * s, .8f * s), (.2f * s, .88f * s), (.1f * s, .98f * s), (.12f * s, 1.5f * s),
                    (.5f * s, 1.68f * s), (.52f * s, 1.74f * s), (.12f * s, 1.66f * s), (.1f * s, 2 * s), (0, 2.2f * s));
                break;
            default: // Bell
                _c.Turn(at, 26, c, Stuff.Metal, (.7f * s, 0), (.62f * s, .1f * s), (.44f * s, .5f * s), (.36f * s, .86f * s), (.12f * s, 1.02f * s), (.1f * s, 1.2f * s), (0, 1.24f * s));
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

    // The flower is painted orange: this tint turns it to another colour.
    private Color Bloom(string hex)
    {
        var c = Near(hex, .1f);
        return new(c.R / .93f, c.G / .56f, c.B / .1f);
    }

    /// <summary>A garland: marigolds threaded on a string between two points.</summary>
    private void Garland(Vector3 a, Vector3 b, float sag, float size = .028f, string? tint = null)
    {
        _c.Wire(a, b, sag, .0035f, new("cdbb93"), sag > 0 ? 14 : 1);
        // The heads touch all the way along, however steeply the string hangs.
        const int steps = 60;
        Vector3 On(float t) => a.Lerp(b, t) + Vector3.Down * (4 * sag * t * (1 - t));
        float length = 0;
        for (int k = 0; k < steps; k++) length += On((float)k / steps).DistanceTo(On((k + 1f) / steps));
        int n = Math.Max(3, (int)(length / (size * 1.2f)));
        float gone = 0;
        for (int i = 0, k = 0; i <= n; i++)
        {
            float along = length * i / n;
            var p = On((float)k / steps);
            while (k < steps)
            {
                var q = On((k + 1f) / steps);
                float step = p.DistanceTo(q);
                if (gone + step >= along) { p = p.MoveToward(q, along - gone); break; }
                (gone, p) = (gone + step, q);
                k++;
            }
            Lay(Good.Marigold, new(Basis.FromEuler(new(_c.R(0, 6), _c.R(0, 6), _c.R(0, 6))).Scaled(Vector3.One * (size / .034f)), p), Bloom(tint ?? (i % 9 < 6 ? "ee8a12" : "f2bd1e")));
        }
    }

    /// <summary>Glass beads: a hank of strings that hangs from a peg.</summary>
    private void Beads(float x, float y, float z, float drop, Color tint, float w = .05f)
    {
        _c.Sheet((u, v) => new(x + (u - .5f) * w * (.5f + .5f * Sin(PI * (1 - v))) * 1.6f, y - drop * (1 - v), z + .012f * Sin(PI * u)), 3, 4, new(.03f, drop * 6), tint, Stuff.Grain, 1);
    }

    // Aluminium momo tiers on a low stove. Without its lid the top tier shows its dumplings.
    private void Steamer(float x, float y, float z, bool open, params ReadOnlySpan<Vector3> clear)
    {
        var tin = new Color("c3c6c6");
        _c.Turn(new Vector3(x, y, z), 26, Iron, Stuff.Metal, (.2f, 0), (.2f, .05f), (.14f, .06f));
        _c.Turn(new Vector3(x, y + .06f, z), 34, tin, Stuff.Metal, (.2f, 0), (.238f, .02f), (.24f, .11f), (.252f, .115f), (.252f, .122f));
        _c.Turn(new Vector3(x, y + .18f, z), 34, tin, Stuff.Metal, (.238f, 0), (.238f, .085f), (.25f, .09f), (.25f, .1f));
        _c.Turn(new Vector3(x, y + .28f, z), 34, tin, Stuff.Metal, (.238f, 0), (.238f, .085f), (.25f, .092f), (.25f, .1f), (.243f, .1f), (.232f, .085f), (.232f, .06f), (0, .06f));
        foreach (int s in new[] { -1, 1 })
            for (int k = 0; k < 2; k++)
            {
                Span<Vector3> ear = [new(x + s * .238f, y + .24f + k * .1f, z - .04f), new(x + s * .27f, y + .24f + k * .1f, z - .035f), new(x + s * .272f, y + .24f + k * .1f, z + .035f), new(x + s * .238f, y + .24f + k * .1f, z + .04f)];
                _c.Tube(ear, .005f, 6, tin, Stuff.Metal);
            }
        for (float d = .05f; d < .21f; d += .062f)
        {
            int n = (int)(Tau * d / .062f);
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3(x + Sin(i * Tau / n) * d, y + .36f, z + Cos(i * Tau / n) * d);
                bool free = true;
                foreach (var c in clear) free &= (p - c with { Y = p.Y }).Length() > .055f;
                if (free) Lay(Good.Momo, At(p.X, p.Y, p.Z, _c.R(0, 6)));
            }
        }
        if (!open) Lay(Good.Lid, At(x, y + Station.Tier + Station.Lid, z), Colors.White);
        _steam.Add((_c.Frame * new Vector3(x, y + .6f, z), 1f));
    }

    private void Kettle(float x, float y, float z, float yaw = 0) => Lay(Good.Kettle, At(x, y + Station.Bail, z, yaw), Colors.White);

    // A clay-lined stove, its three lugs <see cref="Station.Hob"/> above its foot.
    private void Stove(float x, float y, float z)
    {
        _c.Turn(new Vector3(x, y, z), 28, new("7a4a34"), Stuff.Brick, (.155f, 0), (.165f, .02f), (.17f, .13f), (.16f, .15f), (.12f, .15f), (.11f, .06f));
        _c.Turn(new Vector3(x, y + .07f, z), 16, new("ff7a22"), Stuff.Glow, (.11f, 0), (0, .025f));
        for (int i = 0; i < 3; i++) _c.Box(At(x + .135f * Sin(i * Tau / 3), y + .155f, z + .135f * Cos(i * Tau / 3), i * Tau / 3), new(.03f, .03f, .05f), Iron, Stuff.Metal);
    }

    // A steel tray of tea glasses, clear of the one that is being filled.
    private void Glasses(float x, float y, float z, int n, params ReadOnlySpan<Vector3> clear)
    {
        _c.Turn(new Vector3(x, y, z), 32, Steel, Stuff.Metal, (.16f, 0), (.178f, .004f), (.186f, .02f), (.189f, .021f), (.18f, .006f), (0, .004f));
        for (int i = 0; i < n; i++)
        {
            float a = i * 2.4f, d = .037f * Sqrt(i + .3f);
            var p = new Vector3(x + Sin(a) * d, y + .05f, z + Cos(a) * d);
            bool free = d < .15f;
            foreach (var c in clear) free &= (p - c with { Y = p.Y }).Length() > .062f;
            if (free) Lay(Good.Glass, new(Basis.Identity, p), Colors.White);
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
