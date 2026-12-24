using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>Everything solid in a place, as triangles in a tree of boxes. A ray through it costs about a microsecond and may
/// be asked from any thread.</summary>
public sealed class Solids : IFooting
{
    private struct Node { internal Vector3 Min, Max; internal int First, Count; }

    private readonly Vector3[] _a, _u, _v;
    private readonly Node[] _nodes;
    private int _made;
    public int Count => _a.Length;
    public Vector3 Min => _nodes[0].Min;
    public Vector3 Max => _nodes[0].Max;

    /// <summary>Three corners for each triangle.</summary>
    public Solids(IReadOnlyList<Vector3> corners)
    {
        int n = corners.Count / 3;
        (_a, _u, _v) = (new Vector3[n], new Vector3[n], new Vector3[n]);
        var mid = new Vector3[n];
        var order = new int[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 a = corners[i * 3], b = corners[i * 3 + 1], c = corners[i * 3 + 2];
            mid[i] = (Vector3.Min(a, Vector3.Min(b, c)) + Vector3.Max(a, Vector3.Max(b, c))) / 2;
            order[i] = i;
        }
        _nodes = new Node[Math.Max(1, 2 * n)];
        _made = 1;
        Split(0, 0, n, corners, mid, order);
        for (int i = 0; i < n; i++)
        {
            int k = order[i] * 3;
            (_a[i], _u[i], _v[i]) = (corners[k], corners[k + 1] - corners[k], corners[k + 2] - corners[k]);
        }
    }

    private void Split(int node, int from, int to, IReadOnlyList<Vector3> corners, Vector3[] mid, int[] order)
    {
        Vector3 min = new(1e9f), max = new(-1e9f), low = min, high = max;
        for (int i = from; i < to; i++)
        {
            for (int k = 0; k < 3; k++)
            {
                var p = corners[order[i] * 3 + k];
                (min, max) = (Vector3.Min(min, p), Vector3.Max(max, p));
            }
            (low, high) = (Vector3.Min(low, mid[order[i]]), Vector3.Max(high, mid[order[i]]));
        }
        _nodes[node] = new Node { Min = min, Max = max, First = from, Count = to - from };
        var wide = high - low;
        if (to - from <= 4 || wide.LengthSquared() < 1e-9f) return;
        int axis = wide.X > wide.Y && wide.X > wide.Z ? 0 : wide.Y > wide.Z ? 1 : 2;
        // Halfway in space, or in number where all lie on one side.
        float cut = (low[axis] + high[axis]) / 2;
        int at = from;
        for (int i = from; i < to; i++)
        {
            if (mid[order[i]][axis] >= cut) continue;
            (order[i], order[at]) = (order[at], order[i]);
            at++;
        }
        if (at - from < (to - from) / 16 || to - at < (to - from) / 16)
        {
            Array.Sort(order, from, to - from, Comparer<int>.Create((p, q) => mid[p][axis].CompareTo(mid[q][axis])));
            at = (from + to) / 2;
        }
        int left = _made;
        _made += 2;
        (_nodes[node].First, _nodes[node].Count) = (left, 0);
        Split(left, from, at, corners, mid, order);
        Split(left + 1, at, to, corners, mid, order);
    }

    /// <summary>The first thing on the way from a place along a unit direction. The normal faces back.</summary>
    public bool Ray(Vector3 from, Vector3 way, float length, out float far, out Vector3 normal)
    {
        far = length;
        normal = default;
        if (_a.Length == 0) return false;
        int hit = -1, top = 0;
        Span<int> stack = stackalloc int[64];
        var over = new Vector3(1 / (MathF.Abs(way.X) < 1e-9f ? 1e-9f : way.X), 1 / (MathF.Abs(way.Y) < 1e-9f ? 1e-9f : way.Y), 1 / (MathF.Abs(way.Z) < 1e-9f ? 1e-9f : way.Z));
        stack[top++] = 0;
        while (top > 0)
        {
            ref readonly var node = ref _nodes[stack[--top]];
            Vector3 p = (node.Min - from) * over, q = (node.Max - from) * over, near = Vector3.Min(p, q), back = Vector3.Max(p, q);
            float enter = MathF.Max(near.X, MathF.Max(near.Y, near.Z)), leave = MathF.Min(back.X, MathF.Min(back.Y, back.Z));
            if (leave < 0 || enter > leave || enter > far) continue;
            if (node.Count == 0)
            {
                stack[top++] = node.First;
                stack[top++] = node.First + 1;
                continue;
            }
            for (int i = node.First; i < node.First + node.Count; i++)
            {
                Vector3 u = _u[i], v = _v[i], h = Vector3.Cross(way, v);
                float det = Vector3.Dot(u, h);
                if (det is > -1e-12f and < 1e-12f) continue;
                float inv = 1 / det;
                var s = from - _a[i];
                float b = Vector3.Dot(s, h) * inv;
                if (b is < -1e-5f or > 1.00001f) continue;
                var r = Vector3.Cross(s, u);
                float c = Vector3.Dot(way, r) * inv;
                if (c < -1e-5f || b + c > 1.00001f) continue;
                float t = Vector3.Dot(v, r) * inv;
                if (t > 1e-5f && t < far) (far, hit) = (t, i);
            }
        }
        if (hit < 0) return false;
        normal = Vector3.Normalize(Vector3.Cross(_u[hit], _v[hit]));
        if (Vector3.Dot(normal, way) > 0) normal = -normal;
        return true;
    }

    /// <summary>Whether nothing stands between two places.</summary>
    public bool Clear(Vector3 a, Vector3 b)
    {
        float d = Vector3.Distance(a, b);
        return d < 1e-4f || !Ray(a, (b - a) / d, d, out _, out _);
    }

    public bool Find(Vector3 near, Vector3 up, float above, float below, out Vector3 at, out Vector3 normal)
    {
        bool met = Ray(near + up * above, -up, above + below, out float far, out normal);
        at = near + up * (above - far);
        return met;
    }
}
