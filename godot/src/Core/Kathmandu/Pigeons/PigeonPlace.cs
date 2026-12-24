using System;
using System.Collections.Generic;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Kathmandu.Pigeons;

/// <summary>A place to sit up high: the spot, which way its surface faces, and the way to look out from it.</summary>
public readonly record struct Perch(Vector3 At, Vector3 Up, float Yaw)
{
    /// <summary>How it sits there: looking out, or along the edge where the roof behind is too steep for its tail.</summary>
    public float Sit => Up.X * Sin(Yaw) + Up.Z * Cos(Yaw) < .2f ? Yaw : Yaw + (Sin(At.X * 37 + At.Z * 91) < 0 ? -PI / 2 : PI / 2);
}

/// <summary>The square as its pigeons know it, read off the drawn triangles: paving clear to walk on,
/// roof edges to sit on, and the open air between walls, awnings and wires. Metres, y up, from the
/// middle of the square.</summary>
public sealed class PigeonPlace
{
    public const float Reach = 20;
    private const float Fine = .2f, Cell = .5f, Ceiling = 24;
    private const int N = (int)(2 * Reach / Fine), W = (int)(2 * Reach / Cell), H = (int)(Ceiling / Cell);
    private const float Shut = 1e6f;

    private readonly Func<float, float, float> _floor;
    private readonly bool[] _low = new bool[N * N];
    private readonly float[] _room = new float[N * N];
    private readonly float[] _top = new float[N * N];
    private readonly (Vector3 At, Vector3 Up, bool Hard)[] _roof = new (Vector3, Vector3, bool)[N * N];
    private readonly byte[] _clear = new byte[W * W * H];
    private readonly float _base, _perch;
    private float[] _sky = [];
    private readonly List<float[]> _ways = [];

    public List<Vector3> Sites { get; } = [];
    public List<Perch> Perches { get; } = [];
    /// <summary>How high a flock wheels: over the roofs round the square.</summary>
    public float Wheel { get; private set; }

    /// <summary>The height of the ground, and how high above it a bird sits down: out of people's reach.</summary>
    public PigeonPlace(Func<float, float, float> floor, float perch = 2.1f)
    {
        _floor = floor;
        _perch = perch;
        _base = floor(0, 0) - 1.5f;
        Array.Fill(_top, -99);
        Array.Fill(_clear, (byte)9);
    }

    public float Floor(float x, float z) => _floor(x, z);

    private static int Tile(float x, float z)
    {
        int i = (int)MathF.Floor((x + Reach) / Fine), j = (int)MathF.Floor((z + Reach) / Fine);
        return i < 0 || j < 0 || i >= N || j >= N ? -1 : j * N + i;
    }

    private int Box(Vector3 p)
    {
        int i = (int)MathF.Floor((p.X + Reach) / Cell), j = (int)MathF.Floor((p.Z + Reach) / Cell), k = (int)MathF.Floor((p.Y - _base) / Cell);
        return i < 0 || j < 0 || k < 0 || i >= W || j >= W || k >= H ? -1 : (k * W + j) * W + i;
    }

    /// <summary>Takes in one drawn triangle. A hard one can be sat on.</summary>
    public void Add(Vector3 a, Vector3 b, Vector3 c, bool hard)
    {
        var least = Vector3.Min(a, Vector3.Min(b, c));
        var most = Vector3.Max(a, Vector3.Max(b, c));
        if (most.X < -Reach || most.Z < -Reach || least.X > Reach || least.Z > Reach) return;
        var normal = Vector3.Cross(b - a, c - a);
        float area = normal.Length() / 2;
        if (area < 1e-9f) return;
        normal /= area * 2;
        if (normal.Y < 0) normal = -normal;
        float ground = _floor((least.X + most.X) / 2, (least.Z + most.Z) / 2);
        bool near = least.Y < ground + 1.1f;
        float step = near || normal.Y > .6f ? Fine * .5f : Cell * .5f;
        float longest = Max(Vector3.Distance(a, b), Max(Vector3.Distance(b, c), Vector3.Distance(c, a)));
        int n = Math.Clamp((int)MathF.Ceiling(longest / step), 1, 400);
        // Slivers of wire and string stop a bird but don't seat one.
        bool seat = hard && normal.Y > .7f && area > .004f;
        for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n - i; j++)
            {
                var p = a + (b - a) * ((float)i / n) + (c - a) * ((float)j / n);
                int box = Box(p);
                if (box >= 0 && p.Y > ground + .12f) _clear[box] = 0;
                int tile = Tile(p.X, p.Z);
                if (tile < 0) continue;
                if (near && p.Y > ground + .03f && p.Y < ground + 1.1f) _low[tile] = true;
                if (p.Y > _top[tile]) (_top[tile], _roof[tile]) = (p.Y, (p, normal, seat));
            }
    }

    /// <summary>Takes in a small thing by its middle, such as one orange of a heap.</summary>
    public void Add(Vector3 at)
    {
        float ground = _floor(at.X, at.Z);
        if (at.Y < ground + .01f) return;
        if (Box(at) is >= 0 and var box && at.Y > ground + .12f) _clear[box] = 0;
        if (Tile(at.X, at.Z) is >= 0 and var tile && at.Y < ground + 1.1f) _low[tile] = true;
    }

    /// <summary>Houses and walls can come as heights instead: how many half-metre squares there are each way, and the
    /// middle of one.</summary>
    public const int Squares = W;
    public static float Square(int i) => (i + .5f) * Cell - Reach;

    /// <summary>Takes in how high whatever stands on one square reaches: in the way of a bird, and nothing to sit on.</summary>
    public void Raise(int i, int j, float top)
    {
        float x = Square(i), z = Square(j), ground = _floor(x, z);
        if (top < ground + .1f) return;
        for (int k = 0; k < H && _base + k * Cell < top; k++) _clear[(k * W + j) * W + i] = 0;
        for (float dx = -.2f; dx < .21f; dx += .1f)
            for (float dz = -.2f; dz < .21f; dz += .1f)
            {
                int tile = Tile(x + dx, z + dz);
                _low[tile] = true;
                if (top > _top[tile]) (_top[tile], _roof[tile]) = (top, (new(x + dx, top, z + dz), Vector3.UnitY, false));
            }
    }

    /// <summary>Works out rooms, perches and ways once every triangle is in. Slow: meant for another thread.</summary>
    public void Finish(IEnumerable<Vector3> sites, Func<float, float, bool> paved, Random random)
    {
        for (int i = 0; i < _low.Length; i++)
        {
            float x = (i % N + .5f) * Fine - Reach, z = (i / N + .5f) * Fine - Reach;
            _low[i] |= !paved(x, z);
        }
        var wanted = new List<Vector3>(sites);
        Wall(wanted);
        Spread(_room, i => _low[i] ? 0 : 99);
        Clearance();
        float high = 0;
        for (int i = 0; i < _top.Length; i++)
        {
            float x = (i % N + .5f) * Fine - Reach, z = (i / N + .5f) * Fine - Reach;
            if (x * x + z * z < 15 * 15) high = Max(high, _top[i]);
        }
        Wheel = Min(high + 1.6f, _base + Ceiling - 3);
        FindPerches(random);
        _sky = Field(i => i / (W * W) >= (int)((Wheel - 1.5f - _base) / Cell) && _clear[i] > 2);
        foreach (var site in wanted)
        {
            var at = Settle(site);
            Sites.Add(at);
            _ways.Add(Field(i => Vector3.DistanceSquared(Middle(i), at + Vector3.UnitY * .8f) < 1.1f && _clear[i] > 0));
        }
    }

    // Paving that can't be walked to from any site is the inside of a house or a plinth.
    private void Wall(List<Vector3> sites)
    {
        var seen = new bool[_low.Length];
        var queue = new Queue<int>();
        foreach (var site in sites)
        {
            int near = -1;
            float best = 9;
            for (int i = 0; i < _low.Length; i++)
            {
                float x = (i % N + .5f) * Fine - Reach - site.X, z = (i / N + .5f) * Fine - Reach - site.Z, d = x * x + z * z;
                if (!_low[i] && d < best) (near, best) = (i, d);
            }
            if (near < 0 || seen[near]) continue;
            seen[near] = true;
            queue.Enqueue(near);
        }
        while (queue.TryDequeue(out int i))
        {
            int x = i % N, z = i / N;
            foreach (var (dx, dz) in stackalloc[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int u = x + dx, v = z + dz, j = v * N + u;
                if (u < 0 || v < 0 || u >= N || v >= N || seen[j] || _low[j]) continue;
                seen[j] = true;
                queue.Enqueue(j);
            }
        }
        for (int i = 0; i < _low.Length; i++) _low[i] |= !seen[i];
    }

    // The roomiest paving near where somebody wants a site.
    private Vector3 Settle(Vector3 want)
    {
        var best = want;
        float most = -9;
        for (float x = -2; x <= 2; x += .25f)
            for (float z = -2; z <= 2; z += .25f)
            {
                float good = Min(Room(want.X + x, want.Z + z), 1.6f) - .16f * Sqrt(x * x + z * z);
                if (good <= most) continue;
                most = good;
                best = new(want.X + x, 0, want.Z + z);
            }
        return best with { Y = _floor(best.X, best.Z) };
    }

    // Metres from each paving tile to the nearest thing in the way.
    private static void Spread(float[] room, Func<int, float> start)
    {
        var queue = new PriorityQueue<int, float>();
        for (int i = 0; i < room.Length; i++) if ((room[i] = start(i)) == 0) queue.Enqueue(i, 0);
        while (queue.TryDequeue(out int i, out float d))
        {
            if (d > room[i]) continue;
            int x = i % N, z = i / N;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int u = x + dx, v = z + dz;
                    if (u < 0 || v < 0 || u >= N || v >= N) continue;
                    float next = d + Fine * Sqrt(dx * dx + dz * dz);
                    if (next < room[v * N + u]) queue.Enqueue(v * N + u, room[v * N + u] = next);
                }
        }
    }

    // How many half metres each piece of air is from anything solid.
    private void Clearance()
    {
        var queue = new Queue<int>();
        for (int i = 0; i < _clear.Length; i++)
        {
            var p = Middle(i);
            if (p.Y < _floor(p.X, p.Z)) _clear[i] = 0;
            if (_clear[i] == 0) queue.Enqueue(i);
        }
        while (queue.TryDequeue(out int i))
        {
            if (_clear[i] >= 8) continue;
            foreach (int j in Around(i)) if (_clear[j] > _clear[i] + 1) { _clear[j] = (byte)(_clear[i] + 1); queue.Enqueue(j); }
        }
    }

    private static IEnumerable<int> Around(int i)
    {
        int x = i % W, z = i / W % W, y = i / (W * W);
        if (x > 0) yield return i - 1;
        if (x < W - 1) yield return i + 1;
        if (z > 0) yield return i - W;
        if (z < W - 1) yield return i + W;
        if (y > 0) yield return i - W * W;
        if (y < H - 1) yield return i + W * W;
    }

    private Vector3 Middle(int i) => new((i % W + .5f) * Cell - Reach, _base + (i / (W * W) + .5f) * Cell, (i / W % W + .5f) * Cell - Reach);

    /// <summary>The cost of flying from every piece of air to the nearest of the goals.</summary>
    private float[] Field(Func<int, bool> goal)
    {
        var cost = new float[_clear.Length];
        Array.Fill(cost, Shut);
        var queue = new PriorityQueue<int, float>();
        for (int i = 0; i < cost.Length; i++) if (goal(i)) queue.Enqueue(i, cost[i] = 0);
        while (queue.TryDequeue(out int i, out float d))
        {
            if (d > cost[i]) continue;
            int x = i % W, z = i / W % W, y = i / (W * W);
            for (int dy = -1; dy <= 1; dy++)
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int u = x + dx, v = z + dz, w = y + dy;
                        if (u < 0 || v < 0 || w < 0 || u >= W || v >= W || w >= H) continue;
                        int j = (w * W + v) * W + u;
                        byte clear = _clear[j];
                        if (clear == 0) continue;
                        // Close to things is dear, so that ways keep to the middle of a gap.
                        float next = d + Cell * Sqrt(dx * dx + dy * dy + dz * dz) * (clear == 1 ? 5 : clear == 2 ? 1.8f : 1);
                        if (next < cost[j]) queue.Enqueue(j, cost[j] = next);
                    }
        }
        return cost;
    }

    private void FindPerches(Random random)
    {
        var found = new List<Perch>();
        for (int j = 3; j < N - 3; j++)
            for (int i = 3; i < N - 3; i++)
            {
                var (at, up, hard) = _roof[j * N + i];
                float floor = _floor(at.X, at.Z);
                if (!hard || at.Y < floor + _perch || at.Y > Wheel - 1 || at.X * at.X + at.Z * at.Z > 17 * 17) continue;
                // An edge: the way out over the drop.
                var drop = Vector3.Zero;
                bool flush = true;
                for (int dz = -3; dz <= 3; dz++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        float fall = at.Y - _top[(j + dz) * N + i + dx];
                        if (fall > 1.2f) drop += Vector3.Normalize(new(dx, 0, dz));
                        // Tail and wings need air behind and beside.
                        if (Math.Abs(dx) <= 1 && Math.Abs(dz) <= 1 && fall < (dx == 0 || dz == 0 ? -.19f : -.27f)) flush = false;
                    }
                if (!flush || drop.Length() < 3 || drop.Length() > 24) continue;
                drop = Vector3.Normalize(drop);
                if (Vector3.Dot(drop, Vector3.Normalize(new Vector3(1.6f, 0, 3) - at with { Y = 0 })) < .1f && at.Length() > 6) continue;
                found.Add(new(at, up, Atan2(drop.X, drop.Z)));
            }
        for (int i = found.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (found[i], found[j]) = (found[j], found[i]);
        }
        foreach (var p in found)
        {
            if (Perches.Count == 150) break;
            if (!Perches.Exists(q => Vector3.DistanceSquared(p.At, q.At) < .3f * .3f)) Perches.Add(p);
        }
    }

    /// <summary>Metres of free paving round a point.</summary>
    public float Room(float x, float z) => Tile(x, z) is >= 0 and var i ? _room[i] : 0;

    /// <summary>The way to more room, for keeping off things on the ground.</summary>
    public Vector3 Away(float x, float z) => new(Room(x + Fine, z) - Room(x - Fine, z), 0, Room(x, z + Fine) - Room(x, z - Fine));

    /// <summary>Half metres from here to anything solid, eased between the middles of the boxes.</summary>
    public float Clear(Vector3 p) => Ease3(p, i => _clear[i], 9);

    /// <summary>Whether a straight or curved way through these points is open air.</summary>
    public bool Open(Vector3 p) => Box(p) is var i && (i < 0 || _clear[i] > 0);

    private float Ease3(Vector3 p, Func<int, float> read, float outside)
    {
        var q = new Vector3((p.X + Reach) / Cell - .5f, (p.Y - _base) / Cell - .5f, (p.Z + Reach) / Cell - .5f);
        int x = (int)MathF.Floor(q.X), y = (int)MathF.Floor(q.Y), z = (int)MathF.Floor(q.Z);
        float fx = q.X - x, fy = q.Y - y, fz = q.Z - z, sum = 0;
        for (int k = 0; k < 8; k++)
        {
            int u = x + (k & 1), v = z + (k >> 1 & 1), w = y + (k >> 2);
            float share = ((k & 1) == 1 ? fx : 1 - fx) * ((k >> 1 & 1) == 1 ? fz : 1 - fz) * (k >> 2 == 1 ? fy : 1 - fy);
            sum += share * (u < 0 || v < 0 || w < 0 || u >= W || v >= W || w >= H ? outside : read((w * W + v) * W + u));
        }
        return sum;
    }

    /// <summary>Which way opens up from here.</summary>
    public Vector3 Shy(Vector3 p)
    {
        const float e = Cell * .8f;
        return new(Clear(p + Vector3.UnitX * e) - Clear(p - Vector3.UnitX * e), Clear(p + Vector3.UnitY * e) - Clear(p - Vector3.UnitY * e), Clear(p + Vector3.UnitZ * e) - Clear(p - Vector3.UnitZ * e));
    }

    /// <summary>The way to fly from here to a site, or up over the roofs at -1.</summary>
    public Vector3 Way(Vector3 p, int site)
    {
        var field = site < 0 ? _sky : _ways[site];
        int x = (int)MathF.Floor((p.X + Reach) / Cell), z = (int)MathF.Floor((p.Z + Reach) / Cell), y = (int)MathF.Floor((p.Y - _base) / Cell);
        // Towards the cheapest air near by, each weighed by how much it saves.
        float here = Shut;
        for (int pass = 0; pass < 2; pass++)
        {
            var way = Vector3.Zero;
            for (int dy = -2; dy <= 2; dy++)
                for (int dz = -2; dz <= 2; dz++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int u = x + dx, v = z + dz, w = y + dy;
                        if (u < 0 || v < 0 || w < 0 || u >= W || v >= W || w >= H) continue;
                        float cost = field[(w * W + v) * W + u];
                        if (pass == 0) here = Min(here, cost + 3 * Vector3.Distance(Middle((w * W + v) * W + u), p));
                        else if (cost < here && cost < Shut)
                        {
                            var to = Middle((w * W + v) * W + u) - p;
                            float save = here - cost, far = to.Length() + .1f;
                            way += to / far * (save * save / far);
                        }
                    }
            if (pass == 1 && way.LengthSquared() > 1e-8f) return Vector3.Normalize(way);
        }
        return Vector3.UnitY;
    }
}
