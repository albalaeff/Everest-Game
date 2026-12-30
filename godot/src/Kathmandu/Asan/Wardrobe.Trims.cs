using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What goes on the head, round the neck and under the feet.</summary>
internal sealed partial class Wardrobe
{
    /// <summary>A Dhaka topi with a higher front and a slanted, folded crown.</summary>
    internal void Topi()
    {
        if (_r.Id == "m022") UncapKeeper();
        var fit = Fit(a => .003f - .004f * Cos(a) + .002f * Sin(a));
        Crown(fit, 14, (a, v) =>
        {
            float up = Min(1, v * 1.4f), shut = Mathf.SmoothStep(.69f, 1, v);
            float crest = fit.Top + .022f + .012f * Cos(a) + .007f * Sin(a);
            float r = fit.Seat(a) * (1 - .1f * up) * (1 - shut);
            float fold = .012f * Abs(Sin(a)) * Sin(PI * shut);
            float y = Mathf.Lerp(Mathf.Lerp(fit.Rim(a), crest, up), fit.Top + .006f, shut);
            return (y - fold, r);
        });
    }

    // Male_Adult_17 has a baseball cap in the head surface. Its pinstriped
    // panels are also his only scalp above the ears. Carry his nape hair up
    // over them and smooth out the downward-facing lip across both temples.
    private int[]? _scalp;
    private void UncapKeeper()
    {
        var peak = new List<int>();
        var skull = new HashSet<Vector3>();
        var panels = new HashSet<Vector3>();
        float z = _r.Bind[_r.Crown].Origin.Z + .015f;
        for (int i = _body; i < _head; i++)
        {
            var v = _v[i];
            // The two sides of the visor are separate UV islands in the
            // upper corners of m022_head. They meet the scalp at split UVs.
            if (v.Uv.Y < .225f && Abs(v.Uv.X - .5f) > .2f)
            {
                peak.Add(i);
                continue;
            }
            skull.Add(v.At);
            if (v.Uv.Y > .72f && (v.Uv.X > .26f || v.At.Z < 0))
            {
                panels.Add(v.At);
                float u = .02f + .14f * (v.Uv.X - .2f);
                float y = .32f + .35f * (v.Uv.Y - .72f);
                _v[i] = v with { Uv = new(u, y) };
            }
        }

        // Keep just the two root edges, in left-to-right order. They have
        // unequal counts. Use the shorter diagonal at each step to close
        // the forehead without stretching it to the end of the old peak.
        List<int> lower = [], upper = [], seam = [];
        peak.Sort((a, b) => _v[a].Uv.X.CompareTo(_v[b].Uv.X));
        foreach (int i in peak)
        {
            var v = _v[i];
            if (!skull.Contains(v.At)) continue;
            (v.Uv.X < .5f ? lower : upper).Add(i);
            panels.Add(v.At);
            _v[i] = v with { Uv = new(.08f + .6f * v.At.X, .35f + _brow - v.At.Y) };
        }
        for (int i = _body; i < _head; i++)
        {
            var v = _v[i];
            if (!panels.Contains(v.At)) continue;
            // Draw the rolled edge into the hair along the rays of an
            // oval through the temples. Keep the angle round the skull.
            var p = v.At;
            float temple = Mathf.SmoothStep(.05f, .068f, Abs(p.X)) * Mathf.SmoothStep(.005f, .025f, p.Z)
                * Mathf.SmoothStep(_brow + .04f, _brow - .003f, p.Y);
            if (temple > 0)
            {
                float radius = new Vector2(p.X / .082f, (p.Z - .017f) / .09f).Length();
                float scale = Mathf.Lerp(1, 1 / radius, .96f * temple);
                p.X *= scale;
                p.Z = .017f + (p.Z - .017f) * scale;
            }
            var n = new Vector3(p.X, (p.Y - _brow) * .5f, p.Z - z);
            _v[i] = v with { At = p, Normal = n.Normalized() };
        }
        upper.Reverse();
        int a = 0, b = 0;
        while (a + 1 < lower.Count || b + 1 < upper.Count)
        {
            int lo = lower[a], hi = upper[b];
            bool advance = b + 1 == upper.Count || a + 1 < lower.Count &&
                _v[hi].At.DistanceSquaredTo(_v[lower[a + 1]].At) < _v[lo].At.DistanceSquaredTo(_v[upper[b + 1]].At);
            int next = advance ? lower[++a] : upper[++b];
            if (_v[lo].At != _v[hi].At && _v[lo].At != _v[next].At && _v[hi].At != _v[next].At)
                seam.AddRange([lo, hi, next]);
        }

        // Fit and draw the same surface. Reuse the old triangle slots to
        // keep garment offsets intact. Other looks still use the shared rig.
        _scalp = (int[])_r.Head.Index.Clone();
        int slot = 0;
        for (int t = 0; t < _scalp.Length; t += 3)
        {
            if (!peak.Contains(_body + _scalp[t])) continue;
            for (int k = t; k < t + 3; k++)
            {
                _scalp[k] = slot < seam.Count ? seam[slot++] - _body : 0;
                _i[_r.Body.Index.Length + k] = _body + _scalp[k];
            }
        }
    }

    /// <summary>The knit stretches over the ears, then rolls up into a ribbed cuff.</summary>
    internal void Beanie()
    {
        var fit = Fit(a => -.007f - .045f * Mathf.SmoothStep(.72f, 1.57f, Abs(a)) - .021f * Mathf.SmoothStep(1.7f, 2.7f, Abs(a)));
        int start = _v.Count;
        float ease = _cut == 'm' ? .013f : .022f + .006f * (_tailorSeed % 3);
        Crown(fit, 14, (a, v) =>
        {
            var (y, r) = Rounded(fit, a, v, ease);
            float dart = .5f + .5f * Cos(6 * a + .7f * v);
            float draw = (1 - v) * Mathf.SmoothStep(.1f, .77f, v);
            return (y, r + draw * (.012f * dart - .018f * Cos(a)));
        });
        for (int i = start; i < _v.Count; i++)
        {
            int column = (i - start) % (HeadFit.Columns + 1), row = (i - start) / (HeadFit.Columns + 1);
            if (column % 8 == 4 && row >= 4)
                _v[i] = _v[i] with { Tint = _tint.Darkened(.08f) };
        }
        var saved = (_weave, _tint);
        _weave = Weave.Rib;
        _tint = _tint.Darkened(.085f);
        OverBand(fit, rolled: true);
        (_weave, _tint) = saved;
    }

    /// <summary>A cap with a curved, double-layer peak.</summary>
    internal void Cap()
    {
        var fit = Fit(a => .003f - .013f * Mathf.SmoothStep(.86f, 1.92f, Abs(a)));
        Crown(fit, 12, (a, v) => Rounded(fit, a, v, .01f));
        Peak(fit, .072f);
    }

    /// <summary>The crown of a felt hat pinches at the temples above the band.</summary>
    internal void Brim(float wide, float high, float droop)
    {
        var fit = Fit(a => .004f - .003f * Cos(a));
        Crown(fit, 12, (a, v) =>
        {
            float up = Min(1, v / .67f), shut = Mathf.SmoothStep(.66f, 1, v);
            float pinch = .18f * up * Mathf.SmoothStep(.35f, .75f, Abs(a)) * Mathf.SmoothStep(1.3f, .8f, Abs(a));
            float y = Mathf.Lerp(fit.Rim(a), Max(fit.Top + .023f, fit.Brow + high), up);
            float r = (fit.Seat(a) - .011f * up) * (1 - pinch) * (1 - shut);
            return (Mathf.Lerp(y, fit.Top + .008f, shut), r);
        });
        Peak(fit, wide, droop);
    }

    // A closed rounded return, then back along the underside to the crown.
    private void Peak(HeadFit fit, float wide, float droop = 0, bool helmet = false)
    {
        bool full = droop > 0;
        const int Arc = 8;
        int segments = full ? HeadFit.Columns : 2 * Arc;
        float thickness = helmet ? .006f : .0038f;
        Weave2((u, v) =>
        {
            float a = (u - .5f) * Tau * segments / HeadFit.Columns;
            float reach = full ? 1 : Mathf.SmoothStep(PI / 3, .37f, Abs(a));
            float t = Min(1, 2.4f * Min(v, 1 - v));
            float edge = Mathf.SmoothStep(.41f, .59f, v);
            float y = fit.Rim(a) + (helmet ? .025f : .004f) - thickness * edge * reach;
            float r = fit.Seat(a) + (helmet ? .014f : -.003f);
            if (full)
                y += t * t * (-droop * (1.2f - .5f * Abs(Sin(a))) + (droop < .02f ? .019f * Abs(Sin(a)) : 0));
            else y -= t * reach * (t * (helmet ? .015f : .012f) + .008f * (1 - Cos(a)));
            return Fixed(fit.On(a, y, r + reach * (t * wide + .0015f * Sin(PI * edge))));
        }, segments, 12, new(full ? .6f : .2f, wide * 2), fit.Centre);
    }

    /// <summary>Follow the hat over the first few centimetres above its brim.</summary>
    internal void Hatband()
    {
        if (_lining is { } fit) OverBand(fit, rolled: false);
    }

    // Turn the upper and lower edges back onto the actual crown triangles,
    // including where the side of a cap has stretched to clear the ear.
    private void OverBand(HeadFit fit, bool rolled)
    {
        Weave2((u, v) =>
        {
            const int stride = HeadFit.Columns + 1;
            int i = _crownStart + Mathf.RoundToInt(u * HeadFit.Columns);
            float a = (u - .5f) * Tau;
            float rise = rolled ? (.042f + .005f * Cos(a * 2 + .65f)) * v : .006f + .021f * v;
            float y = fit.Rim(a) + rise;
            while (i + stride < _crownStart + stride * _crownRows && _v[i + stride].At.Y < y) i += stride;
            var p = _v[i].At;
            var q = _v[i + stride].At;
            var on = p.Lerp(q, Mathf.Clamp((y - p.Y) / Max(.0001f, q.Y - p.Y), 0, 1));
            float edge = Mathf.SmoothStep(0, .21f, v) * Mathf.SmoothStep(1, .79f, v);
            float extra = (rolled ? .009f : .003f) * edge - .0005f;
            return Fixed(on + new Vector3(Sin(a), 0, Cos(a)) * extra);
        }, HeadFit.Columns, rolled ? 8 : 4, new(.6f, rolled ? .045f : .021f), fit.Centre);
    }

    /// <summary>The helmet clears the uncompressed hair. Its foam liner takes
    /// up the space between hard shell and skin when riding.</summary>
    internal void Helmet(int dye, Color shell)
    {
        Use(0, Weave.Glass, new("17181a"), Prop.Helmet);
        var fit = Fit(a => .008f - .108f * Mathf.SmoothStep(.85f, 1.31f, Abs(a)), helmet: true);
        Use(dye, Weave.Glass, shell, Prop.Helmet);
        Crown(fit, 16, (a, v) =>
        {
            float equator = fit.Brow + .011f;
            float height = fit.Top + .029f - equator;
            float y = equator + height * Sin(v * PI * .5f) + (fit.Rim(a) - equator) * Pow(1 - v, 3);
            float lat = Mathf.Clamp((y - equator) / height, 0, 1);
            return (y, (fit.Seat(a) + .021f) * Sqrt(1 - lat * lat));
        });
        Use(0, Weave.Glass, new("17181a"), Prop.Helmet);
        Peak(fit, .064f, helmet: true);
        float chin = 9, ahead = 0;
        for (int i = _body; i < _head; i++)
            if (_v[i].At.Y < chin && _v[i].At.Y > fit.Brow - .182f && _v[i].At.Z > fit.Z + .066f && Abs(_v[i].At.X) < .02f)
                (chin, ahead) = (_v[i].At.Y, _v[i].At.Z);
        if (chin > 8) (chin, ahead) = (fit.Brow - .147f, fit.Z + .078f);
        // A single fastening under the jaw joins both sides of the strap.
        var catchAt = new Vector3(0, Max(chin, fit.Brow - .153f) - .004f, Min(ahead, fit.Z + .072f));
        var across = Vector3.Right * .016f;
        Rod(catchAt - across, catchAt + across, .006f, _r.Crown, 8);
        foreach (int s in new[] { -1, 1 })
        {
            float a = s * 1.35f;
            var at = fit.On(a, fit.Rim(a), fit.Seat(a) + .01f);
            Rod(at, catchAt + across * (.84f * s), .005f, _r.Crown, 6);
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
            // Deflect the lower outside fold around the actual collar. The
            // top of the roll follows the neck while the lower part sits on the coat.
            var p = new Vector3(Sin(a) * (r + .017f * Cos(t)), y + (.039f + .005f * Sin(a * 3)) * Sin(t), c.Z + Cos(a) * (r + .017f * Cos(t)));
            var outside = worn.Clear(p, c.Z, .004f);
            float neck = Mathf.Lerp(.28f, .81f, Mathf.SmoothStep(y - .03f, y + .03f, p.Y));
            float lift = Mathf.SmoothStep(-.4f, .75f, Cos(t));
            p = p.MoveToward(outside, lift * .014f);
            return new Vertex { At = p, Along = -1, B0 = _r.Neck, W0 = neck, B1 = _r.Spine2, W1 = 1 - neck };
        }, 24, 8, new(.6f, .12f), c);
        // The ends are folded lengthwise, thick in the middle. The shorter one lies over the longer where they come out of the wind.
        foreach (int s in both ? new[] { -1, 1 } : [1])
        {
            int start = _v.Count;
            float top = c.Y - .04f, end = _waist + (s > 0 ? .05f : .16f), x0 = s * .016f;
            Weave2((u, v) =>
            {
                float y = Mathf.Lerp(top, end, v), x = x0 + s * .034f * Mathf.SmoothStep(0, .6f, v) + (u - .5f) * Mathf.Lerp(.055f, .078f, Min(1, v * 2));
                var p = worn.On(x, y, 1, .005f + (s < 0 ? .007f : 0) + .012f * Sin(u * PI) + .003f * Sin(u * 9 + v * 7), new(.012f, .03f));
                float tucked = Mathf.SmoothStep(.28f, 0, v);
                p.Z = Max(p.Z, Mathf.Lerp(p.Z, c.Z + round[0] + .034f, tucked));
                var on = Blend(worn.Cling(p), Rigid(p, _r.Neck), .34f * tucked);
                return on with { Free = (int)(8 * v * v), At = p, Along = -1 };
            }, 6, 14, new(.12f, top - end), new(0, 1.2f, -.3f));
            Turn(start + 14 * 7, 6, 1, c, .004f);
            Turn(start, 14, 7, c, .003f);
            Turn(start + 6, 14, 7, c, .003f);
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
