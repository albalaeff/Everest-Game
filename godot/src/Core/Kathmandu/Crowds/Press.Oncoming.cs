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
    private static readonly float[] Paces = [1, .75f, .5f, .25f, 0];

    // Each of the two gives a little, early, to one side, and stays with that side.
    private static void Steer(Passer q, float dt, in Body you, Vector2 velocity, IReadOnlyList<Passer> near, IGround ground)
    {
        Vector2 r = q.Here - you.At, drift = default;
        float fast = q.Errand.Length(), pace = 1;
        q.Linger -= dt;
        q.Think -= dt;
        if (q.Seen >= 1 && fast > .1f && r.LengthSquared() < Outlook * Outlook)
        {
            var way = q.Errand / fast;
            var left = Body.LeftOf(way);
            // As if they made no more room than they have already.
            var (t, aside) = Meet(way * Vector2.Dot(q.Going, way));
            // Shoulders all but touching will do: nobody clears a street for one more passer-by.
            float wanted = new Body(default, you.Yaw, you.Build).Reach(left) + q.Home.Reach(left) + .03f;
            if (t > 0 && t < (q.Side != 0 ? Foresight * 1.5f : Foresight) && (q.Side != 0 || MathF.Abs(aside) < wanted))
            {
                if (q.Side == 0 || q.Think <= 0) Choose();
                float miss = wanted - aside * q.Side;
                if (miss > 0)
                {
                    float room = MathF.Min(Room(q, q.Body, left * q.Side, .3f, near, ground),
                        Room(q, q.Body with { At = q.Here + q.Going * .3f }, left * q.Side, .3f, near, ground, .3f));
                    // There in good time, not just as the two meet.
                    if (room > .06f) drift = left * (q.Side * MathF.Min(miss / MathF.Max(t - .5f, .3f), Sidestep) * Math.Clamp(room / .2f, 0, 1));
                    pace = MathF.Min(q.Share, 1 - .3f * Math.Clamp(miss / .4f, 0, 1));
                }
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
            // way there. Where it is tight, whoever goes a little slower meets the player at a wider place.
            void Choose()
            {
                float first = q.Side != 0 ? q.Side : MathF.Abs(aside) > .07f ? MathF.Sign(aside) : 1, best = float.MaxValue;
                int sides = q.Side != 0 ? 1 : 2;
                bool comes = Vector2.Dot(velocity, way) < -.3f;
                foreach (float share in Paces)
                    for (int i = 0; i < sides && (share == 1 || comes); i++)
                    {
                        float side = i == 0 ? first : -first, lacks = Lacks(side, share);
                        float cost = 3 * MathF.Max(0, lacks - .03f) + .5f * (1 - share) + (i == 0 ? 0 : .1f + .5f * MathF.Abs(aside));
                        if (cost < best) (best, q.Side, q.Share, q.Lacks) = (cost, side, share, lacks);
                        if (best <= .5f * (1 - share)) { q.Think = .2f; return; }
                    }
                q.Think = .2f;
            }

            // How much room is missing if q goes over to one side at some part of their pace: when they meet, or a step or two
            // further on, where somebody else may stand.
            float Lacks(float side, float share)
            {
                const float step = .2f;
                var going = way * (fast * share);
                var (time, off) = Meet(going);
                float miss = wanted - off * side, got = 0, tight = 0;
                for (float s = 0; s < time + .7f; s += step)
                {
                    var there = q.Body with { At = q.Here + going * s + left * (side * got) };
                    if (s < time && miss - got > .01f) got += Room(q, there, left * side, MathF.Min(miss - got, Sidestep * step), near, ground, s);
                    foreach (var other in near)
                        if (other != q && other.Busy != Busy.Walking) tight = MathF.Max(tight, .05f - there.From(other.Body).Gap);
                }
                return time > 0 ? MathF.Max(tight, miss - got) : 0;
            }
        }
        if (q.Linger < 0) q.Side = 0;
        q.Drift += (drift - q.Drift) * (1 - MathF.Exp(-dt * 6));
        q.Pace += (pace - q.Pace) * (1 - MathF.Exp(-dt * 4.5f));
    }
}
