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
    /// wrist). The neckline is a ring at <paramref name="high"/>, open in front by <paramref name="vee"/> metres more if asked. A
    /// shawl is worn <paramref name="aslant"/>: over the left shoulder and under the right arm, in folds along its edge.</summary>
    internal void Cover(float low, float high, float sleeve, float ease, int smooth = 3, bool under = false, float vee = 0, float slope = .42f, bool aslant = false)
    {
        // The neckline is a ring round the neck, lying on both shoulders.
        var neck = _r.Bind[_r.Neck].Origin;
        var ring = neck + new Vector3(0, .035f, .02f);
        float wide = .088f + neck.Y - high, tip = high - vee;
        // How far from the shawl's edge a point lies, on the side of the left shoulder.
        var free = _r.Bind[_r.Arms[1].Upper].Origin;
        Vector2 neckline = new(-.055f, neck.Y + .03f), rim = (new Vector2(free.X - .03f, free.Y - .2f) - neckline).Normalized();
        float Aslant(Vector3 p) => rim.Cross(new Vector2(p.X, p.Y) - neckline);
        // Metres inside the garment's hem, neckline and sleeves.
        Vector3 Inside(Vector3 p, int i)
        {
            float collar = ((p - ring) / new Vector3(1.1f, .85f, 1)).Length() - wide;
            if (vee > 0 && p.Z > neck.Z) collar = Min(collar, (Abs(p.X) - (p.Y - tip) * slope) * .9f);
            if (aslant) collar = Min(collar, Aslant(p));
            return new(p.Y - low, collar, (sleeve - Reach(p, i)) * .27f);
        }
        var inside = new float[_head];
        var near = new bool[_head];
        for (int i = 0; i < _head; i++)
        {
            var p = _v[i].At;
            if (i >= _body && !Chest(i)) { inside[i] = -1; continue; }
            var edges = Inside(p, i);
            float d = inside[i] = Min(edges.X, Min(edges.Y, edges.Z));
            // Somewhat over the edge: smoothing draws the outermost points in, and the cut comes after it.
            near[i] = Min(edges.X + .07f, Min(edges.Y, edges.Z + .02f)) > -.035f;
            // What shows of the modelled jacket at the collar goes with the cloth.
            if (!under || d > .04f || p.Y < high - .16f || _along[i] > .7f || _v[i].Part != Part.Body) continue;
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
        var hidden = new HashSet<int>();
        for (int t = 0; t < _skin.Length; t += 3)
        {
            int a = _skin[t], b = _skin[t + 1], c = _skin[t + 2];
            if (a == b || !near[a] && !near[b] && !near[c]) continue;
            faces.AddRange([a, b, c]);
            from.Add(t);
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
        foreach (int t in hidden) (_i[t], _i[t + 1], _i[t + 2]) = (0, 0, 0);
        foreach (var (at, source) in _shells) if (hidden.Contains(source)) (_i[at], _i[at + 1], _i[at + 2]) = (0, 0, 0);

        // A point of the body lies in the cloth of a sleeve or of the trunk, and on either side of the seam: one of the cloth for each.
        var made = new Dictionary<(int, int, int, int, int), int>();
        var rims = new HashSet<int>();
        int Sewn(in Corner c, int arm)
        {
            var key = ((int)Round(c.V.At.X * 5000), (int)Round(c.V.At.Y * 5000), (int)Round(c.V.At.Z * 5000), (int)Round(c.V.Uv.X * 100), arm);
            if (made.TryGetValue(key, out int at)) return at;
            made[key] = at = _v.Count;
            _v.Add(c.V);
            if (c.Cut) rims.Add(at);
            return at;
        }
        int first = _i.Count;
        List<Corner> piece = [], left = [];
        for (int f = 0; f < faces.Count; f += 3)
        {
            int one = 0, other = 0;
            for (int k = 0; k < 3; k++) if (_along[faces[f + k]] >= 0) { if (_v[faces[f + k]].At.X > 0) one++; else other++; }
            int arm = one > 1 ? 0 : other > 1 ? 1 : -1;
            float girth = arm < 0 ? Trunks : Sleeves, least = 9, most = -9;
            piece.Clear();
            for (int k = 0; k < 3; k++)
            {
                int i = faces[f + k], id = name[i];
                var way = normal[id].Normalized();
                // Never inside the body it was cut from.
                float sunk = Max(0, (points[id] - shape[id]).Dot(way));
                var at = shape[id] + way * (ease + sunk);
                if (aslant) at += way * (.005f * Sin(Aslant(at) * 62));
                var v = Dress(_v[i] with { At = at, Normal = way, Uv = Laid(at, arm), Blink = 0 }, Part.Cloth);
                (least, most) = (Min(least, v.Uv.X), Max(most, v.Uv.X));
                var edges = Inside(v.At, i);
                piece.Add(new(v, edges.X, edges.Y, edges.Z));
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
            for (int k = 2; k < piece.Count; k++)
            {
                _shells.Add((_i.Count, from[f / 3]));
                _i.AddRange([Sewn(piece[0], arm), Sewn(piece[k - 1], arm), Sewn(piece[k], arm)]);
            }
        }
        if (ease > .015f) Turn(first, rims, ease * .75f);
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
            _v.Add(_v[i] with { At = _v[i].At - _v[i].Normal * deep });
            return at;
        }
        foreach (var (a, b) in open.Values) _i.AddRange([b, a, In(a), b, In(a), In(b)]);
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
    private const float Trunks = .16f * Tau, Sleeves = .052f * Tau;

    // Where a point lies in the cloth: round the trunk and up it, sewn up behind, or round a sleeve and down it, sewn on the side
    // that faces the ribs.
    private Vector2 Laid(Vector3 p, int sleeve)
    {
        if (sleeve < 0) return new(Atan2(p.X, p.Z + .02f) * .16f, p.Y);
        var (upper, lower, end) = _r.Arms[sleeve];
        Vector3 shoulder = _r.Bind[upper].Origin, elbow = _r.Bind[lower].Origin, wrist = _r.Bind[end].Origin;
        float arm = shoulder.DistanceTo(elbow), along = (p - shoulder).Dot(shoulder.DirectionTo(elbow));
        Vector3 way = shoulder.DirectionTo(elbow), axis = shoulder;
        if (along > arm)
        {
            (way, axis) = (elbow.DirectionTo(wrist), elbow);
            along = arm + (p - elbow).Dot(way);
        }
        var outer = new Vector3(sleeve == 0 ? 1 : -1, 1, 0).Slide(way).Normalized();
        var off = (p - axis).Slide(way);
        return new(Atan2(off.Dot(way.Cross(outer)), off.Dot(outer)) * .052f, shoulder.Y - along);
    }
}
