using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>Where a kite may sit: the top of a pole beside a street, along which it comes and goes.</summary>
/// <param name="along">The way the street runs.</param>
/// <param name="face">From the pole towards the middle of the street.</param>
public sealed class Pole(Vector3 at, Vector3 along, Vector3 face)
{
    public Vector3 At { get; } = at;
    internal Kite? Taken { get; set; }

    /// <summary>The heading of a bird that comes one way or the other: in from the middle of the street, or off towards it.</summary>
    internal float Heading(int way, float aside)
    {
        var to = along * way + face * aside;
        return MathF.Atan2(to.X, to.Z);
    }
}

/// <summary>The air over the city and the black kites in it. Each keeps to its own quarter.</summary>
public sealed class Airspace
{
    /// <param name="homes">The middles of the kites' quarters, at the height they like to soar at.</param>
    /// <param name="under">The height of the roof, tree, ground or water below a place.</param>
    public Airspace(IReadOnlyList<Vector3> homes, IEnumerable<Pole> perches, River river, Func<Vector3, float> under, int seed)
    {
        (River, Under, Chance) = (river, under, new(seed));
        Perches.AddRange(perches);
        for (int i = 0; i < homes.Count; i++) Kites.Add(new(this, homes[i], Chance, i * 1.7f + .37f));
    }

    public River River { get; }
    internal Func<Vector3, float> Under { get; }
    internal Random Chance { get; }
    public List<Kite> Kites { get; } = [];
    public List<Pole> Perches { get; } = [];
    public List<Vector3> People { get; } = [];
    /// <summary>1 by day, 0 at night; and how hard it rains.</summary>
    public float Day { get; set; } = 1;
    public float Rain { get; set; }
    /// <summary>Whether it is time to sit out the night or a shower.</summary>
    internal bool Roost => Day < .3f || Rain > .45f;

    public void Step(float dt)
    {
        if (dt <= 0) return;
        foreach (var kite in Kites) kite.Step(dt);
    }

    internal float Near(Vector3 at)
    {
        float best = float.MaxValue;
        foreach (var who in People) best = Math.Min(best, Vector3.Distance(who, at));
        return best;
    }

    /// <summary>A free pole that can be reached along its street, near enough to a place; the nearest of a few.</summary>
    internal (Pole Perch, int Way)? Pick(Kite who, Vector3 here, float reach, float height)
    {
        var free = Perches.Where(p => p.Taken is null && Near(p.At) > 14 && Kites.All(k => k == who || Vector3.Distance(k.At, p.At) > 12))
            .Select(p => (Perch: p, Far: Vector3.Distance(p.At with { Y = 0 }, here with { Y = 0 }))).Where(p => p.Far < reach && p.Far > 30).OrderBy(p => p.Far + Chance.NextSingle() * 40).Take(8);
        foreach (var (perch, _) in free)
            foreach (int way in new[] { 1, -1 })
                if (Clear(perch.At, perch.Heading(way, -Kite.Aslant), height)) return (perch, way);
        return null;
    }

    // Whether a bird that comes in towards a perch, heading there, has nothing in its way.
    private bool Clear(Vector3 at, float yaw, float height)
    {
        var way = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
        for (float d = 4; d < Kite.Approach + 14; d += 3)
            if (Under(at - way * d) > at.Y + Kite.Above(d) - 1.2f) return false;
        return Under(at) < at.Y + height;
    }
}
