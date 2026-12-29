using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    // This source coat has its belt tied in a bow. Press the knot under the
    // pullover before sampling the welt, zipper and pockets. Take a section
    // on either side so the front still follows the body as it tapers.
    private void TuckKnot()
    {
        var coat = new Worn(this);
        for (int i = 0; i < _body; i++)
        {
            var v = _v[i];
            var p = v.At;
            if (v.Along >= 0 || Abs(p.X) >= .113f || Abs(p.Y - _waist) > .165f || p.Z < .03f) continue;
            float a = coat.On(-.108f, p.Y, 1, 0).Z, b = coat.On(.108f, p.Y, 1, 0).Z;
            float u = Mathf.Clamp(p.X / .108f, -1, 1);
            float line = Mathf.Lerp(a, b, .5f + .5f * u) + .031f * (1 - u * u);
            float t = Mathf.SmoothStep(.165f, .11f, Abs(p.Y - _waist))
                * Mathf.SmoothStep(.113f, .086f, Abs(p.X));
            p.Z = Mathf.Lerp(p.Z, Min(p.Z, line), t);
            _v[i] = v with { At = p };
        }
    }

    private Vertex Gather(in Corner c, float ease, float length, float low, bool draped)
    {
        var v = c.V;
        if (draped)
        {
            float seam = Mathf.SmoothStep(.028f, .002f, Min(c.Neck, c.Sleeve));
            return v with { Tint = v.Tint.Darkened(.13f * seam) };
        }
        var p = v.At;
        float arm = length < 0 ? -.6f : length - c.Sleeve / .27f;
        float elbow = Mathf.SmoothStep(.4f, 0, Abs(arm - 1));
        float waist = Mathf.SmoothStep(.17f, .015f, Abs(p.Y - _waist)) * Mathf.SmoothStep(.45f, 0, arm);
        float cuff = length < .55f ? 0 : Mathf.SmoothStep(.125f, .035f, c.Sleeve);
        // Break at the inside of the elbow and bunch above the wrist and waistband.
        float phase = (arm - 1) * 19 + 14 * p.Z;
        float ridge = elbow * (.5f + .5f * Sin(phase)) + cuff * (.5f + .5f * Cos(96 * c.Sleeve + p.Z * 17))
            + waist * (.5f + .5f * Sin(63 * (p.Y - low) + 9 * p.X + 2 * Sin(16 * p.X)));
        float amount = Min(.0075f, ease * .54f) * ridge;
        // The armhole pulls the front and back towards the shoulder. The same
        // cloth is caught at the side seam rather than creasing across the chest.
        float side = Mathf.SmoothStep(.06f, .17f, Abs(p.X));
        float shoulder = _r.Bind[_r.Arms[p.X > 0 ? 0 : 1].Upper].Origin.Y;
        float tension = side * Mathf.SmoothStep(.24f, .06f, Abs(p.Y - shoulder + .15f))
            * Mathf.SmoothStep(.42f, .02f, arm);
        float dart = 48 * (p.Y - shoulder) - 26 * Abs(p.X) + 2 * Sin(11 * p.Z);
        float raised = .5f + .5f * Sin(dart);
        amount += Min(.007f, ease * .49f) * tension * raised;
        float trim = Mathf.SmoothStep(.026f, .002f, Min(c.Neck, c.Sleeve));
        v.Tint = v.Tint.Darkened(.079f * (1 - raised) * tension + .095f * trim);
        if (_weave == Weave.Quilt)
        {
            float above = arm > .2f ? c.Sleeve : c.Hem;
            amount += .006f * (1 - Cos(above * Tau * 12)) * Mathf.SmoothStep(.005f, .04f, above);
        }
        // The cuff is sewn to this exact seam. Move fullness up above
        // the doubled cloth and leave its contact strip undisplaced.
        if (length >= .55f)
        {
            float band = length < .95f ? .014f : _weave is Weave.Wool or Weave.Quilt or Weave.Shell ? .045f : .032f;
            amount *= Mathf.SmoothStep(band, band + .032f, c.Sleeve);
        }
        // The displaced fold must turn the light too. Differentiate the
        // elbow and waist pleats in bind space and keep the seam normals.
        var n = v.Normal;
        if (!c.Cut && amount > 0)
        {
            float wa = 63 * (p.Y - low) + 9 * p.X + 2 * Sin(16 * p.X);
            var slope = Vector3.Up * (.18f * waist * Cos(wa))
                + new Vector3(-.085f * Sign(p.X), .16f, 0) * (tension * Cos(dart));
            if (arm > .15f)
            {
                var limb = _r.Arms[p.X > 0 ? 0 : 1];
                var along = _r.Bind[limb.Lower].Origin.DirectionTo(_r.Bind[limb.End].Origin);
                slope += along * (.16f * elbow * Cos(phase) + .22f * cuff * Sin(96 * c.Sleeve + p.Z * 17));
                if (_weave == Weave.Quilt) slope -= along * (.33f * Sin(c.Sleeve * Tau * 12));
            }
            else if (_weave == Weave.Quilt) slope.Y += .33f * Sin(c.Hem * Tau * 12);
            n = (n - slope.Slide(n) * Mathf.SmoothStep(0, .002f, amount)).Normalized();
        }
        return v with { At = p + v.Normal * amount, Normal = n };
    }

    // Turn a short strip back over the very edge of the sleeve. It inherits exactly the
    // cut's own wrist weights on both sides of the seam, including a bent forearm.
    private void Cuffs(List<(int Face, int Arm, Corner[] Piece)> cuts, float length)
    {
        bool rib = _weave is Weave.Wool or Weave.Quilt or Weave.Shell;
        float width = length < .95f ? .014f : rib ? .045f : .032f;
        var seam = new Dictionary<(int, int, int, int), int>();
        foreach (var (_, arm, piece) in cuts)
        {
            if (arm < 0) continue;
            for (int k = 0; k < piece.Length; k++)
            {
                var a = piece[k]; var b = piece[(k + 1) % piece.Length];
                if (a.Sleeve > .00001f || b.Sleeve > .00001f) continue;
                var limb = _r.Arms[arm];
                var elbow = _r.Bind[limb.Lower].Origin;
                var axis = length > 1 ? _r.Bind[limb.End].Origin.DirectionTo(elbow)
                    : elbow.DirectionTo(_r.Bind[limb.Upper].Origin);
                int start = Edge(a, axis), end = Edge(b, axis);
                if (start == end) continue;
                for (int i = 0; i < 3; i++)
                    _i.AddRange([start + i, end + i, start + i + 1, end + i, end + i + 1, start + i + 1]);
            }
        }
        int Edge(Corner c, Vector3 axis)
        {
            var (x, y, z) = Place(c);
            var key = (x, y, z, (int)Round(c.V.Uv.X * 100));
            if (seam.TryGetValue(key, out int start)) return start;
            seam[key] = start = _v.Count;
            for (int n = 0; n < 4; n++)
            {
                float d = n switch { 0 => 0, 1 => .002f, 2 => width, _ => width + .003f };
                var v = c.V;
                float lift = n switch { 0 => 0, 3 => .001f, _ => .005f };
                _v.Add(v with { At = v.At + axis * d + v.Normal * lift, Uv = v.Uv + new Vector2(0, d),
                    Weave = rib ? Weave.Rib : Weave.Binding, Tint = v.Tint.Darkened(rib ? .13f : .035f) });
            }
            return start;
        }
    }

    // At the hips a continuous hem must span both legs. Two concentric hems can
    // trade places as one leg advances. Recess just the shirt seen between the
    // two turned edges, sharing the edge weights with the outer cloth.
    internal void JacketHem(float hem, float gap, Weave shirt, Color tint)
    {
        int start = _i.Count;
        var grid = Fall(_waist - .073f, hem, .013f, 0, false, .0025f, close: true);
        const int middle = Around / 2;
        int rows = grid.GetLength(0);
        var inset = new int[rows, 3];
        for (int k = 0; k < rows; k++)
        {
            for (int j = -1; j <= 1; j++)
            {
                int index = grid[k, middle + j];
                var v = _v[index];
                var at = v.At;
                if (j != 0)
                {
                    float x = gap + .012f * Mathf.SmoothStep(hem + .14f, hem, at.Y);
                    var next = _v[grid[k, middle + 2 * j]].At;
                    at.X = j * Min(x, Abs(next.X) - .002f);
                    _v[index] = v with { At = at };
                }
                // The first ring tucks under the shirt. As it comes out,
                // leave part of Fall's 7 mm clearance over the trouser waist.
                at.Z -= k == 0 ? .006f : .0025f;
                inset[k, j + 1] = _v.Count;
                _v.Add(v with { At = at, Uv = Laid(at, -1), Weave = shirt, Tint = tint, Dye = 0 });
            }
        }
        // Replace only the two centre panels of each complete ring. The facing
        // turns back to the shirt along the same edge, with no gap on a stride.
        for (int k = 0; k < rows - 1; k++)
        {
            int t = start + (k * Around + middle - 1) * 6;
            for (int j = 0; j < 2; j++)
            {
                int a = inset[k, j], b = inset[k, j + 1], c = inset[k + 1, j], d = inset[k + 1, j + 1];
                _i[t++] = a; _i[t++] = b; _i[t++] = c;
                _i[t++] = b; _i[t++] = d; _i[t++] = c;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                int a = grid[k, middle + side], b = inset[k, side + 1];
                int c = grid[k + 1, middle + side], d = inset[k + 1, side + 1];
                // Unroll the return by its actual depth. Its normal faces into
                // the opening, while the outside of the jacket stays smooth.
                int edge = _v.Count;
                var inward = Vector3.Left * side;
                AddReturn(a, b);
                AddReturn(c, d);
                if (side < 0) _i.AddRange([edge, edge + 1, edge + 2, edge + 1, edge + 3, edge + 2]);
                else _i.AddRange([edge, edge + 2, edge + 1, edge + 1, edge + 2, edge + 3]);

                void AddReturn(int outer, int inner)
                {
                    var v = _v[outer] with { Normal = inward };
                    var p = _v[inner].At;
                    _v.Add(v);
                    _v.Add(v with { At = p, Uv = v.Uv + Vector2.Left * (side * v.At.DistanceTo(p)) });
                }
            }
        }

        // The trouser waistband and the shirt have different skinning. Bridge
        // their meeting line inside the two facings, tucking the upper and
        // lower edges into the existing shirt. Continue the original UVs.
        var lining = new Worn(this);
        var saved = (_dye, _weave, _tint);
        Use(0, shirt, tint);
        int panel = _v.Count;
        Weave2((u, v) =>
        {
            float y = _waist - .081f + (v - .5f) * .134f;
            float x = (2 * u - 1) * (gap - .002f);
            float roll = Mathf.SmoothStep(0, .23f, v) * Mathf.SmoothStep(1, .77f, v);
            float rise = Mathf.Lerp(-.007f, .004f, roll) - .005f * Mathf.SmoothStep(.75f, 1, Abs(2 * u - 1));
            return lining.Cling(lining.On(x, y, 1, rise, new(.004f, .007f)));
        }, 10, 16, new(gap * 2, .134f), new(0, _waist, -.25f));
        for (int index = panel; index < _v.Count; index++)
            _v[index] = _v[index] with { Uv = Laid(_v[index].At, -1) };
        (_dye, _weave, _tint) = saved;
    }

    // Front details are cut over the finished shell. Sample adjacent faces too, so
    // the strip bridges a small crease instead of going through it.
    internal void Fronts(float low, float neck, float opening, bool collar, bool pockets, bool shirt = false)
    {
        var worn = new Worn(this);
        float high = neck - .067f;
        var saved = (Weave: _weave, Tint: _tint);
        float chest = Min(.112f, Abs(_r.Bind[_r.Arms[0].Upper].Origin.X) * .59f);
        Vector3 away = new(0, _waist, -.27f);
        Vertex Cloth(float x, float y, float up)
        {
            var p = worn.On(x, y, 1, up, new(.008f, .009f));
            return worn.Cling(p);
        }
        float Gap(float y) => opening <= 0 ? 0 : opening + .026f * Mathf.SmoothStep(neck - .24f, neck, y)
            + .012f * Mathf.SmoothStep(low + .14f, low, y);

        bool vest = shirt && !pockets && !collar;
        bool hoodie = !shirt && saved.Weave == Weave.Wool && !collar;
        if (!shirt) Zipper(worn, low, high, opening, Gap);
        if (hoodie) Drawcords(worn, neck, opening);
        if (vest) VestWelts(worn, low);
        _weave = Weave.Binding;
        _tint = saved.Tint.Darkened(shirt ? .035f : .17f);
        foreach (int s in new int[] { -1, 1 })
        {
            if (shirt && s == 1)
            {
                float width = vest ? .033f : .026f;
                Weave2((u, v) =>
                {
                    float y = Mathf.Lerp(low + .006f, high, v);
                    float x = (u - .5f) * width;
                    return Cloth(x, y, .002f + .003f * Sin(u * PI));
                }, 3, 26, new(width, high - low), away);
            }
            if (collar)
            {
                _weave = saved.Weave;
                _tint = saved.Tint.Lightened(.045f);
                Weave2((u, v) =>
                {
                    float x = s * (Mathf.Lerp(.073f, Gap(high) + .009f, v) + u * (.049f - v * .024f));
                    float y = neck - .012f - v * (.092f + .04f * u);
                    return Cloth(x, y, .004f + .009f * Sin(v * PI) + .004f * u);
                }, 5, 8, new(.05f, .125f), away);
                _weave = Weave.Binding;
                _tint = saved.Tint.Darkened(.13f);
            }
            if (!pockets || shirt && s < 0) continue;
            if (hoodie)
            {
                SplitPocket(worn, s, low, opening, chest, saved.Tint);
                continue;
            }
            float top = shirt ? high - .085f : _waist + .074f;
            // The welt turns back on itself at the pocket mouth.
            Weave2((u, v) =>
            {
                float x = s * (chest + (u - .5f) * (shirt ? .085f : .053f));
                float y = top - (shirt ? 0 : .107f * u);
                float turn = v < .75f ? v : 1.5f - v;
                return Cloth(x, y - turn * .021f, .002f + .007f * Sin(v * 2.3f));
            }, 8, 4, new(.112f, .021f), away);
            if (shirt)
            {
                _weave = saved.Weave;
                _tint = saved.Tint;
                Weave2((u, v) => Cloth(chest + (u - .5f) * .085f,
                    top - .009f - (.095f - .027f * Abs(u - .5f)) * v, .003f + .003f * Sin(u * PI) * (1 - v)),
                    6, 6, new(.085f, .095f), away);
            }
        }
        if (shirt)
        {
            _weave = Weave.Brass;
            _tint = new("a9977b");
            for (float y = high - .038f; y > low + .045f; y -= .086f)
            {
                int from = _v.Count;
                var v = Cloth(0, y, .008f);
                Ball(v.At, new(.005f, .005f, .002f), _ => v.B0, 8, 4);
                for (int i = from; i < _v.Count; i++)
                    _v[i] = _v[i] with { B0 = v.B0, B1 = v.B1, B2 = v.B2, B3 = v.B3, W0 = v.W0, W1 = v.W1, W2 = v.W2, W3 = v.W3, Dye = 0 };
            }
        }
        (_weave, _tint) = saved;
    }

    internal void ApronPocket()
    {
        var worn = new Worn(this);
        _tint = _tint.Lightened(.045f);
        Weave2((u, v) =>
        {
            float y = _waist - .055f - .115f * v;
            var p = worn.On(.19f * (u - .5f), y, 1, .004f + .009f * Sin(u * PI) * (1 - v), new(.012f, .012f));
            return worn.Cling(p);
        }, 12, 8, new(.19f, .115f), new(0, _waist, -.3f));
    }

    internal void Hood()
    {
        var worn = new Worn(this);
        float y = _r.Bind[_r.Neck].Origin.Y;
        // A folded double layer, supported at the nape and curving inwards below.
        int start = _v.Count;
        Weave2((u, v) =>
        {
            float x = (2 * u - 1) * (.122f - .038f * v);
            float down = Sin(PI * u);
            float height = y - .022f - .041f * v - down * (.053f + .117f * v);
            float lift = .006f + down * (.011f + .012f * Sin(PI * v) + .005f * Sin(PI * (v * 5 + u)));
            lift += .009f * Mathf.SmoothStep(.21f, .02f, v) + .003f * Mathf.SmoothStep(.075f, 0, Abs(u - .5f));
            var p = worn.On(x, height, -1, lift, new(.009f, .013f));
            return worn.Cling(p) with { Free = (int)(v * down * 5) };
        }, 20, 10, new(.27f, .18f), new(0, y, .3f));
        for (int i = start; i < _v.Count; i++)
        {
            int column = (i - start) % 21, row = (i - start) / 21;
            if (column == 10 || row == 0 || row == 10 || column == 0 || column == 20)
                _v[i] = _v[i] with { Tint = _v[i].Tint.Darkened(row == 0 ? .22f : .09f) };
        }
        // The folded hood is worn down. Carry its thickness and the original
        // motion weights through both lips rather than attaching it to the skull.
        Turn(start, 20, 1, new(0, y - .11f, 0), .005f);
        Turn(start + 210, 20, 1, new(0, y, 0), .005f);
    }
}
