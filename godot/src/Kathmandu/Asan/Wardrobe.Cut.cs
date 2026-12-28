using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Shirts, jerseys and jackets: the body's own triangles, smoothed, let out and cut to a hem, a neckline and sleeves.</summary>
internal sealed partial class Wardrobe
{
    // One corner of the cloth, and how far it lies inside the hem, the neckline and the ends of the sleeves, in metres.
    private readonly record struct Corner(Vertex V, float Hem, float Neck, float Sleeve)
    {
        internal float this[int edge] => edge switch { 0 => Hem, 1 => Neck, _ => Sleeve };
        internal bool Cut => Min(Hem, Min(Neck, Sleeve)) < 1e-5f;
    }

    /// <summary>A garment over the trunk and arms, down to <paramref name="low"/> and out to a point on the arm (1 the elbow, 2 the
    /// wrist), or below 0 without sleeves, its armholes cut so many metres in from the shoulders. The neckline is a ring at
    /// <paramref name="high"/>, open in front by <paramref name="vee"/> metres more if asked. A monk's shawl is worn
    /// <paramref name="aslant"/>: over the left shoulder and under the right arm, in folds along its edge. A
    /// <paramref name="wrap"/> goes round both, drawn up to the left one, and its folds fan out from there.</summary>
    internal void Cover(float low, float high, float sleeve, float ease, int smooth = 3, bool under = false, float vee = 0, float slope = .42f, bool aslant = false, bool wrap = false, float opening = 0, bool finish = true)
    {
        // The neckline is a ring round the neck, lying on both shoulders.
        var neck = _r.Bind[_r.Neck].Origin;
        var ring = neck + new Vector3(0, .035f, .02f);
        float wide = .088f + neck.Y - high, tip = high - vee;
        // How far from the shawl's edge a point lies, on the side of the left shoulder. It comes down across the chest and the back,
        // and runs level under the arm, below where a sleeve gathers when the arm hangs down.
        var free = _r.Bind[_r.Arms[1].Upper].Origin;
        float level = free.Y - .115f;
        Vector2 neckline = new(-.055f, neck.Y + .03f), rim = ((_r.Woman ? new Vector2(-.122f, level) : new(free.X - .03f, free.Y - .2f)) - neckline).Normalized();
        float Aslant(Vector3 p) => Max(rim.Cross(new Vector2(p.X, p.Y) - neckline), level - p.Y);
        // How far a fold stands out there, and which way and how steeply it rises.
        var gather = _r.Bind[_r.Arms[0].Upper].Origin + new Vector3(-.03f, .03f, 0);
        (float Out, Vector3 Rise) Fold(Vector3 p)
        {
            if (aslant)
            {
                float d = rim.Cross(new Vector2(p.X, p.Y) - neckline), under = level - p.Y;
                // The shawl compresses into narrow pleats at the supporting shoulder
                // and fans into wider folds across the ribcage.
                float extent = Max(d, under);
                float wave = extent * 46 + .66f * Sin(13 * p.X + 2 * p.Z);
                float roll = .006f * Sin(wave) + .0025f * Sin(wave * 2 + .4f);
                var rise = (d > under ? new Vector3(-rim.Y, rim.X, 0) : Vector3.Down)
                    * (.276f * Cos(wave) + .23f * Cos(wave * 2 + .4f));
                return (.004f + roll, rise);
            }
            if (!wrap) return (0, Vector3.Zero);
            Vector2 off = new(p.X - gather.X, p.Y - gather.Y);
            float far = off.Length(), full = .0065f * Mathf.SmoothStep(.05f, .16f, far), turn = Atan2(off.Y, off.X) * 13 + 5 * p.Z;
            return (full * Sin(turn), full * 13 * Cos(turn) / Max(far, .05f) / Max(far, .05f) * new Vector3(-off.Y, off.X, 0));
        }
        // The two fronts of an unfastened coat. Continue the opening into a wider lapel,
        // keeping the back, side seam and sleeve in one piece.
        float Front(Vector3 p, int side)
        {
            float across = opening + .026f * Mathf.SmoothStep(high - .24f, high, p.Y)
                + .012f * Mathf.SmoothStep(low + .14f, low, p.Y);
            return side * p.X - across;
        }
        // Metres inside the garment's hem, neckline and sleeves.
        Vector3 Inside(Vector3 p, int i)
        {
            float collar = ((p - ring) / new Vector3(1.1f, .85f, 1)).Length() - wide;
            if (vee > 0 && p.Z > neck.Z) collar = Min(collar, (Abs(p.X) - (p.Y - tip) * slope) * .9f);
            if (aslant) collar = Min(collar, Aslant(p));
            float hem = wrap ? low + .22f * Mathf.Clamp(p.X + .1f, 0, .3f) : low;
            return new(p.Y - hem, collar, sleeve < 0 ? Armhole(p, i, -sleeve) : ((aslant && p.X < 0 ? .4f : wrap ? sleeve - 2.2f * p.Z : sleeve) - Reach(p, i)) * .27f);
        }
        var inside = new float[_head];
        var near = new bool[_head];
        for (int i = 0; i < _head; i++)
        {
            var p = _v[i].At;
            if (i >= _body && !Chest(i)) { inside[i] = -1; continue; }
            var edges = Inside(p, i);
            float d = inside[i] = Min(edges.X, Min(edges.Y, edges.Z));
            if (opening > 0 && p.Z > neck.Z + .012f) inside[i] = Min(d, Front(p, p.X < 0 ? -1 : 1));
            // Somewhat over the edge: smoothing draws the outermost points in, and the cut comes after it.
            near[i] = Min(edges.X + .07f, Min(edges.Y, edges.Z + .02f)) > -.035f;
            // What shows of the modelled jacket at the collar and the wrists goes with the cloth.
            if (under && _v[i].Part == Part.Body && (_along[i] > 1.7f ? sleeve > 2 && !_hands[i] : _along[i] < .7f && d <= .04f && p.Y > high - .16f))
                _v[i] = _v[i] with { Part = Part.Dyed, Dye = _dye, Tint = _tint with { A = 1 }, Weave = _weave };
        }
        // Weld seams so the shell stays shut where the texture is cut.
        var weld = new Dictionary<(int, int, int), int>();
        var name = new int[_head];
        var points = new List<Vector3>();
        for (int i = 0; i < _head; i++)
        {
            var p = _v[i].At;
            var key = ((int)Round(p.X * 2000), (int)Round(p.Y * 2000), (int)Round(p.Z * 2000));
            if (!weld.TryGetValue(key, out int id)) { weld[key] = id = points.Count; points.Add(p); }
            name[i] = id;
        }
        List<int> faces = [], from = [];
        for (int t = 0; t < _skin.Length; t += 3)
        {
            int a = _skin[t], b = _skin[t + 1], c = _skin[t + 2];
            if (a == b || !near[a] && !near[b] && !near[c]) continue;
            faces.AddRange([a, b, c]);
            from.Add(t);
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
        var cuts = new List<(int Face, int Arm, Corner[] Piece)>();
        var worn = new Dictionary<int, Vector3>();
        List<Corner> piece = [], left = [];
        for (int f = 0; f < faces.Count; f += 3)
        {
            int one = 0, other = 0;
            for (int k = 0; k < 3; k++) if (_along[faces[f + k]] >= 0) { if (_v[faces[f + k]].At.X > 0) one++; else other++; }
            int arm = sleeve < 0 ? -1 : one > 1 ? 0 : other > 1 ? 1 : -1;
            float girth = arm < 0 ? Trunks : Sleeves, least = 9, most = -9;
            piece.Clear();
            for (int k = 0; k < 3; k++)
            {
                int i = faces[f + k], id = name[i];
                var way = normal[id].Normalized();
                if (_r.Id == "f017" && points[id].Z > .03f && _along[i] < 0)
                {
                    // Pressed belt edges can have opposing normals. Let the
                    // outer knit take its normal from the smoothed profile.
                    var p = points[id];
                    float blend = Mathf.SmoothStep(.125f, .085f, Abs(p.X))
                        * Mathf.SmoothStep(.165f, .11f, Abs(p.Y - _waist))
                        * Mathf.SmoothStep(.03f, .075f, p.Z);
                    way = way.Lerp(new Vector3(5.3f * p.X, 0, 1).Normalized(), blend).Normalized();
                }
                // Never inside the body it was cut from, nor what is worn beneath it.
                float sunk = Max(0, (points[id] - shape[id]).Dot(way)), lift = ease + sunk;
                if (_over.TryGetValue(i, out var beneath)) lift = Max(lift, (beneath - shape[id]).Dot(way) + .004f);
                var at = shape[id] + way * lift;
                var (up, rise) = Fold(at);
                // Leave enough thickness at the bottom of a fold to clear the underlayer.
                at += way * Max(up, -.003f);
                way = (way - rise.Slide(way)).Normalized();
                var v = Dress(_v[i] with { At = at, Normal = way, Uv = Laid(at, arm), Blink = 0 }, Part.Cloth);
                (least, most) = (Min(least, v.Uv.X), Max(most, v.Uv.X));
                var edges = Inside(v.At, i);
                piece.Add(new(v, edges.X, edges.Y, edges.Z));
                if (Min(edges.X, Min(edges.Y, edges.Z)) > 0 && (opening <= 0 || at.Z < neck.Z + .012f || Front(at, at.X < 0 ? -1 : 1) >= 0)) worn[i] = v.At;
            }
            if (most - least > girth / 2)
                for (int k = 0; k < 3; k++) if (piece[k].V.Uv.X < 0) piece[k] = piece[k] with { V = piece[k].V with { Uv = piece[k].V.Uv + new Vector2(girth, 0) } };
            for (int edge = 0; edge < 3 && piece.Count > 2; edge++)
            {
                left.Clear();
                for (int k = 0; k < piece.Count; k++)
                {
                    Corner a = piece[k], b = piece[(k + 1) % piece.Count];
                    if (a[edge] >= 0) left.Add(a);
                    if (a[edge] >= 0 != b[edge] >= 0) left.Add(Between(a, b, a[edge] / (a[edge] - b[edge]), edge));
                }
                (piece, left) = (left, piece);
            }
            if (piece.Count < 3) continue;
            if (opening <= 0 || piece.TrueForAll(c => c.V.At.Z < neck.Z + .012f)
                || piece.TrueForAll(c => c.V.At.X < -opening - .04f) || piece.TrueForAll(c => c.V.At.X > opening + .04f))
            {
                cuts.Add((f, arm, [.. piece]));
                continue;
            }
            // Clip each half independently. A coarse triangle can cross both plackets.
            for (int sign = -1; sign <= 1; sign += 2)
            {
                left.Clear();
                for (int k = 0; k < piece.Count; k++)
                {
                    var a = piece[k];
                    var b = piece[(k + 1) % piece.Count];
                    float da = Front(a.V.At, sign), db = Front(b.V.At, sign);
                    if (da >= 0) left.Add(a);
                    if (da >= 0 != db >= 0) left.Add(Between(a, b, da / (da - db), 1));
                }
                if (left.Count > 2) cuts.Add((f, arm, [.. left]));
            }
        }
        foreach (var (i, at) in worn) _over[i] = at;
        Scrap(cuts);
        // Faces spanning the open front must not delete the shirt behind the gap.
        bool Closed(int f)
        {
            if (opening <= 0) return true;
            var a = _v[faces[f]].At; var b = _v[faces[f + 1]].At; var c = _v[faces[f + 2]].At;
            return Max(a.Z, Max(b.Z, c.Z)) <= neck.Z + .012f || (a.X > 0) == (b.X > 0) && (a.X > 0) == (c.X > 0);
        }
        // What lies well under it need not be drawn, neither the body nor what was put on before.
        var hidden = new HashSet<int>();
        foreach (var (f, _, _) in cuts) if (Closed(f) && Min(inside[faces[f]], Min(inside[faces[f + 1]], inside[faces[f + 2]])) > .012f) hidden.Add(from[f / 3]);
        foreach (int t in hidden) (_i[t], _i[t + 1], _i[t + 2]) = (0, 0, 0);
        foreach (var (at, source) in _shells) if (hidden.Contains(source)) (_i[at], _i[at + 1], _i[at + 2]) = (0, 0, 0);

        // A point of the body lies in the cloth of a sleeve or of the trunk, and on either side of the seam: one of the cloth for each.
        var made = new Dictionary<(int, int, int, int, int), int>();
        var rims = new HashSet<int>();
        int Sewn(in Corner c, int arm)
        {
            var (x, y, z) = Place(c);
            var key = (x, y, z, (int)Round(c.V.Uv.X * 100), arm);
            if (made.TryGetValue(key, out int at)) return at;
            made[key] = at = _v.Count;
            _v.Add(Gather(c, ease, sleeve, low, aslant || wrap));
            if (c.Cut) rims.Add(at);
            return at;
        }
        int first = _i.Count;
        foreach (var (f, arm, cut) in cuts)
            for (int k = 2; k < cut.Length; k++)
            {
                _shells.Add((_i.Count, from[f / 3]));
                _i.AddRange([Sewn(cut[0], arm), Sewn(cut[k - 1], arm), Sewn(cut[k], arm)]);
            }
        if (finish)
        {
            Turn(first, rims, Max(.003f, ease * .72f));
            if (sleeve >= .55f && !aslant && !wrap) Cuffs(cuts, sleeve);
        }
    }

    // How far a point lies from the hole for an arm: nearly straight down from the shoulder, and in a round under the arm. Seen
    // from the front, as the figures are modelled with their arms half raised.
    private float Armhole(Vector3 p, int i, float deep)
    {
        const float low = .085f;
        int side = p.X > 0 ? 0 : 1;
        var joint = _r.Bind[_r.Arms[side].Upper].Origin;
        float x = Abs(p.X) - Abs(joint.X), y = p.Y - joint.Y + .02f;
        if (y > 0) return .2f * y - deep - x;
        float far = Sqrt(x * x + y * y), under = x > 0 ? -y - low : far - far / Sqrt(x * x / deep / deep + y * y / low / low);
        return y > -.06f ? under : Min(under, (.35f - Down(p, i, side).Held) * .1f);
    }

    private static (int, int, int) Place(in Corner c) => ((int)Round(c.V.At.X * 5000), (int)Round(c.V.At.Y * 5000), (int)Round(c.V.At.Z * 5000));

    // Where the edge runs across the tip of a collar or a strap on the shoulder, a bit of it is left beyond that hangs on nothing.
    private static void Scrap(List<(int Face, int Arm, Corner[] Piece)> cuts)
    {
        const float Least = .015f;
        var one = new Union<(int, int, int)>();
        foreach (var (_, _, piece) in cuts)
            for (int k = 1; k < piece.Length; k++) one.Join(Place(piece[0]), Place(piece[k]));
        var size = new Dictionary<(int, int, int), float>();
        foreach (var (_, _, piece) in cuts)
        {
            var whole = one.Of(Place(piece[0]));
            for (int k = 2; k < piece.Length; k++)
                size[whole] = size.GetValueOrDefault(whole) + (piece[k].V.At - piece[0].V.At).Cross(piece[k - 1].V.At - piece[0].V.At).Length() / 2;
        }
        cuts.RemoveAll(c => size[one.Of(Place(c.Piece[0]))] < Least);
    }

    // Thick cloth is turned in at its edges: a strip from the rim back towards what is worn beneath.
    private void Turn(int first, HashSet<int> rims, float deep)
    {
        var open = new Dictionary<(int, int), (int A, int B)>();
        for (int t = first; t < _i.Count; t += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = _i[t + k], b = _i[t + (k + 1) % 3];
                if (!rims.Contains(a) || !rims.Contains(b)) continue;
                var key = (Math.Min(a, b), Math.Max(a, b));
                if (!open.Remove(key)) open[key] = (a, b);
            }
        var within = new Dictionary<int, int>();
        int In(int i)
        {
            if (within.TryGetValue(i, out int at)) return at;
            within[i] = at = _v.Count;
            _v.Add(_v[i] with { At = _v[i].At - _v[i].Normal * deep, Uv = _v[i].Uv + new Vector2(0, deep) });
            return at;
        }
        // Both the rim and its return used to sit on the same ray, so the
        // return folded back through the outer strip. Roll away from the
        // opening's supporting triangle, in the tangent plane at each end.
        var across = new Dictionary<int, Vector3>();
        for (int t = first; t < _i.Count; t += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = _i[t + k], b = _i[t + (k + 1) % 3], c = _i[t + (k + 2) % 3];
                if (!open.ContainsKey((Math.Min(a, b), Math.Max(a, b)))) continue;
                var direction = _v[a].At.DirectionTo(_v[b].At);
                var outwards = (_v[a].At - _v[c].At).Slide(direction).Normalized();
                across[a] = across.GetValueOrDefault(a) + outwards;
                across[b] = across.GetValueOrDefault(b) + outwards;
            }
        var lip = new Dictionary<int, int>();
        int Rolled(int i)
        {
            if (lip.TryGetValue(i, out int index)) return index;
            lip[i] = index = _v.Count;
            var v = _v[i];
            var edge = across.GetValueOrDefault(i).Slide(v.Normal).Normalized();
            _v.Add(v with { At = v.At + edge * Min(deep * .58f, .003f) - v.Normal * (deep * .22f),
                Normal = (edge + v.Normal * .44f).Normalized(), Tint = v.Tint.Darkened(.105f),
                Uv = v.Uv + new Vector2(0, .002f), Weave = Weave.Binding });
            return index;
        }
        foreach (var (a, b) in open.Values)
        {
            int c = Rolled(a), d = Rolled(b);
            _i.AddRange([b, a, c, b, c, d, d, c, In(a), d, In(a), In(b)]);
        }
    }

    // Where an edge of the garment crosses from one corner to the next. It is the same from either side: neighbours meet there.
    private static Corner Between(in Corner a, in Corner b, float t, int edge)
    {
        var (p, q) = (a.V.At, b.V.At);
        if (p.X > q.X || p.X == q.X && (p.Y > q.Y || p.Y == q.Y && p.Z > q.Z)) return Between(b, a, 1 - t, edge);
        var v = Blend(a.V, b.V, t) with { At = p.Lerp(q, t), Normal = a.V.Normal.Lerp(b.V.Normal, t).Normalized(), Uv = a.V.Uv.Lerp(b.V.Uv, t) };
        return new(v, edge == 0 ? 0 : Mathf.Lerp(a.Hem, b.Hem, t), edge == 1 ? 0 : Mathf.Lerp(a.Neck, b.Neck, t), edge == 2 ? 0 : Mathf.Lerp(a.Sleeve, b.Sleeve, t));
    }

    // A vertex that moves partly as one does and partly as another, with the four bones that matter most.
    private static Vertex Blend(in Vertex a, in Vertex b, float t)
    {
        Span<(int Bone, float Weight)> all =
        [
            (a.B0, a.W0 * (1 - t)), (a.B1, a.W1 * (1 - t)), (a.B2, a.W2 * (1 - t)), (a.B3, a.W3 * (1 - t)),
            (b.B0, b.W0 * t), (b.B1, b.W1 * t), (b.B2, b.W2 * t), (b.B3, b.W3 * t)
        ];
        for (int i = 1; i < 8; i++)
            for (int k = 0; k < i; k++)
                if (all[k].Bone == all[i].Bone && all[k].Weight > 0) { all[k].Weight += all[i].Weight; all[i].Weight = 0; }
        all.Sort((x, y) => y.Weight.CompareTo(x.Weight));
        float sum = all[0].Weight + all[1].Weight + all[2].Weight + all[3].Weight;
        return (t < .5f ? a : b) with
        {
            B0 = all[0].Bone, B1 = all[1].Bone, B2 = all[2].Bone, B3 = all[3].Bone,
            W0 = all[0].Weight / sum, W1 = all[1].Weight / sum, W2 = all[2].Weight / sum, W3 = all[3].Weight / sum
        };
    }

    // Once round the trunk and once round a sleeve, in the metres of the weave.
    private const float Trunks = 1.024f, Sleeves = .32f;

    // Where a point lies in the cloth: round the trunk and up it, sewn up behind, or round a sleeve and down it, sewn on the side
    // that faces the ribs.
    private Vector2 Laid(Vector3 p, int sleeve)
    {
        if (sleeve < 0) return new(Atan2(p.X, p.Z + .02f) * (Trunks / Tau), p.Y);
        var (upper, lower, end) = _r.Arms[sleeve];
        Vector3 shoulder = _r.Bind[upper].Origin, elbow = _r.Bind[lower].Origin, wrist = _r.Bind[end].Origin;
        float arm = shoulder.DistanceTo(elbow), along = (p - shoulder).Dot(shoulder.DirectionTo(elbow));
        Vector3 way = shoulder.DirectionTo(elbow), axis = shoulder;
        var fore = elbow.DirectionTo(wrist);
        // Rotate the cylindrical UV frame gradually around the bend, with a continuous
        // centre line on both sides of the elbow.
        float turn = Mathf.SmoothStep(arm - .075f, arm + .075f, along);
        along = Mathf.Lerp(along, arm + (p - elbow).Dot(fore), turn);
        axis = along < arm ? shoulder + way * along : elbow + fore * (along - arm);
        way = way.Lerp(fore, turn).Normalized();
        var outer = new Vector3(sleeve == 0 ? 1 : -1, 1, 0).Slide(way).Normalized();
        var off = (p - axis).Slide(way);
        return new(Atan2(off.Dot(way.Cross(outer)), off.Dot(outer)) * (Sleeves / Tau), shoulder.Y - along);
    }
}
