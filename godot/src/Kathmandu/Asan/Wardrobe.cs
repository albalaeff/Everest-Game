using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What the shader does with a vertex.</summary>
internal enum Part { Body, Head, Hair, Cloth, Gear, Dyed }

/// <summary>Weaves and surfaces for <see cref="Part.Cloth"/> and <see cref="Part.Gear"/>.</summary>
internal enum Weave { Plain, Buti, Zari, Dhaka, Check, Stripe, Wool, Cane, Brass, Jute, Glass, Skin, Leaf, Steel, Screen, Pangden, Quilt, Felt, Denim, Twill, Leather, Rubber, Shell, Rib, Binding, Cotton }

/// <summary>Things that show only while the wearer uses them.</summary>
internal enum Prop { Always, Tea, Doko, Sack, Helmet, Beads }

/// <summary>Cuts clothes and carried things for one figure, in its modelling pose, from its own body:
/// shells over the body's triangles, skirts lofted round the legs, gear built where a pose holds it.</summary>
internal sealed partial class Wardrobe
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
        // 0 for an anchored seam, 15 for a loose tip. Never sent to the movement controller.
        internal int Free;
        /// <summary>How far down an arm it lies: 0 at the shoulder, 1 at the elbow, below 0 on the trunk.</summary>
        internal float Along;
        internal readonly bool Arm => Along >= .5f;
        /// <summary>Hangs round the legs: seated, it sinks into the lap.</summary>
        internal bool Skirt;
    }

    private readonly Rig _r;
    private readonly List<Vertex> _v = [];
    private readonly List<int> _i = [];
    private readonly int _body, _head;
    private readonly bool[] _hide;
    // The triangles of the body and the head, whatever has been put on over them since: with a low neckline the chest belongs to
    // the head. Then those of each garment, with the one that each was cut from: where the next garment covers it, neither is drawn.
    private readonly int[] _skin;
    private readonly List<(int At, int From)> _shells = [];
    // How far out the cloth lies that has been cut over a vertex of theirs so far.
    private readonly Dictionary<int, Vector3> _over = [];
    private readonly float[] _along;
    // The hands, with as much of the arm as is skin in one piece with them: what else there is at a wrist is a modelled sleeve.
    private readonly bool[] _hands;
    private readonly float _waist, _knee, _crotch;
    // The brow's height, for hats, tika and head-straps. What goes under a hat is pressed down later, so it is measured once.
    private readonly float _brow;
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
        _skin = [.. _i];
        Append(rig.Hair, Part.Hair);
        _hide = new bool[_v.Count];
        _along = new float[_v.Count];
        _waist = rig.Bind[rig.Spine].Origin.Y + .04f;
        _crotch = rig.Bind[rig.Legs[0].Upper].Origin.Y;
        _knee = rig.Bind[rig.Legs[0].Lower].Origin.Y;
        _brow = rig.Head.Points.Max(p => p.Y) - .085f;
        for (int i = 0; i < _v.Count; i++) _v[i] = _v[i] with { Along = _along[i] = Sleeve(i) };
        _hands = Hands();
        // The shader is told which skin is a hand: a pale one would pass for a sleeve and be dyed.
        for (int i = 0; i < _body; i++) if (_hands[i]) _v[i] = _v[i] with { Weave = Weave.Buti };
        if (rig.Woman) Soles();
    }

    // A hand and a modelled sleeve are pieces of their own in the texture, whether or not they are sewn together.
    private bool[] Hands()
    {
        var one = new Union<int>();
        for (int t = 0; t < _skin.Length && _skin[t] < _body; t += 3)
            for (int k = 1; k < 3; k++) one.Join(_skin[t], _skin[t + k]);
        var fingers = new HashSet<int>();
        for (int i = 0; i < _body; i++) if (_along[i] > 2.3f) fingers.Add(one.Of(i));
        var hands = new bool[_body];
        for (int i = 0; i < _body; i++) hands[i] = fingers.Contains(one.Of(i));
        return hands;
    }

    /// <summary>What hangs together, by any thing of it.</summary>
    private sealed class Union<T> where T : notnull
    {
        private readonly Dictionary<T, T> _up = [];

        internal T Of(T one)
        {
            while (_up.TryGetValue(one, out var up)) one = up;
            return one;
        }

        internal void Join(T one, T other)
        {
            (one, other) = (Of(one), Of(other));
            if (!one.Equals(other)) _up[one] = other;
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

    // Whether something of the head's mesh is skin below the neck, and neither the face nor hair that hangs down the back.
    private bool Chest(int i)
    {
        var neck = _r.Bind[_r.Neck].Origin;
        return _v[i].At.Y < neck.Y + .045f && Weight(i, _r.Crown) < .3f && (_v[i].At.Z > neck.Z - .02f || _r.Id is not ("f003" or "f008" or "f018"));
    }

    // How far down an arm a vertex sits: below 0 on the trunk, 1 at the elbow, 2 at the wrist, more on the hand.
    private float Sleeve(int i)
    {
        float best = -1;
        for (int s = 0; s < 2; s++)
        {
            var (t, held) = Down(_v[i].At, i, s);
            if (held >= .35f) best = Max(best, Max(0, t));
        }
        return best;
    }

    // The same for a point of cloth over a vertex, without a step at the shoulder, for cutting an armhole along.
    private float Reach(Vector3 p, int i)
    {
        float reach = -.6f;
        for (int s = 0; s < 2; s++)
        {
            var (t, held) = Down(p, i, s);
            if (held > 0) reach = Max(reach, Mathf.Lerp(-.6f, t, Mathf.SmoothStep(0, .5f, held)));
        }
        return reach;
    }

    private (float T, float Held) Down(Vector3 p, int i, int side)
    {
        var (upper, lower, end) = _r.Arms[side];
        float hand = Weight(i, end);
        foreach (int f in _r.Fingers[side]) hand += Weight(i, f);
        float fore = Weight(i, lower), up = Weight(i, upper);
        Vector3 a = _r.Bind[upper].Origin, b = _r.Bind[lower].Origin, c = _r.Bind[end].Origin;
        return (fore + hand > up ? 1 + (p - b).Dot(b.DirectionTo(c)) / b.DistanceTo(c) : (p - a).Dot(a.DirectionTo(b)) / a.DistanceTo(b), hand + fore + up);
    }

    internal void Use(int dye, Weave weave, Color? tint = null, Prop prop = Prop.Always)
    {
        (_dye, _weave, _tint, _prop) = (dye, weave, tint ?? Colors.White, prop);
    }

    private Vertex Dress(Vertex v, Part part)
    {
        (v.Part, v.Weave, v.Dye, v.Tint, v.Prop) = (part, _weave, _dye, _tint, _prop);
        return v;
    }

    private const int Around = 28;

    /// <summary>A skirt, a shirt tail or a sari's fall: rings round the hips and legs down to the hem. An apron goes round only as
    /// far as <paramref name="arc"/> to either side of the front. The centre column faces forward.</summary>
    internal int[,] Fall(float top, float hem, float ease, float flare, bool slit, float folds = .004f, float arc = PI, bool close = false)
    {
        // It comes out steeply from under what is worn above, so that the two meet in a line and not in patches.
        const float First = .016f;
        int rings = Math.Max(4, (int)((top - hem) / .055f));
        var grid = new int[rings + 1, Around + 1];
        var radius = new float[rings + 1, Around];
        float centre = _r.Bind[_r.Spine].Origin.Z * .5f + .01f;
        var worn = new Worn(this);
        float High(float k) => k <= 0 ? top : Mathf.Lerp(top - First, hem, (k - 1) / (rings - 1));
        for (int k = 0; k <= rings; k++)
        {
            float y = High(k);
            // What ends just above or below pushes it out as well: a pocket, or the hem of a shirt.
            var here = worn.Ring(y, centre, Around);
            foreach (float by in stackalloc[] { -.014f, .014f })
            {
                if (k == 0) break;
                var beside = worn.Ring(y + by, centre, Around);
                for (int s = 0; s < Around; s++) here[s] = Max(here[s], beside[s]);
            }
            for (int pass = 0; pass < 2; pass++)
            {
                var soft = new float[Around];
                for (int s = 0; s < Around; s++) soft[s] = Max(here[s] * .985f, (here[(s + 1) % Around] + here[(s + Around - 1) % Around] + here[s]) / 3);
                here = soft;
            }
            float lie = k == 0 ? -.012f : Max(.003f, ease * Min(1, .35f + .4f * k));
            for (int s = 0; s < Around; s++)
                radius[k, s] = Max(here[s] + lie, k == 0 ? 0 : radius[k - 1, s] + flare * (top - hem) / rings * (y < _crotch + .1f ? 1 : .3f) - (flare < .04f ? .003f : 0));
        }
        // What lies close is let out where something beneath would still look through between its corners.
        const int Fine = 4;
        for (int j = Fine; close && j < rings * Fine; j++)
        {
            int k = j / Fine;
            float down = (float)(j % Fine) / Fine;
            var beneath = worn.Ring(High(k + down), centre, Around * Fine);
            for (int i = 0; i < beneath.Length; i++)
            {
                int s = i / Fine, next = (s + 1) % Around;
                float on = (float)(i % Fine) / Fine;
                float lack = beneath[i] + .007f - Mathf.Lerp(Mathf.Lerp(radius[k, s], radius[k, next], on), Mathf.Lerp(radius[k + 1, s], radius[k + 1, next], on), down);
                if (lack <= 0) continue;
                foreach (int row in stackalloc[] { k, k + 1 }) (radius[row, s], radius[row, next]) = (radius[row, s] + lack, radius[row, next] + lack);
            }
        }
        for (int k = 0; k <= rings; k++)
            for (int s = 0; s <= Around; s++)
            {
                // Put the seam behind. A partial-width apron has continuous UVs across the front.
                int sector = (s + Around / 2) % Around;
                float a = (s - Around / 2) * Tau / Around, y = High(k);
                grid[k, s] = -1;
                if (Abs(a) > arc + .01f) continue;
                float r = radius[k, sector];
                float flareAt = Mathf.SmoothStep(.02f, .28f, top - y);
                float gather = _weave == Weave.Zari ? .8f * Mathf.SmoothStep(.85f, .08f, Abs(a)) : 0;
                r += folds * (Sin(a * 9 + 1.3f * Sin(a * 2) + .45f * flareAt) +
                    gather * Sin(13 * a) + .35f) * Mathf.SmoothStep(0, 1, (float)k / rings);
                var p = new Vector3(Sin(a) * r, y, centre + Cos(a) * r);
                grid[k, s] = _v.Count;
                var v = Legs(new Vertex { At = p, Along = -1 });
                // What lies close moves with whatever is beneath it, but between the legs it still belongs to both.
                if (close) v = Blend(worn.Cling(p), v, Mathf.SmoothStep(.1f, .03f, Abs(p.X)));
                _v.Add(Dress(v with { At = p, Uv = new(a * (1.216f / Tau), y), Free = close ? 0 : (int)(7 * Mathf.SmoothStep(.22f, 0, y - hem)), Skirt = !slit && hem < _crotch - .2f }, Part.Cloth));
            }
        int first = _i.Count;
        for (int k = 0; k < rings; k++)
            for (int s = 0; s < Around; s++)
            {
                if (slit && (s == Around / 4 || s == Around * 3 / 4) && _v[grid[k, s]].At.Y < _crotch - .02f) continue;
                int a = grid[k, s], b = grid[k, s + 1], c = grid[k + 1, s], d = grid[k + 1, s + 1];
                if (a >= 0 && b >= 0) _i.AddRange([a, b, c, b, d, c]);
            }
        Shade(first, new(0, _crotch, centre));
        if (arc < PI) return grid;
        // Close the seam's shading.
        for (int k = 0; k <= rings; k++)
        {
            var (a, b) = (_v[grid[k, 0]], _v[grid[k, Around]]);
            a.Normal = b.Normal = (a.Normal + b.Normal).Normalized();
            (_v[grid[k, 0]], _v[grid[k, Around]]) = (a, b);
        }
        // What the cloth covers need not be drawn, nor can it poke through.
        for (int i = 0; i < _body; i++) _hide[i] |= _v[i].At.Y < top - .02f && _v[i].At.Y > hem + (slit ? .06f : .05f) && _along[i] < 0;
        foreach (var (at, source) in _shells)
        {
            // Both sides of the trouser legs remain visible through a split tunic,
            // particularly on a long stride. Do not cull the cloth behind the opening.
            if (slit && _i[at] < _lowerEnd) continue;
            bool under = _i[at] != _i[at + 1];
            for (int k = 0; k < 3 && under; k++) under = _along[_skin[source + k]] < 0 && _v[_i[at + k]].At.Y is var y && y < top - .05f && y > hem + .02f;
            if (under) (_i[at], _i[at + 1], _i[at + 2]) = (0, 0, 0);
        }
        return grid;
    }

    /// <summary>The apron of a married woman, down to <paramref name="hem"/>. It takes the place of the front of her
    /// <paramref name="skirt"/>, a little further out and closed at its edges: of two sheets as close as that, the one beneath looks
    /// through the other at a long stride.</summary>
    internal void Pangden(int[,] skirt, float hem)
    {
        const int Wide = 4;
        Use(0, Weave.Pangden);
        int last = 2, first = _i.Count, start = _v.Count, row = 2 * Wide + 3;
        while (last < skirt.GetLength(0) - 1 && _v[skirt[last, Around / 2]].At.Y > hem + .028f) last++;
        var covered = new HashSet<int>();
        for (int k = 1; k <= last + 1; k++)
            for (int s = -Wide - 1; s <= Wide + 1; s++)
            {
                bool edge = k > last || Abs(s) > Wide;
                int column = Math.Clamp(s, -Wide, Wide), under = skirt[Math.Min(k, last), Around / 2 + column];
                covered.Add(under);
                var v = _v[under];
                // Its top is under the sash.
                float lie = edge ? 0 : Min(.009f, .005f * k - .003f);
                _v.Add(Dress(v with { At = v.At + v.Normal * lie, Uv = new(column * 1.216f / Around, v.At.Y) }, Part.Cloth));
            }
        for (int t = 0; t < first; t += 3)
            if (covered.Contains(_i[t]) && covered.Contains(_i[t + 1]) && covered.Contains(_i[t + 2])) (_i[t], _i[t + 1], _i[t + 2]) = (0, 0, 0);
        for (int k = 0; k < last; k++)
            for (int s = 0; s < row - 1; s++)
            {
                int a = start + k * row + s, c = a + row;
                if (k < last - 1 || s > 0 && s < row - 2) _i.AddRange([a, a + 1, c, a + 1, c + 1, c]);
            }
        Shade(first, new(0, _crotch, 0));
    }

    /// <summary>What a jersey, a shirt or a jacket ends in: a band straight all round, over whatever is worn beneath it.</summary>
    internal void Band(float top, float hem, float ease = .004f) => Fall(top, hem, ease + .003f, 0, false, .0015f, close: true);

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
        return new Vertex { At = p, Along = -1, B0 = _r.Spine2, W0 = a, B1 = _r.Spine1, W1 = b * (1 - a), B2 = _r.Pelvis, W2 = (1 - b) * (1 - a) };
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
                _v.Add(Dress(v, _weave is >= Weave.Cane and < Weave.Pangden ? Part.Gear : Part.Cloth));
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
    private void Drape(float sx, Func<float, float, (float X, float S)> line, Func<float, float> width, int nu, int nv, Vector2 size, bool tucked = false, float thick = .013f, bool pleats = false, bool strap = false)
    {
        const float Under = .07f;
        var worn = new Worn(this, .22f);
        float shoulder = _r.Bind[_r.Arms[0].Upper].Origin.Y, ridge = shoulder;
        foreach (var v in _v)
            if (v.Part is not (Part.Head or Part.Hair) && v.Prop == Prop.Always && !v.Arm && v.At.Y < shoulder + .1f && Abs(Abs(v.At.X) - sx) < .02f) ridge = Max(ridge, v.At.Y);
        float py = ridge - Under, over = PI * (Under + .02f);
        float pz = (worn.On(sx, py, 1, 0).Z + worn.On(sx, py, -1, 0).Z) / 2;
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
                float v = (float)j / nv, across = (v - .5f) * width(u), lift = thick + .005f * Sin(v * 19 + u * 3);
                // An end that is tucked in comes out from under what it is tucked into.
                if (tucked) lift = Mathf.Lerp(-.014f, lift, Mathf.SmoothStep(0, .1f, u));
                float px = x - along.Y * across, ps = s + along.X * across;
                if (ps < 0) grid[i, j] = worn.On(px, py + ps, 1, lift);
                else if (ps < over)
                {
                    float a = ps / over * PI, r = worn.Over(px, py, pz, a, Under) + lift;
                    grid[i, j] = new(px, py + Sin(a) * r, pz + Cos(a) * r);
                }
                else
                {
                    // Down the back it hangs clear of the hollow above the hips.
                    float y = py + over - ps;
                    grid[i, j] = worn.On(px, y, -1, lift + .015f * Min(1, (ps - over) / .5f));
                }
            }
        }
        // Cloth bridges the small hollows and steps of what lies under it.
        for (int pass = 0; pass < 3; pass++)
        {
            var old = (Vector3[,])grid.Clone();
            for (int i = 1; i < nu; i++)
                for (int j = 0; j <= nv; j++)
                {
                    var p = old[i, j] * .5f + (old[i - 1, j] + old[i + 1, j]) * .25f;
                    // Along an edge only its height above the body is evened out, not its line.
                    if (j > 0 && j < nv) p = p * .6f + (old[i, j - 1] + old[i, j + 1]) * .2f;
                    grid[i, j] = p;
                }
        }
        // What the smoothing sank into the body comes out again.
        for (int i = tucked ? nu / 10 + 1 : 0; i <= nu; i++)
            for (int j = 0; j <= nv; j++)
            {
                var p = grid[i, j];
                if (p.Y <= py) { grid[i, j] = worn.Clear(p, pz, thick - .005f); continue; }
                var off = new Vector2(p.Z - pz, p.Y - py);
                float r = worn.Over(p.X, py, pz, off.Angle(), 0) + thick - .005f, far = off.Length();
                if (far < r && far > .01f) grid[i, j] = new(p.X, py + off.Y / far * r, pz + off.X / far * r);
            }
        // Carry the folded edge from the right hip across the left shoulder.
        // Optical weight and stitching follow the same arclength as the cloth.
        if (pleats)
            for (int i = 0; i <= nu; i++)
            {
                float u = (float)i / nu;
                float pressed = Mathf.SmoothStep(.08f, .27f, u);
                for (int j = 0; j <= nv; j++)
                {
                    float v = (float)j / nv;
                    var p = grid[i, j];
                    var outwards = new Vector3(0, Max(0, p.Y - py), p.Z - pz).Normalized();
                    float fold = .0055f * (.5f + .5f * Cos(Tau * (v * 3 + .12f * Sin(8 * u))));
                    float lip = j == 1 || j == nv - 1 ? .004f : 0;
                    grid[i, j] += outwards * (pressed * (lip + fold));
                }
            }
        int start = _v.Count;
        Weave2((u, v) =>
        {
            var at = grid[Mathf.RoundToInt(u * nu), Mathf.RoundToInt(v * nv)];
            // Stitched straps can only give in the middle. Ends of a scarf are loose.
            float pull = strap ? 2 * Sin(PI * u) :
                11 * Mathf.SmoothStep(.73f, 1, u) + (tucked ? 0 : 11 * Mathf.SmoothStep(.27f, 0, u));
            return worn.Cling(at) with { Free = Math.Max(0, (int)pull) };
        }, nu, nv, size, new(0, 1.2f, 0));
        // Unroll by centreline distance. A wide end gets more yarn, never larger stitches.
        float length = 0;
        for (int i = 0; i <= nu; i++)
        {
            if (i > 0) length += grid[i, nv / 2].DistanceTo(grid[i - 1, nv / 2]);
            for (int j = 0; j <= nv; j++)
            {
                int index = start + j * (nu + 1) + i;
                float across = ((float)j / nv - .5f) * Abs(width((float)i / nu));
                var v = _v[index];
                if (pleats && (j == 0 || j == nv)) v.Tint = v.Tint.Darkened(.23f);
                if (strap && (j == 1 || j == nv - 1)) v.Tint = v.Tint.Lightened(.09f);
                _v[index] = v with { Uv = new(length, across) };
            }
        }
    }

    /// <summary>The loose end of a sari: out of the waist at the right hip, across the chest, over the left shoulder, down the back.
    /// A monk's shawl ends the same way, but it comes from under the arm, <paramref name="rise"/> above the belt, and lies closer to
    /// the neck.</summary>
    internal void Pallu(float end, float rise = 0)
    {
        var shoulder = _r.Bind[_r.Arms[0].Upper].Origin;
        float sx = shoulder.X * (rise > 0 ? .5f : .62f), low = _waist + rise - .05f - shoulder.Y + .04f, back = shoulder.Y - .04f - end;
        Drape(sx, (u, over) =>
        {
            if (u < .44f)
            {
                float t = u / .44f;
                return (Mathf.Lerp(-.14f, sx, Sin(t * PI / 2) * .5f + t * .5f), Mathf.Lerp(low, 0, t));
            }
            if (u < .58f) return (sx, (u - .44f) / .14f * over);
            float d = (u - .58f) / .42f;
            return (sx - .04f * d, over + back * d);
        }, u => -(u < .44f ? Mathf.Lerp(.2f, .11f, u / .44f) : Mathf.Lerp(.11f, .17f, Mathf.SmoothStep(.58f, .8f, u))), 48, rise > 0 ? 16 : 8, new(1.9f, .5f), true, pleats: rise > 0);
    }

    /// <summary>A scarf laid over the chest with both ends down the back, the way a dupatta is worn.</summary>
    internal void Dupatta(float end)
    {
        var shoulder = _r.Bind[_r.Arms[0].Upper].Origin;
        float sx = shoulder.X * .62f, down = shoulder.Y - .04f - end;
        Drape(sx, (u, over) =>
        {
            float t = u * 2 - 1, side = Sign(t), a = Abs(t);
            if (a < .4f) return (sx * Sin(t / .4f * PI / 2), -.17f * Cos(t / .4f * PI / 2));
            if (a < .6f) return (side * sx, (a - .4f) / .2f * over);
            float d = (a - .6f) / .4f;
            return (side * (sx - .035f * d), over + down * d);
        }, u =>
        {
            float a = Abs(u * 2 - 1);
            return a < .4f ? Mathf.Lerp(.13f, .08f, a / .4f) : Mathf.Lerp(.08f, .11f, Mathf.SmoothStep(.6f, .8f, a));
        }, 72, 8, new(2.2f, .3f));
    }

    /// <summary>A woollen shawl drawn round the shoulders and the upper arms, with one end thrown back over the left shoulder.</summary>
    internal void Shawl()
    {
        Cover(_waist + .03f, _r.Bind[_r.Neck].Origin.Y + .012f, .92f, .02f, 9, wrap: true);
        // It keeps to the inside of the shoulder blade, clear of what moves with the arm.
        var shoulder = _r.Bind[_r.Arms[0].Upper].Origin;
        float sx = shoulder.X * .5f, low = _waist + .075f - shoulder.Y + .04f, back = shoulder.Y - .04f - _waist - .05f;
        Drape(sx, (u, over) =>
        {
            if (u < .42f)
            {
                float t = u / .42f;
                return (Mathf.Lerp(-.17f, sx, Sin(t * PI / 2) * .4f + t * .6f), Mathf.Lerp(low, 0, t));
            }
            if (u < .56f) return (sx, (u - .42f) / .14f * over);
            float d = (u - .56f) / .44f;
            return (sx - .06f * Mathf.SmoothStep(0, .5f, d), over + back * d);
        }, u => -(u < .42f ? Mathf.Lerp(.17f, .11f, u / .42f) : Mathf.Lerp(.11f, .17f, Mathf.SmoothStep(.56f, .8f, u))), 48, 10, new(1.9f, .5f), true, .016f);
    }

    /// <summary>A cook's apron: a bib on the chest, a skirt round the front, and the string it is tied with.</summary>
    internal void Apron(float top, float hem)
    {
        var worn = new Worn(this);
        Weave2((u, v) => worn.Cling(worn.On((u * 2 - 1) * Mathf.Lerp(.11f, .15f, v), Mathf.Lerp(top, _waist - .02f, v), 1, .007f, new(.035f, .04f))), 8, 8, new(.3f, .3f), new(0, 1.2f, -.3f));
        Fall(_waist + .005f, hem, .011f, .02f, false, .006f, 1.25f);
        Fall(_waist + .012f, _waist - .012f, .006f, 0, false, .001f);
    }

    private Vertex Rigid(Vector3 p, int bone) => new() { At = p, Tint = _tint, B0 = bone, W0 = 1 };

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
        for (int i = _body; i < _v.Count; i++)
        {
            var v = _v[i];
            // The head, and what is on it.
            if (i >= _hide.Length && Weight(i, _r.Crown) < .5f) continue;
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
    }, nu, nv, new(Tau * Max(r.X, r.Z), PI * r.Y), at);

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
    internal void Satchel(float size, int style = 0)
    {
        _worn = _v.Count;
        float y = _r.Bind[_r.Spine2].Origin.Y + .02f, z = -Face(0, y, -1);
        // Let the padded back give under the straps of the larger daypack.
        float depth = size > 1 ? .079f : .085f;
        var main = _tint;
        var fabric = _weave;
        _weave = Weave.Shell;
        int spine = _r.Spine2;
        float back = z - 2 * depth * size, pocket = back - .04f * size;
        Ball(new(0, y - .06f, z - depth * size), new(.15f * size, .215f * size, depth * size), _ => spine, 24, 12, style % 2 == 0 ? .53f : .43f);
        _tint = style % 3 == 1 ? new("363a40") : main.Darkened(.19f);
        Ball(new(0, y - .15f, back), new(.115f * size, .095f * size, .04f * size), _ => spine, 20, 10, .45f);
        // A bound zip with a pull, and either a safety tab or a cord rack.
        // Trim follows the front of the pocket without adding another rigid load.
        _weave = Weave.Binding;
        _tint = new("24262b");
        for (int side = -1; side <= 1; side += 2)
        {
            Rod(new(.089f * side, y - .072f, pocket + .006f),
                new(.106f * side, y - .183f, pocket + .005f), .005f, spine);
        }
        Rod(new(-.092f, y - .077f, pocket + .004f), new(.092f, y - .077f, pocket + .004f), .005f, spine);
        _tint = new("beb4a1");
        Rod(new(.066f, y - .076f, pocket), new(.06f, y - .107f, pocket - .004f), .0035f, spine);
        if (style % 3 == 2)
        {
            _tint = new("989893");
            for (int i = 0; i < 3; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                Rod(new(side * .087f, y - .106f - i * .03f, pocket),
                    new(-side * .087f, y - .136f - i * .03f, pocket), .0026f, spine);
            }
        }
        else Ball(new(0, y - .17f, pocket), new(.038f, .007f, .0025f), _ => spine, 10, 4, .38f);
        _tint = new("292d32");
        Ball(new(0, y - .052f, z - 2 * depth * size), new(.12f * size, .006f, .006f), _ => _r.Spine2, 8, 4, .6f);
        Ball(new(0, y + .1f, z - .1f * size), new(.135f * size, .007f, .075f * size), _ => _r.Spine2, 12, 4, .6f);
        // Straps come from under the arms, up the chest, over the shoulders and down to the bag.
        var shoulder = _r.Bind[_r.Arms[0].Upper].Origin;
        float under = shoulder.Y - .04f - (y - .11f), sx = shoulder.X * .6f;
        foreach (int s in new[] { -1, 1 })
            Drape(sx, (u, over) =>
            {
                if (u > .6f) return (s * sx, (u - .6f) / .4f * (over + .07f));
                float t = 1 - u / .6f;
                return (s * (sx + .055f * t * t), -under * t);
            }, _ => s * .042f, 32, 4, new(.6f, .04f), true, strap: true);
        (_tint, _weave) = (main, fabric);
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

    /// <summary>How far it all reaches behind the middle between the feet in a pose, from the hips up, and how far ahead the head is.</summary>
    internal (float Behind, float Ahead) Length(Transform3D[] pose)
    {
        var skin = pose.Select((p, i) => p * _r.Bind[i].AffineInverse()).ToArray();
        float behind = 0, ahead = 0;
        foreach (var v in _v)
        {
            if (v.Arm || v.Part == Part.Hair) continue;
            var at = skin[v.B0] * v.At * v.W0 + skin[v.B1] * v.At * v.W1 + skin[v.B2] * v.At * v.W2 + skin[v.B3] * v.At * v.W3;
            if (v.Part == Part.Head) ahead = Max(ahead, at.Z);
            else if (at.Y > _waist) behind = Max(behind, -at.Z);
        }
        return (behind, ahead);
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
            kind[k] = new((int)v.Part + 8 * (int)v.Weave + (v.Skirt ? 256 : 0), (int)v.Prop + 16 * v.Dye + 64 * v.Free + Math.Clamp(v.Blink * 20, 0, .45f));
            Join(v, bones.AsSpan(k * 4, 4), weights.AsSpan(k * 4, 4));
            (tint[k * 4], tint[k * 4 + 1], tint[k * 4 + 2], tint[k * 4 + 3]) = (B(v.Tint.R), B(v.Tint.G), B(v.Tint.B), B(v.Tint.A));
            // Only head vertices ignore tint RGB. Preserve its grey-hair alpha, all garment
            // channels and the original bone indices, including on simplified meshes.
            int h = order[k] - _body;
            if (v.Part == Part.Head && h >= 0 && h < _r.Head.Eyes.Length)
            {
                _r.Head.Expression.AsSpan(h * 3, 3).CopyTo(tint.AsSpan(k * 4, 3));
                kind[k].X += _r.Head.Eyes[h];
            }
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
