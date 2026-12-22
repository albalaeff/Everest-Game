using System;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    private float _nextHorn;
    internal Action<Vector3>? Horn;

    private static bool Neighbours(Walker p) =>
        p.Person.Job is Trade.Neighbour or Trade.Guide or Trade.Visitor or Trade.Runner && p.A.X < 600;

    private void Meet(Walker p)
    {
        if (p == _sweeper || p == _flowerSeller || p == _clothSeller || p == _grainSeller) return;
        if (p.Person.Job == Trade.Visitor && p.Standing && p.Work.DistanceSquaredTo(Ason) < 50 * 50 &&
            p.Body.Position.DistanceSquaredTo(Ground(p.Work)) < .25f && !_day.Bandh)
        {
            foreach (var seller in new[] { _clothSeller, _flowerSeller, _grainSeller })
            {
                if (!seller.Body.Visible || seller.Chat > 0 || seller.Cooldown > 0 ||
                    seller.Body.Position.DistanceSquaredTo(p.Body.Position) > 2.5f || !Clear(p, seller.Body.Position)) continue;
                Converse(p, seller, 2.6f + .38f * (p.Stops % 3));
                return;
            }
        }
        if (p.InHall && p.Standing)
        {
            // Travelling together. Only talk across the small gap at the
            // shared end of the aisle, never through the luggage or belts.
            foreach (var other in _near)
            {
                if (other == p || !other.InHall || !other.Standing || other.Cooldown > 0 || other.Chat > 0
                    || p.A.Z != other.A.Z || p.Body.Position.DistanceSquaredTo(other.Body.Position) > 4
                    || !Clear(p, other.Body.Position)) continue;
                Converse(p, other, 1.8f + .35f * (p.Person.Id % 3));
                break;
            }
            return;
        }
        if (!Neighbours(p) || p.Person.Mood < 30) return;
        foreach (var other in _near)
        {
            if (other == p || other == _sweeper || other == _flowerSeller || other == _clothSeller || other == _grainSeller ||
                other.Cooldown > 0 || other.Chat > 0 || other.Sheltering || !Neighbours(other)) continue;
            bool directions = p.Person.Job == Trade.Guide && other.Person.Job == Trade.Visitor;
            bool acquainted = p.Person.Job == Trade.Neighbour && other.Person.Job == Trade.Neighbour;
            if (!directions && !(acquainted && p.Person.Social >= 30)) continue;
            float distance = p.Body.Position.DistanceSquaredTo(other.Body.Position);
            if (distance is < .68f or > 5 || !Clear(p, other.Body.Position)) continue;
            Converse(p, other, directions ? 3.8f : 1.65f);
            return;
        }
    }

    private static void Converse(Walker p, Walker other, float seconds)
    {
        p.Chat = other.Chat = seconds;
        p.Cooldown = other.Cooldown = 42;
        p.Look = other.Body.Position;
        other.Look = p.Body.Position;
        p.Person.Greet();
        other.Person.Greet();
    }

    // One visitor at a time. The second keeps their own place on the other side.
    // Recheck the seller and both positions after the conversation before settling.
    private void Exchange(Walker p)
    {
        if (_vendor is not { } seller || !seller.Body.Visible || !seller.Person.ReadyToSell
            || seller.Body.Position.DistanceSquaredTo(p.Body.Position) > 2.4f)
        {
            if (_guest == p) _guest = null;
            p.Person.Finish(_day, false);
            return;
        }
        if (seller.Chat > 0 || _guest != null && _guest != p) return;
        if (_guest == null)
        {
            _guest = p;
            Converse(seller, p, p.Person.Goal == Errand.Buy ? 3.2f : 1.8f);
            return;
        }
        _guest = null;
        int visits = p.Person.Visits;
        p.Person.Finish(_day, true, seller.Person);
        if (p.Person.Visits == visits) return;
        _tray!.Show(_day.Stock);
        if (p == _courier) _delivered = true;
        p.Depart = 1.2f;
        _trades++;
    }

    private static bool Clear(Walker p, Vector3 to)
    {
        var eye = Vector3.Up * 1.4f;
        var query = PhysicsRayQueryParameters3D.Create(p.Body.Position + eye, to + eye, 1 | 4 | 8);
        return p.Body.GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
    }

    private Walker? Listener(Vector3 viewer, float yaw)
    {
        var forward = Vector3.Forward.Rotated(Vector3.Up, yaw);
        Walker? closest = null;
        float range = 2.4f * 2.4f;
        foreach (var p in _near)
        {
            if (p.Chat > 0 || p == _guest || p == _vendor && _guest != null || p.Person.Job is Trade.Clerk or Trade.Pilgrim or Trade.Keeper || p == _curbWalker) continue;
            var gap = p.Body.Position - viewer;
            if (gap.LengthSquared() >= range || gap.Normalized().Dot(forward) < .84f) continue;
            closest = p;
            range = gap.LengthSquared();
        }
        return closest;
    }

    internal bool CanGreet(Vector3 viewer, float yaw) => Listener(viewer, yaw) != null;

    internal string? Hello(Vector3 viewer, float yaw)
    {
        var p = Listener(viewer, yaw);
        if (p == null || !Clear(p, viewer)) return null;
        p.Look = viewer;
        p.Chat = 2.4f;
        p.Cooldown = 25;
        p.Person.Greet();
        return $"{p.Person.Name}  ·  {Reply(p)}";
    }

    private string Reply(Walker p)
    {
        if (p.Sheltering) return "I’ll wait under here until the rain eases.";
        if (_day.Bandh) return "It’s quiet today. I’ll try again this afternoon.";
        if (p.Person.Goal == Errand.Eat) return "I brought lunch. Time for a break.";
        if (p.Person.Goal == Errand.Rest) return "I need a minute to catch my breath.";
        if (p.Person.Goal == Errand.Home) return "That’s it for me today.";
        if (_day.Festival.Length > 0 && p.Person.Goal == Errand.Meet)
            return $"I’m meeting family for {_day.Festival}.";
        return p.Person.Job switch
        {
            Trade.Vendor when !p.Person.ReadyToSell => "I’ll be back at the stall later.",
            Trade.Vendor when _day.Stock == 0 => "Sold out. I’m waiting for the next delivery.",
            Trade.Vendor => $"Oranges are {_day.Price} each. I have {_day.Stock} left.",
            Trade.Supplier => p.Person.Travelling ? "I’ve got Mira’s order." : "That was my last delivery.",
            Trade.Buyer when p.Person.Goal == Errand.Compare => "I’m saving the rest for my taxi.",
            Trade.Buyer => p.Person.Travelling ? "I’m checking the price of fruit." : "I’ll eat on the way.",
            Trade.Passenger when p.InHall => p.Place switch
            {
                "the seats" => "We’re waiting here until our group arrives.",
                "the bags" => "I’m keeping an eye on our luggage.",
                _ => "I’m checking which desk is open."
            },
            Trade.Passenger => $"I’m meeting someone by {p.Place}.",
            Trade.Guide when p.Body.Position.DistanceTo(Ground(Durbar)) < 70 => "Head north past the palace and follow the cloth stalls to Asan.",
            Trade.Guide => "The trekking shop is on the west side of Thamel Marg.",
            Trade.Visitor => $"I’m comparing prices near {p.Place}.",
            Trade.Runner => $"I’m checking the pickup point by {p.Place}.",
            _ => $"I’m meeting a friend by {p.Place}."
        };
    }

    private float TrafficFactor(Vector3 here)
    {
        float speed = 1 - .22f * _day.Rain;
        if (_day.Bandh) return speed * .65f;
        if (!_day.Rush) return speed;
        if (here.DistanceSquaredTo(Ason) < 90 * 90 || here.DistanceSquaredTo(Ratna) < 110 * 110)
            return speed * .68f;
        return speed;
    }

    private void QueueHorn(Motor m, float dt, float goal, float distance)
    {
        float previous = m.Queued;
        m.Queued = goal == 0 && m.Speed < .3f ? previous + dt : 0;
        if (previous >= 2.8f || m.Queued < 2.8f || _time < _nextHorn || distance > 36 * 36) return;
        if (_day.Minute is < 420 or > 1190 || m.Here.DistanceTo(Stupa) < 90 || m.Here.DistanceTo(Durbar) < 80) return;
        Horn?.Invoke(m.Body.Position);
        _nextHorn = _time + 14;
    }
}
