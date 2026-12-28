using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

// What porters carry on their backs, and the namlo it hangs from.
internal sealed partial class Wardrobe
{
    /// <summary>A doko: a woven cone on the back, heaped with leaves.</summary>
    internal void Doko(Color load, Transform3D[] g)
    {
        _worn = _v.Count;
        int first = _i.Count;
        float y = _r.Bind[_r.Spine].Origin.Y - .12f, z = -Face(0, y + .3f, -1) - .24f;
        Use(0, Weave.Cane, new("b08a52"), Prop.Doko);
        var cone = new Transform3D(Basis.FromEuler(new(.12f, 0, 0)), new(0, y, z + .02f));
        Lathe(cone, _r.Spine2, 18, (0, 0), (.13f, 0), (.17f, .18f), (.225f, .38f), (.265f, .56f), (.255f, .56f), (.2f, .4f));
        Use(0, Weave.Leaf, load, Prop.Doko);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.4f, r = i == 0 ? 0 : .15f;
            Ball(new(Sin(a) * r, y + .58f + (i == 0 ? .06f : .01f * (i % 3)), z + .09f + Cos(a) * r), new(.12f, .085f, .12f), _ => _r.Spine2, 9, 5);
        }
        Namlo(g, first, cone.Origin, cone * new Vector3(.23f, .4f, 0));
    }

    /// <summary>A grain sack carried high on the back.</summary>
    internal void Load(Color jute, Transform3D[] g)
    {
        _worn = _v.Count;
        int first = _i.Count;
        float y = _r.Bind[_r.Spine2].Origin.Y - .02f, z = -Face(0, y, -1) - .17f;
        Use(0, Weave.Jute, jute, Prop.Sack);
        Ball(new(0, y - .02f, z), new(.26f, .38f, .17f), _ => _r.Spine2, 18, 12, .62f);
        Ball(new(0, y + .39f, z + .02f), new(.1f, .06f, .07f), _ => _r.Spine2, 8, 5);
        Namlo(g, first, new(0, y - .4f, z), new(.26f, y - .02f, z));
    }

    /// <summary>The namlo: a broad band over the top of the brow, its ends past the ears, where the hands have them, and over the
    /// shoulders to the load, then a rope down its sides and round underneath. The load is what was made from the triangle
    /// <paramref name="first"/> on; the rope goes by its <paramref name="flank"/>, on either side, to its <paramref name="foot"/>.</summary>
    private void Namlo(Transform3D[] g, int first, Vector3 foot, Vector3 flank)
    {
        Transform3D skull = g[_r.Crown] * _r.Bind[_r.Crown].AffineInverse(), back = g[_r.Spine2] * _r.Bind[_r.Spine2].AffineInverse();
        // It is taut, so it lies in the plane through the brow and the load, and round the head like a string round a post.
        var mid = new Vector3(0, _brow + .045f, _r.Bind[_r.Crown].Origin.Z + .02f);
        var brow = mid + new Vector3(0, 0, HeadRadius(0, mid.Y, mid));
        var ahead = ((skull.AffineInverse() * (back * flank)) with { X = 0 }).DirectionTo(brow);
        var up = ahead.Cross(Vector3.Right);
        var post = new List<Vector2>();
        for (int i = _body; i < _head; i++)
            if (_v[i].At - brow is var d && Abs(d.Dot(up)) < .024f) post.Add(new Vector2(d.X, d.Dot(ahead)));
        var core = new Vector2(0, -.09f);
        for (int i = 0; i < post.Count; i++) post[i] += (post[i] - core).Normalized() * .006f;
        var hands = new[] { Acting.Namlo(_r, 0) - brow, Acting.Namlo(_r, 1) - brow };
        foreach (var h in hands) post.Add(new(h.X, h.Dot(ahead)));
        var band = Evenly(String(post), 24);

        var line = new List<(Vector3 At, Vector3 Out, float Wide, float Thick, float Back)>();
        Below(0);
        line.Reverse();
        for (int i = 0; i < band.Length; i++)
        {
            float x = Abs(i * 2f / (band.Length - 1) - 1), over = hands[i * 2 < band.Length ? 0 : 1].Dot(up) * x * x;
            var way = band[Math.Min(i + 1, band.Length - 1)] - band[Math.Max(i - 1, 0)];
            var p = skull * (brow + Vector3.Right * band[i].X + ahead * band[i].Y + up * over);
            line.Add((p, skull.Basis * (Vector3.Right * way.Y - ahead * way.X), Mathf.Lerp(.058f, .02f, Mathf.SmoothStep(.3f, 1, x)), Mathf.Lerp(.005f, .013f, x * x), 0));
        }
        Below(1);

        int n = line.Count - 1;
        float length = Enumerable.Range(1, n).Sum(i => line[i].At.DistanceTo(line[i - 1].At));
        Use(0, Weave.Jute, new("a58c5e"), _prop);
        Held(g, () => Weave2((u, v) =>
        {
            int i = (int)Round(u * n);
            var (at, outward, wide, thick, load) = line[i];
            var along = line[i == n ? 1 : i + 1].At - line[i == 0 ? n - 1 : i - 1].At;
            var y = outward.Slide(along.Normalized()).Normalized();
            var x = y.Cross(along).Normalized();
            return new Vertex { At = at + x * (Cos(v * Tau) * wide / 2) + y * (Sin(v * Tau) * thick / 2), Tint = _tint, B0 = _r.Crown, W0 = 1 - load, B1 = _r.Spine2, W1 = load };
        }, n, 6, new(length, .05f), brow));

        // From a hand down to the load, and on this to the middle of its underside.
        void Below(int side)
        {
            var hand = back.AffineInverse() * (skull * (brow + hands[side])) - foot;
            var wide = ((flank with { X = side == 0 ? flank.X : -flank.X }) - foot).Slide(hand.Normalized()).Normalized();
            // Tilted a little, so that nothing lies further from the hand than the end of the rope does.
            var high = (hand.Normalized() + wide * .1f).Normalized();
            wide = wide.Slide(high).Normalized();
            var posts = new List<Vector2> { new(hand.Dot(high), hand.Dot(wide)), default };
            foreach (var p in Cut(first, foot, high.Cross(wide)))
                if (p - foot is var d && d.Dot(wide) > 0) posts.Add(new(d.Dot(high), d.Dot(wide)));
            var rope = String(posts);
            float free = rope[0].DistanceTo(rope[1]), all = 0;
            var fine = new List<Vector2> { rope[0] };
            foreach (var p in rope.Skip(1))
            {
                var from = fine[^1];
                int pieces = p != default && from.DistanceTo(p) < .012f ? 0 : (int)Ceiling(from.DistanceTo(p) / .065f);
                for (int i = 1; i <= pieces; i++) fine.Add(from.Lerp(p, (float)i / pieces));
            }
            for (int i = 1; i < fine.Count; i++)
            {
                all += fine[i].DistanceTo(fine[i - 1]);
                var way = fine[Math.Min(i + 1, fine.Count - 1)] - fine[i - 1];
                var off = new Vector2(way.Y, -way.X).Normalized();
                float on = Min(1, all / free);
                var p = foot + high * (fine[i].X + off.X * .006f * on) + wide * (fine[i].Y + off.Y * .006f * on);
                line.Add((back * p, back.Basis * (high * off.X + wide * off.Y), .017f, .013f, on));
            }
        }
    }

    // Where a plane goes through what was made from a triangle on.
    private IEnumerable<Vector3> Cut(int first, Vector3 at, Vector3 normal)
    {
        for (int t = first; t < _i.Count; t += 3)
            for (int k = 0; k < 3; k++)
            {
                Vector3 a = _v[_i[t + k]].At, b = _v[_i[t + (k + 1) % 3]].At;
                float da = (a - at).Dot(normal), db = (b - at).Dot(normal);
                if (da * db < 0) yield return a.Lerp(b, da / (da - db));
            }
    }

    // The line of a string drawn round posts, over the front from the outermost on the left to the outermost on the right.
    private static List<Vector2> String(List<Vector2> posts)
    {
        var front = new List<Vector2>();
        foreach (var p in posts.OrderByDescending(p => p.X).ThenBy(p => p.Y))
        {
            while (front.Count > 1 && (front[^1] - front[^2]).Cross(p - front[^1]) <= 0) front.RemoveAt(front.Count - 1);
            front.Add(p);
        }
        return front;
    }

    private static Vector2[] Evenly(List<Vector2> line, int n)
    {
        float all = Enumerable.Range(1, line.Count - 1).Sum(i => line[i].DistanceTo(line[i - 1]));
        var even = new Vector2[n + 1];
        for (int k = 0; k <= n; k++)
        {
            float left = all * k / n;
            int i = 1;
            while (i < line.Count - 1 && left > line[i].DistanceTo(line[i - 1])) left -= line[i].DistanceTo(line[i++ - 1]);
            even[k] = line[i - 1].Lerp(line[i], Math.Clamp(left / Max(1e-5f, line[i].DistanceTo(line[i - 1])), 0, 1));
        }
        return even;
    }
}
