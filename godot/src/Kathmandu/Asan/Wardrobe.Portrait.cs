using Godot;
using System.Collections.Generic;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    // Refine after tailoring, when the hat, child scale and every hidden triangle
    // are known. Keep the coarse edges as the second level. Both meshes carry the
    // same original UV islands, expression channels and bones.
    private List<int> Portrait()
    {
        MatchNeck();
        var baseFace = new List<int>(_r.Head.Index.Length);
        var cards = new List<int>(_r.Hair.Index.Length);
        var smooth = new Dictionary<Vector3, Vector3>();
        for (int i = _body; i < _head; i++)
        {
            var v = _v[i];
            smooth[v.At] = smooth.GetValueOrDefault(v.At) + v.Normal;
        }
        for (int i = 0; i < _i.Count; i += 3)
        {
            int a = _i[i], b = _i[i + 1], c = _i[i + 2];
            if (a == b || b == c || a == c || _v[a].Part is not (Part.Head or Part.Hair)) continue;
            if (_hide[a] && _hide[b] && _hide[c]) continue;
            var into = _v[a].Part == Part.Head ? baseFace : cards;
            into.Add(a);
            into.Add(b);
            into.Add(c);
        }
        int first = _v.Count;
        var fine = Refine(baseFace, smooth, false);
        for (int i = first; i < _v.Count; i++)
        {
            var v = _v[i];
            smooth[v.At] = smooth.GetValueOrDefault(v.At) + v.Normal;
        }
        fine = Refine(fine, smooth, true);
        for (int i = _body; i < _head; i++) Carve(i);
        for (int i = first; i < _v.Count; i++) Carve(i);
        // Recompute a smooth normal over the displaced surface, retaining
        // split normals at the lips and the separation of lids from the globe.
        var sum = new Vector3[_v.Count];
        for (int i = 0; i < fine.Count; i += 3)
        {
            int a = fine[i], b = fine[i + 1], c = fine[i + 2];
            var p = _v[a].At;
            var n = (_v[c].At - p).Cross(_v[b].At - p);
            if (n.Dot(_v[a].Normal) < 0) n = -n;
            sum[a] += n;
            sum[b] += n;
            sum[c] += n;
        }
        for (int i = _body; i < sum.Length; i++)
        {
            if (i >= _head && i < first || sum[i].LengthSquared() < 1e-17f) continue;
            var v = _v[i];
            var normal = sum[i].Normalized();
            if (v.NeckSeam || normal.Dot(v.Normal) < .35f) continue;
            float weight = Mathf.SmoothStep(-114, -93, Offset(v.At).Y) * (v.Weave == Globe ? .34f : .55f);
            _v[i] = v with { Normal = v.Normal.Lerp(normal, weight).Normalized() };
        }
        // Both sides of a scalp card carry the light of the same lock. Blend
        // the roots into the skull normal, leaving the free lengths alone.
        for (int i = _head; i < _hide.Length; i++)
        {
            var v = _v[i];
            var p = Offset(v.At);
            var radial = new Vector3(v.At.X * 1100 / _headScale, p.Y - 13, (p.Z + 91) * .88f).Normalized();
            float root = Mathf.SmoothStep(-35, 27, p.Y);
            var normal = v.Normal;
            if (normal.Dot(radial) < 0 && root > .2f) normal = -normal;
            _v[i] = v with { Normal = normal.Lerp(radial, root * .84f).Normalized() };
        }
        SeatLinings(baseFace, fine);
        Groom(fine, first);
        fine.AddRange(cards);
        return fine;
    }

    // A split is a property of an edge. Neighbouring triangles must make the
    // same choice even across a split UV. Bound the tangent-plane correction
    // to keep the two wet lip edges and upper/lower eyelids independent.
    private List<int> Refine(List<int> source, Dictionary<Vector3, Vector3> smooth, bool second)
    {
        var edges = new Dictionary<(int, int), int>();
        var result = new List<int>(source.Count * (second ? 2 : 4));
        int Split(int i, int j)
        {
            if (j < i) (i, j) = (j, i);
            if (edges.TryGetValue((i, j), out int point)) return point;
            var a = _v[i];
            var b = _v[j];
            if (a.NeckSeam || b.NeckSeam) return edges[(i, j)] = -1;
            var p = (a.At + b.At) * .5f;
            var d = Offset(p);
            float x = Abs(p.X) * 1000 / _headScale;
            float mouth = d.Y + _mouthHeight * 1000;
            bool front = d.Z > -28 && x < 61 && d.Y is > -113 and < 39;
            bool ear = x > 58 && d.Z is > -140 and < -59 && d.Y is > -58 and < 27;
            bool feature = front && (Abs(d.X) < 23 && Abs(d.Y) < 14 ||
                x < 26 && d.Y is < -10 and > -50 || x < 38 && Abs(mouth) < 16);
            var chord = b.At - a.At;
            float limit = second ? feature ? .0048f : ear ? .007f : 1f : front || ear ? .0024f : .009f;
            if (d.Y < -125 || chord.LengthSquared() < limit * limit)
                return edges[(i, j)] = -1;
            Vector3 na = smooth.GetValueOrDefault(a.At, a.Normal).Normalized();
            Vector3 nb = smooth.GetValueOrDefault(b.At, b.Normal).Normalized();
            if (na.Dot(nb) > .25f && d.Y < 38 && d.Y > -115)
            {
                var curve = (nb * nb.Dot(chord) - na * na.Dot(chord)) * .125f;
                p += curve.LimitLength(feature ? .00032f : .00087f);
            }
            var v = Between(a, b, .5f);
            point = _v.Count;
            _v.Add(v with { At = p });
            return edges[(i, j)] = point;
        }

        void Tri(int a, int b, int c)
        {
            result.Add(a);
            result.Add(b);
            result.Add(c);
        }
        void Pair(int a, int b, int c, int ab, int bc)
        {
            Tri(ab, b, bc);
            Tri(a, ab, bc);
            Tri(a, bc, c);
        }
        for (int t = 0; t < source.Count; t += 3)
        {
            int a = source[t], b = source[t + 1], c = source[t + 2];
            int ab = Split(a, b), bc = Split(b, c), ca = Split(c, a);
            if (ab >= 0 && bc >= 0 && ca >= 0)
            {
                Tri(a, ab, ca);
                Tri(ab, b, bc);
                Tri(ca, bc, c);
                Tri(ab, bc, ca);
            }
            else if (ab >= 0 && bc >= 0) Pair(a, b, c, ab, bc);
            else if (bc >= 0 && ca >= 0) Pair(b, c, a, bc, ca);
            else if (ca >= 0 && ab >= 0) Pair(c, a, b, ca, ab);
            else if (ab >= 0) { Tri(a, ab, c); Tri(ab, b, c); }
            else if (bc >= 0) { Tri(b, bc, a); Tri(bc, c, a); }
            else if (ca >= 0) { Tri(c, ca, b); Tri(ca, a, b); }
            else Tri(a, b, c);
        }
        return result;
    }

    private static Vertex Between(in Vertex a, in Vertex b, float t)
    {
        uint w = 0;
        // Interpolate each four-bit mask separately. Averaging packed bytes
        // would transfer a carry from the jaw into the lower lip.
        for (int shift = 0; shift < 32; shift += 4)
        {
            float s = Mathf.Lerp((a.Muscles >> shift) & 15, (b.Muscles >> shift) & 15, t);
            w |= (uint)Mathf.RoundToInt(s) << shift;
        }
        var normal = a.Normal.Lerp(b.Normal, t).Normalized();
        return Blend(a, b, t) with
        {
            At = a.At.Lerp(b.At, t), Normal = normal.LengthSquared() > .5f ? normal : a.Normal,
            Uv = a.Uv.Lerp(b.Uv, t), Blink = Mathf.Lerp(a.Blink, b.Blink, t), Muscles = w
        };
    }

    // Some cuts expose the same ring in separate texture islands. At that
    // ring copy the chest position and weights exactly, including on children.
    // Match normals and blend into the adjacent skin without moving the collar.
    private void MatchNeck()
    {
        var chest = new Dictionary<Vector3, int>();
        for (int i = 0; i < _body; i++)
            if (_v[i].At.Y > _r.Bind[_r.Neck].Origin.Y - .23f) chest[_r.Body.Points[i]] = i;
        for (int i = _body; i < _head; i++)
        {
            if (!chest.TryGetValue(_r.Head.Points[i - _body], out int j)) continue;
            var a = _v[i];
            var b = _v[j];
            var normal = (a.Normal + b.Normal).Normalized();
            if (normal.LengthSquared() < .5f) normal = b.Normal;
            _v[i] = a with
            {
                At = b.At, Normal = normal, NeckSeam = true, ChestUv = b.Uv, Muscles = 0, Blink = 0,
                B0 = b.B0, B1 = b.B1, B2 = b.B2, B3 = b.B3,
                W0 = b.W0, W1 = b.W1, W2 = b.W2, W3 = b.W3
            };
            _v[j] = b with { Normal = normal };
        }
    }

    private void Carve(int i)
    {
        var v = _v[i];
        if (v.NeckSeam) return;
        var d = Offset(v.At);
        if (v.Weave == Globe)
        {
            // A shallow corneal dome over the recessed iris. The peripheral
            // sclera keeps the original lid clearance and its gaze weights.
            float r = new Vector2(d.X, d.Y).Length();
            float wet = Mathf.SmoothStep(6.2f, 0, r) * Mathf.SmoothStep(-3, -.7f, d.Z);
            _v[i] = v with { At = v.At + Vector3.Back * (.00048f * wet * _headScale) };
            return;
        }
        if (d.Z < -23 || d.Y < -115 || d.Y > 39) return;
        float x = Abs(v.At.X) * 1000 / _headScale, y = d.Y, mouth = y + _mouthHeight * 1000;
        float temple = d.X;
        float ridge = Bell(temple, y - 5.4f, 13, 1.8f);
        float duct = Bell(temple + 13, y + 2, 2.5f, 1.9f);
        float moat = Bell(temple, y + 8.4f, 14, 2.3f);
        float ala = Bell(x - 15, y + 37, 4.4f, 4.7f) - .77f * Bell(x - 10, y + 40, 3.2f, 2.3f);
        float fold = Bell(x - 21 + (y + 43) * .44f, y + 53, 2.5f, 18);
        float column = Bell(x - 4, mouth - 12, 2.2f, 5.4f) - .6f * Bell(x, mouth - 13, 2.1f, 6);
        float lips = Bell(x, mouth + 4, 17, 3.8f) + Bell(x - 6, mouth - 4.5f, 11, 3.5f);
        float groove = Bell(x, mouth + 12, 14, 3);
        float mm = .42f * ridge - .27f * duct - (.22f + .52f * _age) * moat +
            .72f * ala - (.39f + .84f * _age) * fold + .49f * column + .62f * lips - .54f * groove;
        _v[i] = v with { At = v.At + Vector3.Back * (mm * .001f * _headScale * Mathf.SmoothStep(-23, -5, d.Z)) };
    }
}
