using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    private int _lowerEnd;
    private const float LegWrap = .384f; // Six complete swatches at the inseam.

    // Cut the actual legs into panels. The join at the seat, the shape of the
    // shoe and the four weights on every edge come from this person's rig.
    internal void Lower(char cut, int seed)
    {
        (_cut, _tailorSeed) = (cut, seed);
        bool longSkirt = cut is 'e' or 's' or 'h' or 'm', stockings = cut == 'g';
        bool denim = cut is 'i' or 'j' || (cut is 'c' or 'o' or 'u' or 't' or 'x') && seed % 3 != 1;
        bool work = cut is 'q' or 'p', worn = work || denim && seed % 3 == 0;
        bool trainer = cut is 'i' or 't' or 'x' || denim && seed % 2 == 0;
        bool narrow = stockings || longSkirt || cut is 'k' or 'd';
        Color cloth = cut switch
        {
            'b' or 'g' => new("26304a"),
            'k' or 'd' => Colors.White,
            _ when longSkirt => new("30282a"),
            _ when denim => (seed % 4) switch { 0 => new("46607a"), 1 => new("293648"), 2 => new("304965"), _ => new("383e47") },
            _ => (seed % 5) switch { 0 => new("776a50"), 1 => new("475056"), 2 => new("373336"), 3 => new("655849"), _ => new("43473a") }
        };
        Color upper = trainer ? (seed % 3 == 0 ? new("c0bba9") : new("3c4450")) :
            work || seed % 4 == 1 ? new("513b2c") : new("292829");
        Color sole = trainer ? new("b1aa99") : new("242323");
        float floor = float.MaxValue;
        for (int i = 0; i < _body; i++)
            if (Weight(i, _r.Legs[0].End) + Weight(i, _r.Legs[1].End) > .5f) floor = Min(floor, _v[i].At.Y);
        if (floor == float.MaxValue) return;

        float ankle = (_r.Bind[_r.Legs[0].End].Origin.Y + _r.Bind[_r.Legs[1].End].Origin.Y) * .5f;
        float welt = floor + (trainer ? .022f : .016f);
        float hem = Max(welt + .055f, ankle + (work ? .056f : narrow ? .038f : .022f));
        float high = longSkirt ? hem + .05f : stockings ? _knee + .08f : _crotch + .06f;
        float turn = narrow ? .012f : work ? .044f : .024f;
        float width = narrow ? .003f : work ? .013f : seed % 3 == 1 ? .006f : .016f;
        // The rolled edge at the shoe, outside of the cuff, and the folds
        // above and behind the knee all need vertices even on sparse shins.
        List<float> rows = [floor + .004f, welt - .003f, welt, welt + .004f, hem - .004f, hem];
        if (!longSkirt && !stockings)
        {
            rows.AddRange([hem + .004f, hem + turn, hem + turn + .004f, hem + turn + .027f,
                hem + turn + .05f, hem + turn + .071f, _knee - .088f, _knee - .059f,
                _knee - .035f, _knee - .013f, _knee + .012f, _knee + .039f, _knee + .072f,
                _knee + .105f, _knee + .147f]);
        }
        rows.Add(high);
        rows.Sort();

        int start = _i.Count, first = _v.Count;
        var sewn = new Dictionary<(int X, int Y, int Z, int Panel, int U, int V), int>();
        List<Vertex> rest = new(6), below = new(6), above = new(6);
        for (int source = 0; source < _r.Body.Index.Length; source += 3)
        {
            int a = _skin[source], b = _skin[source + 1], c = _skin[source + 2];
            if (_along[a] >= 0 || _along[b] >= 0 || _along[c] >= 0) continue;
            float bottom = Min(_v[a].At.Y, Min(_v[b].At.Y, _v[c].At.Y));
            if (bottom >= high) continue;
            // Each new face retains its source for Cover and Fall. Remove
            // the source triangle itself so no skin can poke through a bend.
            (_i[source], _i[source + 1], _i[source + 2]) = (0, 0, 0);
            rest.Clear();
            rest.Add(_v[a]); rest.Add(_v[b]); rest.Add(_v[c]);
            foreach (float y in rows)
            {
                if (y <= bottom) continue;
                if (rest.Count < 3) break;
                below.Clear(); above.Clear();
                for (int j = 0; j < rest.Count; j++)
                {
                    var p = rest[j];
                    var q = rest[(j + 1) % rest.Count];
                    if (p.At.Y <= y) below.Add(p);
                    if (p.At.Y >= y) above.Add(p);
                    if ((p.At.Y < y && q.At.Y > y) || (p.At.Y > y && q.At.Y < y))
                    {
                        if (p.At.Y > q.At.Y) (p, q) = (q, p);
                        float t = (y - p.At.Y) / (q.At.Y - p.At.Y);
                        var edge = Blend(p, q, t) with
                        {
                            At = p.At.Lerp(q.At, t) with { Y = y },
                            Normal = p.Normal.Lerp(q.Normal, t).Normalized(), Uv = p.Uv.Lerp(q.Uv, t)
                        };
                        below.Add(edge);
                        above.Add(edge);
                    }
                }
                int panel = y <= welt ? 0 : y <= hem ? 1 : 2;
                Stitch(below, panel, source);
                (rest, above) = (above, rest);
            }
            Stitch(rest, 3, source);
        }

        _lowerEnd = _v.Count;

        // Give the folds their own normals. Keep the original shading above
        // the knee, where the cut joins the unmodified seat and shirt.
        var sum = new Vector3[_v.Count - first];
        for (int t = start; t < _i.Count; t += 3)
        {
            int a = _i[t], b = _i[t + 1], c = _i[t + 2];
            var normal = (_v[c].At - _v[a].At).Cross(_v[b].At - _v[a].At);
            sum[a - first] += normal; sum[b - first] += normal; sum[c - first] += normal;
        }
        foreach (var i in sewn.Values)
        {
            var v = _v[i];
            if (v.At.Y > _knee + .16f || sum[i - first].LengthSquared() < 1e-16f) continue;
            var normal = sum[i - first].Normalized();
            if (normal.Dot(v.Normal) < 0) normal = -normal;
            _v[i] = v with { Normal = normal };
        }

        void Stitch(List<Vertex> piece, int panel, int source)
        {
            if (piece.Count < 3) return;
            for (int j = 2; j < piece.Count; j++)
            {
                var a = piece[0]; var b = piece[j - 1]; var c = piece[j];
                if ((b.At - a.At).Cross(c.At - a.At).LengthSquared() < 1e-17f) continue;
                if (panel != 3)
                {
                    a = Shape(a, panel); b = Shape(b, panel); c = Shape(c, panel);
                    // Split the UVs along the inseam instead of drawing the
                    // full circumference across one triangle on the inside.
                    if (Max(a.Uv.X, Max(b.Uv.X, c.Uv.X)) - Min(a.Uv.X, Min(b.Uv.X, c.Uv.X)) > LegWrap * .5f)
                    {
                        a = Unwrap(a); b = Unwrap(b); c = Unwrap(c);
                    }
                }
                int left = CornerAt(a, panel), mid = CornerAt(b, panel), right = CornerAt(c, panel);
                if (left == mid || mid == right || right == left) continue;
                _shells.Add((_i.Count, source));
                _i.AddRange([left, mid, right]);
            }
        }

        int CornerAt(Vertex v, int panel)
        {
            var p = v.At;
            var key = ((int)Round(p.X * 20000), (int)Round(p.Y * 20000), (int)Round(p.Z * 20000), panel,
                (int)Round(v.Uv.X * 1000), (int)Round(v.Uv.Y * 1000));
            if (sewn.TryGetValue(key, out int index)) return index;
            sewn[key] = index = _v.Count;
            _v.Add(v);
            return index;
        }

        static Vertex Unwrap(Vertex v) => v.Uv.X < 0 ? v with { Uv = v.Uv + new Vector2(LegWrap, 0) } : v;

        Vertex Shape(Vertex v, int panel)
        {
            Vector3 p = v.At;
            int side = p.X > 0 ? 0 : 1;
            var leg = _r.Legs[side];
            Vector3 foot = _r.Bind[leg.End].Origin, knee = _r.Bind[leg.Lower].Origin, hip = _r.Bind[leg.Upper].Origin;
            float y = p.Y;
            Vector3 centre = y <= _knee ? foot.Lerp(knee, Mathf.Clamp((y - ankle) / Max(.01f, _knee - ankle), 0, 1))
                : knee.Lerp(hip, Mathf.Clamp((y - _knee) / Max(.01f, _crotch - _knee), 0, 1));
            var outwards = new Vector3(p.X - centre.X, 0, p.Z - centre.Z).Normalized();
            float angle = Atan2(outwards.Z, side == 0 ? outwards.X : -outwards.X);
            float fromHem = y - hem, fromKnee = y - _knee;
            float ease = 0;
            if (y <= welt + .004f)
            {
                // Only the raised lip moves. Keep the footprint and the
                // original sole height, including the filled-in wedge.
                ease = .0035f * Mathf.SmoothStep(floor, floor + .004f, y) * Mathf.SmoothStep(welt + .004f, welt, y);
            }
            else if (!longSkirt && !stockings && fromHem >= 0)
            {
                float outside = Mathf.SmoothStep(.008f, .05f, Abs(p.X));
                float taper = Mathf.SmoothStep(_knee + .16f, hem + .08f, y);
                float edge = Mathf.SmoothStep(0, .004f, fromHem) * Mathf.SmoothStep(turn + .004f, turn, fromHem);
                // Small diagonal stacks break over the shoe. At the knee, tension
                // from the front flattens the cloth and pushes it into the hollow
                // round the back. The two legs compress at slightly different heights.
                float bend = .016f * outwards.X + .008f * Sin(2 * angle + seed % 5);
                float tuck = Sin((fromHem - turn + bend) * 94) * Mathf.SmoothStep(turn + .107f, turn + .02f, fromHem);
                float press = Mathf.SmoothStep(.13f, .026f, Abs(fromKnee));
                float crease = Cos((fromKnee + bend) * 83 + 2.2f * fromKnee * outwards.Z) * press;
                float raised = (work ? .008f : narrow ? .003f : .006f) * (.5f + .5f * crease) * press;
                float ridge = .003f * Mathf.SmoothStep(.38f, .035f, Abs(angle)) * taper;
                float fold = raised * (1 - .68f * outwards.Z) + .005f * tuck + .004f * edge + ridge;
                ease = outside * Mathf.SmoothStep(0, .006f, fromHem) * Max(0, width * taper + fold);
            }
            v.At = p + outwards * ease;
            v.Part = Part.Cloth;
            v.Dye = panel != 2 ? 0 : cut == 'k' ? 2 : cut == 'd' ? 1 : 0;
            v.Weave = panel == 0 ? Weave.Rubber : panel == 1 ? Weave.Leather : denim ? Weave.Denim : Weave.Twill;
            v.Tint = panel == 0 ? sole : panel == 1 ? upper : cloth;
            v.Uv = panel < 2 ? new(p.Z - foot.Z, y + (p.X - foot.X) * .3f) : new(angle * (LegWrap / Tau), y);
            if (panel == 2 && !stockings && !longSkirt)
            {
                float seam = Mathf.SmoothStep(.25f, .03f, Abs(angle));
                float heel = Mathf.SmoothStep(turn + .004f, turn, fromHem);
                float fold = Mathf.SmoothStep(.1f, .016f, Abs(fromKnee)) * Max(0, -outwards.Z);
                v.Tint = v.Tint.Darkened(seam * .11f + heel * .07f + fold * .09f);
            }
            if (panel == 1)
            {
                // A darker rand wrapping over the toe and a lighter seam above
                // the sole. Do not change the footprint or ankle weighting.
                float toe = Mathf.SmoothStep(.085f, .158f, p.Z - foot.Z);
                v.Tint = v.Tint.Darkened(.21f * toe + .18f * Mathf.SmoothStep(welt + .018f, welt, y));
                if (trainer && y <= welt + .004f) v.Tint = upper.Lerp(sole, .32f);
            }
            if (panel == 2 && worn)
            {
                float fade = Mathf.SmoothStep(.12f, 0, Abs(fromKnee)) * Max(0, outwards.Z);
                float dust = Mathf.SmoothStep(.082f, .01f, fromHem);
                v.Tint = v.Tint.Lerp(new Color("b8b5aa"), fade * .22f).Lerp(new Color("a28970"), dust * .17f);
            }
            return v;
        }
    }
}
