using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    /// <summary>What has been put on so far, as a surface: the next cloth is laid on it. The arms are left out from some way down,
    /// for they move by themselves.</summary>
    private sealed class Worn
    {
        private const float Cell = .025f, Side = .5f;
        private const int Nx = 40, Ny = 80;
        private readonly Wardrobe _w;
        private readonly List<(Vector3 A, Vector3 B, Vector3 C)> _faces = [];
        private readonly List<(int A, int B, int C)> _corners = [];
        private readonly List<int>?[] _cells = new List<int>?[Nx * Ny];
        private readonly List<int>?[] _rows = new List<int>?[Ny];
        private readonly Dictionary<(int Height, float Centre), float[]> _rings = [];

        internal Worn(Wardrobe w, float arms = .5f)
        {
            _w = w;
            for (int t = 0; t < w._i.Count; t += 3)
            {
                int a = w._i[t], b = w._i[t + 1], c = w._i[t + 2];
                if (a == b || Off(a) || Off(b) || Off(c) || a < w._hide.Length && b < w._hide.Length && c < w._hide.Length && w._hide[a] && w._hide[b] && w._hide[c]) continue;
                Vector3 p = w._v[a].At, q = w._v[b].At, r = w._v[c].At;
                int id = _faces.Count;
                _faces.Add((p, q, r));
                _corners.Add((a, b, c));
                var (low, high) = (p.Min(q).Min(r), p.Max(q).Max(r));
                for (int y = Row(low.Y); y <= Row(high.Y); y++)
                {
                    (_rows[y] ??= []).Add(id);
                    for (int x = Column(low.X); x <= Column(high.X); x++) (_cells[y * Nx + x] ??= []).Add(id);
                }
            }

            bool Off(int i) => w._v[i] is var v && (v.Part == Part.Hair || v.Part == Part.Head && !w.Chest(i) || v.Prop != Prop.Always || v.Along >= arms || Abs(v.At.X) > .34f);
        }

        private static int Column(float x) => Math.Clamp((int)((x + Side) / Cell), 0, Nx - 1);
        private static int Row(float y) => Math.Clamp((int)(y / Cell), 0, Ny - 1);

        // How far ahead (or behind) the outermost cloth lies at x, y; nothing beside the body.
        private float? Depth(float x, float y, int way)
        {
            if (_cells[Row(y) * Nx + Column(x)] is not { } near) return null;
            float best = -9;
            foreach (int id in near)
            {
                var (a, b, c) = _faces[id];
                float d = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                if (Abs(d) < 1e-9f) continue;
                float u = ((x - a.X) * (c.Y - a.Y) - (c.X - a.X) * (y - a.Y)) / d, v = ((b.X - a.X) * (y - a.Y) - (x - a.X) * (b.Y - a.Y)) / d;
                if (u < -1e-3f || v < -1e-3f || u + v > 1.001f) continue;
                best = Max(best, (a.Z + (b.Z - a.Z) * u + (c.Z - a.Z) * v) * way);
            }
            return best < -8 ? null : best;
        }

        /// <summary>A point of cloth lying on the front (or the back) at x, y. Past the side of the body it goes on round it.</summary>
        internal Vector3 On(float x, float y, int way, float lift)
        {
            if (Depth(x, y, way) is { } z) return new(x, y, way * (z + lift));
            float side = Sign(x);
            for (float by = .008f; by < .22f; by += .008f)
                if (Abs(x) > by && Depth(x - side * by, y, way) is { } edge) return new(x - side * (by - lift), y, way * (edge + lift * .5f - by));
            return new(x, y, way * (.08f + lift));
        }

        /// <summary>The same for a corner of a sheet, clear of whatever stands out between it and the next ones.</summary>
        internal Vector3 On(float x, float y, int way, float lift, Vector2 apart)
        {
            var p = On(x, y, way, lift);
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                    if (Depth(x + apart.X * i / 2, y + apart.Y * j / 2, way) is { } z) p.Z = way * Max(way * p.Z, z + lift);
            return p;
        }

        /// <summary>How far up from a point the cloth over a shoulder lies, towards an angle: 0 ahead, a quarter turn up.</summary>
        internal float Over(float x, float py, float pz, float a, float least)
        {
            var d = new Vector2(Cos(a), Sin(a));
            float best = least;
            int column = Column(x);
            for (int row = Row(py - .05f); row <= Row(py + .25f); row++)
            {
                if (_cells[row * Nx + column] is not { } near) continue;
                foreach (int id in near)
                {
                    var (p, q, r) = _faces[id];
                    if (Slice(p, q, r, 0, x) is not var (m, n)) continue;
                    best = Max(best, Meet(new(m.Z - pz, m.Y - py), new(n.Z - pz, n.Y - py), d));
                }
            }
            return best;
        }

        /// <summary>How far out from an upright axis the cloth goes at a height, in equal steps round from the front.</summary>
        internal float[] Ring(float y, float centre, int around)
        {
            var ring = new float[around];
            foreach (int id in _rows[Row(y)] ?? [])
            {
                var (p, q, r) = _faces[id];
                Section(ring, p, q, r, y, centre);
            }
            return ring;
        }

        // Clothing and headwear both use the outermost crossing of the actual mesh.
        internal static void Section(float[] ring, Vector3 p, Vector3 q, Vector3 r, float y, float centre)
        {
            int around = ring.Length;
            if (Slice(p, q, r, 1, y) is not var (m, n)) return;
            Vector2 a = new(m.X, m.Z - centre), b = new(n.X, n.Z - centre);
            float from = Atan2(a.X, a.Y), by = Mathf.AngleDifference(from, Atan2(b.X, b.Y));
            if (Abs(by) > 2.6f) return;
            float step = Tau / around;
            for (int s = (int)Ceiling(Min(from, from + by) / step - 1e-3f); s <= (int)Floor(Max(from, from + by) / step + 1e-3f); s++)
            {
                int slot = (s % around + around) % around;
                ring[slot] = Max(ring[slot], Meet(a, b, new(Sin(s * step), Cos(s * step))));
            }
        }

        /// <summary>The same point, moved out from the axis until it is clear of what is beneath it.</summary>
        internal Vector3 Clear(Vector3 p, float centre, float by)
        {
            const int Around = 72;
            int high = (int)Round(p.Y * 100);
            // A fitted harness can have a different axis on each side of the coat.
            var key = (high, centre);
            if (!_rings.TryGetValue(key, out var ring)) _rings[key] = ring = Ring(high * .01f, centre, Around);
            var off = new Vector2(p.X, p.Z - centre);
            float at = (Atan2(off.X, off.Y) / Tau + 1) * Around, r = off.Length();
            int s = (int)at;
            float least = Max(ring[s % Around], ring[(s + 1) % Around]) + by;
            return r >= least || r < .01f ? p : new(off.X / r * least, p.Y, centre + off.Y / r * least);
        }

        /// <summary>A point of cloth that moves with whatever it lies on: with the shoulder, but not with a swinging arm.</summary>
        internal Vertex Cling(Vector3 p, bool strap = false)
        {
            // The old nearest-corner test made each strap inherit one whole vertex
            // at a time. On a flexed chest, a run of adjacent samples switched bones
            // together. Project onto the closest face and use the actual mix there.
            float best = float.PositiveInfinity, u = 0, v = 0;
            int nearest = -1;
            for (int y = Row(p.Y - Cell); y <= Row(p.Y + Cell); y++)
                for (int x = Column(p.X - Cell); x <= Column(p.X + Cell); x++)
                    foreach (int id in _cells[y * Nx + x] ?? [])
                    {
                        var (a, b, c) = _faces[id];
                        var ab = b - a; var ac = c - a; var ap = p - a;
                        float aa = ab.LengthSquared(), cc = ac.LengthSquared(), dot = ab.Dot(ac);
                        float da = ap.Dot(ab), dc = ap.Dot(ac), det = aa * cc - dot * dot;
                        float s = da * cc - dc * dot, t = dc * aa - da * dot;
                        if (det > 1e-16f && s >= 0 && t >= 0 && s + t <= det)
                        {
                            Candidate(s / det, t / det);
                            continue;
                        }
                        Candidate(Mathf.Clamp(da / Max(aa, 1e-15f), 0, 1), 0);
                        Candidate(0, Mathf.Clamp(dc / Max(cc, 1e-15f), 0, 1));
                        var bc = c - b;
                        float edge = Mathf.Clamp((p - b).Dot(bc) / Max(bc.LengthSquared(), 1e-15f), 0, 1);
                        Candidate(1 - edge, edge);

                        void Candidate(float across, float down)
                        {
                            float d = (ap - ab * across - ac * down).LengthSquared();
                            if (d < best) (best, nearest, u, v) = (d, id, across, down);
                        }
                    }
            if (nearest < 0) return _w.Trunk(p);
            var face = _corners[nearest];
            var weights = v >= .99999f ? _w._v[face.C] :
                Blend(Blend(_w._v[face.A], _w._v[face.B], Mathf.Clamp(u / (1 - v), 0, 1)), _w._v[face.C], v);
            var on = new Vertex { At = p, Along = -1,
                B0 = weights.B0, B1 = weights.B1, B2 = weights.B2, B3 = weights.B3,
                W0 = weights.W0, W1 = weights.W1, W2 = weights.W2, W3 = weights.W3 };
            foreach (var arm in _w._r.Arms)
            {
                float held = Weight(arm.Upper) + Weight(arm.Lower);
                if (held <= 0) continue;
                // As much of the arm as it follows, and the blade for the rest of it.
                // A strap sits on the shoulder blade, clear of the rotating sleeve.
                // Retain a little of the sleeve's pull where it meets the armhole.
                float with = strap ? .12f : 1 - Mathf.SmoothStep(.55f, .95f, held);
                on = Blend(on, on with { B0 = Blade(on.B0), B1 = Blade(on.B1), B2 = Blade(on.B2), B3 = Blade(on.B3) }, 1 - with);
                int Blade(int bone) => bone == arm.Upper || bone == arm.Lower ? _w._r.Parent[arm.Upper] : bone;
            }
            return on;
            float Weight(int bone) => (on.B0 == bone ? on.W0 : 0) + (on.B1 == bone ? on.W1 : 0) + (on.B2 == bone ? on.W2 : 0) + (on.B3 == bone ? on.W3 : 0);
        }

        // Where a triangle crosses the plane on which one coordinate has a value.
        internal static (Vector3, Vector3)? Slice(Vector3 p, Vector3 q, Vector3 r, int axis, float at)
        {
            float a = p[axis] - at, b = q[axis] - at, c = r[axis] - at;
            if (a > 0 == b > 0 && b > 0 == c > 0) return null;
            // The corner that is alone on its side comes first.
            if (a > 0 == b > 0) (p, a, r, c) = (r, c, p, a);
            else if (a > 0 == c > 0) (p, a, q, b) = (q, b, p, a);
            return (p.Lerp(q, a / (a - b)), p.Lerp(r, a / (a - c)));
        }

        // How far along a direction a stretch of outline is met, or 0.
        internal static float Meet(Vector2 a, Vector2 b, Vector2 way)
        {
            var e = b - a;
            float d = way.Cross(e);
            if (Abs(d) < 1e-9f) return 0;
            float far = a.Cross(e) / d, t = a.Cross(way) / d;
            return t is < -1e-3f or > 1.001f ? 0 : far;
        }
    }
}
