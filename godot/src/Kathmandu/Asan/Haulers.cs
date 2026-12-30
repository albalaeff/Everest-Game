using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;
using Crate = Everest.Core.Kathmandu.Crate;

namespace Everest.Kathmandu.Asan;

/// <summary>The men with handcarts. Each brings a load in from one of the lanes, draws up beside a stall that is
/// waiting for it, carries the crates over one by one, takes the empties back and goes on to the next.</summary>
internal sealed partial class Crowd
{
    /// <summary>What is in one crate, and the colour of its plastic. <see cref="Good.Empties"/> are two in each other.</summary>
    private readonly record struct Parcel(Good Holds, Color Tint);

    /// <summary>Beside a stall: where its crates stand and its empties, and where a cart draws up for them.</summary>
    private sealed class Stop
    {
        internal Vector3 Full, Spare, Bay, Axis;
        /// <summary>The way one faces to put something down there.</summary>
        internal float Yaw;
        internal bool Fruit, Booked;
        /// <summary>Mira's, which only Hari serves.</summary>
        internal bool Miras;
        internal readonly List<Parcel> Stack = [];
        internal Parcel? Empties;
        internal float Since, WatchedUntil;
    }

    private sealed class Haul
    {
        internal readonly CartRound Round = new();
        internal readonly Parcel?[] Deck = new Parcel?[CartLoad.Berths];
        internal Ride Cart = null!;
        internal Soul Man = null!;
        internal AnimatableBody3D Body = null!;
        internal Stop? Stop;
        internal bool Fruit;
        /// <summary>Hari comes when he is sent for, and to Mira's stall alone unless somebody follows him.</summary>
        internal bool Hari, Sent;
        /// <summary>Somebody was near when he came to the end of a lane, so he couldn't vanish there.</summary>
        internal bool Watched;
        /// <summary>In his arms, and where it stood until he took it, or will stand once he lets go.</summary>
        internal Parcel? Hands;
        internal Transform3D Place;
        internal bool Grips = true, Done, Begun;
        /// <summary>How far round the shafts are turned from the cart's own way, and how far the nose is up.</summary>
        internal float Steer, Tilt;
        internal Vector3 Line;
        internal readonly Queue<Vector3> Legs = new();
        internal float Turn, Idle, Bump;
        /// <summary>The side on which he goes round whoever stands in his way, and for how long he keeps to it.</summary>
        internal float Dodge, Dodging;
        internal bool Parked => Round.Step != CartStep.Pull;
        internal bool Between => Round.Step is CartStep.Pull or CartStep.Park or CartStep.StepOut or CartStep.BackIn or CartStep.TakeUp;
    }

    private readonly List<Haul> _hauls = [];
    private readonly List<Stop> _stops = [];
    // Those the search on another thread has found, until it is done and the rest can have them.
    private Stop[] _found = [];
    private static readonly Good[] Vegetables = [Good.Tomatoes, Good.Cauliflowers, Good.Potatoes, Good.Onions], Fruit = [Good.Oranges, Good.Apples];
    private static readonly Color[] Plastics = [new("2a62b0"), new("b5372b"), new("2f7d4b"), new("d6a22b"), new("4b7fb8")];
    private static readonly Vector2 Low = new(-Handcart.Half - .03f, Handcart.Tail - .02f), High = new(Handcart.Half + .03f, Handcart.Tip + .04f);
    // From the middle of the cart to where he stands when he works at it.
    private const float Beside = Handcart.Half - .205f + Station.Before;

    private static Vector3 Flat(Vector3 v) => v with { Y = 0 };
    private static Vector3 Left(Vector3 way) => P(way.Z, -way.X);
    private static float Heading(Vector3 way) => Atan2(way.X, way.Z);
    // A place given across the cart (left is +x) and along it.
    private static Vector3 On(Ride r, float x, float z) => r.At + Left(r.Way) * x + r.Way * z;
    private static System.Numerics.Vector2 Local(Ride r, Vector3 p) => new(Flat(p - r.At).Dot(Left(r.Way)), Flat(p - r.At).Dot(r.Way));

    private void Handcarts()
    {
        for (int i = 0; i < 3; i++)
        {
            var ride = new Ride { Kind = "Cart", Body = new Node3D { Name = "AsanHandcart" + i, Visible = false }, Long = (Handcart.Tip + .3f - Handcart.Tail) / 2, Wide = Handcart.Half + .04f, Top = .96f - i * .06f, Hidden = true, Gone = 1e9f };
            ride.Fore = Handcart.Tail + ride.Long;
            _root.AddChild(ride.Body);
            foreach (var wheel in Handcart.Build(ride.Body, _tole.Surface, i)) ride.Wheels.Add((wheel, Handcart.Radius));
            var man = Add(Pick(r => (r & (i == 2 ? Role.Courier : Role.Porter)) != 0), Vector3.Zero, 0);
            (man.Size, man.Laden, man.Away) = (1, false, true);
            var body = new AnimatableBody3D { CollisionLayer = 0, CollisionMask = 0, SyncToPhysics = false };
            body.AddChild(new CollisionShape3D { Position = new(0, .55f, 0), Shape = new BoxShape3D { Size = new(Handcart.Half * 2, 1.1f, Handcart.Nose - Handcart.Tail) } });
            body.AddChild(new CollisionShape3D { Position = new(0, .5f, 1.45f), Shape = new BoxShape3D { Size = new(Station.Apart * 2 + .05f, .6f, 1) } });
            ride.Body.AddChild(body);
            var haul = new Haul { Cart = ride, Man = man, Body = body, Fruit = i > 0, Hari = i == 2 };
            (ride.Rider, ride.Haul, man.Haul) = (man, haul, haul);
            Play(man, Clip.Halt, true);
            _rides.Add(ride);
            _hauls.Add(haul);
        }
    }

    private Color Plastic() => Plastics[_random.Next(Plastics.Length)];
    private Parcel Crated(bool fruit) => new((fruit ? Fruit : Vegetables) is var from ? from[_random.Next(from.Length)] : default, Plastic());

    // Stalls that have been traded at for a while: some still have a morning's crates by them, most only empties.
    private void Stock()
    {
        foreach (var stop in _stops)
        {
            if (_random.Next(4) == 0) for (int i = 1 + _random.Next(CartRound.Stack); i > 0; i--) stop.Stack.Add(Crated(stop.Fruit));
            else if (_random.Next(4) > 0) stop.Empties = new(Good.Empties, Plastic());
            // Reserve the first delivery before the stall is visible. Keep the
            // same random sequence for the merchandise at all following stops.
            if (stop.Miras && stop.Stack.Count == CartRound.Stack) stop.Stack.RemoveRange(1, 2);
            stop.Since = -_random.NextSingle() * 60;
        }
    }

    private static bool FreightSeen(Vector3 offset, Vector3 ahead, float scale, float most, out float far)
    {
        far = offset.Length() / scale;
        return far < most && (far < 4 || offset.Dot(ahead) > -1.5f);
    }

    private const float StackReach = 45;

    // The crates are emptied while nobody is looking, and wait to be fetched.
    private void Unpack(Vector3 from, Vector3 ahead, float scale)
    {
        foreach (var stop in _stops)
        {
            if (stop.Stack.Count == 0 || stop.Booked || _time - stop.Since < 75) continue;
            if (_time < stop.WatchedUntil || FreightSeen(stop.Full - from, ahead, scale, StackReach, out _)) continue;
            stop.Empties ??= new(Good.Empties, stop.Stack[0].Tint);
            stop.Stack.Clear();
        }
    }

    private void Lade(Haul h)
    {
        h.Round.Begin(1 + _random.Next(5));
        h.Watched = false;
        // A few kinds, each in its own colour of crate.
        Parcel a = h.Hari ? new(Good.Oranges, Plastics[0]) : Crated(h.Fruit), b = h.Hari ? new(Good.Oranges, Plastics[3]) : Crated(h.Fruit);
        for (int i = 0; i < CartLoad.Berths; i++)
            h.Deck[i] = h.Round.Load[CartLoad.At(i)] == Crate.Full ? CartLoad.At(i).Column == 1 ? b : a : null;
        h.Hands = null;
    }

    // One of the two men, one frame on.
    private void Work(Haul h, float dt)
    {
        var (r, s) = (h.Cart, h.Man);
        if (r.Hidden)
        {
            if (h.Hari) { if (h.Sent && (r.Gone -= dt) <= 0) Enter(h); }
            else if (!h.Begun) Start(h);
            else if ((r.Gone -= dt) <= 0) Enter(h);
            if (r.Hidden) return;
        }
        switch (h.Round.Step)
        {
            case CartStep.Pull: Tow(h, dt); break;
            case CartStep.StepOut or CartStep.ToLoad or CartStep.Carry or CartStep.ToEmpties or CartStep.CarryBack or CartStep.ToShafts:
                if (Stroll(h, dt)) Next(h);
                break;
            case CartStep.BackIn:
                {
                    // Backwards between the shafts, with short steps.
                    var to = On(r, 0, Station.Tow);
                    float left = Flat(to - s.At).Length();
                    s.Yaw += Mathf.AngleDifference(s.Yaw, r.Yaw) * (1 - Exp(-6 * dt));
                    s.Speed = Mathf.MoveToward(s.Speed, left < .004f ? 0 : -Mathf.Clamp(left * 2.2f, .12f, .5f), dt * 1.6f);
                    s.At = s.At.MoveToward(to with { Y = Ground(to) }, -s.Speed * dt);
                    s.Way = Vector3.Zero;
                    Play(s, left < .12f ? Clip.Stand : Clip.Walk);
                    if (left < .004f) { s.Speed = 0; Next(h); }
                    break;
                }
            default:
                s.Speed = 0;
                s.Way = Vector3.Zero;
                if (h.Done) Next(h);
                break;
        }
        Set(h, dt);
    }

    private void Next(Haul h)
    {
        var (r, s, round) = (h.Cart, h.Man, h.Round);
        var step = round.Next();
        h.Done = false;
        h.Legs.Clear();
        float side = round.Side == 0 ? 1 : -1;
        switch (step)
        {
            case CartStep.StepOut: Go(On(r, 0, High.Y + .42f), r.Yaw); break;
            case CartStep.ToLoad or CartStep.CarryBack: Go(On(r, side * Beside, Column(round.Berth)), Heading(Left(r.Way) * -side)); break;
            case CartStep.Carry: Go(h.Stop!.Full - Ahead(h.Stop.Yaw) * Station.Before, h.Stop.Yaw); break;
            case CartStep.ToEmpties: Go(h.Stop!.Spare - Ahead(h.Stop.Yaw) * Station.Before, h.Stop.Yaw); break;
            case CartStep.ToShafts: Go(On(r, 0, High.Y + .42f), r.Yaw); break;
            case CartStep.Lift: Act(round.Berth.Layer == 0 ? Clip.Lift : Clip.LiftTop); break;
            case CartStep.Stow:
                h.Place = Berthed(r, round.Berth);
                Act(round.Berth.Layer == 0 ? Clip.Stow : Clip.StowTop);
                break;
            case CartStep.SetDown:
                h.Place = Stacked(h.Stop!, h.Stop!.Stack.Count);
                Act(h.Stop.Stack.Count switch { 0 => Clip.SetLow, 1 => Clip.SetMid, _ => Clip.SetTop });
                break;
            case CartStep.PickUp: Act(Clip.PickUp); break;
            case CartStep.Rest: Act(Clip.Brow); break;
            case CartStep.TakeUp: Act(Clip.TakeUp); break;
            case CartStep.Pull:
                h.Stop!.Booked = false;
                Onward(h, false);
                break;
        }

        void Act(Clip clip) => Play(s, clip);

        void Go(Vector3 to, float turn)
        {
            // Round his own cart if it is in between; out from the shafts and back to them there's nothing in the way.
            if (step is not CartStep.StepOut)
                foreach (var corner in Rounding.Legs(Local(r, s.At), Local(r, to), new(Low.X, Low.Y), new(High.X, High.Y), .42f, .17f)) h.Legs.Enqueue(On(r, corner.X, corner.Y));
            h.Legs.Enqueue(to);
            h.Turn = turn;
        }
    }

    private static Vector3 Ahead(float yaw) => P(Sin(yaw), Cos(yaw));
    private static float Column(Berth b) => (1 - b.Column) * .6f;

    // Where a crate stands on the deck, turned to whoever works on that side.
    private static Transform3D Berthed(Ride r, Berth b)
    {
        float side = b.Side == 0 ? 1 : -1;
        return r.Body.Transform * new Transform3D(new Basis(new(0, 0, side), Vector3.Up, new(-side, 0, 0)), new(side * (Handcart.Half - .205f), Station.Bed + b.Layer * Station.Stacked, Column(b)));
    }

    private Transform3D Stacked(Stop stop, int layer) => new(new Basis(Vector3.Up, stop.Yaw), stop.Full + Vector3.Up * (layer * Station.Stacked));

    // Between his palms, level whatever they do.
    private static Transform3D Embraced(Soul s)
    {
        var f = Frame(s);
        Vector3 left = f * s.Palm(0).Origin, right = f * s.Palm(1).Origin;
        var x = Flat(left - right).Normalized();
        return new(new Basis(x, Vector3.Up, x.Cross(Vector3.Up)), (left + right) / 2 + Vector3.Down * Station.Grasp);
    }

    // On its way between where it stood and his arms, a crate goes over from the one's exact place to the other's.
    private static Transform3D InArms(Haul h)
    {
        var s = h.Man;
        var held = Embraced(s);
        if (h.Round.Step is not (CartStep.Lift or CartStep.PickUp or CartStep.SetDown or CartStep.Stow)) return held;
        float cue = s.Look.Moves.Cues[s.Clip][0].Frame, off = (s.Frame - cue) / Acting.Rate;
        float w = h.Round.Step is CartStep.Lift or CartStep.PickUp ? 1 - Mathf.SmoothStep(0, .5f, off) : Mathf.SmoothStep(-.5f, 0, off);
        return held.InterpolateWith(h.Place, w);
    }

    // What his hands do at a moment of a gesture. Both do the same, so the left one speaks for them.
    private void Handle(Haul h, Cue cue)
    {
        if (cue.Hand != 0) return;
        var (round, stop) = (h.Round, h.Stop);
        switch (round.Step, cue.Act)
        {
            case (CartStep.Park, Everest.Kathmandu.Asan.Act.Put): h.Grips = false; Knock(h, .9f); break;
            case (CartStep.TakeUp, Everest.Kathmandu.Asan.Act.Grab): h.Grips = true; break;
            case (CartStep.Lift, Everest.Kathmandu.Asan.Act.Grab):
                h.Place = Berthed(h.Cart, round.Berth);
                (h.Hands, h.Deck[CartLoad.Index(round.Berth)]) = (h.Deck[CartLoad.Index(round.Berth)], null);
                break;
            case (CartStep.PickUp, Everest.Kathmandu.Asan.Act.Grab):
                h.Place = new(new Basis(Vector3.Up, stop!.Yaw), stop.Spare);
                (h.Hands, stop.Empties) = (stop.Empties, null);
                break;
            case (CartStep.SetDown, Everest.Kathmandu.Asan.Act.Put):
                stop!.Stack.Add(h.Hands!.Value);
                (h.Hands, stop.Since) = (null, _time);
                Knock(h, .78f);
                break;
            case (CartStep.Stow, Everest.Kathmandu.Asan.Act.Put):
                h.Deck[CartLoad.Index(round.Berth)] = h.Hands;
                h.Hands = null;
                Knock(h, 1.15f);
                break;
        }
    }

    // Halfway up a lane to the stall that's nearest to being seen, as if he'd come in a minute ago.
    private void Start(Haul h)
    {
        (h.Begun, h.Cart.Gone) = (true, 2 + _random.NextSingle() * 6);
        Lade(h);
        if (_busy < .2f || Wanted(h, null) is not { } stop) return;
        var field = _riding!.Result[Ways.Gates.Length + _stops.IndexOf(stop)];
        for (int i = 0; i < 400; i++)
        {
            var p = stop.Bay + P(_random.NextSingle() * 60 - 30, _random.NextSingle() * 60 - 30);
            if (_troupe.Watched(p) || !_ways!.Free(p, .9f) || _ways.Far(field, p) is < 14 or > 34 || _rides.Any(o => !o.Hidden && o.At.DistanceSquaredTo(p) < 49)) continue;
            Appear(h, p, stop);
            return;
        }
    }

    private void Enter(Haul h)
    {
        var gate = Ason + Ways.Gates[h.Hari ? Lane : _random.Next(6)];
        if (_busy < .2f && !h.Hari || _troupe.Watched(gate, 26) || _rides.Any(o => !o.Hidden && o.At.DistanceSquaredTo(gate) < 36)) { h.Cart.Gone = 1.5f; return; }
        Lade(h);
        if (Wanted(h, gate) is { } stop) Appear(h, gate, stop);
        else h.Cart.Gone = 5;
    }

    private void Appear(Haul h, Vector3 at, Stop stop)
    {
        var (r, s) = (h.Cart, h.Man);
        Bound(h, stop);
        r.Way = Flat(_ways!.Down(Field(r), at, 6) - at).Normalized();
        r.At = at - r.Way * Station.Tow;
        r.At.Y = _ways.Floor(r.At, 0);
        r.Yaw = Heading(r.Way);
        s.At = at with { Y = Ground(at) };
        (s.Yaw, r.Hidden, s.Away, s.Speed, r.Speed, h.Steer) = (r.Yaw, false, false, 0, 0, 0);
        Play(s, Clip.Pull, true);
    }

    private ushort[] Field(Ride r) => _riding!.Result[r.Goal];

    private void Bound(Haul h, Stop? stop, int gate = 0)
    {
        if (h.Stop is not null) h.Stop.Booked = false;
        h.Stop = stop;
        h.Line = Vector3.Zero;
        if (stop is not null) stop.Booked = true;
        h.Cart.Goal = stop is null ? gate : Ways.Gates.Length + _stops.IndexOf(stop);
    }

    /// <summary>A stall that has run out of what he brings, or once he is sold out, one with empties to go back. Not one
    /// he'd have to turn right round for, unless he is <paramref name="turning"/> anyway. One close to the player goes
    /// first: a delivery nobody sees is a wasted one.</summary>
    private Stop? Wanted(Haul h, Vector3? from, bool turning = false)
    {
        if (h.Hari && h.Sent)
        {
            if (_stops.Find(s => s.Miras) is not { Booked: false } hers || !MakeRoom(hers)) return null;
            h.Sent = false;
            return hers;
        }
        // Three or four stalls make a round, and Hari has only Mira's. With somebody at his heels he can't be gone, and works on.
        if (!h.Watched && (h.Hari || h.Round.Stops > 3)) return null;
        var load = h.Round.Load;
        bool sold = load.Count(Crate.Full) == 0;
        if (sold && load.Room(0) is null && load.Room(1) is null) return null;
        Stop? best = null;
        float least = 1e9f;
        for (int i = 0; i < _stops.Count; i++)
        {
            var stop = _stops[i];
            if (stop.Booked || stop.Miras || stop == h.Stop || (sold ? stop.Empties is null : stop.Stack.Count > 0 || stop.Fruit != h.Fruit)) continue;
            float want = stop.Bay.DistanceTo(_player) + _random.NextSingle() * 10;
            var field = _riding!.Result[Ways.Gates.Length + i];
            if (from is { } at && _ways!.Far(field, at) is < 9 or > 150) continue;
            if (from is { } start && !h.Cart.Hidden)
            {
                if (!turning && Flat(_ways!.Down(field, start, 6) - start).Normalized().Dot(h.Cart.Way) < .45f) continue;
                want += _ways!.Far(field, start) * .3f;
            }
            if (want < least) (least, best) = (want, stop);
        }
        return best;
    }

    // Which of the gates is the far end of the lane where Mira has her stall.
    private const int Lane = 4;

    internal enum Turn { Away, Coming, Handing, Going }

    /// <summary>What Hari is at, where he stands and faces, and whether Mira has her first crate.</summary>
    internal (Turn Doing, Vector3 At, float Yaw, bool Served) Hari
    {
        get
        {
            var h = _hauls[^1];
            var doing = h.Cart.Hidden ? h.Sent ? Turn.Coming : Turn.Away : h.Stop is null ? Turn.Going : h.Parked ? Turn.Handing : Turn.Coming;
            return (doing, h.Man.At, h.Man.Yaw, h.Round.Stops > 0 && (h.Stop is null || h.Stop.Stack.Count > 0));
        }
    }

    // Keep the delivery pending while a full stack is in the picture. Enter
    // retries from the lane without cancelling the errand or removing visible crates.
    private bool MakeRoom(Stop stop)
    {
        if (stop.Stack.Count < CartRound.Stack) return true;
        if (_time < stop.WatchedUntil || _troupe.Watched(stop.Full, 18)) return false;
        stop.Stack.RemoveRange(1, 2);
        return true;
    }

    /// <summary>He is due at Mira's. If nobody could have seen him come, he is only a few steps away from it.</summary>
    internal bool Send(bool near)
    {
        var h = _hauls[^1];
        if (!Open || !h.Cart.Hidden || _stops.Find(s => s.Miras) is not { } stop) return false;
        (h.Sent, h.Cart.Gone) = (true, 0);
        if (!near || !MakeRoom(stop) || _troupe.Watched(stop.Bay) && _player.DistanceSquaredTo(stop.Bay) > 24 * 24) return true;
        Lade(h);
        var line = stop.Axis * (stop.Axis.Dot(StreetLife.Tray.Basis.X) < 0 ? -1 : 1);
        h.Sent = false;
        Appear(h, stop.Bay - line * 4.4f, stop);
        return true;
    }

    // On to the next stall, or out by whichever lane lies ahead.
    private void Onward(Haul h, bool turning)
    {
        var (r, man) = (h.Cart, h.Man);
        if (Wanted(h, man.At, turning) is { } stop) { Bound(h, stop); return; }
        int best = 0;
        float most = -9;
        for (int g = 0; g < Ways.Gates.Length; g++)
        {
            float d = _ways!.Far(_riding!.Result[g], man.At);
            float ahead = Flat(_ways.Down(_riding.Result[g], man.At, 6) - man.At).Normalized().Dot(r.Way) * 2 + Min(d, 30) / 30 + _random.NextSingle() * .4f;
            if (ahead > most) (most, best) = (ahead, g);
        }
        Bound(h, null, best);
    }

    // He walks at the end of the shafts and the axle comes after him, wherever its wheels are pointing.
    private void Tow(Haul h, float dt)
    {
        var (r, s) = (h.Cart, h.Man);
        if (h.Stop is null && (Ason + Ways.Gates[r.Goal]) is var goal && Flat(goal - s.At).LengthSquared() < 9)
        {
            if (!_troupe.Watched(s.At, 26))
            {
                (r.Hidden, r.Gone, r.Body.Visible, s.Away, h.Body.CollisionLayer) = (true, 4 + _random.NextSingle() * 10, false, true, 0);
                return;
            }
            // Followed to the end of the lane, he remembers another stall.
            h.Watched = true;
            Onward(h, true);
        }
        // On his way out he still calls where he is wanted.
        else if (h.Stop is null && r.Tick % 60 == 30 && Wanted(h, s.At) is { } call) Bound(h, call);
        float top = r.Top;
        if (h.Stop is { } stop)
        {
            // Close to the stall he draws up along the bay's own line, and slows as the load comes level with it.
            if (h.Line == Vector3.Zero && r.Tick % 6 == 0) h.Line = Lined(s.At, r.Way, stop);
            if (h.Line != Vector3.Zero)
            {
                float left = Flat(stop.Bay - r.At).Dot(h.Line);
                r.Aim = stop.Bay + h.Line * (Flat(s.At - stop.Bay).Dot(h.Line) + 1.5f);
                top = Min(top, .16f + Max(0, left) * .75f);
                if (left < .03f) { Arrive(h, stop); return; }
            }
        }
        if (++r.Tick % 6 == 0 && h.Line == Vector3.Zero) r.Aim = _ways!.Down(Field(r), s.At, 6);
        var want = Flat(r.Aim - s.At).Normalized();
        float gap = Clear(r, s.At, Ahead(r.Yaw + h.Steer), .35f, ref want);
        want = Dodge(h, want, dt);
        // Held up close to somebody he turns the shafts further than he would on the way.
        float most = r.Wait > 1 ? 1.2f : .8f, steer = Mathf.Clamp(Mathf.AngleDifference(r.Yaw, Heading(want)), -most, most);
        h.Steer = Mathf.MoveToward(h.Steer, steer, dt * 1.5f);
        top *= Mathf.Clamp(1.2f - Abs(h.Steer) * .8f, .4f, 1) * Mathf.Clamp((gap - .2f) * .9f, 0, 1);
        r.Wait = top < .12f ? r.Wait + dt : Max(0, r.Wait - dt);
        if (r.Wait > 3 && gap > .12f) top = Max(top, .3f);
        r.Speed = Mathf.MoveToward(r.Speed, top, dt * (top < r.Speed ? 1.6f : .55f));
        var way = Ahead(r.Yaw + h.Steer);
        var next = s.At + way * r.Speed * dt;
        if (!_ways!.Free(next, .3f) && _ways.Free(s.At, .3f)) next = s.At.Lerp(next, .3f) + Flat(_ways.Down(Field(r), s.At, 2) - s.At).Normalized() * dt * .3f;
        var along = Flat(next - r.At);
        float rolled = along.Length() - Station.Tow;
        r.Way = along.Normalized();
        r.Yaw = Heading(r.Way);
        r.At = Flat(next - r.Way * Station.Tow) + Vector3.Up * r.At.Y;
        s.At = Flat(next) + Vector3.Up * Mathf.Lerp(s.At.Y, Ground(next), 1 - Exp(-13 * dt));
        (s.Yaw, s.Speed, s.Way) = (r.Yaw, r.Speed, way * r.Speed);
        // Each wheel turns by its own share of a bend.
        float bend = Sin(h.Steer) * r.Speed * dt / Station.Tow * Handcart.Track;
        for (int i = 0; i < 2; i++) r.Wheels[i].Wheel.RotateX((rolled + (i == 0 ? -bend : bend)) / Handcart.Radius);
        h.Idle = r.Speed < .06f ? h.Idle + dt : 0;
        if (r.Speed > .1f) Play(s, Clip.Pull);
        else if (h.Idle > .25f) Play(s, Clip.Halt);
        if ((h.Bump -= Max(0, rolled)) < 0)
        {
            h.Bump = .9f + _random.NextSingle() * 1.6f;
            Knock(h, .55f + _random.NextSingle() * .1f, true);
        }
    }

    // Which way along the bay, once there's a clear run to the near end of it. A cart needs a few metres to come straight.
    private Vector3 Lined(Vector3 at, Vector3 way, Stop stop)
    {
        var to = Flat(stop.Bay - at);
        if (to.Length() > 8.5f) return Vector3.Zero;
        var line = stop.Axis * (stop.Axis.Dot(way) < 0 ? -1 : 1);
        if (to.Length() < 3.4f) return line;
        var run = to - line * Min(3, to.Dot(line) * .5f);
        for (float t = .4f; t < run.Length(); t += .4f) if (!_ways!.Free(at + run.Normalized() * t, .5f)) return Vector3.Zero;
        return line;
    }

    // Past the nearest one who stands where he is going, the player like anybody else, wide enough for the cart as well.
    private Vector3 Dodge(Haul h, Vector3 want, float dt)
    {
        var at = h.Man.At;
        var (nearest, clear) = (Vector3.Zero, 0f);
        void Look(Vector3 p, float room)
        {
            var d = Flat(p - at);
            float far = d.Length();
            if (far > 3.2f || far < .01f || d.Dot(want) < 0 || Abs(d.Dot(Left(want))) > room) return;
            if (nearest == Vector3.Zero || far < nearest.Length()) (nearest, clear) = (d, room);
        }
        Look(_player, .82f);
        var (kx, kz) = Key(at + want * 1.6f);
        for (int x = kx - 2; x <= kx + 2; x++)
            for (int z = kz - 2; z <= kz + 2; z++)
                if (_near.TryGetValue((x, z), out var list)) foreach (var s in list) if (s != h.Man && s.Speed < .25f) Look(s.At, .7f);
        if (nearest == Vector3.Zero)
        {
            if ((h.Dodging -= dt) < 0) h.Dodge = 0;
            return want;
        }
        float bearing = Mathf.AngleDifference(Heading(want), Heading(nearest)), wide = Asin(Min(.94f, clear / nearest.Length()));
        if (h.Dodge == 0)
        {
            h.Dodge = bearing > 0 ? -1 : 1;
            bool Open(float side) => _ways!.Free(at + Ahead(Heading(nearest) + side * wide) * (nearest.Length() + .4f), .5f);
            if (!Open(h.Dodge) && Open(-h.Dodge)) h.Dodge *= -1;
        }
        h.Dodging = .8f;
        return Ahead(Heading(want) + Mathf.Clamp(bearing + h.Dodge * wide, -1.25f, 1.25f));
    }

    private void Arrive(Haul h, Stop stop)
    {
        var r = h.Cart;
        float across = Flat(stop.Full - r.At).Dot(Left(r.Way));
        r.Speed = r.Wait = h.Steer = 0;
        if (Abs(across) < 1 || !h.Round.Arrive(across > 0 ? 0 : 1, stop.Stack.Count, stop.Empties is not null)) { Onward(h, false); return; }
        h.Done = false;
        h.Man.Speed = 0;
        Play(h.Man, Clip.Park);
    }

    // The cart on its wheels, its nose as high as his hands hold it, and solid to the player's shins.
    private void Set(Haul h, float dt)
    {
        var (r, s) = (h.Cart, h.Man);
        const float reach = Station.Tow - Station.Trail;
        float floor = (_ways!.Floor(On(r, Handcart.Track, 0), r.At.Y) + _ways.Floor(On(r, -Handcart.Track, 0), r.At.Y)) / 2;
        r.At.Y = Mathf.Lerp(r.At.Y, floor, 1 - Exp(-14 * dt));
        float tilt;
        if (h.Grips)
        {
            var f = Frame(s);
            tilt = Asin(Mathf.Clamp((((f * s.Palm(0)).Origin.Y + (f * s.Palm(1)).Origin.Y) / 2 - r.At.Y - Station.Shaft) / reach, -.3f, .3f));
        }
        else tilt = Atan((_ways.Floor(On(r, 0, .84f), r.At.Y) - r.At.Y) / .84f);
        h.Tilt = Mathf.Lerp(h.Tilt, tilt, 1 - Exp(-18 * dt));
        var basis = new Basis(Vector3.Up, r.Yaw) * new Basis(Vector3.Right, -h.Tilt);
        r.Body.Transform = new(basis, r.At + Vector3.Up * Handcart.Radius - basis.Y * Handcart.Radius);
        r.Body.Visible = true;
        h.Body.CollisionLayer = !_driving && r.At.DistanceSquaredTo(_player) < 25 ? 8u : 0;
    }

    /// <summary>On foot along his few straight legs, giving way like anybody else, and square to what he came for at the end.</summary>
    private bool Stroll(Haul h, float dt)
    {
        var s = h.Man;
        Carried(s);
        bool last = h.Legs.Count == 1, laden = h.Hands is not null;
        var to = h.Legs.Peek();
        var d = Flat(to - s.At);
        float left = d.Length();
        if (last && left < .07f)
        {
            s.Speed = Mathf.MoveToward(s.Speed, 0, dt * 3);
            s.Way = Vector3.Zero;
            Face(s, h.Turn, dt);
            s.At = s.At.MoveToward(to with { Y = Ground(to) }, dt * .25f);
            float off = Abs(Mathf.AngleDifference(s.Yaw, h.Turn));
            Play(s, off > .12f ? laden ? Clip.BearTurn : Clip.Shuffle : laden ? Clip.Bear : Clip.Stand);
            return off < .02f && Abs(s.Swing) < .06f && left < .002f;
        }
        if (!last && left < .25f) { h.Legs.Dequeue(); return false; }
        var want = d / left;
        float yaw = Heading(want), round = Abs(Mathf.AngleDifference(s.Yaw, yaw));
        // Somebody in his place: he waits for them to see him.
        bool barred = last && left < 1.3f && (Flat(_player - to).Length() < .55f || _near.TryGetValue(Key(to), out var there) && there.Any(o => o != s && Flat(o.At - to).Length() < .4f));
        if (barred || round > .75f && s.Speed < .3f)
        {
            s.Speed = Mathf.MoveToward(s.Speed, 0, dt * 2.4f);
            s.Way = Vector3.Zero;
            Face(s, yaw, dt);
            if (s.Speed < .08f) Play(s, round > .12f ? laden ? Clip.BearTurn : Clip.Shuffle : laden ? Clip.Bear : Clip.Stand);
            return false;
        }
        float pace = (laden ? .82f : 1.08f) * Mathf.Clamp(left * 1.6f, last ? .28f : .6f, 1) * Mathf.Clamp(1.35f - round, .2f, 1);
        var push = Vector3.Zero;
        var right = P(-want.Z, want.X);
        // The last step is to an exact place, and isn't argued about.
        if (left > .6f || !last)
        {
            Jostle(s, want, right, s.Stuck > .7f, ref push, ref pace);
            Mind(s, want, ref push, ref pace);
            foreach (var v in _rides) if (!v.Hidden && v != h.Cart) Meet(s, v.Middle, v.Way * v.Speed, v.Long, v.Wide, want, right, ref push, ref pace);
        }
        var velocity = (want * pace + push * .7f).LimitLength(1.15f);
        s.Way = s.Way.Lerp(velocity, 1 - Exp(-7 * dt));
        var next = s.At + s.Way * dt;
        if (!_ways!.Free(next) && _ways.Free(s.At) && !last) next = s.At + want * pace * dt;
        next = Past(s, Aside(s, next, dt, h.Between ? h.Cart : null));
        float moved = Flat(next - s.At).Length();
        s.Stuck = moved < .2f * dt ? s.Stuck + dt : Max(0, s.Stuck - dt * 2);
        s.At = next with { Y = Mathf.Lerp(s.At.Y, Ground(next), 1 - Exp(-13 * dt)) };
        s.Speed = Mathf.Lerp(s.Speed, moved / Max(dt, .001f), 1 - Exp(-7 * dt));
        if (s.Way.LengthSquared() > .01f) Face(s, Heading(s.Way), dt);
        if (s.Speed > .12f) Play(s, laden ? Clip.Carry : Clip.Walk);
        return false;
    }

    // Everything in crates: on the decks, by the stalls, in arms.
    private void Freight(Vector3 eye, Vector3 ahead, float scale)
    {
        void Draw(Parcel p, Transform3D at, float far)
        {
            if (p.Holds == Good.Empties) { Show(Good.Empties, at, p.Tint, far); return; }
            Show(Good.Crate, at, p.Tint, far);
            Show(p.Holds, at, Colors.White, far);
        }
        foreach (var h in _hauls)
        {
            if (h.Cart.Hidden || !FreightSeen(h.Cart.At - eye, ahead, scale, 70, out _)) continue;
            for (int i = 0; i < CartLoad.Berths; i++)
                if (h.Deck[i] is { } p && Berthed(h.Cart, CartLoad.At(i)) is var at) Draw(p, at, at.Origin.DistanceTo(eye) / scale);
            if (h.Hands is { } held) Draw(held, InArms(h), h.Man.At.DistanceTo(eye) / scale);
        }
        foreach (var stop in _stops)
        {
            if (!FreightSeen(stop.Full - eye, ahead, scale, StackReach, out float far)) continue;
            stop.WatchedUntil = _time + WareGrace;
            for (int i = 0; i < stop.Stack.Count; i++) Draw(stop.Stack[i], Stacked(stop, i), far);
            if (stop.Empties is { } spare) Draw(spare, new(new Basis(Vector3.Up, stop.Yaw), stop.Spare), far);
        }
    }

    /// <summary>For pictures and checks: where one of the men, his cart and his crate are, and what he is at.</summary>
    internal (Vector3 Cart, float CartYaw, Vector3 Man, float ManYaw, string Doing)? Hauling(int nth) => _hauls[nth] is var h && h.Cart.Hidden ? null
        : (h.Cart.At, h.Cart.Yaw, h.Man.At, h.Man.Yaw, $"{h.Round.Step} {h.Man.Clip} crates {h.Round.Load.Count(Crate.Full)} empties {h.Round.Load.Count(Crate.Empty)} by the stall {h.Stop?.Stack.Count}");
}
