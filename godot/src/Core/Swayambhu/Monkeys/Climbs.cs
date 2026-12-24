using System;
using System.Collections.Generic;
using System.Numerics;
using static Everest.Core.Swayambhu.Monkeys.Turns;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>Finds where a macaque can get from one island of ground to another: a hop off a step, a climb up a wall with a
/// lip, a leap over a gap. It looks out from every edge of the ground, as the animal would.</summary>
public sealed class Climbs(Ground ground, Solids solids)
{
    /// <summary>What a grown macaque can do, in metres: clear up onto, down from, and across.</summary>
    public float Up = 1.15f, Down = 2.6f, Across = 3.1f, Wall = 11;
    private const float Every = .8f, Body = .30f;
    private readonly Dictionary<(int, int, int, int, int), float> _best = [];
    public int Hops { get; private set; }
    public int Walls { get; private set; }

    /// <summary>Joins the islands. Where says which places matter; nothing is looked for elsewhere.</summary>
    public void Build(Func<Vector3, bool>? where = null)
    {
        int count = ground.Patches.Count;
        for (int i = 0; i < count; i++)
        {
            var p = ground.Patches[i];
            for (int k = 0; k < p.Beyond.Length; k++)
            {
                if (p.Beyond[k] >= 0) continue;
                Vector3 a = p.Corners[k], b = p.Corners[(k + 1) % p.Corners.Length], along = b - a;
                float length = along.Length();
                if (length < .12f) continue;
                along /= length;
                var level = new Vector3(along.X, 0, along.Z);
                if (level.LengthSquared() < .02f) continue;
                level = Vector3.Normalize(level);
                var way = new Vector3(level.Z, 0, -level.X);
                if (Vector3.Dot(way, p.Middle - (a + b) / 2) > 0) way = -way;
                int n = Math.Max(1, (int)MathF.Round(length / Every));
                for (int s = 0; s < n; s++)
                {
                    var at = a + along * (length * (s + .5f) / n);
                    if (where is null || where(at)) Look(i, at, way);
                }
            }
        }
    }

    private bool Better(int from, int to, Vector3 at, float cost)
    {
        // One way in every metre and a half between the same two islands.
        var key = (ground.Patches[from].Island, ground.Patches[to].Island, (int)MathF.Floor(at.X / 1.5f), (int)MathF.Floor(at.Z / 1.5f), (int)MathF.Floor(at.Y / 2));
        if (_best.TryGetValue(key, out float old) && old <= cost) return false;
        _best[key] = cost;
        return true;
    }

    private void Look(int from, Vector3 edge, Vector3 way)
    {
        // Onto the ground itself: the navmesh's edges lie a little above or below it.
        if (!solids.Find(edge - way * .08f, Vector3.UnitY, .35f, .35f, out var here, out _)) here = edge;
        var island = ground.Patches[from].Island;
        // Straight down the outside.
        bool open = solids.Clear(here + Vector3.UnitY * .22f, here + Vector3.UnitY * .22f + way * .42f);
        if (open)
        {
            foreach (float outside in (ReadOnlySpan<float>)[.22f, .45f, .9f])
            {
                var over = here + way * outside + Vector3.UnitY * .3f;
                if (!solids.Ray(over, -Vector3.UnitY, Wall + .3f, out float far, out var normal) || normal.Y < .6f) continue;
                var foot = over - Vector3.UnitY * far;
                float drop = here.Y - foot.Y;
                int to = ground.Find(foot, out var on, .45f, .4f);
                if (to < 0) continue;
                if (drop < .06f)
                {
                    // A seam between two pieces of the same floor.
                    if (ground.Patches[to].Island != island && MathF.Abs(drop) < .3f && Better(from, to, here, .1f)) ground.Join(from, to, [new(here, Vector3.UnitY, By.Walk), new(on, Vector3.UnitY, By.Walk)], .1f, .1f);
                    break;
                }
                if (ground.Patches[to].Island == island && drop < .45f) break;
                if (drop < Up + .1f)
                {
                    if (Better(from, to, here, drop)) Hop(from, here, to, on, drop);
                    break;
                }
                if (Trace(here, way, foot, out var knots))
                {
                    float cost = drop * 1.5f + 1;
                    if (Better(from, to, here, cost))
                    {
                        Walls++;
                        ground.Join(to, from, knots, cost, drop < Down ? drop * .8f + 1 : cost * 1.1f);
                    }
                    break;
                }
                if (drop < Down && Better(from, to, here, drop + 4) && Free(here, on))
                {
                    Hops++;
                    ground.Join(from, to, [new(here, Vector3.UnitY, By.Walk), new(on, Vector3.UnitY, By.Hop)], drop + 1);
                }
                break;
            }
        }
        if (!open) return;
        // Across a gap to anything it can land on.
        for (float d = .8f; d <= Across; d += .35f)
        {
            var over = here + way * d + Vector3.UnitY * 1.0f;
            if (!solids.Ray(over, -Vector3.UnitY, 3.2f, out float far, out var normal) || normal.Y < .62f) continue;
            float rise = 1.0f - far;
            // The further, the less it can gain.
            if (rise > .9f - d * .22f || rise < -2.2f) continue;
            var land = over - Vector3.UnitY * far;
            int to = ground.Find(land + way * .12f, out var on, .3f, .3f);
            if (to < 0) continue;
            int other = ground.Patches[to].Island;
            if (other == island) { if (rise > -.3f && d < 1.2f) return; continue; }
            float cost = d * 1.4f + MathF.Abs(rise) + 1.2f;
            if (Free(here, on) && Better(from, to, here, cost)) Hop(from, here, to, on, cost);
            return;
        }
    }

    private void Hop(int from, Vector3 a, int to, Vector3 b, float cost)
    {
        Hops++;
        ground.Join(from, to, [new(a, Vector3.UnitY, By.Walk), new(b, Vector3.UnitY, By.Hop)], cost + .4f, cost + .6f);
    }

    /// <summary>Whether a leap's arc is clear of everything.</summary>
    private bool Free(Vector3 a, Vector3 b)
    {
        var arc = Leap.Between(a, b);
        var last = a + Vector3.UnitY * .2f;
        for (int i = 1; i <= 6; i++)
        {
            var next = arc.At(arc.Time * i / 6) + Vector3.UnitY * .2f;
            if (!solids.Clear(last, next)) return false;
            last = next;
        }
        return true;
    }

    /// <summary>Feels its way up a wall from its foot to its lip. False where it overhangs or there is nothing to hold.</summary>
    private bool Trace(Vector3 top, Vector3 way, Vector3 foot, out Knot[] knots)
    {
        knots = [];
        const float Step = .16f;
        float height = top.Y - foot.Y, before = float.NaN;
        var points = new List<(Vector3 At, Vector3 Up)>();
        for (float y = .12f; y < height - .02f; y += Step)
        {
            var from = new Vector3(top.X, foot.Y + y, top.Z) + way * 1.5f;
            if (!solids.Ray(from, -way, 2.3f, out float far, out var normal)) return false;
            // Nothing in the way out there, no deep recess, no ledge it would have to swing out over.
            float outside = 1.5f - far;
            if (outside > 1.35f || normal.Y < -.35f) return false;
            if (!float.IsNaN(before) && outside - before > .20f) return false;
            before = outside;
            points.Add((from - way * far, Unit(normal with { Y = Clamp(normal.Y, -.1f, .8f) }, way)));
        }
        if (points.Count < 3) return false;
        // A run up to the wall, the wall, and over the lip.
        var line = new List<(Vector3 At, Vector3 Up)> { (new Vector3(points[0].At.X, foot.Y, points[0].At.Z) + way * .42f, Vector3.UnitY), (new Vector3(points[0].At.X, foot.Y, points[0].At.Z) + way * .10f, Vector3.UnitY) };
        line.AddRange(points);
        line.Add((top + way * .02f, Vector3.UnitY));
        line.Add((top - way * .34f, Vector3.UnitY));
        // Smoothed over a body's length, so that the body bends round the corners.
        var fine = new List<(Vector3 At, Vector3 Up)>();
        for (int i = 0; i + 1 < line.Count; i++)
        {
            int n = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(line[i].At, line[i + 1].At) / .08f));
            for (int k = 0; k < n; k++) fine.Add((Vector3.Lerp(line[i].At, line[i + 1].At, k / (float)n), Vector3.Lerp(line[i].Up, line[i + 1].Up, k / (float)n)));
        }
        fine.Add(line[^1]);
        var made = new List<Knot>();
        for (int i = 0; i < fine.Count; i += i + 2 < fine.Count ? 2 : 1)
        {
            Vector3 at = Vector3.Zero, up = Vector3.Zero;
            int reach = Math.Min(3, Math.Min(i, fine.Count - 1 - i));
            for (int k = i - reach; k <= i + reach; k++) (at, up) = (at + fine[k].At, up + fine[k].Up);
            made.Add(new(at / (2 * reach + 1), Unit(up, Vector3.UnitY), made.Count == 0 ? By.Walk : By.Climb));
            if (i == fine.Count - 1) break;
        }
        knots = [.. made];
        return true;
    }

    /// <summary>A trunk with a bough to sit on, as a patch of its own. Returns the patch.</summary>
    public int Bough(Vector3[] trunk, float radius, Vector3 seat, Vector3 out_)
    {
        var side = Vector3.Normalize(Vector3.Cross(out_, Vector3.UnitY)) * .05f;
        var along = out_ * .35f;
        int patch = ground.Patches.Count;
        ground.Add([seat - along - side, seat + along - side, seat + along + side, seat - along + side], [[0, 1, 2, 3]]);
        // Up the side of the trunk that the bough grows from, turned a little away from it.
        var face = Vector3.Normalize(new Vector3(out_.X, 0, out_.Z));
        var knots = new List<Knot>();
        float foot = trunk[0].Y;
        for (int i = 0; i + 1 < trunk.Length; i++)
        {
            float length = Vector3.Distance(trunk[i], trunk[i + 1]);
            for (float s = 0; s < length; s += .2f)
            {
                var at = Vector3.Lerp(trunk[i], trunk[i + 1], s / length);
                if (at.Y > seat.Y - .15f) break;
                knots.Add(new(at + face * (radius + .01f), face, By.Climb));
            }
        }
        if (knots.Count < 3) return -1;
        var ground0 = trunk[0] + face * (radius + .45f);
        if (!solids.Find(ground0, Vector3.UnitY, 1.2f, 2.5f, out var start, out _)) return -1;
        int from = ground.Find(start, out var on, .8f, .6f);
        if (from < 0) return -1;
        knots.RemoveAll(k => k.At.Y < on.Y + .15f);
        knots.Insert(0, new(on, Vector3.UnitY, By.Walk));
        knots.Add(new(Vector3.Lerp(knots[^1].At, seat, .5f) + Vector3.UnitY * .04f, Unit(face + Vector3.UnitY, face), By.Climb));
        knots.Add(new(seat, Vector3.UnitY, By.Climb));
        float cost = (seat.Y - on.Y) * 1.4f + 1;
        ground.Join(from, patch, [.. knots], cost, cost);
        return patch;
    }
}

/// <summary>A leap: a throw that ends where it should.</summary>
public readonly record struct Leap(Vector3 From, Vector3 Speed, float Time)
{
    public const float Pull = 9.8f;

    public static Leap Between(Vector3 a, Vector3 b, float least = 0)
    {
        float up = b.Y - a.Y, flat = MathF.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
        float top = MathF.Max(least, MathF.Max(0, up) + .06f + .09f * flat);
        float time = MathF.Sqrt(2 * top / Pull) + MathF.Sqrt(2 * (top - up) / Pull);
        return new(a, new((b.X - a.X) / time, MathF.Sqrt(2 * Pull * top), (b.Z - a.Z) / time), time);
    }

    public Vector3 At(float t) => From + Speed * t + new Vector3(0, -Pull * t * t / 2, 0);
    public Vector3 Going(float t) => Speed + new Vector3(0, -Pull * t, 0);
}
