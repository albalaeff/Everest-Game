using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Traffic;
using Godot;
using Flat = System.Numerics.Vector2;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    /// <summary>Somebody's errand across the road: to the zebra, over it when the drivers let them, a while at the
    /// shops there, and back the same way.</summary>
    private sealed class Outing(Crossing over, bool left, Vector3 there, Vector3 look, Random chance)
    {
        private enum Leg { Home, Out, Across, There, Back, Return }

        private Leg _leg = Leg.Home;
        private Stroller? _walk;
        private float _rest = 2 + 34 * chance.NextSingle();

        /// <summary>On the road itself, where the traffic already knows of them.</summary>
        internal bool Crossing => _walk != null;
        /// <summary>Away on it, not free to stop for a neighbour.</summary>
        internal bool Away => _leg != Leg.Home;

        private static Vector3 Lifted(Flat p) => new(p.X, 0, p.Y);
        // Which of the zebra's stripes they take: not the one somebody else waits at.
        private float _stripe;
        private Vector3 Stripe => LeftOf(Lifted(Flat.Normalize(over.Right - over.Left))) * _stripe;
        private Vector3 Near => Lifted(left ? over.Left : over.Right) + Stripe;
        private Vector3 Far => Lifted(left ? over.Right : over.Left) + Stripe;

        private void Choose(StreetLife life, Walker p)
        {
            int first = p.Person.Id % 5;
            for (int i = 0; i < 5; i++)
            {
                _stripe = ((first + i * 2) % 5 - 2) * .4f;
                if (Free(Near) && Free(Far)) return;
            }

            bool Free(Vector3 at)
            {
                foreach (var o in life._near)
                    if (o != p && (o.Standing || o.Over is { Crossing: true }) && ((o.Here - at) with { Y = 0 }).LengthSquared() < .4f) return false;
                return true;
            }
        }

        /// <summary>True while the errand has them.</summary>
        internal bool Step(StreetLife life, Walker p, float dt)
        {
            if (p.Chat > 0 && _walk == null && Away)
            {
                life.Stand(p, dt, p.Look - p.Body.Position);
                return true;
            }
            switch (_leg)
            {
                case Leg.Home:
                    // Out they go between one thing and the next, not in a downpour.
                    if ((_rest -= dt) > 0 || !p.Standing || p.Sheltering || p.Chat > 0 || life._day.Rain > .35f) return false;
                    _leg = Leg.Out;
                    Choose(life, p);
                    return true;
                case Leg.Out:
                    if (Reach(life, p, Near, dt)) Set(life, p, Leg.Across, left);
                    return true;
                case Leg.Across:
                    if (Over(life, p, dt)) (_leg, _rest) = (Leg.There, 8 + 22 * chance.NextSingle());
                    return true;
                case Leg.There:
                    if (Reach(life, p, there, dt))
                    {
                        life.Stand(p, dt, look);
                        if ((_rest -= dt) >= 0) return true;
                        _leg = Leg.Back;
                        Choose(life, p);
                    }
                    return true;
                case Leg.Back:
                    if (Reach(life, p, Far, dt)) Set(life, p, Leg.Return, !left);
                    return true;
                default:
                    if (Over(life, p, dt)) (_leg, _rest) = (Leg.Home, 14 + 40 * chance.NextSingle());
                    return true;
            }
        }

        private static bool Reach(StreetLife life, Walker p, Vector3 to, float dt)
        {
            var way = (to - p.Body.Position) with { Y = 0 };
            if (way.LengthSquared() < .03f) return true;
            life.Walk(p, dt, way);
            return false;
        }

        private void Set(StreetLife life, Walker p, Leg leg, bool fromLeft)
        {
            _leg = leg;
            _walk = new Stroller(over, fromLeft, 1.2f + .05f * (p.Person.Id % 6));
            life._traffic.Strollers.Add(_walk);
        }

        private bool Over(StreetLife life, Walker p, float dt)
        {
            if (_walk is not { } walk) return true;
            var off = (Lifted(walk.At) + Stripe - p.Body.Position) with { Y = 0 };
            var ahead = Lifted(walk.Heading);
            bool backing = off.Dot(ahead) < 0;
            // A step up to the kerb or back from it, and then over the road as fast as they said, or a little faster to catch up.
            float far = off.Length(), most = walk.Walking || walk.Done ? 1.5f + far : .8f;
            p.Speed = Mathf.MoveToward(p.Speed, Math.Min(most, far / Math.Max(dt, .001f)), dt * 4);
            float step = Math.Min(far, p.Speed * dt);
            if (far > .02f && step > .1f * dt)
            {
                p.Body.Position = life.Ground(p.Body.Position + off / far * step);
                p.Going = off / far * p.Speed;
                FaceToward(p, ahead, dt);
                life.Stride(p, step, backing, covered: false);
            }
            else life.Stand(p, dt, ahead);
            if (!walk.Done) return false;
            _walk = null;
            return true;
        }

        /// <summary>The player has gone. Whoever was on the road is over it.</summary>
        internal void Leave(CharacterBody3D body)
        {
            if (_walk is not { } walk) return;
            walk.Drop();
            _walk = null;
            var side = _leg == Leg.Across ? Far : Near;
            body.Position = side with { Y = body.Position.Y };
        }
    }

    private void Hawk(Vector3 at, float yaw)
    {
        var p = Person(at, at, yaw, 1 + _people.Count * 7 % 42, Trade.Keeper);
        p.Hawks = true;
        p.Place = "the barrow";
    }

    // Whoever walks a pavement that ends at a zebra, with another pavement over the road, has business there too.
    private void Outings(IReadOnlyList<(Vector3 A, Vector3 B)> walks)
    {
        var chance = new Random(88);
        int count = 0;
        var crossings = _traffic.Map.Crossroads.SelectMany(n => n.Crossings).ToList();
        foreach (var p in _people)
        {
            if (p.A == p.B || p.Room != null || p.InHall || p.Pickup || p.Person.Job is not (Trade.Neighbour or Trade.Visitor or Trade.Runner)) continue;
            if (p == _guest || p == _courier || p == _sweeper || p == _resident || p == _curbWalker) continue;
            foreach (var over in crossings)
            {
                bool left = Ends(p.A, p.B, Lift(over.Left)) != null;
                if (!left && Ends(p.A, p.B, Lift(over.Right)) == null) continue;
                var far = Lift(left ? over.Right : over.Left);
                var (a, b) = walks.FirstOrDefault(w => Ends(w.A, w.B, far) != null);
                if (a == b) continue;
                var (end, on) = Ends(a, b, far)!.Value;
                var there = end + on * Math.Min(3 + 9 * chance.NextSingle(), a.DistanceTo(b) - 1);
                // With their back to the traffic, at the shops.
                var look = far - Lift(left ? over.Left : over.Right);
                p.Over = new Outing(over, left, there, look, chance);
                count++;
                break;
            }
        }
        GD.Print($"Crossings: {crossings.Count}, {count} people with errands over the road");
    }

    // The end of a pavement's strip that lies beside a kerb, and the way on along it.
    private static (Vector3 End, Vector3 On)? Ends(Vector3 a, Vector3 b, Vector3 kerb)
    {
        var way = (b - a) with { Y = 0 };
        if (way.LengthSquared() < 9) return null;
        way = way.Normalized();
        kerb.Y = a.Y;
        if (((kerb - a) - way * (kerb - a).Dot(way)).Length() > .6f) return null;
        if (kerb.DistanceTo(a with { Y = kerb.Y }) < 9) return (a, way);
        return kerb.DistanceTo(b with { Y = kerb.Y }) < 9 ? (b, -way) : null;
    }
}
