using System;
using System.Collections.Generic;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Swayambhu;

/// <summary>Where people can walk on one level floor: a grid of how far the nearest solid thing is, and ways through it that
/// keep a shoulder's breadth off the walls. X and Y of a place are the world's x and z.</summary>
public sealed class Walks
{
    /// <summary>A cell's side, and how much room a walker's middle needs round it.</summary>
    public const float Cell = .2f, Room = .36f;
    // Beyond this from a wall nobody minds it.
    private const float Ease = 1.1f;

    private readonly int _wide, _deep;
    private readonly Vector2 _from;
    private readonly float[] _clear;

    /// <summary>From the triangles of everything solid between two corners. What rises above a sole and what hangs lower than
    /// a head are in the way. Inside says where the floor itself is.</summary>
    public Walks(IReadOnlyList<Vector3> hard, Vector2 from, Vector2 to, float floor, Func<Vector2, bool> inside)
    {
        _from = from;
        (_wide, _deep) = ((int)((to.X - from.X) / Cell) + 1, (int)((to.Y - from.Y) / Cell) + 1);
        _clear = new float[_wide * _deep];
        for (int z = 0; z < _deep; z++)
            for (int x = 0; x < _wide; x++) _clear[z * _wide + x] = inside(At(x, z)) ? 1e6f : 0;
        float low = floor + .12f, high = floor + 1.85f;
        for (int i = 0; i + 2 < hard.Count; i += 3)
        {
            Vector3 a = hard[i], b = hard[i + 1], c = hard[i + 2];
            if (Max(a.Y, Max(b.Y, c.Y)) < low || Min(a.Y, Min(b.Y, c.Y)) > high) continue;
            Fill(a, b, c, low, high);
        }
        Spread();
    }

    private Vector2 At(int x, int z) => _from + new Vector2(x, z) * Cell;
    private int Of(Vector2 p) => Math.Clamp((int)Round((p.Y - _from.Y) / Cell), 0, _deep - 1) * _wide + Math.Clamp((int)Round((p.X - _from.X) / Cell), 0, _wide - 1);

    // Marks the cells that the part of a triangle between two levels touches, looked at from above.
    private void Fill(Vector3 a, Vector3 b, Vector3 c, float low, float high)
    {
        Span<Vector3> p = stackalloc Vector3[8], q = stackalloc Vector3[8];
        (p[0], p[1], p[2]) = (a, b, c);
        int n = Cut(p, 3, q, low, 1);
        n = Cut(q, n, p, high, -1);
        if (n == 0) return;
        Vector2 min = new(1e9f), max = new(-1e9f);
        for (int i = 0; i < n; i++) (min, max) = (Vector2.Min(min, new(p[i].X, p[i].Z)), Vector2.Max(max, new(p[i].X, p[i].Z)));
        int x0 = Math.Max(0, (int)Floor((min.X - _from.X) / Cell)), x1 = Math.Min(_wide - 1, (int)Ceiling((max.X - _from.X) / Cell));
        int z0 = Math.Max(0, (int)Floor((min.Y - _from.Y) / Cell)), z1 = Math.Min(_deep - 1, (int)Ceiling((max.Y - _from.Y) / Cell));
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                if (Off(At(x, z), p[..n]) < Cell * .55f) _clear[z * _wide + x] = 0;
    }

    private static int Cut(ReadOnlySpan<Vector3> from, int n, Span<Vector3> to, float level, int above)
    {
        int m = 0;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = from[i], b = from[(i + 1) % n];
            float da = (a.Y - level) * above, db = (b.Y - level) * above;
            if (da >= 0) to[m++] = a;
            if (da >= 0 != db >= 0) to[m++] = Vector3.Lerp(a, b, da / (da - db));
        }
        return m;
    }

    // How far a point is from a flat shape with its corners in order; nothing inside it.
    private static float Off(Vector2 p, ReadOnlySpan<Vector3> shape)
    {
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
        {
            Vector2 a = new(shape[j].X, shape[j].Z), b = new(shape[i].X, shape[i].Z), d = b - a;
            float t = d.LengthSquared() < 1e-9f ? 0 : Math.Clamp(Vector2.Dot(p - a, d) / d.LengthSquared(), 0, 1);
            best = Min(best, Vector2.DistanceSquared(p, a + d * t));
            if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside ? 0 : Sqrt(best);
    }

    // Two sweeps give every cell its distance from the nearest wall, true to a few hundredths.
    private void Spread()
    {
        const float straight = Cell, slant = Cell * 1.4142f, knight = Cell * 2.2361f;
        (int X, int Z, float Far)[] near = [(-1, 0, straight), (0, -1, straight), (-1, -1, slant), (1, -1, slant), (-2, -1, knight), (-1, -2, knight), (1, -2, knight), (2, -1, knight)];
        for (int sweep = 0; sweep < 2; sweep++)
            for (int k = 0; k < _clear.Length; k++)
            {
                int i = sweep == 0 ? k : _clear.Length - 1 - k, x = i % _wide, z = i / _wide, s = sweep == 0 ? 1 : -1;
                foreach (var (dx, dz, far) in near)
                {
                    int u = x + dx * s, v = z + dz * s;
                    if (u < 0 || v < 0 || u >= _wide || v >= _deep) continue;
                    _clear[i] = Min(_clear[i], _clear[v * _wide + u] + far);
                }
            }
    }

    /// <summary>How far the nearest thing in the way is.</summary>
    public float Clear(Vector2 p)
    {
        float x = Math.Clamp((p.X - _from.X) / Cell, 0, _wide - 1.001f), z = Math.Clamp((p.Y - _from.Y) / Cell, 0, _deep - 1.001f);
        int i = (int)x, j = (int)z;
        (x, z) = (x - i, z - j);
        float Of(int a, int b) => _clear[Math.Min(b, _deep - 1) * _wide + Math.Min(a, _wide - 1)];
        return float.Lerp(float.Lerp(Of(i, j), Of(i + 1, j), x), float.Lerp(Of(i, j + 1), Of(i + 1, j + 1), x), z);
    }

    /// <summary>The nearest place with room to stand, within a few metres.</summary>
    public Vector2 Near(Vector2 p, float room = Room)
    {
        for (int i = 0; i < 700; i++)
        {
            var q = p + new Vector2(Cos(i * 2.4f), Sin(i * 2.4f)) * .15f * Sqrt(i);
            if (Clear(q) >= room) return q;
        }
        return p;
    }

    /// <summary>The way out of a tight place, straight away from what is near: never through a rail to its other side.</summary>
    public Vector2 Free(Vector2 p)
    {
        const float e = .12f;
        for (int i = 0; i < 40; i++)
        {
            if (Clear(p) >= Room) return p;
            var up = new Vector2(Clear(p + new Vector2(e, 0)) - Clear(p - new Vector2(e, 0)), Clear(p + new Vector2(0, e)) - Clear(p - new Vector2(0, e)));
            if (up.LengthSquared() < 1e-8f) break;
            p += Vector2.Normalize(up) * .04f;
        }
        return Near(p);
    }

    /// <summary>Whether one can walk straight from one place to another.</summary>
    public bool Straight(Vector2 a, Vector2 b, float room = Room)
    {
        float far = Vector2.Distance(a, b);
        for (float d = 0; d < far; d += Cell * .5f) if (Clear(Vector2.Lerp(a, b, d / far)) < room) return false;
        return Clear(b) >= room;
    }

    /// <summary>A way from one place to another as people take it: not along the walls where there is room, straight where
    /// nothing stands. Nothing if there is none.</summary>
    public List<Vector2>? Way(Vector2 a, Vector2 b)
    {
        int from = Of(Near(Free(a))), to = Of(Near(b));
        var cost = new Dictionary<int, (float Cost, int From)> { [from] = (0, -1) };
        var done = new HashSet<int>();
        var open = new PriorityQueue<int, float>();
        open.Enqueue(from, 0);
        var goal = At(to % _wide, to / _wide);
        while (open.TryDequeue(out int at, out _))
        {
            if (at == to) break;
            if (!done.Add(at)) continue;
            int x = at % _wide, z = at / _wide;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int u = x + dx, v = z + dz, next = v * _wide + u;
                    if (dx == 0 && dz == 0 || u < 0 || v < 0 || u >= _wide || v >= _deep || _clear[next] < Room || done.Contains(next)) continue;
                    float step = Cell * (dx != 0 && dz != 0 ? 1.4142f : 1) * (1 + 1.4f * Max(0, 1 - (_clear[next] - Room) / Ease));
                    float g = cost[at].Cost + step;
                    if (cost.TryGetValue(next, out var old) && old.Cost <= g) continue;
                    cost[next] = (g, at);
                    open.Enqueue(next, g + Vector2.Distance(At(u, v), goal));
                }
        }
        if (!cost.ContainsKey(to)) return null;
        var raw = new List<Vector2>();
        for (int at = to; at >= 0; at = cost[at].From) raw.Add(At(at % _wide, at / _wide));
        raw.Reverse();
        // A string pulled through it, but not so tight that it lies against the corners.
        var way = new List<Vector2> { a };
        for (int i = 0; i < raw.Count - 1;)
        {
            int far = i + 1;
            for (int k = Math.Min(raw.Count - 1, i + 60); k > i + 1; k--)
                if (Straight(raw[i], raw[k], Min(Room + .3f, Min(Clear(raw[i]), Clear(raw[k]))))) { far = k; break; }
            way.Add(raw[far]);
            i = far;
        }
        if (Clear(b) >= Room) way[^1] = b;
        return way;
    }
}
