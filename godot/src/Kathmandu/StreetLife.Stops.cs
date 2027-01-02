using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using Clip = Everest.Kathmandu.Asan.Clip;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    // These four waiting parties have their own rhythms. The person crossing
    // the exit to watch the rank taxi keeps the separate right-of-way rules.
    private readonly record struct PickupWalk(float Delay, float Pace, float Wait, Vector3 LookBack);
    private readonly Dictionary<Walker, PickupWalk> _pickupWalks = [];

    // Walk along the covered edge or the apron in front of the bus. Look
    // for the ride at one end and check for companions or traffic at the other.
    private void PickupParties()
    {
        void WaitForRide(Vector3 from, Vector3 to, Vector3 start, Vector3 lookAt, string place, PickupWalk walk)
        {
            var delta = walk.Delay > 0 ? walk.LookBack - start : to - from;
            var p = Person(from, to, Mathf.Atan2(-delta.X, -delta.Z), NextStyle(start), Trade.Passenger);
            p.Body.Position = Ground(start);
            p.Facing = lookAt - to;
            p.Place = place;
            _pickupWalks.Add(p, walk);
        }

        var exit = P(666, 150);
        var zebra = P(655, 150);
        WaitForRide(P(656.4f, 136), P(656.4f, 147.1f), P(656.4f, 144.75f), P(639, 140), "the taxi rank",
            new(.52f, 1.04f, 6.2f, exit));
        WaitForRide(P(656.2f, 153), P(656.2f, 161.2f), P(656.2f, 153.55f), P(653, 163), "the bikes",
            new(0, 1.43f, 3.8f, zebra));
        WaitForRide(P(654, 159.5f), P(635, 159.5f), P(652.2f, 159.5f), P(636, 163), "the tempo",
            new(1.65f, 1.31f, 5.4f, zebra));
        WaitForRide(P(616, 159.3f), P(631.4f, 159.3f), P(621, 159.3f), P(627, 163.5f), "the bus",
            new(.92f, 1.16f, 8.3f, Gate));
    }

    // Leave the hands free for greetings and close passes. Let a gesture
    // settle before the next one, and only adjust a strap that is there.
    private Clip? PickupPause(Walker p)
    {
        if (p.Person.Goal != Errand.Queue || p.Purpose != Purpose.Wait || !p.Standing || p.Chat > 0 ||
            !_pickupWalks.ContainsKey(p) || p.Shape is not { } s) return null;
        if (p.Heeds || Crowds.ConversationBeat.Crowded(s) || s.Clip != Clip.Stand) return Clip.Stand;
        return ((p.Person.Id + p.Stops) % 4) switch
        {
            0 => Clip.Listen,
            1 => Clip.Ease,
            2 when Crowds.ConversationBeat.Strap(s) => Clip.Adjust,
            _ => Clip.Stand
        };
    }

    // Two aisles on each side of the passport lane. The cases and pillars sit
    // between them. Leave a gap for companions even at the ends of their walks.
    private void WaitingAreas(float tile)
    {
        void Traveller(float z, float from, float to, float start, string place)
        {
            var origin = P(from, z);
            var direction = from > to ? Mathf.Pi / 2 : -Mathf.Pi / 2;
            var p = Person(origin, P(to, z), direction, NextStyle(P(start, z)), Trade.Passenger, tile);
            p.Place = place;
            p.Body.Position = Ground(P(start, z));
            p.Facing = WaitingDirection(p, p.Work);
        }

        // Check the open lane from the belt, return to a companion by the
        // benches, or check on luggage. Arrivals on opposite sides have
        // different starting positions, directions and stops.
        Traveller(146.63f, 681.35f, 677.54f, 679.16f, "the lane sign");
        Traveller(143.63f, 677.62f, 680.68f, 678.07f, "the seats");
        Traveller(143.63f, 686.34f, 681.96f, 685.82f, "the seats");
        Traveller(146.63f, 682.65f, 686.28f, 684.18f, "the bags");
        Traveller(153.43f, 681.18f, 677.5f, 680.14f, "the lane sign");
        Traveller(156.58f, 680.56f, 677.51f, 679.01f, "the seats");
        Traveller(156.58f, 681.88f, 686.44f, 682.56f, "the seats");
        Traveller(153.43f, 686.46f, 682.51f, 685.72f, "the bags");
    }

    private static Vector3 WaitingDirection(Walker p, Vector3 stop)
    {
        if (!p.InHall)
        {
            if (p.Facing != Vector3.Zero && stop.IsEqualApprox(p.Work)) return p.Facing;
            return stop.DirectionTo(p.A.Lerp(p.B, .5f));
        }
        float side = Math.Sign(stop.Z - 150);
        if (p.Place == "the lane sign" && stop.X < 679) return Desk - stop;
        if (p.Place == "the seats") return P(stop.X < 681 ? 679.55f : 683.35f, 150 + side * 7.56f) - stop;
        float bag = Math.Clamp(MathF.Round((stop.X - 679.27f) / 2), 0, 3);
        return P(679.27f + 2 * bag, 150 + side * (4.28f + bag % 2)) - stop;
    }

    // A scheduled appointment is settled exactly once. Subsequent trips use
    // the same clear pavement, without reopening the appointment or the till.
    private void PauseAtStop(Walker p, bool blocked = false)
    {
        p.Leaving = false;
        p.Wait = 0;
        if (!p.Person.BetweenVisits || p.A == p.B) return;
        int beat = (p.Person.Id * 13 + p.Stops++ * 7) % 17;
        p.WaitingLook = blocked ? Vector3.Zero : WaitingDirection(p, p.Target);
        // Alternate between the two ends of the strip. Prefer a real shop
        // front or a meeting point if the next one is far enough away.
        var here = p.Body.Position with { Y = 0 };
        bool towardsB = here.DistanceSquaredTo(p.A) < here.DistanceSquaredTo(p.B);
        var next = towardsB ? p.B : p.A;
        if (!blocked && beat < 11)
        {
            var visit = towardsB ? p.Work : p.A.Lerp(p.B, .24f);
            if (here.DistanceTo(visit) > .52f * p.A.DistanceTo(p.B)) next = visit;
        }
        if (blocked) next = p.Target.DistanceSquaredTo(p.A) < p.Target.DistanceSquaredTo(p.B) ? p.B : p.A;
        p.NextStop = next;
        // Retain the taxi's existing crossing priority after its first pickup.
        if (p == _curbWalker) p.Back = next.Z < here.Z;
        p.Depart = blocked ? 1.2f : 1.7f + beat * .26f;
        if (p.InHall && p.Stops == 1) p.Depart = .68f + p.Person.Id % 5 * .77f;
        if (!blocked && p.Person.Goal == Errand.Queue && _pickupWalks.TryGetValue(p, out var walk))
        {
            // A shorter check back along the apron, a longer wait by the ride.
            // The first stop already includes the time spent completing Arrive.
            if (towardsB) p.WaitingLook = walk.LookBack - here;
            p.Depart = (towardsB ? 1.7f : walk.Wait) + beat * .11f;
            if (p.Stops == 1) p.Depart = Math.Max(.6f, p.Depart - p.Rest);
        }
        if (!blocked && p.Shape is not null && p.Wall != Vector3.Zero)
        {
            // Up to the window for a longer look, or with their back to the wall and an eye on the street.
            bool window = p.WaitingLook.Normalized().Dot(p.Wall) > .9f;
            if (window) p.Depart = 4 + beat * .5f;
            else p.WaitingLook = p.WaitingLook.Normalized() * .7f - p.Wall;
            StandAside(p, window ? .56f : .5f);
        }
        if (p.Stops == 1 && p.Person.Goal is Errand.Eat or Errand.Rest) p.Depart += 18;
    }

    private void Cover(Walker p)
    {
        if (p.Awning == Vector3.Zero || _day.Rain <= .25f || p.Person.Goal is Errand.Home or Errand.Close)
        {
            p.Sheltering = false;
            return;
        }
        // Some press on. Others wait out a gust, then continue even in
        // sustained rain. A blocked approach uses the same bounded timer.
        if (p.Sheltering && _time >= p.CoverUntil) p.Sheltering = false;
        if (p.Sheltering || _time < p.SeekCoverAfter || p.Person.Id % 3 == 0) return;
        p.Sheltering = true;
        p.CoverUntil = _time + 12 + p.Person.Id % 13;
        p.SeekCoverAfter = p.CoverUntil + 47 + p.Person.Id % 29;
    }
}
