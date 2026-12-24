using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static Everest.Core.Swayambhu.Monkeys.Turns;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>How a stretch of a route is covered.</summary>
public enum By { Walk, Hop, Climb }

/// <summary>A place on a route, which way is up there, and how to reach it from the one before.</summary>
public readonly record struct Knot(Vector3 At, Vector3 Up, By By);

/// <summary>A way between two patches of ground that don't touch: over a wall, up a trunk, across a gap.</summary>
public sealed record Link(int From, int To, Knot[] Knots, float Cost);

/// <summary>What monkeys walk on: the navmesh's patches, on the paving as on walls' tops and roofs, with the climbs and
/// leaps between them. Finds the way from any place to any other.</summary>
public sealed class Ground
{
    /// <summary>A flat patch: its corners in order, the patch across each edge or -1, and the links that start on it.</summary>
    public sealed class Patch
    {
        public required Vector3[] Corners;
        public required int[] Beyond;
        public required Vector3 Middle;
        public readonly List<Link> Links = [];
        /// <summary>Patches that hang together on foot share a number.</summary>
        public int Island;
        public float Area;
    }

    private const float Cell = 2;
    public readonly List<Patch> Patches = [];
    private readonly Dictionary<(int, int), List<int>> _grid = [];
    public int Islands { get; private set; }
    /// <summary>Square metres and mean height of each island.</summary>
    public (float Area, float Height)[] Sizes { get; private set; } = [];

    /// <summary>Adds a baked piece of navmesh: corners and the patches between them.</summary>
    public void Add(IReadOnlyList<Vector3> corners, IReadOnlyList<int[]> patches)
    {
        int first = Patches.Count;
        var edges = new Dictionary<(int, int), (int, int)>();
        for (int i = 0; i < patches.Count; i++)
        {
            var p = patches[i];
            var at = p.Select(k => corners[k]).ToArray();
            // The engine's mesher now and then throws a corner far out of the world.
            if (at.Max(c => c.Y) - at.Min(c => c.Y) > 60) at = [at[0], at[0], at[0]];
            var middle = Vector3.Zero;
            foreach (var c in at) middle += c / at.Length;
            var patch = new Patch { Corners = at, Beyond = Enumerable.Repeat(-1, p.Length).ToArray(), Middle = middle };
            for (int k = 1; k + 1 < at.Length; k++) patch.Area += Vector3.Cross(at[k] - at[0], at[k + 1] - at[0]).Length() / 2;
            Patches.Add(patch);
            for (int k = 0; k < p.Length; k++)
            {
                int a = p[k], b = p[(k + 1) % p.Length];
                var key = a < b ? (a, b) : (b, a);
                if (edges.TryGetValue(key, out var other))
                {
                    patch.Beyond[k] = other.Item1;
                    Patches[other.Item1].Beyond[other.Item2] = first + i;
                }
                else edges[key] = (first + i, k);
            }
            Vector3 min = at.Aggregate(Vector3.Min), max = at.Aggregate(Vector3.Max);
            for (int x = (int)MathF.Floor(min.X / Cell); x <= (int)MathF.Floor(max.X / Cell); x++)
                for (int z = (int)MathF.Floor(min.Z / Cell); z <= (int)MathF.Floor(max.Z / Cell); z++)
                {
                    if (!_grid.TryGetValue((x, z), out var list)) _grid[(x, z)] = list = [];
                    list.Add(first + i);
                }
        }
    }

    /// <summary>Numbers the islands. Call it after the last piece.</summary>
    public void Settle()
    {
        foreach (var p in Patches) p.Island = -1;
        Islands = 0;
        var sizes = new List<(float, float)>();
        var stack = new Stack<int>();
        for (int i = 0; i < Patches.Count; i++)
        {
            if (Patches[i].Island >= 0) continue;
            float area = 0, high = 0;
            stack.Push(i);
            Patches[i].Island = Islands;
            while (stack.TryPop(out int at))
            {
                var p = Patches[at];
                area += p.Area;
                high += p.Area * p.Middle.Y;
                foreach (int b in p.Beyond)
                    if (b >= 0 && Patches[b].Island < 0) { Patches[b].Island = Islands; stack.Push(b); }
            }
            sizes.Add((area, high / MathF.Max(area, 1e-6f)));
            Islands++;
        }
        Sizes = [.. sizes];
    }

    /// <summary>Forgets every patch that can't be reached from a place, or from which there is no way back.</summary>
    public int Prune(Vector3 seed)
    {
        int start = Find(seed, out _, 3, 2);
        if (start < 0) return 0;
        var back = new List<int>[Patches.Count];
        for (int i = 0; i < back.Length; i++) back[i] = [];
        for (int i = 0; i < back.Length; i++)
        {
            foreach (int b in Patches[i].Beyond) if (b >= 0) back[b].Add(i);
            foreach (var l in Patches[i].Links) back[l.To].Add(i);
        }
        var there = Spread(i => Patches[i].Beyond.Where(b => b >= 0).Concat(Patches[i].Links.Select(l => l.To)));
        var home = Spread(i => back[i]);
        there.IntersectWith(home);
        for (int i = 0; i < Patches.Count; i++) Patches[i].Links.RemoveAll(l => !there.Contains(i) || !there.Contains(l.To));
        foreach (var list in _grid.Values) list.RemoveAll(i => !there.Contains(i));
        return there.Count;

        HashSet<int> Spread(Func<int, IEnumerable<int>> next)
        {
            var seen = new HashSet<int> { start };
            var stack = new Stack<int>([start]);
            while (stack.TryPop(out int at)) foreach (int b in next(at)) if (seen.Add(b)) stack.Push(b);
            return seen;
        }
    }

    /// <summary>A link both ways. The way back has the same knots the other way round.</summary>
    public void Join(int a, int b, Knot[] knots, float cost, float back = -1)
    {
        Patches[a].Links.Add(new(a, b, knots, cost));
        if (back < 0) return;
        var turned = new Knot[knots.Length];
        for (int i = 0; i < knots.Length; i++) turned[i] = knots[knots.Length - 1 - i] with { By = i == 0 ? By.Walk : knots[knots.Length - i].By };
        Patches[b].Links.Add(new(b, a, turned, back));
    }

    /// <summary>The nearest place on one patch, seen from above.</summary>
    public Vector3 On(int patch, Vector3 p)
    {
        var c = Patches[patch].Corners;
        bool inside = true;
        float best = float.MaxValue;
        Vector3 near = c[0];
        int sign = 0;
        for (int i = 0; i < c.Length; i++)
        {
            Vector3 a = c[i], b = c[(i + 1) % c.Length];
            float cross = (b.X - a.X) * (p.Z - a.Z) - (b.Z - a.Z) * (p.X - a.X);
            int s = cross > 1e-7f ? 1 : cross < -1e-7f ? -1 : 0;
            if (s != 0) { if (sign == 0) sign = s; else if (s != sign) inside = false; }
            float dx = b.X - a.X, dz = b.Z - a.Z, t = Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / MathF.Max(1e-9f, dx * dx + dz * dz));
            var q = a + (b - a) * t;
            float d = (q.X - p.X) * (q.X - p.X) + (q.Z - p.Z) * (q.Z - p.Z);
            if (d < best) (best, near) = (d, q);
        }
        return inside ? new(p.X, Level(patch, p), p.Z) : near;
    }

    private float Level(int patch, Vector3 p)
    {
        var c = Patches[patch].Corners;
        float best = float.MaxValue, y = Patches[patch].Middle.Y;
        for (int k = 1; k + 1 < c.Length; k++)
        {
            Vector3 a = c[0], b = c[k], d = c[k + 1];
            float det = (b.Z - d.Z) * (a.X - d.X) + (d.X - b.X) * (a.Z - d.Z);
            if (MathF.Abs(det) < 1e-9f) continue;
            float u = ((b.Z - d.Z) * (p.X - d.X) + (d.X - b.X) * (p.Z - d.Z)) / det, v = ((d.Z - a.Z) * (p.X - d.X) + (a.X - d.X) * (p.Z - d.Z)) / det, w = 1 - u - v;
            float off = MathF.Max(0, -MathF.Min(u, MathF.Min(v, w)));
            if (off < best) (best, y) = (off, u * a.Y + v * b.Y + w * d.Y);
        }
        return y;
    }

    /// <summary>The patch under or beside a place, no further off than reach.</summary>
    public int Find(Vector3 p, out Vector3 on, float reach = 1, float tall = 1.2f)
    {
        int found = -1;
        float best = float.MaxValue;
        on = p;
        int r = (int)MathF.Ceiling(reach / Cell), cx = (int)MathF.Floor(p.X / Cell), cz = (int)MathF.Floor(p.Z / Cell);
        for (int x = cx - r; x <= cx + r; x++)
            for (int z = cz - r; z <= cz + r; z++)
            {
                if (!_grid.TryGetValue((x, z), out var list)) continue;
                foreach (int i in list)
                {
                    var q = On(i, p);
                    float up = MathF.Abs(q.Y - p.Y), flat = MathF.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Z - p.Z) * (q.Z - p.Z));
                    if (flat > reach || up > tall) continue;
                    float d = flat + up * .7f;
                    if (d < best) (best, found, on) = (d, i, q);
                }
            }
        return found;
    }

    /// <summary>Every patch within reach of a place, for choosing among them.</summary>
    public void Around(Vector3 p, float reach, List<int> into)
    {
        into.Clear();
        int r = (int)MathF.Ceiling(reach / Cell), cx = (int)MathF.Floor(p.X / Cell), cz = (int)MathF.Floor(p.Z / Cell);
        for (int x = cx - r; x <= cx + r; x++)
            for (int z = cz - r; z <= cz + r; z++)
                if (_grid.TryGetValue((x, z), out var list))
                    foreach (int i in list)
                        if (Vector3.DistanceSquared(Patches[i].Middle, p) < reach * reach && !into.Contains(i)) into.Add(i);
    }

    /// <summary>Goes from a patch towards a place, sliding along the edges of the ground.</summary>
    public Vector3 Slide(ref int patch, Vector3 to)
    {
        var on = On(patch, to);
        float best = Off(on, to);
        if (best < 1e-8f) return on;
        Span<int> seen = stackalloc int[24];
        int n = 0, read = 0, start = patch;
        seen[n++] = start;
        while (read < n)
        {
            var p = Patches[seen[read++]];
            foreach (int b in p.Beyond)
            {
                if (b < 0 || n >= seen.Length || seen[..n].Contains(b)) continue;
                var q = On(b, to);
                float d = Off(q, to);
                if (d > best + .3f) continue;
                seen[n++] = b;
                if (d < best - 1e-7f) (best, patch, on) = (d, b, q);
            }
        }
        return on;
    }

    private static float Off(Vector3 a, Vector3 b) => (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);

    // ------------------------------------------------------------------ the way

    /// <summary>One searcher's working memory; keep one for each thread.</summary>
    public sealed class Search
    {
        internal readonly Dictionary<int, (float Cost, int From, Link? Link, Vector3 At)> Seen = [];
        internal readonly HashSet<int> Done = [];
        internal readonly PriorityQueue<int, float> Open = new();
    }

    /// <summary>The way from one place to another, or nothing. Shy keeps it off the ground near these places.</summary>
    public List<Knot>? Route(Search memory, int from, Vector3 a, int to, Vector3 b, float climbing = 1, IReadOnlyList<(Vector3 At, float Reach, float Weight)>? shun = null, int most = 6000)
    {
        if (from < 0 || to < 0) return null;
        var (seen, done, open) = (memory.Seen, memory.Done, memory.Open);
        seen.Clear();
        done.Clear();
        open.Clear();
        seen[from] = (0, -1, null, a);
        open.Enqueue(from, 0);
        while (open.TryDequeue(out int at, out _))
        {
            if (at == to) return Trace(seen, from, a, to, b);
            if (!done.Add(at) || --most < 0) continue;
            var (cost, _, _, here) = seen[at];
            var p = Patches[at];
            for (int k = 0; k < p.Beyond.Length; k++)
            {
                int next = p.Beyond[k];
                if (next < 0 || done.Contains(next)) continue;
                Vector3 u = p.Corners[k], v = p.Corners[(k + 1) % p.Corners.Length];
                // Through the point of the edge nearest to the straight line.
                float t = Nearest(here, b, u, v);
                Take(next, at, null, u + (v - u) * Clamp(t, .1f, .9f), cost, here, 1);
            }
            foreach (var link in p.Links)
                if (!done.Contains(link.To)) Take(link.To, at, link, link.Knots[^1].At, cost + Vector3.Distance(here, link.Knots[0].At) + link.Cost * climbing, link.Knots[^1].At, 1);
        }
        return null;

        void Take(int next, int at, Link? link, Vector3 place, float cost, Vector3 here, float pace)
        {
            float g = cost + Vector3.Distance(here, place) * pace;
            if (shun is not null)
                foreach (var (centre, reach, weight) in shun)
                {
                    float d = Vector3.Distance(place, centre);
                    if (d < reach) g += (1 - d / reach) * weight;
                }
            if (seen.TryGetValue(next, out var old) && old.Cost <= g) return;
            seen[next] = (g, at, link, place);
            open.Enqueue(next, g + Vector3.Distance(place, b));
        }
    }

    // How far along an edge a straight line passes it, seen from above.
    private static float Nearest(Vector3 a, Vector3 b, Vector3 u, Vector3 v)
    {
        float dx = b.X - a.X, dz = b.Z - a.Z, ex = v.X - u.X, ez = v.Z - u.Z, det = dx * ez - dz * ex;
        if (MathF.Abs(det) < 1e-6f) return .5f;
        return ((u.X - a.X) * dz - (u.Z - a.Z) * dx) / det;
    }

    private List<Knot> Trace(Dictionary<int, (float Cost, int From, Link? Link, Vector3 At)> seen, int from, Vector3 a, int to, Vector3 b)
    {
        var way = new List<(int Patch, Link? Link)>();
        for (int at = to; at != from; at = seen[at].From) way.Add((at, seen[at].Link));
        way.Add((from, null));
        way.Reverse();
        var knots = new List<Knot> { new(a, Vector3.UnitY, By.Walk) };
        int start = 0;
        var here = a;
        for (int i = 1; i <= way.Count; i++)
        {
            bool end = i == way.Count;
            if (!end && way[i].Link is null) continue;
            var goal = end ? b : way[i].Link!.Knots[0].At;
            Pull(way, start, i - 1, here, goal, knots);
            if (end) break;
            var link = way[i].Link!;
            for (int k = 1; k < link.Knots.Length; k++) knots.Add(link.Knots[k]);
            here = link.Knots[^1].At;
            start = i;
        }
        return knots;
    }

    // A string pulled tight through the patches' edges, a body's half width from their ends.
    private void Pull(List<(int Patch, Link? Link)> way, int first, int last, Vector3 a, Vector3 b, List<Knot> knots)
    {
        const float Half = .15f;
        var left = new List<Vector3>();
        var right = new List<Vector3>();
        for (int i = first; i < last; i++)
        {
            var p = Patches[way[i].Patch];
            int k = Array.IndexOf(p.Beyond, way[i + 1].Patch);
            if (k < 0) continue;
            Vector3 u = p.Corners[k], v = p.Corners[(k + 1) % p.Corners.Length];
            float wide = Vector3.Distance(u, v), cut = MathF.Min(Half / MathF.Max(wide, 1e-4f), .45f);
            (u, v) = (Vector3.Lerp(u, v, cut), Vector3.Lerp(v, u, cut));
            // Which end is on the left, going from this patch to the next.
            var on = Patches[way[i + 1].Patch].Middle - p.Middle;
            if (on.X * (v.Z - u.Z) - on.Z * (v.X - u.X) > 0) (u, v) = (v, u);
            left.Add(v);
            right.Add(u);
        }
        left.Add(b);
        right.Add(b);
        Vector3 apex = a, l = a, r = a;
        int li = -1, ri = -1;
        for (int i = 0; i < left.Count; i++)
        {
            if (Side(apex, r, right[i]) <= 0)
            {
                if (Same(apex, r) || Side(apex, l, right[i]) > 0) (r, ri) = (right[i], i);
                else
                {
                    Turn(l);
                    i = li;
                    (apex, r, ri) = (l, l, li);
                    continue;
                }
            }
            if (Side(apex, l, left[i]) >= 0)
            {
                if (Same(apex, l) || Side(apex, r, left[i]) < 0) (l, li) = (left[i], i);
                else
                {
                    Turn(r);
                    i = ri;
                    (apex, l, li) = (r, r, ri);
                    continue;
                }
            }
        }
        Turn(b);

        void Turn(Vector3 p)
        {
            if (Vector3.DistanceSquared(knots[^1].At, p) > 1e-4f) knots.Add(new(p, Vector3.UnitY, By.Walk));
        }
        static bool Same(Vector3 p, Vector3 q) => Vector3.DistanceSquared(p, q) < 1e-6f;
        static float Side(Vector3 o, Vector3 p, Vector3 q) => (p.X - o.X) * (q.Z - o.Z) - (p.Z - o.Z) * (q.X - o.X);
    }
}
