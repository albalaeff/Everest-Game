using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What goes on the head, round the neck and under the feet.</summary>
internal sealed partial class Wardrobe
{
    /// <summary>A Dhaka topi: a soft cap, taller in front, its top folded down to a slanting crease. Bhaktapur's is the same in black.</summary>
    internal void Topi()
    {
        float brow = _brow + .004f;
        var c = new Vector3(0, brow, _r.Bind[_r.Crown].Origin.Z + .02f);
        Weave2((u, v) =>
        {
            float a = u * Tau, r = HeadRadius(a, brow, c) + .008f;
            float high = .071f + .011f * Cos(a) + .008f * Sin(a);
            // Up the side, over a soft rim, and in to the crease, which lies lower than the rim and runs from the front to the back.
            float rise = Mathf.SmoothStep(0, .62f, v), shut = Mathf.SmoothStep(.6f, 1, v);
            float x = Sin(a) * r * (1 - .13f * rise), z = Cos(a) * r * (1 - .09f * rise);
            float y = brow - .008f * Cos(a) + high * (v < .62f ? v / .62f : 1) + .004f * Sin(Mathf.Clamp((v - .5f) / .3f, 0, 1) * PI) - .017f * shut;
            return Rigid(new(x * (1 - shut) + .014f * rise, y, c.Z + z * (1 - .35f * shut)), _r.Crown);
        }, 28, 12, new(.6f, .16f), c);
        Bald(brow + .012f);
    }

    // Something round the skull, from its rim up: for every angle and every row a height over the brow and how far from the head's axis.
    private void Hat(int rows, Func<float, float, (float Up, float Out)> shape, float around = Tau, int n = 26)
    {
        var c = new Vector3(0, _brow, _r.Bind[_r.Crown].Origin.Z + .015f);
        Weave2((u, v) =>
        {
            float a = (u - .5f) * around;
            var (up, r) = shape(a, v);
            return Rigid(new(Sin(a) * r, c.Y + up, c.Z + Cos(a) * r), _r.Crown);
        }, n, rows, new(.6f * around / Tau, .2f), c);
    }

    // The skull at the brow. What a full head of hair adds goes under the hat.
    private float Skull(float a) => Min(HeadRadius(a, _brow, new(0, _brow, _r.Bind[_r.Crown].Origin.Z + .015f)), 1 / Sqrt(Sin(a) * Sin(a) / (.083f * .083f) + Cos(a) * Cos(a) / (.106f * .106f)));

    // The round of a head under soft cloth: v from 0 at the brow to 1 at the top.
    private static (float Up, float Out) Dome(float skull, float v, float high) => (high * Sin(v * PI / 2), skull * Pow(Max(0, Cos(v * PI / 2)), .72f));

    /// <summary>A knitted cap, pulled down over the ears, with its rim turned up.</summary>
    internal void Beanie()
    {
        float Rim(float a) => -.012f - .034f * Mathf.SmoothStep(.7f, 1.7f, Abs(a)) - .03f * Mathf.SmoothStep(1.9f, 2.7f, Abs(a));
        // Six shaped panels cinch into the crown. The extra length of a softer
        // knit is taken towards the nape instead of swelling the whole skull.
        int start = _v.Count;
        float ease = _cut == 'm' ? .012f : .021f + .006f * (_tailorSeed % 3);
        Hat(12, (a, v) =>
        {
            var (up, r) = Dome(Skull(a) + .009f, v, .11f);
            float draw = Mathf.SmoothStep(.28f, .85f, v);
            float dart = .5f + .5f * Cos(6 * a + .7f * v);
            float sag = ease * draw * (.76f - .31f * Cos(a) * (1 - v));
            float extra = (1 - v) * draw * (.011f * dart - .018f * Cos(a));
            return (up + sag + Rim(a) * Pow(1 - v, 4), r + extra);
        }, n: 36);
        for (int i = start; i < _v.Count; i++)
        {
            int column = (i - start) % 37, row = (i - start) / 37;
            if (column % 6 == 3 && row >= 4)
                _v[i] = _v[i] with { Tint = _tint.Darkened(.08f) };
        }
        // A separate rib knit with its outer lip rolled back towards the body
        // of the hat, leaving a soft shadow at the fold.
        var saved = (_weave, _tint);
        _weave = Weave.Rib;
        _tint = _tint.Darkened(.085f);
        Hat(7, (a, v) =>
        {
            float high = .045f + .006f * Cos(a * 2 + .65f);
            float turn = Mathf.SmoothStep(0, .25f, v) * Mathf.SmoothStep(1, .77f, v);
            return (Rim(a) - .004f + high * v, Skull(a) + .0075f + .0095f * turn);
        }, n: 36);
        (_weave, _tint) = saved;
        Bald(_brow + .012f, .062f, .03f);
    }

    /// <summary>A cap with a peak.</summary>
    internal void Cap()
    {
        Hat(9, (a, v) =>
        {
            var (up, r) = Dome(Skull(a) + .009f, v, .094f);
            return (up + .004f - .014f * Mathf.SmoothStep(.7f, 1.7f, Abs(a)) * (1 - v), r);
        });
        Hat(3, (a, v) => (.008f - .02f * v * v + .012f * (1 - Cos(a)) * v, Skull(a) + .004f + .07f * v * Mathf.SmoothStep(1.05f, .3f, Abs(a))), 2.1f, 14);
        Bald(_brow + .02f);
    }

    /// <summary>A hat with a brim all round: felt for the old men, cotton against the sun for those who come to see the mountains.</summary>
    internal void Brim(float wide, float high, float droop)
    {
        // The crown narrows upwards and is pressed in along the middle.
        Hat(8, (a, v) =>
        {
            float up = Min(1, v / .7f), shut = Mathf.SmoothStep(.7f, 1, v);
            // The front is pinched between finger and thumb.
            float pinch = 1 - .2f * up * Mathf.SmoothStep(.35f, .75f, Abs(a)) * Mathf.SmoothStep(1.3f, .8f, Abs(a));
            return (.006f + high * (up - .24f * shut * Abs(Cos(a))), (Skull(a) + .008f - .014f * up) * pinch * (1 - shut));
        });
        Hat(4, (a, v) => (.006f - droop * v * v * (1.2f - .5f * Abs(Sin(a))) + .02f * v * v * Abs(Sin(a)) * (droop < .02f ? 1 : 0), Skull(a) + .006f + wide * v));
        Bald(_brow + .016f);
    }

    /// <summary>The band of a hat.</summary>
    internal void Hatband() => Hat(2, (a, v) => (.008f + .022f * v, Skull(a) + .0105f - .003f * v));

    /// <summary>An open helmet with its peak and strap, for whoever rides in front on a motorbike.</summary>
    internal void Helmet(int dye, Color shell)
    {
        float brow = _brow, top = brow + .085f;
        var c = new Vector3(0, brow - .005f, _r.Bind[_r.Crown].Origin.Z + .015f);
        float fore = HeadRadius(0, brow, c) + .032f, back = HeadRadius(PI, brow, c) + .036f, side = HeadRadius(PI / 2, brow, c) + .036f, high = top + .036f - c.Y;
        float Out(float a) => 1 / Sqrt(Sin(a) * Sin(a) / (side * side) + Cos(a) * Cos(a) / (Cos(a) > 0 ? fore * fore : back * back));
        // Over the brow in front, down past the ears and to the nape.
        float Rim(float a) => c.Y + Mathf.Lerp(.022f, -.128f, Mathf.SmoothStep(.82f, 1.3f, Abs(a)));
        Vector3 On(float a, float v, float swell)
        {
            float rim = Rim(a) - c.Y, r = Out(a) + swell, y;
            float low = rim >= 0 ? Asin(rim / high) : 0, up = rim >= 0 ? v : Min(1, v / .66f);
            float lift = Mathf.Lerp(PI / 2, low, up);
            (r, y) = (r * Cos(lift), (high + swell) * Sin(lift));
            if (rim < 0 && v > .66f) { float down = (v - .66f) / .34f; y = rim * down; r *= 1 - .07f * down * down; }
            return new(Sin(a) * r, c.Y + y, c.Z + Cos(a) * r);
        }
        Use(dye, Weave.Glass, shell, Prop.Helmet);
        Weave2((u, v) => Rigid(On((u - .5f) * Tau, v, 0), _r.Crown), 30, 11, new(1, 1), c);
        Use(0, Weave.Glass, new("17181a"), Prop.Helmet);
        // A rubber edge that turns in towards the head, and a peak.
        Weave2((u, v) => Rigid(On((u - .5f) * Tau, 1, v < .4f ? .003f : -.026f) + Vector3.Down * (v < .1f ? -.008f : .004f), _r.Crown), 30, 3, new(1, 1), c);
        Weave2((u, v) =>
        {
            float a = (u - .5f) * 2.1f, r = Out(a) - .004f + .062f * v * Cos(a * 1.35f);
            return Rigid(new(Sin(a) * r, c.Y + .05f - .012f * v, c.Z + Cos(a) * r), _r.Crown);
        }, 14, 2, new(1, 1), c + Vector3.Down * .3f);
        // Straps from both sides to under the chin.
        float chin = 9, ahead = 0;
        for (int i = _body; i < _head; i++) if (_v[i].At.Y < chin && _v[i].At.Z > c.Z + .05f && Abs(_v[i].At.X) < .02f) (chin, ahead) = (_v[i].At.Y, _v[i].At.Z);
        if (chin > 8) return;
        chin = Max(chin, brow - .155f);
        foreach (int s in new[] { -1, 1 }) Rod(On(s * 1.35f, 1, -.012f), new(s * .008f, chin - .006f, Min(ahead, c.Z + .07f)), .005f, _r.Crown, 5);
    }

    // What is under a hat: hair and scalp above its rim aren't drawn, and just beneath they are pressed in as far as the hat is wide,
    // and further down where it is pulled over the nape.
    private void Bald(float above, float pressed = .02f, float nape = 0)
    {
        var c = new Vector3(0, _brow, _r.Bind[_r.Crown].Origin.Z + .015f);
        float full = Skull(0), side = Skull(PI / 2), back = Skull(PI);
        for (int i = _body; i < _hide.Length; i++)
        {
            var p = _v[i].At;
            Vector2 off = new(p.X, p.Z - c.Z);
            if (p.Y > above) _hide[i] = true;
            if (p.Y < above - pressed - nape * Mathf.SmoothStep(-.02f, -.07f, off.Y)) continue;
            // The top of what is still drawn goes no further up: there the hat narrows.
            if (p.Y > above + .01f) _v[i] = _v[i] with { At = p = p with { Y = above + .01f } };
            float r = off.Length(), wide = 1 / Sqrt(off.X * off.X / (side * side) + off.Y * off.Y / (off.Y > 0 ? full * full : back * back)) * r - .005f;
            // The face stays as it is.
            if (r > wide && off.Y < .05f) _v[i] = _v[i] with { At = p with { X = off.X / r * wide, Z = c.Z + off.Y / r * wide } };
        }
    }

    /// <summary>Only the hair that is painted on the head.</summary>
    internal void Cropped()
    {
        for (int i = _head; i < _hide.Length; i++) _hide[i] = true;
    }

    /// <summary>No hair at all, nor a knot or a tail of it that is part of a woman's head: the scalp closes over its root.</summary>
    internal void Shaven()
    {
        for (int i = _head; i < _hide.Length; i++) _hide[i] = true;
        if (!_r.Woman) return;
        var crown = _r.Bind[_r.Crown].Origin;
        bool[] tail = new bool[_head];
        for (int i = _body; i < _head; i++)
            tail[i] = Weight(i, _r.Crown) > .5f && _v[i].At.Z - crown.Z < Mathf.Lerp(-.062f, -.1f, Mathf.SmoothStep(_brow - .14f, _brow - .05f, _v[i].At.Y));
        var root = Vector3.Zero;
        int n = 0;
        for (int t = 0; t < _skin.Length; t += 3)
            for (int k = 0; k < 3; k++)
                if (!tail[_skin[t + k]] && (tail[_skin[t + (k + 1) % 3]] || tail[_skin[t + (k + 2) % 3]])) (root, n) = (root + _v[_skin[t + k]].At, n + 1);
        for (int i = _body; i < _head && n > 0; i++) if (tail[i]) _v[i] = _v[i] with { At = root / n + Vector3.Back * .006f, Normal = new(0, -.6f, -.8f) };
    }

    /// <summary>A woollen scarf wound round the neck with one end or both hanging down in front.</summary>
    internal void Muffler(bool both)
    {
        var worn = new Worn(this);
        var c = _r.Bind[_r.Neck].Origin + new Vector3(0, .03f, .012f);
        // It lies close round the neck and its collar, lower in front than behind, thick, and never quite even.
        var round = worn.Ring(c.Y + .018f, c.Z, 24);
        for (int pass = 0; pass < 3; pass++)
        {
            var old = (float[])round.Clone();
            for (int i = 0; i < 24; i++) round[i] = Mathf.Clamp(old[i] * .5f + (old[(i + 1) % 24] + old[(i + 23) % 24]) * .25f, .05f, .078f);
        }
        Weave2((u, v) =>
        {
            float a = u * Tau, t = v * Tau, k = u * 24;
            int i = (int)k;
            float r = Mathf.Lerp(round[i % 24], round[(i + 1) % 24], k - i) + .015f + .006f * Cos(a), y = c.Y - .034f * Cos(a) + .004f * Sin(a * 5);
            var p = new Vector3(Sin(a) * (r + .017f * Cos(t)), y + (.039f + .005f * Sin(a * 3)) * Sin(t), c.Z + Cos(a) * (r + .017f * Cos(t)));
            return new Vertex { At = p, Along = -1, B0 = _r.Neck, W0 = .5f, B1 = _r.Spine2, W1 = .5f };
        }, 24, 8, new(.6f, .12f), c);
        // The ends are folded lengthwise, thick in the middle. The shorter one lies over the longer where they come out of the wind.
        foreach (int s in both ? new[] { -1, 1 } : [1])
        {
            float top = c.Y - .04f, end = _waist + (s > 0 ? .05f : .16f), x0 = s * .016f;
            Weave2((u, v) =>
            {
                float y = Mathf.Lerp(top, end, v), x = x0 + s * .034f * Mathf.SmoothStep(0, .6f, v) + (u - .5f) * Mathf.Lerp(.055f, .078f, Min(1, v * 2));
                var p = worn.On(x, y, 1, .005f + (s < 0 ? .007f : 0) + .012f * Sin(u * PI) + .003f * Sin(u * 9 + v * 7), new(.012f, .03f));
                return worn.Cling(p) with { Free = (int)(10 * v * v), At = p with { Z = Max(p.Z, Mathf.Lerp(c.Z + round[0] + .034f, p.Z, Mathf.SmoothStep(0, .3f, v))) } };
            }, 6, 14, new(.12f, top - end), new(0, 1.2f, -.3f));
        }
    }

    /// <summary>Coral and turquoise on a string, as the women of the north wear them.</summary>
    internal void Necklace()
    {
        var worn = new Worn(this);
        var neck = _r.Bind[_r.Neck].Origin;
        for (int i = 0; i < 17; i++)
        {
            float a = (i - 8) / 8f * 1.25f, x = Sin(a) * .074f, y = neck.Y + .03f - .15f * Cos(a);
            Use(0, Weave.Glass, i % 4 == 0 ? new("2c8f8a") : new Color("b5341f"));
            Ball(worn.On(x, y, 1, .004f), Vector3.One * (i == 8 ? .0125f : i % 4 == 0 ? .0085f : .0065f), _ => _r.Spine2, 6, 4);
        }
    }

    /// <summary>Most of the women were modelled in high heels. The shoe is filled in beneath, down to the ground: a low wedge.</summary>
    private void Soles()
    {
        static (int, int, int) Spot(Vector3 p) => ((int)Round(p.X * 5000), (int)Round(p.Y * 5000), (int)Round(p.Z * 5000));
        foreach (var leg in _r.Legs)
        {
            float ball = _r.Bind[leg.End].Origin.Z + .09f, ground = 9;
            var under = new HashSet<(int, int, int)>();
            for (int i = 0; i < _body; i++)
            {
                if (Weight(i, leg.End) < .5f) continue;
                var v = _v[i];
                ground = Min(ground, v.At.Y);
                if (v.At.Y < .075f && v.At.Z < ball && v.Normal.Y < -.4f) under.Add(Spot(v.At));
            }
            for (int i = 0; i < _body; i++)
                if (Weight(i, leg.End) >= .5f && under.Contains(Spot(_v[i].At))) _v[i] = _v[i] with { At = _v[i].At with { Y = ground } };
        }
    }
}
