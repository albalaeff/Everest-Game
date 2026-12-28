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
internal enum Prop { Always, Tea, Doko, Sack, Helmet, Beads }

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
        internal float Blink;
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
            // The shader is told which skin is a hand: a pale one would pass for a sleeve and be dyed.
            if (i < _body && _along[i] > 2.1f) _v[i] = _v[i] with { Weave = Weave.Buti };
        }
    }

    private void Append(Rig.Skin skin, Part part)
    {
        int from = _v.Count;
        for (int i = 0; i < skin.Points.Length; i++)
            _v.Add(new Vertex
            {
                At = skin.Points[i], Normal = skin.Normals[i], Uv = skin.Uv[i], Part = part, Tint = Colors.White, Blink = skin.Blink[i],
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
    internal void Cover(float low, float high, float sleeve, float ease, int smooth = 3, bool under = false)
    {
        // The neckline is a ring round the neck, lying on both shoulders.
        var neck = _r.Bind[_r.Neck].Origin;
        var ring = neck + new Vector3(0, .035f, .02f);
        float wide = .088f + neck.Y - high;
        // Metres inside the garment's edge. The shader trims the cloth where this passes zero.
        var inside = new float[_body];
        for (int i = 0; i < _body; i++)
        {
            float d = _v[i].At.Y - low;
            var off = (_v[i].At - ring) / new Vector3(1.1f, .85f, 1);
            d = Min(d, off.Length() - wide);
            if (_along[i] >= 0) d = Min(d, (sleeve - _along[i]) * .27f);
            inside[i] = d;
            // What shows of the modelled jacket at the collar goes with the cloth.
            if (!under || d > .04f || _v[i].At.Y < high - .16f || _along[i] > .7f || _v[i].Part != Part.Body) continue;
            _v[i] = _v[i] with { Part = Part.Dyed, Dye = _dye, Tint = _tint with { A = 1 }, Weave = _weave };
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
        // The lower the cloth, the more both legs share it: it spans the stride instead of tearing between the calves.
        float share = Mathf.Lerp(.1f, .19f, calf);
        float left = Mathf.SmoothStep(-share, share, v.At.X), hips = 1 - leg;
        float t = leg * (1 - calf), c = leg * calf;
        (v.B0, v.W0) = left >= .5f ? (_r.Legs[0].Upper, t * left) : (_r.Legs[1].Upper, t * (1 - left));
        (v.B1, v.W1) = left >= .5f ? (_r.Legs[1].Upper, t * (1 - left)) : (_r.Legs[0].Upper, t * left);
        (v.B2, v.W2) = (_r.Legs[left >= .5f ? 0 : 1].Lower, c * (hips > 0 ? 1 : Max(left, 1 - left)));
        (v.B3, v.W3) = hips > 0 ? (_r.Pelvis, hips) : (_r.Legs[left >= .5f ? 1 : 0].Lower, c * Min(left, 1 - left));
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
    private float Face(float x, float y, int way, bool head = false, float within = .045f)
    {
        float best = -9;
        for (int i = 0; i < _worn; i++)
        {
            var v = _v[i];
            if ((v.Part == Part.Head) != head || v.Part == Part.Hair || v.Prop != Prop.Always || v.Arm) continue;
            float dx = v.At.X - x, dy = v.At.Y - y;
            if (dx * dx + dy * dy < within * within) best = Max(best, v.At.Z * way);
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

    /// <summary>A band of cloth laid over the shoulder: the line of its middle is drawn on the trunk as if that were
    /// unrolled (across; up the front, over the shoulder and down the back), and it lies on what is worn beneath.</summary>
    private void Drape(float sx, Func<float, float, (float X, float S)> line, Func<float, float> width, int nu, int nv, Vector2 size)
    {
        const float Under = .07f;
        float shoulder = _r.Bind[_r.Arms[0].Upper].Origin.Y, ridge = shoulder;
        var worn = new List<Vector3>();
        foreach (var v in _v)
        {
            if (v.Part is Part.Head or Part.Hair || v.Prop != Prop.Always || v.Arm || v.At.Y > shoulder + .1f) continue;
            worn.Add(v.At);
            if (Abs(Abs(v.At.X) - sx) < .02f) ridge = Max(ridge, v.At.Y);
        }
        float py = ridge - Under, over = PI * (Under + .02f);
        float Out(float x, float y, int way)
        {
            float best = -9;
            foreach (var at in worn)
            {
                float dx = at.X - x, dy = at.Y - y;
                if (dx * dx + dy * dy < .0016f) best = Max(best, at.Z * way);
            }
            return best < -8 ? .08f : best;
        }
        float pz = (Out(sx, py, 1) - Out(sx, py, -1)) / 2;
        float Round(float x, float a)
        {
            float best = Under;
            foreach (var at in worn)
            {
                float dy = at.Y - py, dz = at.Z - pz;
                if (dy > -.03f && Abs(at.X - x) < .025f && Abs(Mathf.AngleDifference(Atan2(dy, dz), a)) < .3f) best = Max(best, Sqrt(dy * dy + dz * dz));
            }
            return best;
        }
        var grid = new Vector3[nu + 1, nv + 1];
        for (int i = 0; i <= nu; i++)
        {
            float u = (float)i / nu;
            var (x0, s0) = line(Max(0, u - .01f), over);
            var (x1, s1) = line(Min(1, u + .01f), over);
            var (x, s) = line(u, over);
            var along = new Vector2(x1 - x0, s1 - s0).Normalized();
            for (int j = 0; j <= nv; j++)
            {
                float v = (float)j / nv, across = (v - .5f) * width(u), lift = .013f + .005f * Sin(v * 19 + u * 3);
                float px = x - along.Y * across, ps = s + along.X * across;
                if (ps < 0) grid[i, j] = new(px, py + ps, Out(px, py + ps, 1) + lift);
                else if (ps < over)
                {
                    float a = ps / over * PI, r = Round(px, a) + lift;
                    grid[i, j] = new(px, py + Sin(a) * r, pz + Cos(a) * r);
                }
                else
                {
                    float y = py + over - ps;
                    grid[i, j] = new(px, y, -Out(px, Max(y, _crotch), -1) - lift - .04f * Min(1, (ps - over) / .8f));
                }
            }
        }
        // Cloth bridges the small hollows and steps of what lies under it.
        for (int pass = 0; pass < 3; pass++)
        {
            var old = (Vector3[,])grid.Clone();
            for (int i = 1; i < nu; i++)
                for (int j = 0; j <= nv; j++)
                    grid[i, j] = old[i, j] * .5f + (old[i - 1, j] + old[i + 1, j]) * .25f;
        }
        Weave2((u, v) => Trunk(grid[Mathf.RoundToInt(u * nu), Mathf.RoundToInt(v * nv)]), nu, nv, size, new(0, 1.2f, 0));
    }

    /// <summary>The loose end of a sari: from the right hip across the chest, over the left shoulder, down the back.</summary>
    internal void Pallu(float end)
    {
        var shoulder = _r.Bind[_r.Arms[0].Upper].Origin;
        float sx = shoulder.X * .62f, low = _waist - .02f - shoulder.Y + .04f, back = shoulder.Y - .04f - end;
        Drape(sx, (u, over) =>
        {
            if (u < .44f)
            {
                float t = u / .44f;
                return (Mathf.Lerp(-.13f, sx, Sin(t * PI / 2) * .5f + t * .5f), Mathf.Lerp(low, 0, t));
            }
            if (u < .58f) return (sx, (u - .44f) / .14f * over);
            float d = (u - .58f) / .42f;
            return (sx - .04f * d, over + back * d);
        }, u => -(u < .44f ? Mathf.Lerp(.2f, .11f, u / .44f) : Mathf.Lerp(.11f, .17f, Mathf.SmoothStep(.58f, .8f, u))), 44, 8, new(1.9f, .5f));
    }

    /// <summary>A scarf laid over the chest with both ends down the back, the way a dupatta is worn.</summary>
    internal void Dupatta(float end)
    {
        var shoulder = _r.Bind[_r.Arms[0].Upper].Origin;
        float sx = shoulder.X * .62f, back = shoulder.Y - .04f - end;
        Drape(sx, (u, over) =>
        {
            float t = u * 2 - 1, side = Sign(t), a = Abs(t);
            if (a < .4f) return (sx * Sin(t / .4f * PI / 2), -.17f * Cos(t / .4f * PI / 2));
            if (a < .6f) return (side * sx, (a - .4f) / .2f * over);
            return (side * sx, over + back * (a - .6f) / .4f);
        }, u =>
        {
            float a = Abs(u * 2 - 1);
            return a < .4f ? Mathf.Lerp(.13f, .08f, a / .4f) : Mathf.Lerp(.08f, .13f, Mathf.SmoothStep(.6f, .8f, a));
        }, 72, 6, new(2.2f, .3f));
    }

    /// <summary>An apron tied over the front.</summary>
    internal void Apron(float top, float hem) => Weave2((u, v) =>
    {
        float y = Mathf.Lerp(top, hem, v), wide = y > _waist ? .13f : .2f, x = (u * 2 - 1) * wide;
        var p = new Vector3(x, y, Max(Face(x, y, 1, within: .06f), y < _crotch ? Face(x, _crotch, 1, within: .06f) : -9) + .02f - .05f * Pow(Abs(u * 2 - 1), 3) * (y < _waist ? 1 : .3f));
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

    /// <summary>An open helmet with its peak and strap, for whoever rides in front on a motorbike.</summary>
    internal void Helmet(int dye, Color shell)
    {
        float brow = Brow, top = brow + .085f;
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

    // Hair and scalp under a hat.
    private void Bald(float above)
    {
        for (int i = _body; i < _hide.Length; i++) _hide[i] |= _v[i].At.Y > above;
    }

    /// <summary>A shawl or sari end drawn over the head and shoulders.</summary>
    internal void Veil()
    {
        const int Nu = 28, Nv = 22;
        var c = _r.Bind[_r.Crown].Origin + new Vector3(0, .06f, 0);
        var shoulder = _r.Bind[_r.Arms[0].Upper].Origin;
        float brow = Brow, chin = c.Y - .08f;
        var worn = new List<Vector3>();
        foreach (var v in _v)
            if (v.Part is not (Part.Head or Part.Hair) && v.Prop == Prop.Always && v.At.Y < shoulder.Y + .1f && v.At.Y > shoulder.Y - .25f) worn.Add(v.At - c);
        var grid = new Vector3[Nu + 1, Nv + 1];
        for (int i = 0; i <= Nu; i++)
        {
            // From one side of the face round the back to the other.
            float a = Mathf.Lerp(-2.15f, 2.15f, (float)i / Nu) + PI, wide = Abs(Sin(a)), fore = Mathf.SmoothStep(.97f, .6f, wide), end = shoulder.Y + .04f - .2f * fore;
            for (int j = 0; j <= Nv; j++)
            {
                float v = (float)j / Nv, y, r;
                if (v < .36f)
                {
                    float turn = v / .36f * PI / 2;
                    y = brow - .02f + .118f * Cos(turn);
                    r = (HeadRadius(a, Min(y, brow), c) + .022f) * Sin(turn);
                }
                else
                {
                    y = Mathf.Lerp(brow - .02f, end, (v - .36f) / .64f);
                    // Below the chin it leaves the head for the neck and shoulders, and ends on top of these.
                    float t = Mathf.SmoothStep(chin, shoulder.Y + .03f, y), body = .08f;
                    foreach (var at in worn)
                        if (Abs(at.Y + c.Y - y) < .035f && Abs(Mathf.AngleDifference(Atan2(at.X, at.Z), a)) < .25f) body = Max(body, Sqrt(at.X * at.X + at.Z * at.Z));
                    r = Mathf.Lerp(HeadRadius(a, Max(y, chin), c) + .022f, Min(body, .11f / Max(.3f, wide)) + .018f, t);
                    r += .004f * Sin(a * 9) * t;
                }
                var p = new Vector3(Sin(a) * r, y - c.Y, Cos(a) * r);
                if (v > .5f && fore < .5f)
                {
                    float top = p.Y;
                    foreach (var at in worn)
                        if ((at.X - p.X) * (at.X - p.X) + (at.Z - p.Z) * (at.Z - p.Z) < .0006f) top = Max(top, at.Y + .014f);
                    p.Y = top;
                }
                grid[i, j] = p + c;
            }
        }
        // The cloth is one piece: it bridges what lies under it, most of all round its loose hem.
        for (int pass = 0; pass < 8; pass++)
        {
            var old = (Vector3[,])grid.Clone();
            for (int i = 1; i < Nu; i++)
                for (int j = 1; j <= Nv; j++)
                {
                    if (pass < 2 && j < Nv) grid[i, j] = old[i, j] * .5f + (old[i - 1, j] + old[i + 1, j] + old[i, j - 1] + old[i, j + 1]) * .125f;
                    else if (j > Nv * .6f) grid[i, j] = old[i, j] * .5f + (old[i - 1, j] + old[i + 1, j]) * .25f;
                }
        }
        Weave2((u, v) =>
        {
            var p = grid[Mathf.RoundToInt(u * Nu), Mathf.RoundToInt(v * Nv)];
            float chest = Mathf.SmoothStep(chin, c.Y - .2f, p.Y);
            return new Vertex { At = p, B0 = _r.Crown, W0 = 1 - chest, B1 = _r.Spine2, W1 = chest };
        }, Nu, Nv, new(.9f, .6f), c + Vector3.Down * .05f);
        // Hair goes under it, a bun or a tail that is part of the head as well.
        for (int i = _body; i < _hide.Length; i++) _hide[i] |= i >= _head || _v[i].At.Z < c.Z - .05f && _v[i].At.Y < brow - .03f;
    }

    internal void Tika()
    {
        _worn = _v.Count;
        float y = _r.Brows.Y + .011f, z = Face(0, y, 1, true, .012f) + .0008f;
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

    /// <summary>The glass of tea that sitters nurse, in the right hand.</summary>
    internal void Glass(Transform3D[] g)
    {
        int right = _r.Arms[1].End;
        Use(0, Weave.Glass, new("a4642c"), Prop.Tea);
        Held(g, () => Lathe(new(Basis.Identity, g[right] * new Vector3(.085f, .035f, 0) + Vector3.Down * .045f), right, 16, (0, 0), (.022f, 0), (.03f, .085f), (.027f, .085f), (.025f, .066f), (0, .066f)));
    }

    /// <summary>A string of 108 beads told with the right hand: a loop over the forefinger, with a tassel.</summary>
    internal void Beads(Transform3D[] g)
    {
        int right = _r.Arms[1].End;
        var over = g[right] * new Vector3(.10f, .03f, 0);
        Held(g, () =>
        {
            // Hung from a finger it makes a narrow loop. The beads are half as many and twice as large as real ones.
            Use(0, Weave.Glass, new("5a2c1a"), Prop.Beads);
            const int n = 46;
            Vector3 At(float t) => over + new Vector3(.034f * Sin(t * Tau) * (1 - .35f * Cos(t * Tau)), -.115f * (1 - Cos(t * Tau)), .012f * Sin(t * Tau));
            for (int i = 0; i < n; i++) Ball(At((float)i / n), Vector3.One * (i % 27 == 0 && i > 0 ? .0075f : .0056f), _ => right, 5, 3);
            Use(0, Weave.Wool, new("a3202a"), Prop.Beads);
            Rod(At(.5f) + Vector3.Down * .005f, At(.5f) + Vector3.Down * .045f, .004f, right, 5);
        });
    }

    /// <summary>Three levels of detail of the finished figure as one surface each.</summary>
    /// <summary>How thick it all is round the trunk and on the forearms.</summary>
    internal Bulk Girth()
    {
        // Limbs move by themselves: the arms don't count, and the legs only as far as a skirt or the tail of a shirt hides them.
        var limbs = new HashSet<int>();
        foreach (var arm in _r.Arms) foreach (int bone in _r.Below[arm.Upper]) limbs.Add(bone);
        float low = _crotch - .22f, high = _r.Bind[_r.Neck].Origin.Y - .07f;
        var trunk = new List<Vector3>();
        for (int t = 0; t < _i.Count; t += 3)
        {
            int a = _i[t], b = _i[t + 1], c = _i[t + 2];
            if (a == b || b == c || a < _hide.Length && _hide[a] && _hide[b] && _hide[c]) continue;
            if (Worn(a) && Worn(b) && Worn(c)) trunk.AddRange([_v[a].At, _v[b].At, _v[c].At]);
        }
        var sleeves = new List<(float, float)>();
        foreach (var arm in _r.Arms)
        {
            Vector3 elbow = _r.Bind[arm.Lower].Origin, wrist = _r.Bind[arm.End].Origin, way = elbow.DirectionTo(wrist);
            for (int i = 0; i < _v.Count; i++)
            {
                var p = _v[i].At - elbow;
                float along = p.Dot(way) / elbow.DistanceTo(wrist);
                if (_v[i].Prop == Prop.Always && along is > -.1f and < 1.05f && Weight(i, arm.Lower) > .5f) sleeves.Add((along, p.Slide(way).Length()));
            }
        }
        return new(trunk, sleeves, low, high);

        bool Worn(int i)
        {
            var v = _v[i];
            if (v.Part is Part.Head or Part.Hair || v.Prop != Prop.Always || v.At.Y < low - .1f || v.At.Y > high + .1f) return false;
            float arm = (limbs.Contains(v.B0) ? v.W0 : 0) + (limbs.Contains(v.B1) ? v.W1 : 0) + (limbs.Contains(v.B2) ? v.W2 : 0) + (limbs.Contains(v.B3) ? v.W3 : 0);
            return arm < .25f;
        }
    }

    /// <summary>What has been made, for the engine to simplify. It stands there with its knees and elbows bent: made straight, a
    /// skirt or a sleeve would lose the very rows it folds at. <paramref name="at"/> and <paramref name="normal"/> are how it
    /// was cut, which is what is drawn.</summary>
    internal ImporterMesh Mesh(out Vector3[] at, out Vector3[] normal)
    {
        // Leave out what is hidden and what nothing uses.
        var map = new int[_v.Count];
        Array.Fill(map, -1);
        var order = new List<int>();
        List<int> index = [], face = [];
        for (int t = 0; t < _i.Count; t += 3)
        {
            int a = _i[t], b = _i[t + 1], c = _i[t + 2];
            if (a == b || b == c || a < _hide.Length && b < _hide.Length && c < _hide.Length && _hide[a] && _hide[b] && _hide[c]) continue;
            var into = _v[a].Part is Part.Head or Part.Hair ? face : index;
            foreach (int i in stackalloc[] { a, b, c })
            {
                if (map[i] < 0) { map[i] = order.Count; order.Add(i); }
                into.Add(map[i]);
            }
        }
        int n = order.Count;
        (at, normal) = (new Vector3[n], new Vector3[n]);
        var uv = new Vector2[n];
        var kind = new Vector2[n];
        byte[] bones = new byte[n * 4], weights = new byte[n * 4], tint = new byte[n * 4];
        for (int k = 0; k < n; k++)
        {
            var v = _v[order[k]];
            (at[k], normal[k], uv[k]) = (v.At, v.Normal, v.Uv);
            // What is left over a whole number is how far an eyelid falls, in twentieths of a metre.
            kind[k] = new((int)v.Part + 8 * (int)v.Weave, (int)v.Prop + 16 * v.Dye + Math.Clamp(v.Blink * 20, 0, .45f));
            Join(v, bones.AsSpan(k * 4, 4), weights.AsSpan(k * 4, 4));
            (tint[k * 4], tint[k * 4 + 1], tint[k * 4 + 2], tint[k * 4 + 3]) = (B(v.Tint.R), B(v.Tint.G), B(v.Tint.B), B(v.Tint.A));
        }
        // Bytes that add up to one exactly: a hundredth missing would pull a cheek a centimetre towards the feet.
        static void Join(in Vertex v, Span<byte> bones, Span<byte> weights)
        {
            Span<(int Bone, float Weight)> all = [(v.B0, v.W0), (v.B1, v.W1), (v.B2, v.W2), (v.B3, v.W3)];
            float sum = 0;
            for (int i = 0; i < 4; i++)
            {
                sum += all[i].Weight;
                for (int k = 0; k < i; k++)
                    if (all[k].Bone == all[i].Bone) { all[k].Weight += all[i].Weight; all[i].Weight = 0; }
            }
            all.Sort((a, b) => b.Weight.CompareTo(a.Weight));
            int left = 255;
            for (int i = 1; i < 4; i++)
            {
                bones[i] = (byte)all[i].Bone;
                weights[i] = B(all[i].Weight / Max(1e-5f, sum));
                left -= weights[i];
            }
            (bones[0], weights[0]) = ((byte)all[0].Bone, (byte)left);
        }
        static byte B(float x) => (byte)Math.Clamp((int)(x * 255 + .5f), 0, 255);
        var bent = Bent();
        var (turned, faced) = (new Vector3[n], new Vector3[n]);
        for (int k = 0; k < n; k++)
        {
            var v = _v[order[k]];
            float all = Max(1e-5f, v.W0 + v.W1 + v.W2 + v.W3);
            foreach (var (bone, weight) in stackalloc[] { (v.B0, v.W0), (v.B1, v.W1), (v.B2, v.W2), (v.B3, v.W3) })
            {
                turned[k] += bent[bone] * v.At * (weight / all);
                faced[k] += bent[bone].Basis * v.Normal * weight;
            }
            faced[k] = faced[k].Normalized();
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = turned;
        arrays[(int)Godot.Mesh.ArrayType.Normal] = faced;
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Godot.Mesh.ArrayType.TexUV2] = kind;
        arrays[(int)Godot.Mesh.ArrayType.Custom0] = bones;
        arrays[(int)Godot.Mesh.ArrayType.Custom1] = weights;
        arrays[(int)Godot.Mesh.ArrayType.Custom2] = tint;
        arrays[(int)Godot.Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ImporterMesh();
        mesh.AddSurface(Godot.Mesh.PrimitiveType.Triangles, arrays);
        using var head = arrays.Duplicate();
        head[(int)Godot.Mesh.ArrayType.Index] = face.ToArray();
        mesh.AddSurface(Godot.Mesh.PrimitiveType.Triangles, head);
        mesh.GenerateLods(60, 25, []);
        return mesh;
    }

    // Every bone's way from the modelling pose to one with the knees and the elbows bent.
    private Transform3D[] Bent()
    {
        var bent = new Transform3D[_r.Count];
        for (int b = 0; b < bent.Length; b++)
        {
            float by = 0;
            foreach (var leg in _r.Legs) by += b == leg.Upper ? -.5f : b == leg.Lower ? .95f : 0;
            foreach (var arm in _r.Arms) by += b == arm.Lower ? -1.1f : 0;
            var (turn, joint) = (new Basis(Vector3.Right, by), _r.Bind[b].Origin);
            var own = new Transform3D(turn, joint - turn * joint);
            bent[b] = _r.Parent[b] < 0 ? own : bent[_r.Parent[b]] * own;
        }
        return bent;
    }
}
