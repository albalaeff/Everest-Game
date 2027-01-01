using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

// Somebody on their way is about to meet the player.
internal sealed partial class Press
{
    /// <summary>How long before they meet somebody begins to make room, from how far off at most, and how fast they go sideways
    /// for it, in m/s.</summary>
    internal const float Foresight = 1.9f, Outlook = 7.4f;
    private const float Sidestep = .42f;
    // From where to where a wider place is looked for, and how far from it the steps get short.
    private const float Search = .3f, Stopping = .45f;

    /// <summary>Where the player's dog is and which way it goes, if there is one with them. Nobody walks over it.</summary>
    internal (Vector2 At, Vector2 Going)? Dog;
    // As wide as it is long: it may well turn.
    private const float Hind = .27f;
    private static Body Hound((Vector2 At, Vector2 Going) dog, float later) => new(dog.At + dog.Going * later, 0, new(0, Hind));

    // Each of the two gives a little, early, to one side, and stays with that side.
    private static void Steer(Passer q, float dt, in Body you, Vector2 velocity, (Vector2 At, Vector2 Going)? dog, IReadOnlyList<Passer> near, IGround ground)
    {
        Vector2 r = q.Here - you.At, drift = default;
        float fast = q.Errand.Length(), pace = 1;
        q.Linger -= dt;
        q.Think -= dt;
        var way = fast > .1f ? q.Errand / fast : default;
        var left = Body.LeftOf(way);
        if (q.Seen >= 1 && fast > .1f && r.LengthSquared() < Outlook * Outlook)
        {
            // As if they made no more room than they have already.
            var (t, aside) = Meet(way * Vector2.Dot(q.Going, way));
            // Shoulders all but touching will do: nobody clears a street for one more passer-by.
            float wanted = new Body(default, you.Yaw, you.Build).Reach(left) + q.Home.Reach(left) + .03f;
            if (t > 0 && t < (q.Side != 0 ? Foresight * 1.5f : Foresight) && (q.Side != 0 || MathF.Abs(aside) < wanted))
            {
                if (q.Side == 0) q.Line = q.Here;
                if (q.Side == 0 || q.Think <= 0) Choose();
                float miss = wanted - aside * q.Side;
                if (miss > 0)
                {
                    float room = MathF.Min(Room(q, q.Body, left * q.Side, .3f, near, ground),
                        Room(q, q.Body with { At = q.Here + q.Going * .3f }, left * q.Side, .3f, near, ground, .3f));
                    // There in good time, not just as the two meet.
                    if (room > .06f) drift = left * (q.Side * MathF.Min(miss / MathF.Max(t - .5f, .3f), Sidestep) * Math.Clamp(room / .2f, 0, 1));
                    pace = 1 - .3f * Math.Clamp(miss / .4f, 0, 1);
                }
                // On to the wider place, and there they stay until the player is past.
                if (q.Bay is { } bay) pace = MathF.Min(pace, Math.Clamp(Vector2.Dot(bay - q.Here, way) / Stopping, 0, 1));
                // Nowhere to go: rather wait than dance from side to side.
                if (q.Lacks > .06f) pace = MathF.Min(pace, Math.Clamp((t - .35f) / 1.1f, 0, 1));
                // The near shoulder goes back as the two pass.
                if (t < .75f && MathF.Abs(aside) < wanted + .1f)
                {
                    q.AimTwist = -q.Side * MathF.Min(q.Reachable, .5f) * Math.Clamp((wanted + .1f - MathF.Abs(aside)) / .2f, 0, 1) * (Vector2.Dot(q.Going - velocity, way) > 0 ? 1 : 0);
                    q.Kept = MathF.Max(q.Kept, .12f);
                }
                q.Linger = .5f;
            }

            // In how many seconds they are closest, and how far to the left of the player that is.
            (float Time, float Aside) Meet(Vector2 going)
            {
                var v = going - velocity;
                float closing = v.LengthSquared(), time = closing > .02f ? -Vector2.Dot(r, v) / closing : -1;
                return (time, Vector2.Dot(r + v * time, left));
            }

            // People keep left here, as the traffic does, unless they are over on the other side already or somebody stands in the
            // way there. Where it is tight, they meet the player at a wider place: a doorway, or before the narrow part begins.
            void Choose()
            {
                float first = q.Side != 0 ? q.Side : MathF.Abs(aside) > .07f ? MathF.Sign(aside) : 1, best = float.MaxValue;
                int sides = q.Side != 0 ? 1 : 2;
                bool comes = Vector2.Dot(velocity, way) < -.3f;
                q.Think = .2f;
                // Whoever waits somewhere stays there until the player is past.
                if (comes && q.Bay is { } bay && Vector2.Dot(bay - q.Here, way) is > -.15f and var kept && Try(MathF.Max(0, kept), 0)) return;
                if (Try(null, 0) || !comes) return;
                float far = MathF.Max(0, Meet(way * fast).Time * fast);
                for (float on = far - Search * .5f; on > -Search; on -= Search)
                    if (Try(MathF.Max(0, on), .1f + .5f * (1 - MathF.Max(0, on) / MathF.Max(far, .1f)))) return;

                // Walking on, or standing so far on when they meet, to one side or the other. True if that will do.
                bool Try(float? on, float dear)
                {
                    for (int i = 0; i < sides; i++)
                    {
                        float side = i == 0 ? first : -first, lacks = Lacks(side, on);
                        float cost = 3 * MathF.Max(0, lacks - .03f) + dear + (i == 0 ? 0 : .1f + .5f * MathF.Abs(aside));
                        if (cost < best) (best, q.Side, q.Bay, q.Lacks) = (cost, side, on is { } stand ? q.Here + way * stand : null, lacks);
                    }
                    return q.Lacks <= .03f && best < float.MaxValue;
                }
            }

            // How much room is missing if q goes over to one side, walking on or standing so far on: when they meet, or a step or
            // two further on, where somebody else may stand.
            float Lacks(float side, float? stand)
            {
                const float step = .2f;
                var (time, off) = Meet(way * fast);
                float there = fast * time, spare = time;
                if (stand is { } on)
                {
                    time = (-Vector2.Dot(r, way) - on) / -Vector2.Dot(velocity, way);
                    (off, there, spare) = (Vector2.Dot(r - velocity * time, left), on, time - on / fast);
                }
                if (time <= 0) return stand is null ? 0 : 9;
                float miss = wanted - off * side, got = 0, tight = 0;
                if (miss > .01f) got = MathF.Min(Room(q, q.Body with { At = q.Here + way * there }, left * side, miss, near, ground, time), Sidestep * MathF.Max(0, spare));
                foreach (var other in near)
                    if (other != q && other.Busy != Busy.Walking)
                        for (float s = 0; s < time + .7f; s += step) tight = MathF.Max(tight, .05f - Then(s).From(other.Body).Gap);
                if (dog is { } hound)
                    for (float s = 0; s < time + .7f; s += step) tight = MathF.Max(tight, .05f - Then(s).From(Hound(hound, s)).Gap);
                return MathF.Max(tight, miss - got);

                // Where they are so many seconds later.
                Body Then(float s)
                {
                    float gone = stand is null ? fast * s : MathF.Min(fast * s, there);
                    float over = MathF.Min(got, Sidestep * MathF.Max(0, stand is null ? s : s - there / fast));
                    return q.Body with { At = q.Here + way * gone + left * (side * over) };
                }
            }
        }
        if (q.Linger < 0) (q.Side, q.Bay) = (0, null);
        if (fast > .1f && dog is { } low) Round(low, you);
        if (q.Side == 0 && q.Line is { } line && fast > .1f) Return(line);
        q.Drift += (drift - q.Drift) * (1 - MathF.Exp(-dt * 6));
        q.Pace += (pace - q.Pace) * (1 - MathF.Exp(-dt * 4.5f));

        // A step to the side for the dog, if they come to it before they come to the player, and not between the two. Without room
        // for that they wait before it, so near that it gets up and goes.
        void Round((Vector2 At, Vector2 Going) dog, in Body you)
        {
            Vector2 off = q.Here - dog.At, v = way * fast - dog.Going, beside = you.At - dog.At;
            float closing = v.LengthSquared(), t = closing > .02f ? -Vector2.Dot(off, v) / closing : -1, ahead = -Vector2.Dot(off, way);
            if (t is < 0 or > Foresight || q.Side != 0 && Vector2.Dot(beside, way) < -.2f) return;
            float aside = Vector2.Dot(off + v * t, left), wide = q.Home.Reach(left) + Hind, over = Vector2.Dot(beside, left);
            if (MathF.Abs(aside) >= wide) return;
            // Choose already allowed for the dog when picking a side of an oncoming player.
            // Keep that side and wait for space instead of cutting back across the player.
            float side = q.Side != 0 && Vector2.Dot(velocity, way) < -.3f ? q.Side : Way(1) <= Way(-1) ? 1 : -1;
            float miss = wide - aside * side, room = MathF.Min(miss, Room(q, q.Body, left * side, miss, near, ground));
            drift = left * (side * MathF.Min(miss / MathF.Max(t - .4f, .3f), Sidestep) * Math.Clamp(room / MathF.Min(miss, .2f), 0, 1));
            pace = MathF.Min(pace, room < miss - .02f ? Math.Clamp((ahead - .42f) / 1.1f, 0, 1) : 1 - .3f * Math.Clamp(miss / .4f, 0, 1));

            // What it costs to pass on one side.
            float Way(float side)
            {
                float miss = wide - aside * side;
                bool between = over * side is > 0 and var gap && gap < wide + q.Home.Reach(left) + .3f && MathF.Abs(Vector2.Dot(beside, way)) < .7f;
                return miss + 3 * MathF.Max(0, miss - .02f - Room(q, q.Body, left * side, miss, near, ground)) + (between ? 1 : 0);
            }
        }

        // Out of the doorway again, back to where they walked before, if the wall is in the way now.
        void Return(Vector2 line)
        {
            float over = Vector2.Dot(q.Here - line, left);
            if (MathF.Abs(over) < .04f || Vector2.Dot(q.Here - line, way) > 4) { q.Line = null; return; }
            float ahead = ground.Clear(q.Here, way, 1.2f, q.Build.Deep + q.Build.Half * .7f);
            if (ahead > 1.15f) return;
            // Aslant, so that they are clear of the post by the time they come to it.
            drift = left * (-MathF.Sign(over) * MathF.Min(Sidestep, MathF.Abs(over) * 4));
            pace = Math.Clamp((ahead - .1f) * Sidestep / (MathF.Abs(over) * fast), 0, 1);
        }
    }
}
