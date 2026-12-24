using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Where Asan's feet and wheels can go: a half-metre grid of the paved lanes, less every
/// wall, stall and pillar, and one field of walking distances for each place worth going to.</summary>
internal sealed class Ways
{
    private const float Cell = .5f;
    private const int W = 290, H = 290;
    private static readonly Vector3 Corner = Ason + P(-80, -68);
    // The lanes run on past Asan's own houses into the city's streets.
    private static readonly (Vector3 A, Vector3 B, float Half)[] Beyond =
    [
        (P(.75f, -44), P(1.05f, -64), 3), (P(22, 0), P(60, -.4f), 3), (P(-38, -20.7f), P(-60, -32.8f), 2.7f), (P(-47, 40.6f), P(-68, 58.7f), 3)
    ];
    internal static readonly Vector3[] Gates =
        [P(1, -62), P(58, -.4f), P(25.8f, -16.2f), P(20.4f, 27.2f), P(-66, 57), P(-57.5f, -31.4f)];

    private readonly int[] _name = new int[W * H];
    private readonly List<int> _cells = [];
    private readonly bool[] _shut;
    private readonly float[] _room;
    private readonly float[] _floor;
    private readonly float[] _busy;
    private static readonly (int X, int Z, float D)[] Steps =
        [(1, 0, 1), (-1, 0, 1), (0, 1, 1), (0, -1, 1), (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f)];

    internal Ways(RoadGrade grade, PhysicsDirectSpaceState3D space)
    {
        Array.Fill(_name, -1);
        bool Open(Vector3 world)
        {
            if (Plan.Paving(world) < -.05f) return true;
            var p = world - Ason;
            foreach (var (a, b, half) in Beyond) if (Geometry3D.GetClosestPointToSegment(p, a, b).DistanceTo(p) < half) return true;
            return false;
        }
        for (int i = 0; i < W * H; i++)
            if (Open(Centre(i))) { _name[i] = _cells.Count; _cells.Add(i); }
        int n = _cells.Count;
        _shut = new bool[n];
        _room = new float[n];
        _floor = new float[n];
        _busy = new float[n];
        using var body = new CylinderShape3D { Radius = .24f, Height = 1 };
        using var query = new PhysicsShapeQueryParameters3D { Shape = body, CollisionMask = 1 };
        for (int k = 0; k < n; k++)
        {
            var p = Centre(_cells[k]);
            _floor[k] = grade.Height(p);
            query.Transform = new(Basis.Identity, p + Vector3.Up * (_floor[k] + .85f));
            _shut[k] = space.IntersectShape(query, 1).Count > 0;
        }
        foreach (var (centre, half, yaw) in Plan.Solids)
        {
            var back = new Basis(Vector3.Up, -yaw);
            float r = half.Length() + .7f;
            for (float x = -r; x <= r; x += Cell)
                for (float z = -r; z <= r; z += Cell)
                {
                    int k = Name(centre + P(x, z));
                    if (k < 0) continue;
                    var d = back * (Centre(_cells[k]) - centre);
                    if (Abs(d.X) < half.X + .2f && Abs(d.Z) < half.Y + .2f) _shut[k] = true;
                }
        }
        // Metres to the nearest obstacle, for keeping off walls and for wheels.
        var queue = new PriorityQueue<int, float>();
        for (int k = 0; k < n; k++)
        {
            _room[k] = 99;
            bool edge = _shut[k];
            foreach (var (x, z, _) in Steps) edge |= Next(k, x, z) < 0;
            if (edge) { _room[k] = _shut[k] ? 0 : Cell * .5f; queue.Enqueue(k, _room[k]); }
        }
        while (queue.TryDequeue(out int k, out float d))
        {
            if (d > _room[k]) continue;
            foreach (var (x, z, s) in Steps)
            {
                int j = Next(k, x, z);
                if (j < 0 || _room[j] <= d + s * Cell) continue;
                queue.Enqueue(j, _room[j] = d + s * Cell);
            }
        }
    }

    internal int Count => _cells.Count;

    private static Vector3 Centre(int i) => Corner + P((i % W + .5f) * Cell, (i / W + .5f) * Cell);

    internal int Name(Vector3 world)
    {
        int x = (int)Math.Floor((world.X - Corner.X) / Cell), z = (int)Math.Floor((world.Z - Corner.Z) / Cell);
        return x < 0 || z < 0 || x >= W || z >= H ? -1 : _name[z * W + x];
    }

    private int Next(int k, int dx, int dz)
    {
        int i = _cells[k], x = i % W + dx, z = i / W + dz;
        return x < 0 || z < 0 || x >= W || z >= H ? -1 : _name[z * W + x];
    }

    internal bool Free(Vector3 p, float room = 0)
    {
        int k = Name(p);
        return k >= 0 && !_shut[k] && _room[k] >= room;
    }

    internal float Room(Vector3 p) => Name(p) is >= 0 and var k ? _room[k] : 0;

    /// <summary>The ground's height, eased between the middles of the cells.</summary>
    internal float Floor(Vector3 p, float otherwise)
    {
        float x = (p.X - Corner.X) / Cell - .5f, z = (p.Z - Corner.Z) / Cell - .5f, sum = 0, all = 0;
        int x0 = (int)MathF.Floor(x), z0 = (int)MathF.Floor(z);
        for (int i = 0; i < 4; i++)
        {
            int cx = x0 + (i & 1), cz = z0 + (i >> 1);
            if (cx < 0 || cz < 0 || cx >= W || cz >= H || _name[cz * W + cx] is not (>= 0 and var k)) continue;
            float share = (1 - Abs(x - cx)) * (1 - Abs(z - cz)) + 1e-4f;
            (sum, all) = (sum + _floor[k] * share, all + share);
        }
        return all > 0 ? sum / all : otherwise;
    }

    /// <summary>Walking cost from every cell to a place. Obstacles are dear, not closed, close to the place itself.</summary>
    internal ushort[] Field(Vector3 to, bool wheels)
    {
        var cost = new float[Count];
        Array.Fill(cost, 60000f);
        var queue = new PriorityQueue<int, float>();
        int from = Name(to);
        for (float r = 0; from < 0 && r < 3; r += .5f)
            for (float a = 0; a < Tau && from < 0; a += .4f) from = Name(to + P(Sin(a) * r, Cos(a) * r));
        if (from < 0) return [];
        queue.Enqueue(from, cost[from] = 0);
        while (queue.TryDequeue(out int k, out float d))
        {
            if (d > cost[k]) continue;
            foreach (var (x, z, s) in Steps)
            {
                int j = Next(k, x, z);
                if (j < 0) continue;
                float step = s;
                if (wheels) step *= (_room[j] < .55f ? 40 : 1 + 6 * Max(0, 1.4f - _room[j])) + _busy[j];
                else if (_shut[j]) step *= Centre(_cells[j]).DistanceSquaredTo(to with { Y = Corner.Y }) < 4 ? 8 : 400;
                else step *= 1 + 4 * Max(0, .9f - _room[j]);
                if (cost[j] <= d + step) continue;
                queue.Enqueue(j, cost[j] = d + step);
            }
        }
        var field = new ushort[Count];
        for (int k = 0; k < Count; k++) field[k] = (ushort)Min(65000, cost[k] * 16);
        return field;
    }

    /// <summary>How far away a field's place is from a point, in metres of open lane.</summary>
    internal float Far(ushort[] field, Vector3 p) => Name(p) is >= 0 and var k ? field[k] * Cell / 16 : 9999;

    /// <summary>A point a few cells further down a field, no further than one can walk straight to.</summary>
    internal Vector3 Down(ushort[] field, Vector3 p, int cells)
    {
        int k = Name(p);
        if (k < 0)
        {
            // Pushed off the paving: back to the nearest flag.
            float best = 1e9f;
            for (float a = 0; a < Tau; a += .5f)
                for (float r = .5f; r < 3; r += .5f)
                    if (Name(p + P(Sin(a) * r, Cos(a) * r)) is >= 0 and var c && r < best) (best, k) = (r, c);
            if (k < 0) return Ason;
        }
        bool clear = !_shut[k];
        for (int s = 0; s < cells; s++)
        {
            int best = k;
            foreach (var (x, z, _) in Steps)
                if (Next(k, x, z) is >= 0 and var j && field[j] < field[best]) best = j;
            if (best == k || s > 0 && clear && !Straight(p, Centre(_cells[best]))) break;
            k = best;
        }
        return Centre(_cells[k]);
    }

    private bool Straight(Vector3 a, Vector3 b)
    {
        a.Y = b.Y;
        int n = (int)(a.DistanceTo(b) / .2f);
        for (int i = 1; i < n; i++) if (!Free(a.Lerp(b, (float)i / n))) return false;
        return true;
    }

    internal static Task<ushort[][]> Fields(Ways ways, IReadOnlyList<Vector3> places, bool wheels, IReadOnlyList<Vector3>? stands = null) => Task.Run(() =>
    {
        // Riders keep clear of where people stop to buy.
        if (stands is not null)
            foreach (var p in stands)
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                        if (ways.Name(p + P(x * Cell, z * Cell)) is >= 0 and var k) ways._busy[k] = 6;
        var all = new ushort[places.Count][];
        Parallel.For(0, places.Count, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => all[i] = ways.Field(places[i], wheels));
        return all;
    });
}
