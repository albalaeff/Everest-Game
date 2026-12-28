using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>Somebody to keep clear of: where they are, how fast they go, and how near to their middle one's own may come.</summary>
internal readonly record struct Other(Vector2 At, Vector2 Going, float Room);

/// <summary>How far one bears off from the way one wants to go, to the left, and how much of the pace one keeps.</summary>
internal readonly record struct Veer(float Turn, float Share)
{
    internal static readonly Veer None = new(0, 1);
}

/// <summary>How people afoot find their way among each other. A few ways of going on are weighed up: each is followed into
/// the next seconds, against where everybody else is going by then. What counts is the time left until two would meet, more
/// than how near they are, as with real people (Karamouzas, Skinner and Guy, 2014): they turn a little early rather than
/// much late, and slow down where turning won't do.</summary>
internal static class Stroll
{
    /// <summary>How many seconds ahead a meeting counts, and how much longer than wide the space is that one keeps before one's
    /// feet: there is a stride in it.</summary>
    internal const float Horizon = 3.2f, Long = 1.7f;

    private static readonly float[] Turns = [0, .1f, -.1f, .22f, -.22f, .38f, -.38f, .6f, -.6f, .9f, -.9f, 1.25f, -1.25f, 1.6f, -1.6f, 2.2f, -2.2f];
    private static readonly float[] Shares = [1, .8f, .55f, .28f, 0];

    /// <summary>The way on for one who would go at <paramref name="want"/> and has gone at <paramref name="kept"/> until now.
    /// <paramref name="shut"/> says what a place costs in half a second and in one: the edge of the path, a wall. Whoever has been
    /// <paramref name="held"/> up, 1 after some seconds and more later on, goes a longer way round, a step back if need be, and
    /// makes do with less room.</summary>
    internal static Veer Choose(Vector2 at, Vector2 want, Veer kept, IReadOnlyList<Other> others, Func<Vector2, float>? shut = null, float held = 0)
    {
        float pace = want.Length();
        if (pace < .05f) return Veer.None;
        var way = want / pace;
        var left = Body.LeftOf(way);
        var best = Veer.None;
        float least = float.MaxValue, eager = MathF.Min(held, 1), bother = .75f * (1 - .55f * eager), room = 1 - .2f * eager;
        foreach (float share in Shares)
            foreach (float turn in Turns)
            {
                // Right across one's way, or back, only when there is no other.
                if (share == 0 && turn != 0 || MathF.Abs(turn) > (held < .2f ? 1 : held < 1.2f ? 2 : 3)) break;
                var (sin, cos) = MathF.SinCos(turn);
                var go = (way * cos + left * sin) * (pace * share);
                float cost = (1.15f + held) * (1 - share) + bother * MathF.Abs(turn) + .35f * MathF.Abs(turn - kept.Turn) + .3f * MathF.Abs(share - kept.Share);
                // Out round somebody on the left, as the traffic does.
                if (turn < 0) cost += .035f;
                if (shut is not null) cost += shut(at + go * .5f) + shut(at + go);
                for (int i = 0; i < others.Count && cost < least; i++) cost += Meets(at, go, way, left, others[i], room);
                if (cost < least) (least, best) = (cost, new(turn, share));
            }
        return best;
    }

    // What meeting somebody costs, for one who goes that way: the more the sooner it comes to it.
    private static float Meets(Vector2 at, Vector2 go, Vector2 way, Vector2 left, in Other o, float less)
    {
        float room = o.Room * less;
        Vector2 to = o.At - at, by = go - o.Going;
        // Seen along the way one goes, whose length counts for less than its width.
        Vector2 p = new(Vector2.Dot(to, way) / Long, Vector2.Dot(to, left)), v = new(Vector2.Dot(by, way) / Long, Vector2.Dot(by, left));
        float far = p.Length(), nearer = Vector2.Dot(p, v);
        if (nearer <= 0) return 0;
        // In each other's space already: the faster it leads further in, the worse.
        if (far < room) return 4.5f * nearer / MathF.Max(far, .05f);
        float speed = v.LengthSquared(), square = p.LengthSquared(), miss = square - nearer * nearer / speed;
        float soon = nearer / speed;
        if (miss < room * room)
        {
            float touch = (nearer - MathF.Sqrt(nearer * nearer - speed * (square - room * room))) / speed;
            if (touch >= Horizon) return 0;
            float time = 1 - touch / Horizon;
            return .25f + 2.6f * time * time;
        }
        // Past each other, but nearer than one likes.
        const float Ease = .22f;
        float space = MathF.Sqrt(miss) - room;
        return space < Ease && soon < Horizon ? .22f * (1 - space / Ease) * (1 - soon / Horizon) : 0;
    }
}
