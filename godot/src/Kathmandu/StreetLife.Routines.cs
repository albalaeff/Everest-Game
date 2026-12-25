using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;
using Flat = System.Numerics.Vector2;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    private Vector3 Ground(Vector3 point) => point with { Y = _grade.Height(point) };

    private readonly CityDay _day;
    private readonly StreetWeather _weather;
    private readonly List<(Vector3 Wall, Vector3 Normal, string Sign, bool Open)> _fronts;
    private readonly List<Walker> _near = [];
    private Walker? _vendor, _guest;
    private FruitTray? _tray;
    private int _trades;
    private static readonly Vector3 MarketWay = Ason.DirectionTo(Durbar);
    private static readonly Vector3 MarketSide = MarketWay.Cross(Vector3.Up);
    internal static readonly Vector3 Stall = Ason + MarketWay * 56.64f + MarketSide * 4.42f;
    /// <summary>Mira's tray: its foot, with the goods towards the lane.</summary>
    internal static readonly Transform3D Tray = new(new Basis(Vector3.Up, Mathf.Atan2(-MarketSide.X, -MarketSide.Z)), Stall + MarketSide * .74f + MarketWay * .58f);
    private static readonly Vector3 Vending = Stall + MarketWay * .16f + MarketSide * .074f, Browsing = Valley.Market(55.76f, 4.33f);
    /// <summary>Where Mira and Jo stand and walk, for the carts to keep clear of.</summary>
    internal static readonly Vector3[] Posts = [Vending, .. Enumerable.Range(0, 12).Select(i => Valley.Market(49.64f, 4.33f).Lerp(Browsing, i / 11f))];

    // MarketPeople binds the three trading roles on the short shop run explicitly.
    private Trade Occupation(Vector3 a, Vector3 b, int index)
    {
        if (Math.Abs(a.DistanceTo(Stupa) - BoudhaPlan.Kora) < .02f && Math.Abs(b.DistanceTo(Stupa) - BoudhaPlan.Kora) < .02f)
            return Trade.Pilgrim;
        if (a.DistanceSquaredTo(Airport) < 40 * 40) return Trade.Passenger;
        if (a.DistanceSquaredTo(Durbar) < 42 * 42 || a.DistanceSquaredTo(Thamel) < 70 * 70)
            return index % 3 == 0 ? Trade.Guide : Trade.Visitor;
        return (_people.Count % 4) switch { 0 => Trade.Runner, 1 => Trade.Visitor, _ => Trade.Neighbour };
    }

    private void Bind(Walker p)
    {
        switch (p.Person.Job)
        {
            case Trade.Pilgrim:
                var radial = p.A - Stupa;
                p.Bearing = Mathf.Atan2(radial.X, radial.Z);
                p.Body.Position = Stupa + radial.Normalized() * p.Orbit;
                p.Body.Rotation = Vector3.Up * (p.Bearing + Mathf.Pi / 2);
                p.Place = "the stupa";
                break;
            case Trade.Vendor:
                _vendor = p;
                _tray = new FruitTray(_root, Ground(Tray.Origin), -MarketSide);
                _tray.Show(_day.Stock);
                p.Body.Position = p.Home = p.Work = Vending;
                p.Facing = MarketSide;
                p.Place = "the market";
                break;
            case Trade.Supplier:
            case Trade.Buyer:
                p.Body.Position = p.Home = p.A;
                p.Work = p.B;
                p.Facing = p.A.DirectionTo(p.B);
                p.Place = "Mira’s stall";
                break;
            case Trade.Passenger:
                p.Place = "the pickup lane";
                break;
            default:
                if (p.A != p.B) Front(p);
                break;
        }
    }

    // Only use a real facade facing this particular piece of pavement. Aim along the
    // safe strip, not at a shop door or through the solid display plinth.
    private void Front(Walker p)
    {
        var direction = p.A.DirectionTo(p.B);
        float length = p.A.DistanceTo(p.B);
        float best = float.MaxValue;
        foreach (var (wall, normal, sign, open) in _fronts)
        {
            if (Math.Abs(direction.Dot(normal)) > .01f) continue;
            float along = (wall - p.A).Dot(direction);
            if (along < .4f || along > length - .4f) continue;
            var point = p.A + direction * along;
            float depth = (point - wall).Dot(normal);
            if (depth is < 1.1f or > 1.3f) continue;
            if (open) p.Awning = point - normal * .12f;
            float score = Math.Abs(along - length * .72f) + (open ? 0 : length);
            if (score >= best) continue;
            best = score;
            p.Work = point;
            p.Facing = -normal;
            p.Place = sign.Length == 0 ? "the storefront" : sign;
        }
    }

    private void Pedestrians(float dt, Vector3 viewer, Vector3 car)
    {
        _near.Clear();
        float market = _day.Activity(true), regular = _day.Activity(false);
        foreach (var p in _people)
        {
            float distance = viewer.DistanceSquaredTo(p.Body.Position);
            bool active = distance < (p.Body.Visible ? 73 * 73 : 65 * 65);
            if (p.Person.Job == Trade.Keeper)
            {
                active = distance < (p.Body.Visible ? 36 * 36 : 31 * 31)
                    && p.Body.ToLocal(viewer).Z < 1.6f
                    && (p.Room == null || !p.Room.Call("closed").AsBool());
                // Hawkers pack up when it gets dark. Nobody sees one go.
                if (p.Hawks) active = distance < (p.Body.Visible ? 60 * 60 : 54 * 54) && (p.Body.Visible || !_day.Bandh && _day.Minute is > 380 and < 1190);
            }
            // Change density on admission only. A visible person must never vanish at noon.
            if (active && !p.Body.Visible && p.A != p.B && p.Person.Job is Trade.Neighbour or Trade.Visitor or Trade.Runner)
                active = (p.Person.Id * 37 % 100) < 100 * (p.A.X < -390 ? market : regular);
            if (active && !p.Body.Visible && p == _sweeper)
            {
                active = !_day.Bandh && _day.Minute >= 330 && _day.Minute < 600;
            }
            // Nobody turns up where a vehicle is just now.
            if (active && !p.Body.Visible && Taken(Streets.Plan(p.Body.Position))) active = false;
            if (p == _courier) active = Courier(dt, viewer);
            if (active != p.Body.Visible) Show(p, active);
            if (active) _near.Add(p);
        }
        // The taxi follows its own clearance envelope, including when off camera.
        bool watch = _curbWalker != null && _rankTaxi != null &&
            _rankTaxi.Call("advance", dt, viewer, viewer == car, _curbWalker.Body, _curbWalker.Back).AsBool();
        foreach (var p in _near)
        {
            if (p == _courier) continue;
            p.Hands?.Restore();
            Think(p, dt);
            Act(p, dt, watch && p == _curbWalker);
            if (p.Standing) p.Expression!.Breathe(_time);
            MarketAction(p, viewer, dt);
            if (p.Standing && p.Person.Job == Trade.Keeper)
            {
                var customer = p.Body.ToLocal(viewer);
                bool serving = customer.Z is < -.55f and > -4.7f && Math.Abs(customer.X) < 3.2f;
                p.Attention = Mathf.MoveToward(p.Attention, serving ? 1 : 0, dt * 1.65f);
                p.Expression!.Attend(_time, customer, p.Attention);
            }
            p.Expression!.Update(_time, p.Body.Position.DistanceSquaredTo(viewer) < 14 * 14);
        }
        if (_birds.Loft is not { } loft) return;
        loft.Walkers.Clear();
        loft.Walkers.Add(viewer);
        loft.Standing.Clear();
        foreach (var p in _near)
            if (StupaPigeons.Near(p.Body.Position)) (p.Standing ? loft.Standing : loft.Walkers).Add(p.Body.Position);
    }

    private bool Taken(Flat at)
    {
        foreach (var v in _traffic.Near(at, 8))
            if (v.Active && v.Box.Holds(at, .5f)) return true;
        return false;
    }

    private void Think(Walker p, float dt)
    {
        p.Chat = Math.Max(0, p.Chat - dt);
        p.Cooldown = Math.Max(0, p.Cooldown - dt);
        p.Think -= dt;
        if (p.Think > 0) return;
        p.Think = .34f + .023f * (p.Person.Id % 9);
        if (p.Person.Plan(_day)) Start(p);
        bool sheltered = p.Sheltering;
        Cover(p);
        // A queue at the awning is not a blockage on the original route.
        if (sheltered != p.Sheltering)
        {
            p.Wait = 0;
            p.Rest = 0;
        }
        if (p.Cooldown <= 0 && p.Chat <= 0 && !p.Sheltering) Meet(p);
    }

    private void Start(Walker p)
    {
        if (p == _guest || p == _vendor) _guest = null;
        p.Leaving = false;
        p.Stops = 0;
        p.WaitingLook = Vector3.Zero;
        p.Depart = p.Wait = p.Rest = 0;
        p.Pickup = p == _curbWalker && p.Person.Goal == Errand.Queue;
        p.Back = false;
        p.Target = p.Person.Goal switch
        {
            Errand.Home or Errand.Close => p.Home,
            Errand.Meet or Errand.Rest or Errand.Eat => p.A.Lerp(p.B, .35f),
            _ => p.Work
        };
        p.NextStop = p.Home;
        if (p.Person.Job == Trade.Pilgrim)
        {
            // Round and round until it is time to rest, then over to the houses, out of the others' way.
            p.Corners = p.Person.Goal == Errand.Circuit ? 1 << 20 : 0;
            if (p.Corners > 0) NextArc(p);
            else p.Target = Stupa + ((p.Body.Position - Stupa) with { Y = 0 }).Normalized() * (BoudhaPlan.KoraOut + .7f);
            p.Facing = Stupa - p.Body.Position;
        }
    }

    // The real path is seldom empty: small companies walk round besides the twelve on the middle of it, each on a
    // way of their own so that nobody walks into another's back. The first of each company walks by the wall.
    private void Pilgrims()
    {
        float bearing = .2f;
        foreach (int company in (ReadOnlySpan<int>)[2, 3, 1, 2, 3, 2, 1, 3, 2, 2])
        {
            for (int i = 0; i < company; i++)
            {
                // One who follows the wall turns where it does, at its corners.
                const float turn = Mathf.Tau / WallArcs;
                float a = i == 0 ? (Mathf.Round(bearing / turn - .5f) + .5f) * turn : bearing + i * .009f;
                var at = Stupa + Vector3.Back.Rotated(Vector3.Up, a) * BoudhaPlan.Kora;
                var p = Person(at, at, 0, Plain(at), Trade.Pilgrim);
                p.ByWall = i == 0;
                p.Orbit = i == 0 ? BoudhaPlan.Wall + ByWheels : BoudhaPlan.KoraIn + new[] { 0, 2.45f, 3.35f }[i];
                p.Body.Position = Ground(OnRound(p));
            }
            bearing += Mathf.Tau / 10 + .06f * (company - 2);
        }
    }

    // Nobody goes round in a cook's apron or a pilot's cap.
    private int Plain(Vector3 at)
    {
        int style = NextStyle(at);
        for (int i = 0; i < _publicCount && !_cast[style].ResourcePath.Contains("_Adult_"); i++) style = NextStyle(at);
        return style;
    }

    // Three metres or so at a time, and by the wall seven a side, the last at its corner.
    private const int PathArcs = 104, WallArcs = 7 * BoudhaPlan.Sides;
    private const float ByWheels = .56f;
    private readonly Shrine.Precinct _stupa;
    private readonly StupaPigeons _birds;

    private static Vector3 OnRound(Walker p)
    {
        const float side = Mathf.Tau / BoudhaPlan.Sides;
        float far = p.ByWall ? p.Orbit / Mathf.Cos(p.Bearing - Mathf.Round(p.Bearing / side) * side) : p.Orbit;
        if (p.Skirt > 0) far += .95f;
        return Stupa + Vector3.Back.Rotated(Vector3.Up, p.Bearing) * far;
    }

    private static void NextArc(Walker p)
    {
        // South -> west on the XZ plan. Keep the stupa on the walker's right.
        p.Skirt = Math.Max(0, p.Skirt - 1);
        float turn = Mathf.Tau / p.Arcs;
        // By the wall the arcs end at its corners, also after a step aside.
        p.Bearing = p.ByWall ? (Mathf.Ceil(p.Bearing / turn - .52f) - .5f) * turn : p.Bearing - turn;
        p.Target = OnRound(p);
    }

    private static void FaceToward(Walker p, Vector3 direction, float dt)
    {
        if (p.Person.Job == Trade.Vendor) return;
        if (direction.LengthSquared() < .001f) return;
        float yaw = Mathf.Atan2(-direction.X, -direction.Z);
        float current = p.Body.Rotation.Y;
        float turn = Mathf.AngleDifference(current, yaw);
        float limit = p.InHall ? dt * 3.2f : p.Stops > 0 ? dt * 4.5f : Mathf.Pi;
        p.Body.Rotation = Vector3.Up * (current + Mathf.Clamp(turn * Math.Min(1, dt * 6), -limit, limit));
    }

    private static void Stand(Walker p, float dt, Vector3 look)
    {
        p.Speed = 0;
        p.Body.Velocity = Vector3.Zero;
        FaceToward(p, look, dt);
        if (p.Standing) return;
        p.Standing = true;
        p.Motion!.Seek(p.Cycle + 1d / 30, true);
    }

    private void Act(Walker p, float dt, bool watch)
    {
        if (p.Over is { } over && over.Step(this, p, dt)) return;
        if (watch || p.Chat > 0)
        {
            Stand(p, dt, watch ? Vector3.Zero : p.Look - p.Body.Position);
            return;
        }
        if (p.Depart > 0 && !p.Sheltering)
        {
            p.Depart -= dt;
            if (p.Depart <= 0)
            {
                p.Leaving = true;
                p.Target = p.NextStop;
                p.Wait = 0;
            }
        }
        if (!p.Person.Travelling && !p.Sheltering && !p.Leaving)
        {
            Stand(p, dt, p.Stops > 0 ? p.WaitingLook : p.Facing);
            return;
        }
        var end = p.Sheltering ? p.Awning : p.Target;
        var delta = end - p.Body.Position;
        delta.Y = 0;
        if (delta.LengthSquared() > .0225f)
        {
            Walk(p, dt, delta);
            return;
        }
        if (p.Leaving && !p.Sheltering)
        {
            PauseAtStop(p);
            Stand(p, dt, p.Stops > 0 ? p.WaitingLook : p.B - p.A);
            return;
        }
        if (p.Corners > 1)
        {
            p.Corners--;
            NextArc(p);
            return;
        }
        Stand(p, dt, p.Facing);
        if (p.Person.Travelling && !p.Sheltering) Arrive(p, dt);
    }

    private void Walk(Walker p, float dt, Vector3 delta)
    {
        var heading = delta.Normalized();
        var body = p.Body;
        FaceToward(p, heading, dt);
        float pace = p.Person.Job == Trade.Pilgrim ? 1.06f :
            p.InHall ? .85f + .07f * (p.Person.Id % 5) : 1.23f + .04f * (p.Person.Id % 5);
        bool covered = p.FloorTrim > 0 || p.Sheltering && delta.LengthSquared() < 1;
        if (!covered && _day.Rain > 0)
        {
            var surface = RoadSurface.At(body.Position);
            pace *= 1 - _day.Rain * Math.Clamp(.84f - surface.Grip(_day.Rain), 0, .45f) * .45f;
        }
        // Keep the walk in phase with distance and the turn in phase with the feet.
        float alignment = Math.Max(0, -body.Basis.Z.Dot(heading));
        float approach = p.Corners > 1 ? pace : Math.Min(pace, .28f + delta.Length() * 1.8f);
        // Never carry speed backwards into a turn when the destination changes.
        p.Speed = alignment <= 0 ? 0 : Mathf.MoveToward(p.Speed, approach * alignment, dt * 3);
        var start = body.Position;
        bool blocked = body.TestMove(body.Transform, heading * .26f);
        if (!blocked)
        {
            body.Velocity = heading * p.Speed;
            body.MoveAndSlide();
            body.Position = Ground(body.Position);
        }
        float step = start.DistanceTo(body.Position);
        if (blocked || p.Speed > .25f && step < dt * .05f)
        {
            Stand(p, dt, heading);
            p.Wait += dt;
            // Somebody stands in the way round: a step aside, and past them.
            if (p.Wait > .7f && p.Corners > 1 && p.Person.Job == Trade.Pilgrim)
            {
                (p.Wait, p.Skirt) = (0, 3);
                p.Bearing = Mathf.Atan2(body.Position.X - Stupa.X, body.Position.Z - Stupa.Z) - .35f / p.Orbit;
                p.Target = OnRound(p);
            }
            if (p.Wait > 5 && !p.Sheltering && p.Corners == 0)
            {
                // Keep a completed trade intact when the player blocks the return path.
                if (p.Leaving && p.Person.Job == Trade.Buyer) p.Wait = 0;
                else if (p.Leaving && p.Person.BetweenVisits) PauseAtStop(p, blocked: true);
                else
                {
                    p.Person.Finish(_day, false);
                    p.Leaving = false;
                }
            }
            return;
        }
        if (step <= .00001f) return;
        Stride(p, step, backing: false, covered);
    }

    private void Stride(Walker p, float step, bool backing, bool covered)
    {
        p.Wait = 0;
        // Release the additive standing pose before the next stride owns those bones.
        if (p.Standing) p.Expression!.Release();
        p.Standing = false;
        double cycleLength = p.Style % 2 == 0 ? 1.60 : 1.50;
        int previous = (int)(2 * p.Stride / cycleLength);
        p.Stride += step;
        double phase = p.Stride / cycleLength % 1;
        p.Motion!.Seek(p.Cycle * (backing ? 1 - phase : phase), true);
        if ((int)(2 * p.Stride / cycleLength) != previous)
            Contacts.Foot(p.Body.Position, p.FloorTrim > 0, covered ? 0 : _day.Rain, player: false, speed: p.Speed);
    }

    private void Arrive(Walker p, float dt)
    {
        p.Rest += dt;
        if (p.Rest < (p.InHall ? .7f : p.Pickup ? 1.1f : 2.1f + p.Person.Id % 4 * .42f)) return;
        if (p.Pickup)
        {
            // Check the approaching cab once, then walk to the north pickup point.
            p.Pickup = false;
            p.Back = true;
            p.Target = p.A;
            p.Rest = 0;
            return;
        }
        if (p.Person.Goal is Errand.Buy or Errand.Deliver)
        {
            Exchange(p);
            return;
        }
        p.Person.Finish(_day, true);
        PauseAtStop(p);
    }
}
