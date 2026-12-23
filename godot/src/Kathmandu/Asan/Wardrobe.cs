using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What the shader does with a vertex.</summary>
internal enum Part { Body, Head, Hair, Cloth, Gear, Dyed }

/// <summary>Weaves and surfaces for <see cref="Part.Cloth"/> and <see cref="Part.Gear"/>.</summary>
internal enum Weave { Plain, Buti, Zari, Dhaka, Check, Stripe, Wool, Cane, Brass, Jute, Glass, Skin, Leaf, Steel, Screen }

/// <summary>Things that show only while the wearer uses them.</summary>
internal enum Prop { Always, Tea, Bag, Phone, Scales, Cloth, Beads, Kettle, Ladle, Offering, Doko, Sack }

/// <summary>Cuts clothes and carried things for one figure, in its modelling pose, from its own body:
/// shells over the body's triangles, skirts lofted round the legs, gear built where a pose holds it.</summary>
internal sealed class Wardrobe
{
    private struct Vertex
    {
        internal Vector3 At, Normal;
        internal Vector2 Uv;
        internal Part Part;
        internal Weave Weave;
        internal Prop Prop;
        internal Color Tint;
        /// <summary>0 takes the tint, 1 the wearer's main dye, 2 the second.</summary>
        internal int Dye;
        internal int B0, B1, B2, B3;
        internal float W0, W1, W2, W3;
        /// <summary>Lies on an arm below the middle of its sleeve.</summary>
        internal bool Arm;
    }

    private readonly Rig _r;
    private readonly List<Vertex> _v = [];
    private readonly List<int> _i = [];
    private readonly int _body, _head;
    private readonly bool[] _hide;
    private readonly float[] _along;
    private readonly float _waist, _knee, _crotch;
    private Weave _weave;
    private int _dye;
    // Vertices worn under the piece being made: a cloth lies on those, not on itself.
    private int _worn;
    private Prop _prop;
    private Color _tint = Colors.White;

    internal Wardrobe(Rig rig)
    {
        _r = rig;
        Append(rig.Body, Part.Body);
        _body = _v.Count;
        Append(rig.Head, Part.Head);
        _head = _v.Count;
        Append(rig.Hair, Part.Hair);
        _hide = new bool[_v.Count];
        _along = new float[_v.Count];
        _waist = rig.Bind[rig.Spine].Origin.Y + .04f;
        _crotch = rig.Bind[rig.Legs[0].Upper].Origin.Y;
        _knee = rig.Bind[rig.Legs[0].Lower].Origin.Y;
        for (int i = 0; i < _v.Count; i++)
        {
            _along[i] = Sleeve(i);
            _v[i] = _v[i] with { Arm = _along[i] >= .5f };
        }
    }

    private void Append(Rig.Skin skin, Part part)
    {
        int from = _v.Count;
        for (int i = 0; i < skin.Points.Length; i++)
            _v.Add(new Vertex
            {
                At = skin.Points[i], Normal = skin.Normals[i], Uv = skin.Uv[i], Part = part, Tint = Colors.White,
                B0 = skin.Bones[i * 4], B1 = skin.Bones[i * 4 + 1], B2 = skin.Bones[i * 4 + 2], B3 = skin.Bones[i * 4 + 3],
                W0 = skin.Weights[i * 4], W1 = skin.Weights[i * 4 + 1], W2 = skin.Weights[i * 4 + 2], W3 = skin.Weights[i * 4 + 3]
            });
        foreach (int i in skin.Index) _i.Add(from + i);
    }

    private float Weight(int i, int bone)
    {
        var v = _v[i];
        return (v.B0 == bone ? v.W0 : 0) + (v.B1 == bone ? v.W1 : 0) + (v.B2 == bone ? v.W2 : 0) + (v.B3 == bone ? v.W3 : 0);
    }

    // How far down an arm a vertex sits: below 0 on the trunk, 1 at the elbow, 2 at the wrist, more on the hand.
    private float Sleeve(int i)
    {
        float best = -1;
        for (int s = 0; s < 2; s++)
        {
            var (upper, lower, end) = _r.Arms[s];
            float hand = Weight(i, end);
            foreach (int f in _r.Fingers[s]) hand += Weight(i, f);
            float fore = Weight(i, lower), up = Weight(i, upper);
            if (hand + fore + up < .35f) continue;
            var p = _v[i].At;
            Vector3 a = _r.Bind[upper].Origin, b = _r.Bind[lower].Origin, c = _r.Bind[end].Origin;
            float t = fore + hand > up ? 1 + (p - b).Dot(b.DirectionTo(c)) / b.DistanceTo(c) : (p - a).Dot(a.DirectionTo(b)) / a.DistanceTo(b);
            best = Max(best, Max(0, t));
        }
        return best;
    }

    internal void Use(int dye, Weave weave, Color? tint = null, Prop prop = Prop.Always)
    {
        (_dye, _weave, _tint, _prop) = (dye, weave, tint ?? Colors.White, prop);
    }

    /// <summary>Dye the modelled trousers or shirt, keeping their folds.</summary>
    internal void Recolour(float high)
    {
        for (int i = 0; i < _body; i++)
        {
            var v = _v[i];
            if (v.Part != Part.Body || v.At.Y > high || _along[i] >= .01f) continue;
            v.Part = Part.Dyed;
            // Down to the ankle: shoes and feet keep their own colours.
            (v.Dye, v.Tint, v.Weave) = (_dye, _tint, _weave);
            v.Tint.A = Mathf.Clamp(.5f + (v.At.Y - .1f) * 5, 0, 1);
            _v[i] = v;
        }
    }

    /// <summary>A garment over the trunk and arms: the body's own triangles, smoothed and let out.</summary>
    internal void Cover(float low, float high, float sleeve, float ease, int smooth = 3)
    {
        // Metres inside the garment's edge. The shader trims the cloth where this passes zero.
        var inside = new float[_body];
        for (int i = 0; i < _body; i++)
        {
            float d = _v[i].At.Y - low;
            d = Min(d, _along[i] >= 0 ? (sleeve - _along[i]) * .27f : high - _v[i].At.Y);
            inside[i] = d;
        }
        // Weld seams so the shell stays shut where the texture is cut.
        var weld = new Dictionary<(int, int, int), int>();
        var name = new int[_body];
        var points = new List<Vector3>();
        for (int i = 0; i < _body; i++)
        {
            var p = _v[i].At;
            var key = ((int)Round(p.X * 2000), (int)Round(p.Y * 2000), (int)Round(p.Z * 2000));
            if (!weld.TryGetValue(key, out int id)) { weld[key] = id = points.Count; points.Add(p); }
            name[i] = id;
        }
        var faces = new List<int>();
        var hidden = new List<int>();
        for (int t = 0; t < _i.Count; t += 3)
        {
            int a = _i[t], b = _i[t + 1], c = _i[t + 2];
            if (a >= _body || b >= _body || c >= _body || a == b || Max(inside[a], Max(inside[b], inside[c])) <= 0) continue;
            faces.AddRange([a, b, c]);
            if (Min(inside[a], Min(inside[b], inside[c])) > .012f) hidden.Add(t);
        }
        var shape = points.ToArray();
        var normal = new Vector3[shape.Length];
        for (int pass = 0; pass <= smooth; pass++)
        {
            Array.Clear(normal);
            var sum = new Vector3[shape.Length];
            var n = new int[shape.Length];
            for (int t = 0; t < faces.Count; t += 3)
            {
                int a = name[faces[t]], b = name[faces[t + 1]], c = name[faces[t + 2]];
                var face = (shape[c] - shape[a]).Cross(shape[b] - shape[a]);
                normal[a] += face; normal[b] += face; normal[c] += face;
                sum[a] += shape[b] + shape[c]; sum[b] += shape[a] + shape[c]; sum[c] += shape[a] + shape[b];
                n[a] += 2; n[b] += 2; n[c] += 2;
            }
            if (pass == smooth) break;
            for (int k = 0; k < shape.Length; k++) if (n[k] > 0) shape[k] = shape[k].Lerp(sum[k] / n[k], .55f);
        }
        var made = new Dictionary<int, int>();
        foreach (int i in faces)
        {
            if (!made.TryGetValue(i, out int at))
            {
                made[i] = at = _v.Count;
                int id = name[i];
                var way = normal[id].Normalized();
                var v = _v[i];
                // Never inside the body it was cut from.
                float sunk = Max(0, (points[id] - shape[id]).Dot(way));
                v.At = shape[id] + way * (ease + sunk);
                v.Normal = way;
                v.Uv = _along[i] >= 0 ? new(Sign(v.At.X) * (.25f + Atan2(v.At.Z + .04f, v.At.Y - 1.2f) * .06f), _r.Bind[_r.Arms[0].Upper].Origin.Y - _along[i] * .28f) : new(Atan2(v.At.X, v.At.Z + .02f) * .16f, v.At.Y);
                v = Dress(v, Part.Cloth);
                v.Tint.A = Mathf.Clamp(.5f + inside[i] * 5, 0, 1);
                _v.Add(v);
            }
            _i.Add(at);
        }
        foreach (int t in hidden) (_i[t], _i[t + 1], _i[t + 2]) = (0, 0, 0);
    }

    private Vertex Dress(Vertex v, Part part)
    {
        (v.Part, v.Weave, v.Dye, v.Tint, v.Prop) = (part, _weave, _dye, _tint, _prop);
        return v;
    }

    private const int Around = 28;

    /// <summary>A skirt, a shirt tail or a sari's fall: rings round the hips and legs down to the hem.</summary>
    internal void Fall(float top, float hem, float ease, float flare, bool slit, float folds = .004f)
    {
        int rings = Math.Max(4, (int)((top - hem) / .055f));
        var grid = new int[rings + 1, Around + 1];
        var radius = new float[Around];
        float centre = _r.Bind[_r.Spine].Origin.Z * .5f + .01f;
        for (int k = 0; k <= rings; k++)
        {
            float y = Mathf.Lerp(top, hem, (float)k / rings);
            var here = new float[Around];
            for (int i = 0; i < _v.Count; i++)
            {
                var v = _v[i];
                if (v.Part is Part.Head or Part.Hair || v.Prop != Prop.Always || Abs(v.At.Y - y) > .035f || i < _along.Length && _along[i] >= 0 && y > _crotch - .2f) continue;
                if (v.Arm || Abs(v.At.X) > .34f) continue;
                float x = v.At.X, z = v.At.Z - centre;
                float r = Sqrt(x * x + z * z), a = Atan2(x, z);
                for (int s = -2; s <= 2; s++)
                {
                    int slot = ((int)Round(a / Tau * Around) + s + Around) % Around;
                    float off = Abs(Mathf.AngleDifference(a, slot * Tau / Around));
                    if (off < Tau / Around * 1.6f) here[slot] = Max(here[slot], r * Cos(off));
                }
            }
            for (int pass = 0; pass < 2; pass++)
            {
                var soft = new float[Around];
                for (int s = 0; s < Around; s++) soft[s] = Max(here[s] * .985f, (here[(s + 1) % Around] + here[(s + Around - 1) % Around] + here[s]) / 3);
                here = soft;
            }
            for (int s = 0; s < Around; s++) radius[s] = Max(here[s] + ease, k == 0 ? 0 : radius[s] + flare * (top - hem) / rings * (y < _crotch + .1f ? 1 : .3f) - (flare < .04f ? .003f : 0));
            for (int s = 0; s <= Around; s++)
            {
                float a = s * Tau / Around;
                float r = radius[s % Around] + folds * Sin(a * 9 + 1.3f * Sin(a * 2)) * Mathf.SmoothStep(0, 1, (float)k / rings);
                var p = new Vector3(Sin(a) * r, y, centre + Cos(a) * r);
                grid[k, s] = _v.Count;
                _v.Add(Dress(Legs(new Vertex { At = p, Uv = new(a * .19f, y) }), Part.Cloth));
            }
        }
        int first = _i.Count;
        for (int k = 0; k < rings; k++)
            for (int s = 0; s < Around; s++)
            {
                if (slit && (s == Around / 4 || s == Around * 3 / 4) && _v[grid[k, s]].At.Y < _crotch - .02f) continue;
                int a = grid[k, s], b = grid[k, s + 1], c = grid[k + 1, s], d = grid[k + 1, s + 1];
                _i.AddRange([a, b, c, b, d, c]);
            }
        Shade(first, new(0, _crotch, centre));
        // Close the seam's shading.
        for (int k = 0; k <= rings; k++)
        {
            var (a, b) = (_v[grid[k, 0]], _v[grid[k, Around]]);
            a.Normal = b.Normal = (a.Normal + b.Normal).Normalized();
            (_v[grid[k, 0]], _v[grid[k, Around]]) = (a, b);
        }
        // What the cloth covers need not be drawn, nor can it poke through.
        for (int i = 0; i < _body; i++) _hide[i] |= _v[i].At.Y < top - .02f && _v[i].At.Y > hem + (slit ? .06f : .05f) && _along[i] < 0;
    }

    private Vertex Legs(Vertex v)
    {
        float leg = Mathf.SmoothStep(_crotch + .1f, _crotch - .24f, v.At.Y), calf = Mathf.SmoothStep(_knee + .1f, _knee - .14f, v.At.Y) * .9f;
        float left = Mathf.SmoothStep(-.1f, .1f, v.At.X), hips = 1 - leg;
        float t = leg * (1 - calf), c = leg * calf;
        (v.B0, v.W0) = left >= .5f ? (_r.Legs[0].Upper, t * left) : (_r.Legs[1].Upper, t * (1 - left));
        (v.B1, v.W1) = left >= .5f ? (_r.Legs[1].Upper, t * (1 - left)) : (_r.Legs[0].Upper, t * left);
        (v.B2, v.W2) = (left >= .5f ? _r.Legs[0].Lower : _r.Legs[1].Lower, c);
        (v.B3, v.W3) = (_r.Pelvis, hips);
        return v;
    }

    // Smooth normals for the triangles from an index on, turned away from a centre.
    private void Shade(int first, Vector3 away)
    {
        var sum = new Dictionary<int, Vector3>();
        for (int t = first; t < _i.Count; t += 3)
        {
            int a = _i[t], b = _i[t + 1], c = _i[t + 2];
            var n = (_v[c].At - _v[a].At).Cross(_v[b].At - _v[a].At);
            foreach (int i in stackalloc[] { a, b, c }) sum[i] = sum.GetValueOrDefault(i) + n;
        }
        // One sign for the whole sheet, so both faces light properly.
        float side = 0;
        foreach (var (i, n) in sum) side += n.Dot(_v[i].At - away);
        foreach (var (i, n) in sum)
        {
            var v = _v[i];
            v.Normal = n.LengthSquared() < 1e-16f ? Vector3.Up : n.Normalized() * (side < 0 ? -1 : 1);
            _v[i] = v;
        }
        if (side < 0) for (int t = first; t < _i.Count; t += 3) (_i[t + 1], _i[t + 2]) = (_i[t + 2], _i[t + 1]);
    }

    // Loose cloth hangs from the back and hips, never from a swinging arm.
    private Vertex Trunk(Vector3 p)
    {
        float chest = _r.Bind[_r.Spine2].Origin.Y, belly = _r.Bind[_r.Spine1].Origin.Y, hip = _r.Bind[_r.Spine].Origin.Y;
        float a = Mathf.SmoothStep(belly, chest, p.Y), b = Mathf.SmoothStep(hip - .06f, belly, p.Y);
        return new Vertex { At = p, B0 = _r.Spine2, W0 = a, B1 = _r.Spine1, W1 = b * (1 - a), B2 = _r.Pelvis, W2 = (1 - b) * (1 - a) };
    }

    // The outermost dressed point ahead of (or behind) the trunk at x, y.
    private float Face(float x, float y, int way, bool head = false)
    {
        float best = -9;
        for (int i = 0; i < _worn; i++)
        {
            var v = _v[i];
            if ((v.Part == Part.Head) != head || v.Part == Part.Hair || v.Prop != Prop.Always || v.Arm) continue;
            float dx = v.At.X - x, dy = v.At.Y - y;
            if (dx * dx + dy * dy < .045f * .045f) best = Max(best, v.At.Z * way);
        }
        return best < -8 ? .08f : best;
    }

    private void Weave2(Func<float, float, Vertex> point, int nu, int nv, Vector2 size, Vector3 away)
    {
        int from = _v.Count, first = _i.Count;
        _worn = from;
        for (int j = 0; j <= nv; j++)
            for (int i = 0; i <= nu; i++)
            {
                var v = point((float)i / nu, (float)j / nv);
                v.Uv = new((float)i / nu * size.X, (float)j / nv * size.Y);
                _v.Add(Dress(v, _weave >= Weave.Cane ? Part.Gear : Part.Cloth));
            }
        for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                int a = from + j * (nu + 1) + i;
                _i.AddRange([a, a + 1, a + nu + 1, a + 1, a + nu + 2, a + nu + 1]);
            }
        Shade(first, away);
    }

    /// <summary>The loose end of a sari: from the right hip across the chest, over the left shoulder, down the back.</summary>
    internal void Pallu(float end)
    {
        var shoulder = _r.Bind[_r.Arms[0].Upper].Origin;
        float top = shoulder.Y + .035f, sx = shoulder.X * .62f;
        var keep = new Dictionary<(int, int), float>();
        Weave2((u, v) =>
        {
            float across = (v - .5f) * Mathf.Lerp(.2f, .17f, u);
            Vector3 p;
            if (u < .44f)
            {
                float t = u / .44f;
                float x = Mathf.Lerp(-.13f, sx, t) + across * .55f, y = Mathf.Lerp(_waist - .02f, top - .05f, t) - across * (1 - t * .8f);
                p = new(x, y, Face(x, y, 1) + .014f);
            }
            else if (u < .56f)
            {
                float t = (u - .44f) / .12f * PI;
                float x = sx + across * .75f;
                float front = Face(x, top - .05f, 1) + .014f, back = -Face(x, top - .05f, -1) - .014f;
                p = new(x, top - .05f + .065f * Sin(t), Mathf.Lerp(front, back, .5f - .5f * Cos(t)));
            }
            else
            {
                float t = (u - .56f) / .44f;
                float x = sx + across - .04f * t, y = Mathf.Lerp(top - .05f, end, t);
                p = new(x, y, -Face(x, Max(y, _crotch), -1) - .016f - .02f * t);
            }
            p.Z += .005f * Sin(v * 19) * (p.Z > 0 ? 1 : -1);
            return Trunk(p);
        }, 30, 6, new(1.9f, .5f), new(0, 1.2f, 0));
    }

    /// <summary>A scarf laid over the chest with both ends down the back, the way a dupatta is worn.</summary>
    internal void Dupatta(float end)
    {
        var shoulder = _r.Bind[_r.Arms[0].Upper].Origin;
        float top = shoulder.Y + .03f, sx = shoulder.X * .58f;
        Weave2((u, v) =>
        {
            float t = u * 2 - 1, side = Sign(t), a = Abs(t), across = v - .5f;
            Vector3 p;
            if (a < .36f)
            {
                float k = a / .36f;
                float x = side * sx * Sin(k * PI / 2), y = Mathf.Lerp(top - .2f, top - .03f, 1 - Cos(k * PI / 2)) - across * .11f * (1 - .5f * k);
                p = new(x, y, Face(x, y, 1) + .016f);
            }
            else if (a < .5f)
            {
                float k = (a - .36f) / .14f * PI, x = side * (sx + across * .09f);
                p = new(x, top - .04f + .06f * Sin(k), Mathf.Lerp(Face(x, top - .04f, 1) + .016f, -Face(x, top - .04f, -1) - .016f, .5f - .5f * Cos(k)));
            }
            else
            {
                float k = (a - .5f) / .5f, x = side * (sx + across * Mathf.Lerp(.09f, .13f, Min(1, k * 3))), y = Mathf.Lerp(top - .04f, end, k);
                p = new(x, y, -Face(x, Max(y, _crotch), -1) - .018f - .02f * k);
            }
            return Trunk(p);
        }, 44, 4, new(2.2f, .3f), new(0, 1.25f, 0));
    }

    /// <summary>An apron tied over the front.</summary>
    internal void Apron(float top, float hem) => Weave2((u, v) =>
    {
        float y = Mathf.Lerp(top, hem, v), wide = y > _waist ? .13f : .2f, x = (u * 2 - 1) * wide;
        var p = new Vector3(x, y, Max(Face(x, y, 1), y < _crotch ? Face(x, _crotch, 1) : -9) + .014f - .05f * Pow(Abs(u * 2 - 1), 3) * (y < _waist ? 1 : .3f));
        var skin = y < _crotch + .08f ? Legs(new Vertex()) : Trunk(p);
        skin.At = p;
        return y < _crotch + .08f ? Legs(skin) : skin;
    }, 8, 12, new(.5f, 1), new(0, 1, 0));

    private Vertex Rigid(Vector3 p, int bone) => new() { At = p, Tint = _tint, B0 = bone, W0 = 1 };

    /// <summary>The brow's height, used by hats, tika and head-straps.</summary>
    private float Brow
    {
        get
        {
            float top = 0;
            for (int i = _body; i < _head; i++) top = Max(top, _v[i].At.Y);
            return top - .085f;
        }
    }

    private float HeadRadius(float a, float y, Vector3 c)
    {
        float r = .07f;
        for (int i = _body; i < _head; i++)
        {
            var d = _v[i].At - c;
            if (Abs(_v[i].At.Y - y) > .02f || Abs(Mathf.AngleDifference(Atan2(d.X, d.Z), a)) > .35f) continue;
            r = Max(r, Sqrt(d.X * d.X + d.Z * d.Z));
        }
        return r;
    }

    /// <summary>A Dhaka topi, taller at the front and pinched to one side.</summary>
    internal void Topi()
    {
        float brow = Brow - .004f;
        var c = new Vector3(0, brow, _r.Bind[_r.Crown].Origin.Z + .02f);
        Weave2((u, v) =>
        {
            float a = u * Tau, r = HeadRadius(a, brow, c) + .009f;
            float high = .098f + .018f * Cos(a) + .008f * Sin(a);
            float rise = Min(1, v * 1.5f), shut = Max(0, (v - .67f) / .33f);
            r *= (1 - .1f * rise) * (1 - shut);
            float y = brow - .012f * Cos(a) + high * rise - .02f * shut;
            return Rigid(new(Sin(a) * r + .012f * rise, y, c.Z + Cos(a) * r), _r.Crown);
        }, 24, 9, new(.6f, .2f), c);
        Bald(brow + .01f);
    }

    // Hair and scalp under a hat.
    private void Bald(float above)
    {
        for (int i = _body; i < _hide.Length; i++) _hide[i] |= _v[i].At.Y > above;
    }

    /// <summary>A shawl or sari end drawn over the head and shoulders.</summary>
    internal void Veil()
    {
        var c = _r.Bind[_r.Crown].Origin + new Vector3(0, .06f, .0f);
        float brow = Brow;
        var shoulder = _r.Bind[_r.Arms[0].Upper].Origin;
        Weave2((u, v) =>
        {
            // u runs from one side of the face round the back to the other, v from the crown down.
            float a = Mathf.Lerp(-2.15f, 2.15f, u) + PI;
            float down = v * v * .1f + v * .9f, y = Mathf.Lerp(brow + .1f, shoulder.Y - .1f, down);
            float r;
            if (y > c.Y - .08f)
            {
                float t = Mathf.Clamp((y - brow + .02f) / .12f, 0, 1);
                r = (HeadRadius(a, Min(y, brow), c) + .024f) * Sqrt(Max(0, 1 - t * t)) + .001f;
            }
            else
            {
                float t = Mathf.SmoothStep(c.Y - .08f, shoulder.Y - .1f, y);
                r = Mathf.Lerp(.115f, .19f + .05f * Abs(Sin(a)), t) + .045f * Max(0, -Cos(a));
            }
            var p = new Vector3(Sin(a) * r, y + .006f, c.Z + Cos(a) * r * (y > c.Y - .08f ? 1 : .8f));
            float chest = Mathf.SmoothStep(c.Y - .08f, c.Y - .22f, y);
            // Over the shoulders it lies on whatever is worn beneath.
            if (chest > 0)
            {
                int way = Cos(a) > 0 ? 1 : -1;
                float clear = (Face(p.X, y, way) + .02f) * Mathf.SmoothStep(0, .35f, Abs(Cos(a)));
                p.Z = way * Max(way * p.Z, Mathf.Lerp(way * p.Z, clear, chest));
            }
            return new Vertex { At = p, B0 = _r.Crown, W0 = 1 - chest, B1 = _r.Spine2, W1 = chest };
        }, 22, 12, new(.9f, .6f), c + Vector3.Down * .05f);
        for (int i = _head; i < _hide.Length; i++) _hide[i] = true;
    }

    internal void Tika()
    {
        _worn = _v.Count;
        float y = Brow - .035f, z = Face(0, y, 1, true) + .0015f;
        Ball(new(0, y, z), new(.0055f, .0075f, .0025f), _ => _r.Crown, 6, 4);
    }

    internal void Blush(float grey)
    {
        // Age shows in the hair only: the head's alpha carries it to the shader.
        for (int i = _body; i < _hide.Length; i++)
        {
            var v = _v[i];
            v.Tint = new(1, 1, 1, 1 - grey);
            _v[i] = v;
        }
    }

    /// <summary>A child's head is nearly a grown one's size on a smaller body.</summary>
    internal void Child(float size)
    {
        var c = _r.Bind[_r.Neck].Origin;
        for (int i = _body; i < _hide.Length; i++)
        {
            var v = _v[i];
            float t = Mathf.SmoothStep(c.Y - .02f, c.Y + .07f, v.At.Y);
            v.At = c + (v.At - c) * Mathf.Lerp(1, size, t);
            _v[i] = v;
        }
    }

    private void Ball(Vector3 at, Vector3 r, Func<Vector3, int> bone, int nu = 10, int nv = 6, float square = 1) => Weave2((u, v) =>
    {
        float a = u * Tau, b = v * PI;
        // Below 1 the ball fills out towards a box, as stuffed bags do.
        float S(float x) => Sign(x) * Pow(Abs(x), square);
        var p = at + new Vector3(S(Sin(a)) * S(Sin(b)) * r.X, S(Cos(b)) * r.Y, S(Cos(a)) * S(Sin(b)) * r.Z);
        return Rigid(p, bone(p));
    }, nu, nv, new(1, .5f), at);

    private void Lathe(Transform3D frame, int bone, int n, params (float R, float Y)[] profile) => Weave2((u, v) =>
    {
        float a = u * Tau, k = v * (profile.Length - 1);
        int i = Math.Min((int)k, profile.Length - 2);
        float r = Mathf.Lerp(profile[i].R, profile[i + 1].R, k - i), y = Mathf.Lerp(profile[i].Y, profile[i + 1].Y, k - i);
        return Rigid(frame * new Vector3(Sin(a) * r, y, Cos(a) * r), bone);
    }, n, profile.Length - 1, new(1, 1), frame.Origin);

    private void Rod(Vector3 a, Vector3 b, float r, int bone, int n = 6)
    {
        var y = a.DirectionTo(b);
        var x = y.Cross(Abs(y.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized();
        Lathe(new(new Basis(x, y, x.Cross(y)), a), bone, n, (0, 0), (r, 0), (r, a.DistanceTo(b)), (0, a.DistanceTo(b)));
    }

    /// <summary>A school satchel or a trekker's daypack.</summary>
    internal void Satchel(float size)
    {
        _worn = _v.Count;
        float y = _r.Bind[_r.Spine2].Origin.Y + .02f, z = -Face(0, y, -1);
        Ball(new(0, y - .06f, z - .085f * size), new(.15f * size, .215f * size, .085f * size), _ => _r.Spine2, 24, 12, .45f);
        Ball(new(0, y - .15f, z - .17f * size), new(.115f * size, .095f * size, .04f * size), _ => _r.Spine2, 16, 8, .45f);
        var main = _tint;
        _tint = new("24262b");
        Ball(new(0, y - .052f, z - .17f * size), new(.12f * size, .006f, .006f), _ => _r.Spine2, 8, 4, .6f);
        Ball(new(0, y + .1f, z - .1f * size), new(.135f * size, .007f, .075f * size), _ => _r.Spine2, 12, 4, .6f);
        // Straps come from under the arms, up the chest and over the shoulders.
        float over = _r.Bind[_r.Arms[0].Upper].Origin.Y + .045f, under = y - .1f;
        foreach (int s in new[] { -1, 1 })
            Weave2((u, v) =>
            {
                float t = u * PI, low = u < .5f ? Pow(1 - Sin(t), 2) : 0, x = s * (.1f + .055f * low + (v - .5f) * .038f), h = under + (over - under) * Sin(t);
                float front = Mathf.Lerp(Face(x, Min(h, over - .05f), 1) + .018f, 0, low * low);
                return Trunk(new(x, h, Mathf.Lerp(front, z - .012f, Mathf.SmoothStep(.36f, .64f, u))));
            }, 18, 1, new(.6f, .04f), new(0, y, 0));
        _tint = main;
    }

    /// <summary>A doko: a woven cone on the back, hung from a strap across the brow, heaped with leaves.</summary>
    internal void Doko(Color load)
    {
        _worn = _v.Count;
        float y = _r.Bind[_r.Spine].Origin.Y - .12f, z = -Face(0, y + .3f, -1) - .24f;
        Use(0, Weave.Cane, new("b08a52"), Prop.Doko);
        Lathe(new(Basis.FromEuler(new(.12f, 0, 0)), new(0, y, z + .02f)), _r.Spine2, 18, (0, 0), (.13f, 0), (.17f, .18f), (.225f, .38f), (.265f, .56f), (.255f, .56f), (.2f, .4f));
        Use(0, Weave.Leaf, load, Prop.Doko);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.4f, r = i == 0 ? 0 : .15f;
            Ball(new(Sin(a) * r, y + .58f + (i == 0 ? .06f : .01f * (i % 3)), z + .09f + Cos(a) * r), new(.12f, .085f, .12f), _ => _r.Spine2, 9, 5);
        }
        Strap(new(.24f, y + .42f, z + .05f), Prop.Doko);
    }

    private void Strap(Vector3 side, Prop prop)
    {
        Use(0, Weave.Jute, new("a58c5e"), prop);
        float brow = Brow + .025f;
        var c = new Vector3(0, brow, _r.Bind[_r.Crown].Origin.Z + .02f);
        Weave2((u, v) =>
        {
            float t = u * 2 - 1, a = t * 1.5f / .6f;
            if (Abs(t) < .6f)
            {
                float r = HeadRadius(a, brow, c) + .007f;
                return Rigid(new(Sin(a) * r, brow + (v - .5f) * .045f + .02f * Abs(a), c.Z + Cos(a) * r), _r.Crown);
            }
            float k = (Abs(t) - .6f) / .4f, s = Sign(t);
            float reach = HeadRadius(s * 1.5f, brow, c) + .007f;
            var from = new Vector3(s * reach, brow + .03f, c.Z);
            var p = from.Lerp(side with { X = side.X * s }, k) + Vector3.Up * (v - .5f) * .04f * (1 - k * .6f);
            return new Vertex { At = p, B0 = _r.Crown, W0 = 1 - k, B1 = _r.Spine2, W1 = k };
        }, 30, 1, new(1.2f, .05f), c);
    }

    /// <summary>A grain sack carried high on the back under the same brow strap.</summary>
    internal void Load(Color jute)
    {
        _worn = _v.Count;
        float y = _r.Bind[_r.Spine2].Origin.Y - .02f, z = -Face(0, y, -1) - .17f;
        Use(0, Weave.Jute, jute, Prop.Sack);
        Ball(new(0, y - .02f, z), new(.26f, .38f, .17f), _ => _r.Spine2, 18, 12, .62f);
        Ball(new(0, y + .39f, z + .02f), new(.1f, .06f, .07f), _ => _r.Spine2, 8, 5);
        Strap(new(.23f, y - .05f, z + .04f), Prop.Sack);
    }

    // Build things where a pose holds them: points come in posed space and go back through the skin.
    private void Held(Transform3D[] pose, Action build)
    {
        int from = _v.Count, first = _i.Count;
        build();
        for (int i = from; i < _v.Count; i++)
        {
            var v = _v[i];
            Transform3D Skin(int b) => pose[b] * _r.Bind[b].AffineInverse();
            Transform3D a = Skin(v.B0), b = Skin(v.B1);
            var m = new Transform3D(
                a.Basis.X * v.W0 + b.Basis.X * v.W1, a.Basis.Y * v.W0 + b.Basis.Y * v.W1, a.Basis.Z * v.W0 + b.Basis.Z * v.W1, a.Origin * v.W0 + b.Origin * v.W1).AffineInverse();
            v.At = m * v.At;
            v.Normal = (m.Basis * v.Normal).Normalized();
            _v[i] = v;
        }
        _ = first;
    }

    private static readonly Color Brass = new("c79a45"), Iron = new("3b3a38");

    /// <summary>Everything the hands of this figure may hold, each drawn only when its act calls for it.</summary>
    internal void Hands(Func<Clip, float, Transform3D[]> at, bool keeper, Color cloth)
    {
        Vector3 Palm(Transform3D[] g, int side, float along = .085f, float off = .035f) => g[_r.Arms[side].End] * new Vector3(along, off, 0);
        int left = _r.Arms[0].End, right = _r.Arms[1].End;
        {
            var g = at(Clip.Sip, .37f);
            Use(0, Weave.Glass, new("a4642c"), Prop.Tea);
            Held(g, () => Lathe(new(Basis.Identity, Palm(g, 1) + Vector3.Down * .045f), right, 10, (0, 0), (.022f, 0), (.03f, .085f), (.027f, .085f), (.025f, .066f), (0, .066f)));
        }
        if (keeper)
        {
            var g = at(Clip.Weigh, .6f);
            Held(g, () =>
            {
                var grip = Palm(g, 1);
                Use(0, Weave.Steel, Iron, Prop.Scales);
                Rod(grip + new Vector3(-.24f, -.05f, .02f), grip + new Vector3(.24f, -.05f, .02f), .007f, right);
                Rod(grip + Vector3.Up * .03f, grip + new Vector3(0, -.05f, .02f), .005f, right);
                foreach (int s in new[] { -1, 1 })
                {
                    var hook = grip + new Vector3(s * .23f, -.05f, .02f);
                    Use(0, Weave.Steel, Iron, Prop.Scales);
                    for (int i = 0; i < 3; i++) Rod(hook, hook + new Vector3(Sin(i * Tau / 3) * .1f, -.27f, Cos(i * Tau / 3) * .1f), .0018f, right, 3);
                    Use(0, Weave.Brass, Brass, Prop.Scales);
                    Lathe(new(Basis.Identity, hook + Vector3.Down * .3f), right, 14, (0, 0), (.06f, .003f), (.115f, .032f), (.111f, .034f), (0, .008f));
                    Use(0, Weave.Leaf, s < 0 ? new("c2341f") : new("33312e"), Prop.Scales);
                    if (s < 0) for (int i = 0; i < 5; i++) Ball(hook + new Vector3(Sin(i * 1.3f) * .045f, -.265f + .01f * (i % 2), Cos(i * 1.3f) * .045f), new(.03f, .027f, .03f), _ => right, 7, 5);
                    else Lathe(new(Basis.Identity, hook + Vector3.Down * .29f), right, 8, (0, 0), (.032f, 0), (.03f, .045f), (0, .045f));
                }
            });
            g = at(Clip.Pour, .42f);
            Held(g, () =>
            {
                var grip = Palm(g, 1);
                Use(0, Weave.Steel, new("8f8d86"), Prop.Kettle);
                Lathe(new(Basis.FromEuler(new(0, 0, -.35f)), grip + new Vector3(.02f, -.2f, .03f)), right, 14, (0, 0), (.075f, 0), (.095f, .05f), (.08f, .1f), (.045f, .13f), (.012f, .145f), (0, .15f));
                Rod(grip + new Vector3(.08f, -.17f, .04f), grip + new Vector3(.18f, -.1f, .05f), .012f, right);
                for (int s = -1; s <= 1; s += 2) Rod(grip + new Vector3(s * .05f, 0, .01f), grip + new Vector3(s * .08f, -.12f, .03f), .005f, right, 4);
                Rod(grip + new Vector3(-.055f, 0, .01f), grip + new Vector3(.055f, 0, .01f), .009f, right);
                Use(0, Weave.Glass, new("a4642c"), Prop.Kettle);
                Lathe(new(Basis.Identity, Palm(g, 0) + Vector3.Down * .045f), left, 10, (0, 0), (.022f, 0), (.03f, .085f), (.027f, .085f), (.025f, .06f), (0, .06f));
            });
            g = at(Clip.Fry, .5f);
            Held(g, () =>
            {
                var grip = Palm(g, 1);
                Use(0, Weave.Steel, new("9b9890"), Prop.Ladle);
                var tip = grip + new Vector3(.06f, -.16f, .24f);
                Rod(grip - (tip - grip) * .25f, tip, .005f, right);
                Lathe(new(Basis.FromEuler(new(.5f, 0, 0)), tip), right, 12, (0, 0), (.055f, .004f), (.055f, .008f), (0, .004f));
            });
            g = at(Clip.Show, .45f);
            Use(0, Weave.Zari, cloth, Prop.Cloth);
            Held(g, () =>
            {
                Vector3 a = Palm(g, 0), b = Palm(g, 1);
                Weave2((u, v) => new Vertex
                {
                    At = a.Lerp(b, u) + new Vector3(0, -.05f * Sin(u * PI) - v * .62f, .02f + .02f * Sin(u * 17 + v * 2) * v),
                    B0 = left, W0 = 1 - u, B1 = right, W1 = u
                }, 14, 6, new(.8f, .62f), a.Lerp(b, .5f) + Vector3.Forward);
            });
            g = at(Clip.Thread, .25f);
            Held(g, () =>
            {
                Vector3 a = Palm(g, 0), b = Palm(g, 1);
                for (int i = 0; i < 13; i++)
                {
                    float t = i / 12f;
                    Use(0, Weave.Glass, cloth, Prop.Beads);
                    var p = a.Lerp(b, t) + Vector3.Down * .05f * Sin(t * PI);
                    int from = _v.Count;
                    Ball(p, new(.008f, .007f, .008f), _ => left, 6, 4);
                    for (int k = from; k < _v.Count; k++) { var v = _v[k]; (v.W0, v.B1, v.W1) = (1 - t, right, t); _v[k] = v; }
                }
            });
        }
        else
        {
            var g = at(Clip.WalkBag, .1f);
            Held(g, () =>
            {
                var grip = Palm(g, 1, .08f);
                Use(1, Weave.Stripe, null, Prop.Bag);
                Lathe(new(Basis.Identity.Scaled(new(.5f, 1, 1)), grip + Vector3.Down * .42f), right, 12, (0, 0), (.13f, 0), (.16f, .1f), (.15f, .24f), (.09f, .33f), (.02f, .42f));
                Use(0, Weave.Leaf, new("4f7a2a"), Prop.Bag);
                for (int i = 0; i < 4; i++) Ball(grip + new Vector3(.01f * i, -.1f + .015f * i, -.07f + i * .045f), new(.035f, .06f, .035f), _ => right, 7, 5);
            });
            g = at(Clip.Photo, .1f);
            Held(g, () =>
            {
                var c = Palm(g, 0).Lerp(Palm(g, 1), .5f);
                Use(0, Weave.Screen, new("16181c"), Prop.Phone);
                Ball(c + Vector3.Up * .02f, new(.082f, .041f, .007f), _ => right, 8, 6);
            });
            g = at(Clip.Offer, .24f);
            Held(g, () =>
            {
                var c = Palm(g, 0);
                Use(0, Weave.Brass, Brass, Prop.Offering);
                Lathe(new(Basis.Identity, c + new Vector3(-.03f, .005f, .02f)), left, 14, (0, 0), (.08f, .004f), (.1f, .022f), (.096f, .024f), (0, .008f));
                Use(0, Weave.Leaf, new("e88a12"), Prop.Offering);
                for (int i = 0; i < 6; i++) Ball(c + new Vector3(-.03f + Sin(i * 2.4f) * .045f, .03f, .02f + Cos(i * 2.4f) * .045f), new(.02f, .014f, .02f), _ => left, 7, 4);
                Use(0, Weave.Leaf, new("b3161c"), Prop.Offering);
                Ball(c + new Vector3(-.03f, .035f, .02f), new(.022f, .02f, .022f), _ => left, 7, 4);
            });
        }
    }

    /// <summary>Three levels of detail of the finished figure as one surface each.</summary>
    internal ImporterMesh Mesh()
    {
        // Leave out what is hidden and what nothing uses.
        var map = new int[_v.Count];
        Array.Fill(map, -1);
        var order = new List<int>();
        var index = new List<int>();
        for (int t = 0; t < _i.Count; t += 3)
        {
            int a = _i[t], b = _i[t + 1], c = _i[t + 2];
            if (a == b || b == c || a < _hide.Length && b < _hide.Length && c < _hide.Length && _hide[a] && _hide[b] && _hide[c]) continue;
            foreach (int i in stackalloc[] { a, b, c })
            {
                if (map[i] < 0) { map[i] = order.Count; order.Add(i); }
                index.Add(map[i]);
            }
        }
        int n = order.Count;
        var at = new Vector3[n];
        var normal = new Vector3[n];
        var uv = new Vector2[n];
        var kind = new Vector2[n];
        byte[] bones = new byte[n * 4], weights = new byte[n * 4], tint = new byte[n * 4];
        for (int k = 0; k < n; k++)
        {
            var v = _v[order[k]];
            (at[k], normal[k], uv[k]) = (v.At, v.Normal, v.Uv);
            kind[k] = new((int)v.Part + 8 * (int)v.Weave, (int)v.Prop + 16 * v.Dye);
            (bones[k * 4], bones[k * 4 + 1], bones[k * 4 + 2], bones[k * 4 + 3]) = ((byte)v.B0, (byte)v.B1, (byte)v.B2, (byte)v.B3);
            float sum = Max(1e-5f, v.W0 + v.W1 + v.W2 + v.W3);
            (weights[k * 4], weights[k * 4 + 1], weights[k * 4 + 2], weights[k * 4 + 3]) = (B(v.W0 / sum), B(v.W1 / sum), B(v.W2 / sum), B(v.W3 / sum));
            (tint[k * 4], tint[k * 4 + 1], tint[k * 4 + 2], tint[k * 4 + 3]) = (B(v.Tint.R), B(v.Tint.G), B(v.Tint.B), B(v.Tint.A));
        }
        static byte B(float x) => (byte)Math.Clamp((int)(x * 255 + .5f), 0, 255);
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = at;
        arrays[(int)Godot.Mesh.ArrayType.Normal] = normal;
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Godot.Mesh.ArrayType.TexUV2] = kind;
        arrays[(int)Godot.Mesh.ArrayType.Custom0] = bones;
        arrays[(int)Godot.Mesh.ArrayType.Custom1] = weights;
        arrays[(int)Godot.Mesh.ArrayType.Custom2] = tint;
        arrays[(int)Godot.Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ImporterMesh();
        mesh.AddSurface(Godot.Mesh.PrimitiveType.Triangles, arrays);
        mesh.GenerateLods(60, 25, []);
        return mesh;
    }
}
