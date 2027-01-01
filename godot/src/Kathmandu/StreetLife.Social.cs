using System;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Everest.Kathmandu.Crowds;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    // Drivers stay by the exit. Their hands and gaze can invite a greeting,
    // but only the ordinary, unobstructed Say hello action starts a reply.
    private void WaitingDriver(Vector3 post, Vector3 toward, bool north)
    {
        var facing = toward - post;
        var p = Person(post, post, Mathf.Atan2(-facing.X, -facing.Z), NextStyle(post), Trade.Passenger);
        p.Facing = facing;
        p.Driver = new TaxiDriver(north);
    }

    private sealed class TaxiDriver(bool north)
    {
        private int _visit, _reply = -1, _beat;
        private bool _inviting, _present;
        private float _again;

        // Keep the travelling bags on the passengers and choose different silhouettes.
        public bool Wears(Look look) => north ? look.Cut == 'j' : look.Cut is 'v' or 'o' or 'w';

        public void Notice(Walker p, Figure s, Vector3 viewer, float time, bool driving)
        {
            var to = viewer - p.Here;
            if (to.LengthSquared() > 25) _present = false;
            if (p.Chat > 0) { _inviting = false; return; }
            if (!_inviting && (_present || time < _again)) return;
            bool close = !driving && p.Cooldown <= 0 && to.LengthSquared() is > 1 and < 14 &&
                (north || viewer.Z > 151) && to.Normalized().Dot(p.Facing.Normalized()) > .42f &&
                !ConversationBeat.Crowded(s);
            if (!close)
            {
                if (_inviting)
                {
                    ConversationBeat.Release(s);
                    p.Whim = .8f;
                }
                _inviting = false;
                return;
            }
            if (_inviting)
            {
                _inviting = Acting.Sales(s.Clip);
                p.Heeds |= _inviting;
                return;
            }
            if (!p.Standing || Math.Abs(p.Swing) > .6f || !Clear(p, viewer)) return;
            _again = time + 35;
            _present = _inviting = p.Heeds = true;
            s.Begin((_visit++ % 3) switch
            {
                0 => north ? Clip.DrawRight : Clip.MarkLeft,
                1 => north ? Clip.SweepRight : Clip.DrawLeft,
                _ => north ? Clip.MarkRight : Clip.SweepLeft
            });
            p.Whim = float.PositiveInfinity;
        }

        public string Offer()
        {
            _present = true;
            _beat = 0;
            _reply = (_reply + 1) % 3;
            return (north, _reply) switch
            {
                (true, 0) => "Taxi to Thamel? I’m parked just past the crossing.",
                (true, 1) => "Heading into town? My taxi’s over there.",
                (true, _) => "Still looking for a taxi? I’m free.",
                (false, 0) => "Need a taxi? I can take you to Boudha.",
                (false, 1) => "I’ve got room for your bags in my taxi.",
                _ => "Taxi to the stupa? I’m heading that way."
            };
        }

        public Clip Answer() => ((_reply + _beat++) % 3) switch
        {
            0 => north ? Clip.SweepRight : Clip.DrawLeft,
            1 => north ? Clip.SettleRight : Clip.MarkLeft,
            _ => north ? Clip.DrawRight : Clip.SweepLeft
        };
    }

    private static bool Neighbours(Walker p) =>
        p.Person.Job is Trade.Neighbour or Trade.Guide or Trade.Visitor or Trade.Runner && p.A.X < 600;

    private void Meet(Walker p)
    {
        if (p == _sweeper) return;
        if (p.InHall && p.Standing)
        {
            // Travelling together. Only talk across the small gap at the
            // shared end of the aisle, never through the luggage or belts.
            foreach (var other in _near)
            {
                if (other == p || !other.InHall || !other.Standing || other.Cooldown > 0 || other.Chat > 0
                    || p.A.Z != other.A.Z || p.Body.Position.DistanceSquaredTo(other.Body.Position) > 4
                    || !Clear(p, other.Body.Position)) continue;
                Converse(p, other, p.Shape is null ? 1.8f + .35f * (p.Person.Id % 3) : 2.6f + .5f * (p.Person.Id % 3));
                break;
            }
            return;
        }
        if (!Neighbours(p) || p.Person.Mood < 30 || p.Over is { Away: true }) return;
        foreach (var other in _near)
        {
            if (other == p || other == _sweeper || other.Cooldown > 0 || other.Chat > 0 || other.Sheltering || other.Over is { Away: true } || !Neighbours(other)) continue;
            bool directions = p.Person.Job == Trade.Guide && other.Person.Job == Trade.Visitor;
            bool acquainted = p.Person.Job == Trade.Neighbour && other.Person.Job == Trade.Neighbour;
            if (!directions && !(acquainted && p.Person.Social >= 30)) continue;
            float distance = p.Body.Position.DistanceSquaredTo(other.Body.Position);
            if (distance is < .68f or > 11 || !Clear(p, other.Body.Position)) continue;
            if (p.Shape is null || other.Shape is null) { Converse(p, other, directions ? 3.8f : 1.65f); return; }
            Converse(p, other, (directions ? 14 : 24) + 32 * _whim.NextSingle());
            Together(p, other);
            return;
        }
    }

    // Out of the others' way: both by the wall, an arm's length and a half apart.
    private void Together(Walker p, Walker other)
    {
        (p.With, other.With, p.Telling, other.Telling) = (other, p, true, false);
        if (p.Wall == Vector3.Zero || other.Wall == Vector3.Zero || p.Wall.Dot(other.Wall) < .9f) return;
        var along = LeftOf(p.Wall);
        var middle = (p.Body.Position + other.Body.Position) / 2;
        middle += p.Wall * (.52f - (middle - p.A).Dot(p.Wall));
        float side = Mathf.Sign((p.Body.Position - other.Body.Position).Dot(along));
        foreach (var (who, by) in new[] { (p, side), (other, -side) })
        {
            var way = (middle + along * (by * .5f) - who.Body.Position) with { Y = 0 };
            float far = way.Length();
            if (far < .03f) continue;
            float room = Space(who, way / far, far, Vector3.Zero);
            who.Nook = who.Body.Position + way / far * Math.Max(0, room < far ? room - .07f : room);
        }
    }

    private static void Converse(Walker p, Walker other, float seconds)
    {
        p.With = other.With = null;
        // Even a brief exchange in the hall has a speaker and a listener.
        (p.Telling, other.Telling) = (true, false);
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
            || seller.Body.Position.DistanceSquaredTo(p.Body.Position) > (p == _courier ? 12 : 2.4f))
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
        // Hari's oranges are on the tray once he has carried them over.
        if (p == _courier) _paid = true;
        else _tray!.Show(_day.Stock);
        p.Depart = 1.2f;
        _trades++;
    }

    private static bool Clear(Walker p, Vector3 to)
    {
        var eye = Vector3.Up * 1.4f;
        var query = PhysicsRayQueryParameters3D.Create(p.Body.Position + eye, to + eye, 1 | 4 | 8);
        return p.Body.GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
    }

    // Not every passer-by has something to tell: whoever shows the way, sells or carries does, whoever waits for somebody, and
    // whoever stands before a shop.
    private bool Tells(Walker p) => p.Person.Job switch
    {
        Trade.Guide or Trade.Vendor or Trade.Buyer or Trade.Supplier => true,
        Trade.Passenger => p.Standing && (p.Driver == null || p.Cooldown <= 0),
        Trade.Visitor => p.Standing && AtWindow(p),
        _ => p.A == p.B
    };

    Passer? IHosts.Before(Sight sight)
    {
        Walker? closest = null;
        foreach (var p in _near)
            if (p.Pass is { } q && Tells(p) && p.Chat <= 0 && p.Over is not { Away: true } && p != _guest && (p != _vendor || _guest == null) && p.Person.Job is not (Trade.Clerk or Trade.Keeper) && p != _curbWalker
                && sight.Faces(q, p.Here)) closest = p;
        return closest?.Pass;
    }

    (string, string) IHosts.Hear(Passer who, Vector3 player)
    {
        var p = _near.Find(p => p.Pass == who)!;
        p.With = null;
        p.Look = player;
        p.Chat = p.Shape is null ? 2.4f : Kora.Word;
        p.Hears = p.Shape is not null;
        p.Bows = p.Shape is { } s && (s.Look.Role & Asan.Role.Visitor) == 0;
        p.Cooldown = 25;
        p.Person.Greet();
        string line = Reply(p);
        if (p.Shape is { } shape) shape.Line = line;
        else p.Expression?.Answer(line);
        return (p.Person.Name, line);
    }

    // Whoever they talk with. To the player they turn no further than they have to: the head does the rest.
    private static Vector3 Listening(Walker p)
    {
        var to = ((p.With?.Here ?? p.Look) - p.Here) with { Y = 0 };
        return p.Hears && to.AngleTo(-p.Body.Basis.Z) < .42f ? Vector3.Zero : to;
    }

    private string Reply(Walker p)
    {
        if (p.Driver is { } driver) return driver.Offer();
        if (p.Place == "Shechen Monastery")
            return p.A == p.B ? "I’m waiting here for a friend." : "The assembly hall is across the courtyard.";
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
}
