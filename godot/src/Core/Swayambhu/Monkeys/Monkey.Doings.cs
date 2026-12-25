using System;
using System.Collections.Generic;
using System.Numerics;
using static Everest.Core.Swayambhu.Monkeys.Turns;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>What a monkey does, step by step. Every script gives back control once a step and may be broken off then.</summary>
public sealed partial class Monkey
{
    private bool _failed;

    // ------------------------------------------------------------------ getting about

    private IEnumerable<bool> Wait(float seconds)
    {
        for (float end = _troop.Time + seconds; _troop.Time < end;) yield return true;
    }

    /// <summary>Goes to a place. Near stops it that far off. It sets _failed if there is no way or it gets stuck.</summary>
    private IEnumerable<bool> Go(Vector3 to, float pace, float near = 0, Func<Vector3>? moving = null)
    {
        _failed = false;
        for (int tries = 0; tries < 3; tries++)
        {
            while (Way.Busy) yield return true;
            if (Way.Going is Going.Hanging)
            {
                Way.Leave();
                while (Way.Busy) yield return true;
            }
            // Getting up from sitting takes a moment.
            if (Body.Act is not (Act.Stand or Act.Go) && pace < 2.5f)
            {
                Body.Do(Act.Stand, .13f);
                foreach (var _ in Wait(.18f)) yield return true;
            }
            while (!_troop.MaySearch()) yield return true;
            if (_troop.Route(this, to, out int patch) is not { } route) { _failed = true; yield break; }
            Way.Face = null;
            Way.Follow(route, patch);
            float still = 0, planned = _troop.Time, best = float.MaxValue;
            bool again = false;
            while (!Way.There)
            {
                Way.Pace = pace * Body.Size switch { < .5f => .8f, < .8f => .92f, _ => 1 };
                if (near > 0 && !Way.Busy && Far(moving?.Invoke() ?? to) < near) { Way.Stop(); yield break; }
                if (moving is not null && !Way.Busy && _troop.Time - planned > .6f && Vector3.Distance(moving(), Way.Goal) > .7f) { to = moving(); again = true; tries--; break; }
                // No nearer for a while: something is in the way, and another way is looked for.
                float left = Way.Remaining;
                if (left < best - .05f || Way.Busy) (best, still) = (left, 0);
                else still += _troop.Dt;
                if (still > 1.4f) { again = true; break; }
                yield return true;
            }
            if (!again) yield break;
        }
        _failed = true;
        Way.Stop();
    }

    private IEnumerable<bool> Turn(Vector3 toward, float most = 1.4f)
    {
        Way.Face = toward;
        for (float end = _troop.Time + most; _troop.Time < end;)
        {
            var way = (toward - At).Flat(Vector3.UnitY);
            if (way.LengthSquared() < .01f || Vector3.Dot(Vector3.Normalize(way), Body.Ahead.Flat(Vector3.UnitY)) > .96f) break;
            yield return true;
        }
    }

    /// <summary>A seat with a view that nobody has and nobody mightier is close to.</summary>
    private Seat? Pick(Vector3 round, float reach, float high, Vector3? away = null, float lazy = 4.5f)
    {
        _troop.Seats.Around(round, reach, _seats);
        Seat? best = null;
        float most = -9;
        for (int i = 0; i < 26 && _seats.Count > 0; i++)
        {
            var seat = _seats[_dice.Next(_seats.Count)];
            float worth = _dice.NextSingle() * .8f + Math.Min(seat.High, high) / Math.Max(high, .1f) - Vector3.Distance(seat.At, At) / (away is null ? lazy : reach * 2.5f) - (away is null ? MathF.Abs(seat.At.Y - At.Y) * .14f : 0);
            if (away is { } from) worth += Clamp((Vector3.Distance(seat.At, from) - Far(from)) / 5, -2, 1.5f);
            if (_troop.Taken(seat.At, this)) worth -= 4;
            if (worth > most) (most, best) = (worth, seat);
        }
        return most > -1.5f ? best : null;
    }

    // ------------------------------------------------------------------ alone

    private IEnumerable<bool> Watch()
    {
        while (Way.Busy) yield return true;
        if (Way.Going is Going.Walking) Way.Stop();
        bool sits = Body.Act is not (Act.Stand or Act.Go) || Chance(.75f);
        Body.Do(sits ? Act.Sit : Act.Stand, .16f);
        foreach (var _ in Wait(Roll(2.5f, 7))) yield return true;
        if (sits) foreach (var _ in Fidget()) yield return true;
    }

    // The small things a sitting monkey does.
    private IEnumerable<bool> Fidget()
    {
        float p = _dice.NextSingle();
        var (act, seconds) = p < .24f ? (Act.Scratch, Roll(1.6f, 3.6f)) : p < .42f ? (Act.Pick, Roll(1.8f, 4.5f)) : p < .50f && Role is not Role.Infant ? (Act.Yawn, 2.1f) : (Act.Sit, Roll(2, 6));
        Body.Do(act, .13f);
        foreach (var _ in Wait(seconds)) yield return true;
        Body.Do(Act.Sit, .15f);
        foreach (var _ in Wait(Roll(.8f, 3))) yield return true;
    }

    private IEnumerable<bool> Rest()
    {
        if (Holds is { } thing)
        {
            foreach (var _ in Enjoyed(thing)) yield return true;
            yield break;
        }
        // The best places go to the mightiest; the rest make do.
        var station = _troop.Station;
        if (_troop.Night > .5f)
        {
            foreach (var _ in Sleep()) yield return true;
            yield break;
        }
        _bed = null;
        var round = Far(station.At) < station.Reach * 1.4f ? At : station.At;
        if ((Tired > .3f || Chance(.4f)) && Pick(round, 9, Mix(.8f, 3.5f, Rank)) is { } seat && Far(seat.At) > .4f)
        {
            foreach (var _ in Go(seat.At, Roll(.55f, 1.0f))) yield return true;
            if (!_failed) foreach (var _ in Turn(seat.At + new Vector3(-MathF.Sin(seat.Yaw), 0, -MathF.Cos(seat.Yaw)))) yield return true;
        }
        Body.Do(Act.Sit, .17f);
        foreach (var _ in Wait(Roll(4, 9))) yield return true;
        for (int i = _dice.Next(3, 8); i > 0; i--)
        {
            foreach (var _ in Fidget()) yield return true;
            if (Tired < .45f || Chance(.4f)) continue;
            Body.Do(Role is Role.Alpha or Role.Juvenile && Chance(.35f) ? Act.Sprawl : Act.Doze, .3f);
            foreach (var _ in Wait(Roll(8, 24))) yield return true;
            Body.Do(Act.Sit, .25f);
            foreach (var _ in Wait(Roll(1, 4))) yield return true;
        }
    }

    // For the night they go up: a roof, a ledge, a bough. There they doze till it is light, stirring now and then.
    private IEnumerable<bool> Sleep()
    {
        for (int tries = 0; tries < 4 && (_bed is not { } bed || Far(bed) > 1); tries++)
        {
            if (Pick(At, 16, 6, null, 14) is not { } seat) break;
            foreach (var _ in Go(seat.At, Roll(.6f, 1.1f))) yield return true;
            if (_failed) continue;
            _bed = seat.At;
            foreach (var _ in Turn(seat.At + new Vector3(-MathF.Sin(seat.Yaw), 0, -MathF.Cos(seat.Yaw)))) yield return true;
        }
        Body.Do(Act.Sit, .3f);
        foreach (var _ in Wait(Roll(1, 6))) yield return true;
        while (_troop.Night > .5f)
        {
            Body.Do(Act.Doze, .4f);
            foreach (var _ in Wait(Roll(25, 80))) yield return true;
            if (Chance(.6f)) foreach (var _ in Fidget()) yield return true;
        }
    }

    private IEnumerable<bool> Forage()
    {
        // Along the ground from one find to the next, never straight on.
        for (int i = _dice.Next(3, 7); i > 0; i--)
        {
            if (_troop.Bait(this, i % 3 == 0 ? 7 : 2.6f) is not { } spot) break;
            foreach (var _ in Go(spot, Roll(.45f, .95f))) yield return true;
            if (_failed) break;
            Body.Do(Act.Forage, .15f);
            float end = _troop.Time + Roll(6, 19);
            while (_troop.Time < end)
            {
                Hunger = Math.Max(0, Hunger - _troop.Dt * .022f);
                yield return true;
            }
            if (Chance(.3f))
            {
                Body.Do(Act.Eat, .15f);
                foreach (var _ in Wait(Roll(2.5f, 6))) { Hunger = Math.Max(0, Hunger - _troop.Dt * .03f); yield return true; }
            }
            if (Hunger < .08f) break;
        }
    }

    private IEnumerable<bool> Follow()
    {
        var station = _troop.Station;
        float angle = Roll(0, MathF.Tau), far = station.Reach * MathF.Sqrt(_dice.NextSingle());
        var goal = station.At + new Vector3(MathF.Sin(angle) * far, 0, MathF.Cos(angle) * far);
        // Mothers wait until the little one holds on.
        foreach (var young in Young)
            if (young.Role is Role.Infant) for (float end = _troop.Time + 4; !young.Carried && _troop.Time < end;) yield return true;
        if (Chance(.4f)) _troop.Cry(this, Call.Coo);
        foreach (var _ in Go(_troop.Floor(goal) ?? station.At, Roll(.8f, 1.35f) + (Role is Role.Juvenile ? Roll(0, 1.4f) : 0))) yield return true;
    }

    // Down the stair's rail, or up to a line of flags to swing.
    private IEnumerable<bool> Ride(bool rail)
    {
        _slid = _troop.Time + Roll(25, 80);
        if (_troop.Near(this, rail) is not { } place) yield break;
        var (thread, s, from) = place;
        foreach (var _ in Go(from, Roll(1.2f, 2.4f))) yield return true;
        if (_failed || _troop.Used(thread, this)) yield break;
        var point = thread.At(s, out _);
        Eye(() => point, 3);
        foreach (var _ in Turn(point, .8f)) yield return true;
        Body.Amount = .7f;
        Body.Do(Act.Crouch, .1f);
        foreach (var _ in Wait(Roll(.25f, .6f))) yield return true;
        Curiosity *= .5f;
        _firm = true;
        Way.Board(thread, s);
        while (Way.Going is Going.Flying) yield return true;
        if (!rail)
        {
            _troop.Cry(this, Call.Chatter);
            float end = _troop.Time + Roll(5, 14);
            while (_troop.Time < end && Fear < .4f) yield return true;
            Way.Leave();
        }
        while (Way.Busy) yield return true;
        _firm = false;
        Body.Do(Act.Stand);
        foreach (var _ in Wait(Roll(.3f, 1.2f))) yield return true;
        // Once more, as often as not.
        if (rail && Chance(.55f)) _slid = _troop.Time + 4;
    }

    // ------------------------------------------------------------------ food and finds

    private IEnumerable<bool> Fetch()
    {
        if (_troop.Food(this) is not { } thing) yield break;
        thing.Claimed = this;
        // One who holds a stolen thing lets it go for food.
        foreach (var _ in Go(thing.At, 1.6f + 2.2f * Nature.Greedy, .30f * Body.Size + .08f, () => thing.At)) { if (thing.Holder is not null || thing.Gone || thing.Claimed != this) yield break; yield return true; }
        if (_failed) { _gaveUp = _troop.Time; thing.Claimed = null; yield break; }
        Body.Work = thing.At;
        Body.Do(Act.Forage, .1f);
        Eye(() => thing.At, 1);
        foreach (var _ in Wait(.35f)) yield return true;
        if (thing.Holder is not null || thing.Gone) yield break;
        Take(thing);
        if (_troop.Visitor.Here && Vector3.Distance(thing.At, _troop.Visitor.At) < 8) Trust = Clamp(Trust + .10f);
        // Away from the others with it, before it is taken.
        foreach (var _ in Away(3, 9, Roll(1.4f, 2.6f))) yield return true;
        foreach (var _ in Enjoyed(thing)) yield return true;
    }

    internal void Take(Thing thing)
    {
        (thing.Holder, thing.Resting, thing.Claimed) = (this, false, null);
        Holds = thing;
    }

    internal void Let(bool gone)
    {
        if (Holds is not { } thing) return;
        (thing.Holder, thing.Gone, thing.Speed) = (null, gone, Body.Ahead * .3f);
        Holds = null;
    }

    private IEnumerable<bool> Enjoyed(Thing thing)
    {
        while (Way.Busy) yield return true;
        if (thing.Edible)
        {
            Body.Do(Act.Eat, .15f);
            while (thing.Left > 0 && Holds == thing)
            {
                thing.Left -= _troop.Dt / Mix(14, 8, Nature.Greedy);
                Hunger = Math.Max(0, Hunger - _troop.Dt * .06f);
                yield return true;
            }
            if (Holds == thing) { Let(true); _troop.Ate?.Invoke(this, thing); }
            foreach (var _ in Fidget()) yield return true;
            yield break;
        }
        // It can't be eaten: it is turned over, sniffed and bitten, and grows dull.
        Body.Do(Act.Wonder, .16f);
        float end = _troop.Time + Roll(35, 70);
        while (_troop.Time < end && Holds == thing)
        {
            if (_troop.Tuning.Barter && _troop.Bribe(this) is { } bribe)
            {
                Let(false);
                _troop.Returned?.Invoke(this, thing);
                Hunger = Math.Max(Hunger, .8f);
                bribe.Claimed = this;
                yield break;
            }
            yield return true;
        }
        Let(false);
    }

    private IEnumerable<bool> Away(float least, float most, float pace)
    {
        for (int i = 0; i < 3; i++)
        {
            if (Pick(At, most, 2.5f, _troop.Visitor.Here ? _troop.Visitor.At : null) is not { } seat || Far(seat.At) < least * .5f) continue;
            foreach (var _ in Go(seat.At, pace)) yield return true;
            if (_failed) continue;
            foreach (var _ in Turn(seat.At + new Vector3(-MathF.Sin(seat.Yaw), 0, -MathF.Cos(seat.Yaw)), .8f)) yield return true;
            yield break;
        }
    }

    // ------------------------------------------------------------------ with others

    private IEnumerable<bool> Groom()
    {
        if (_troop.Mate(this, Aim.Groom) is not { } other) { Company *= .8f; yield break; }
        var bond = new Bond(this, other, Aim.Groom);
        (Bond, other.Bond) = (bond, bond);
        other.Begin(Aim.Partner);
        Vector3 Beside() => other.At - other.Body.Ahead.Flat(Vector3.UnitY) * .30f * other.Body.Size + Vector3.Cross(other.Body.Ahead, Vector3.UnitY) * (Id % 2 == 0 ? .22f : -.22f) * other.Body.Size;
        foreach (var _ in Go(Beside(), Roll(.6f, 1.1f), .16f, null)) { if (bond.Over) yield break; yield return true; }
        if (_failed || Far(other.At) > 1.1f) { bond.Over = true; Bond = null; yield break; }
        foreach (var _ in Turn(other.At, .9f)) yield return true;
        if (Chance(.5f)) _troop.Cry(this, Call.Smack);
        bond.Met = true;
        Body.Do(Act.Groom, .2f);
        float end = _troop.Time + Roll(16, 45), move = 0;
        var place = Vector3.Zero;
        while (_troop.Time < end && !bond.Over)
        {
            if (_troop.Time > move)
            {
                // Works its way over the back and the shoulders.
                move = _troop.Time + Roll(2.5f, 6);
                place = new(Roll(-.045f, .045f), Roll(.36f, .425f), Roll(-.10f, .10f));
            }
            var rig = other.Body.Rig;
            Body.Work += (rig.Carry(place.Z < -.05f ? Joint.Chest : Joint.Spine2, place) - Body.Work) * (Vector3.DistanceSquared(Body.Work, At) > 1 ? 1 : Toward(_troop.Dt, .35f));
            Way.Face = other.At;
            Eye(() => Body.Work, 1);
            Company = Math.Max(0, Company - _troop.Dt / 30);
            other.Company = Math.Max(0, other.Company - _troop.Dt / 40);
            yield return true;
        }
        bond.Over = true;
        Bond = null;
        Body.Do(Act.Sit, .2f);
        foreach (var _ in Wait(Roll(1, 3))) yield return true;
    }

    // The other half of whatever a friend began.
    private IEnumerable<bool> Partner()
    {
        if (Bond is not { } bond) yield break;
        for (float end = _troop.Time + 14; !bond.Met && !bond.Over && _troop.Time < end;)
        {
            if (bond.Aim is Aim.Groom && Body.Act is not (Act.Sit or Act.Doze)) Body.Do(Act.Sit, .16f);
            yield return true;
        }
        if (bond.Aim is Aim.Groom)
        {
            if (!bond.Met) { bond.Over = true; Bond = null; yield break; }
            Body.Do(Act.Enjoy, .25f);
            while (!bond.Over) yield return true;
            Bond = null;
            Body.Do(Act.Sit, .2f);
            foreach (var _ in Wait(Roll(1, 4))) yield return true;
            yield break;
        }
        foreach (var _ in Romp(bond)) yield return true;
    }

    private IEnumerable<bool> Play()
    {
        if (Role is Role.Infant && !Chance(.4f))
        {
            foreach (var _ in Explore()) yield return true;
            yield break;
        }
        if (_troop.Mate(this, Aim.Play) is not { } other)
        {
            foreach (var _ in Explore()) yield return true;
            yield break;
        }
        var bond = new Bond(this, other, Aim.Play);
        (Bond, other.Bond) = (bond, bond);
        other.Begin(Aim.Partner);
        foreach (var _ in Go(other.At, Roll(1.4f, 2.6f), .55f, () => other.At)) { if (bond.Over) yield break; yield return true; }
        if (_failed) { bond.Over = true; Bond = null; yield break; }
        bond.Met = true;
        foreach (var _ in Romp(bond)) yield return true;
    }

    // Wrestling, breaking off, one after the other over walls and steps, and wrestling again.
    private IEnumerable<bool> Romp(Bond bond)
    {
        var other = bond.Other(this);
        bool first = bond.First == this;
        _troop.Cry(this, Call.Chatter);
        for (int round = _dice.Next(2, 4); round > 0 && !bond.Over; round--)
        {
            // Together on the ground, on level places only.
            if (first)
            {
                bond.Clock = _troop.Time;
                bond.Swapped = Chance(.5f);
            }
            float end = _troop.Time + 5.2f;
            if (Far(other.At) < 1.1f && _troop.Level(At, .5f))
            {
                _firm = true;
                while (_troop.Time < end && !bond.Over && Fear < .4f && other.Fear < .4f)
                {
                    float clock = _troop.Time - bond.Clock;
                    bool over = first != bond.Swapped ^ (int)(clock / 2.6f) % 2 == 1;
                    Body.Amount = clock + Id % 3;
                    Body.Do(over ? Act.Over : Act.Under, .12f);
                    if (first) Way.Set(other.At + Vector3.Transform(new Vector3(0, 0, .05f), other.Body.Heading), Bearing(other.Body.Ahead) + .35f * Drift(clock * 1.3f, Id), _troop.Dt);
                    Company = Math.Max(0, Company - _troop.Dt / 25);
                    yield return true;
                }
                _firm = false;
            }
            if (bond.Over || Fear >= .4f) break;
            // One runs, the other after it, turn about.
            bool runs = first == (round % 2 == 0);
            Body.Do(Act.Stand, .09f);
            if (runs)
            {
                if (Pick(At, 8, 2.2f) is { } seat) foreach (var _ in Go(seat.At, Roll(2.6f, 3.9f))) { if (bond.Over) break; yield return true; }
            }
            else
            {
                foreach (var _ in Wait(Roll(.25f, .5f))) yield return true;
                for (float late = _troop.Time + 7; _troop.Time < late && !bond.Over && (Far(other.At) > .6f || other.Way.Going is not Going.Still);)
                {
                    foreach (var _ in Go(other.At, Roll(2.8f, 3.9f), .5f, () => other.At)) { if (_troop.Time > late || bond.Over) break; yield return true; }
                    yield return true;
                }
            }
            for (float late = _troop.Time + 1.5f; _troop.Time < late && Far(other.At) > .8f;) yield return true;
        }
        bond.Over = true;
        Bond = null;
        Company *= .4f;
        Tired = Clamp(Tired + .1f);
        while (Way.Busy) yield return true;
        Body.Do(Act.Sit, .15f);
        foreach (var _ in Wait(Roll(1, 4))) yield return true;
    }

    private static float Bearing(Vector3 v) => MathF.Atan2(-v.X, -v.Z);

    // A little one tries things out, never far from its mother.
    private IEnumerable<bool> Explore()
    {
        var home = Mother ?? this;
        for (int i = _dice.Next(2, 5); i > 0; i--)
        {
            float a = Roll(0, MathF.Tau), far = Roll(.5f, Role is Role.Infant ? 1.8f : 5);
            if (_troop.Floor(home.At + new Vector3(MathF.Sin(a) * far, 0, MathF.Cos(a) * far)) is not { } spot) continue;
            foreach (var _ in Go(spot, Roll(.5f, 1.5f))) yield return true;
            Body.Do(Chance(.4f) ? Act.Forage : Chance(.4f) ? Act.Rise : Act.Sit, .13f);
            foreach (var _ in Wait(Roll(1, 4))) yield return true;
        }
        _slid = _troop.Time + Roll(8, 30);
    }

    // On its mother: under her belly when she goes, at her breast when she sits.
    private IEnumerable<bool> Cling()
    {
        if (Mother is not { } mother) yield break;
        if (!Carried)
        {
            foreach (var _ in Go(Lap(), 1.2f + 2.2f * Fear, .2f, Lap)) yield return true;
            if (mother.Way.Going is Going.Still && Fear < .4f) foreach (var _ in Turn(mother.At)) yield return true;
            if (Far(mother.At) > .7f || mother.Way.Going is not (Going.Still or Going.Walking)) yield break;
            _firm = true;
            Hold(true);
        }
        _firm = false;
        for (float end = _troop.Time + Roll(8, 40); _troop.Time < end || mother.Way.Going is not Going.Still || mother.Fear > .3f;) yield return true;
        // Lets go only when a better thing to do has been found (Leave).

        // In front of her while she is still: from there it climbs to her breast without going through her.
        Vector3 Lap() => mother.Way.Going is Going.Still && Beside(mother, .30f, 0) is { } at ? at : mother.At;
    }

    // A place on her level by one who keeps still, so far ahead of her and to the side.
    private Vector3? Beside(Monkey who, float ahead, float side)
    {
        var way = who.Body.Ahead.Flat(Vector3.UnitY) is var f && f.LengthSquared() > .01f ? Vector3.Normalize(f) : Vector3.UnitZ;
        var at = who.At + way * ahead + Vector3.Cross(way, Vector3.UnitY) * side;
        return _troop.Floor(at) is { } on && MathF.Abs(on.Y - who.At.Y) < .10f ? on : null;
    }

    private bool _rides;

    /// <summary>Where a carried one is: against its mother's belly or on her loins, moving with her.</summary>
    internal void Hold(bool begin)
    {
        if (Mother is not { } mother) return;
        var rig = mother.Body.Rig;
        bool sits = mother.Way.Going is Going.Still && mother.Body.Act is not (Act.Stand or Act.Go);
        bool ride = Body.Size > .46f && !sits;
        begin |= ride != _rides;
        _rides = ride;
        Body.Do(ride ? Act.Ride : Act.Cling, .16f);
        var bone = ride ? Joint.Spine1 : Joint.Spine2;
        var skin = ride ? rig.Carry(bone, new(0, .415f, .085f)) : rig.Carry(bone, new(0, .282f, -.035f));
        var turn = rig.Turn[(int)bone] * (ride ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI));
        Way.Carry(skin, turn, _troop.Dt, begin);
    }

    internal void Unhold()
    {
        if (Mother is not { } mother) return;
        float hand = Chance(.5f) ? 1 : -1;
        bool sits = Body.Ahead.Y > .6f;
        if (mother.Way.Going is Going.Still && Fear < .5f
            && ((sits ? Beside(mother, .28f, .10f * hand) : Beside(mother, .06f, .30f * hand)) ?? Beside(mother, .06f, -.30f * hand)) is { } spot)
        {
            Way.Lower(spot);
            return;
        }
        var side = Vector3.Cross(mother.Body.Ahead, Vector3.UnitY) * .34f * hand;
        Way.Drop(mother.At + side + mother.Body.Ahead * .1f);
    }

    // ------------------------------------------------------------------ the visitor

    private IEnumerable<bool> Beg()
    {
        var v = _troop.Visitor;
        Curiosity *= .7f;
        float far = MathF.Max(1.25f, Shyness(v) + .25f);
        var off = (At - v.At).Flat(Vector3.UnitY);
        off = Unit(off + v.Look.Flat(Vector3.UnitY) * 1.2f, Vector3.UnitX) * far;
        if (_troop.Floor(v.At + off) is not { } spot) yield break;
        foreach (var _ in Go(spot, Roll(.6f, 1.2f), 0, null)) yield return true;
        foreach (var _ in Turn(v.At)) yield return true;
        bool up = Chance(.35f + .3f * Nature.Bold);
        for (float end = _troop.Time + Roll(7, 16); _troop.Time < end && Far(v.At) < far + 2.4f;)
        {
            Way.Face = v.At;
            Eye(() => v.Hand is null ? v.Eyes : v.HandAt, 1);
            if (v.Hand is { Edible: true }) Body.Do(up && Far(v.At) < 2.4f ? Act.Plead : Act.Beg, .16f);
            else Body.Do(up ? Act.Rise : Act.Sit, .16f);
            if (Chance(_troop.Dt * .12f)) _troop.Cry(this, Call.Coo);
            if (Chance(_troop.Dt * .2f)) up = !up && Chance(.5f);
            yield return true;
        }
    }

    // Food held out: step by step up to the hand, takes it, and is off a little way.
    private IEnumerable<bool> Accept()
    {
        var v = _troop.Visitor;
        if (v.Hand is not { } food) yield break;
        bool Still() => v.Offering && v.Hand == food && !food.Gone && food.Holder is null;
        Vector3 Before() => _troop.Floor(v.HandAt + v.Look.Flat(Vector3.UnitY) * .34f * Body.Size) ?? v.At;
        float reach = .62f + (v.HandAt.Y - At.Y > .75f ? .12f : 0);
        while (Still() && Vector3.Distance(At with { Y = v.HandAt.Y }, v.HandAt) > reach)
        {
            float shy = 1 - Clamp(Nature.Bold * .7f + Trust * .6f);
            foreach (var _ in Go(Before(), Mix(1.5f, .55f, shy), reach * .8f, Before)) { if (!Still()) yield break; yield return true; if (Way.Speed > 0 && Far(v.At) < 2.6f && Chance(_troop.Dt * shy * 1.4f)) { Way.Stop(); break; } }
            // Stops, looks up at the face, comes on.
            Body.Do(Act.Stand, .12f);
            Way.Face = v.HandAt;
            Eye(() => v.Eyes, .6f);
            foreach (var _ in Wait(Roll(.2f, .5f + shy))) yield return true;
        }
        if (!Still()) yield break;
        foreach (var _ in Turn(v.HandAt, .5f)) yield return true;
        Eye(() => v.HandAt, 1);
        Body.Work = v.HandAt;
        Body.Do(Act.Snatch, .10f);
        for (float end = _troop.Time + .20f; _troop.Time < end;) { Body.Work = v.HandAt; yield return true; }
        if (!Still()) yield break;
        Give(food);
        Trust = Clamp(Trust + .22f);
        _troop.Took?.Invoke(this, food);
        foreach (var _ in Wait(.25f)) yield return true;
        foreach (var _ in Away(1.5f, 7, Roll(1.2f, 2.2f))) yield return true;
        foreach (var _ in Enjoyed(food)) yield return true;
    }

    private void Give(Thing thing)
    {
        var v = _troop.Visitor;
        if (v.Hand == thing) v.Hand = null;
        v.Worn.Remove(thing);
        thing.Worn = false;
        Take(thing);
    }

    private IEnumerable<bool> Steal()
    {
        var v = _troop.Visitor;
        if (_troop.Loot(this) is not { } loot) yield break;
        _stole = _troop.Time;
        _troop.NextTheft = _troop.Time + 14;
        Vector3 Where() => v.Hand == loot ? v.HandAt : loot.At;
        // Round behind, slowly. Caught looking, it sits down and has nothing to do with it.
        bool Seen() => Vector3.Dot(Unit(At - v.Eyes, Vector3.UnitY), v.Look) > .80f;
        int bluffs = 2;
        for (float end = _troop.Time + 26; Far(v.At) > 2.0f && _troop.Time < end;)
        {
            var side = v.Look.Flat(Vector3.UnitY);
            var behind = _troop.Floor(v.At - Unit(side, Vector3.UnitX) * 1.7f) ?? v.At;
            foreach (var _ in Go(behind, Roll(.8f, 1.3f), .5f, null))
            {
                if (Far(v.At) < 2.0f || Seen() && Far(v.At) < 6 && bluffs > 0 && !Way.Busy) break;
                yield return true;
            }
            if (Far(v.At) < 2.0f) break;
            if (Seen() && bluffs-- > 0)
            {
                Way.Stop();
                Body.Do(Chance(.5f) ? Act.Sit : Act.Pick, .14f);
                float yaw = Roll(.9f, 1.6f) * (Chance(.5f) ? 1 : -1);
                var away = Vector3.Transform(Body.Ahead, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
                Eye(() => At + away * 5 + Vector3.UnitY * .4f, 2.5f);
                for (float wait = _troop.Time + Roll(1.2f, 2.8f); _troop.Time < wait || Seen() && _troop.Time < wait + 2.5f;) yield return true;
            }
            else if (_failed) yield break;
            yield return true;
        }
        if (Far(v.At) > 2.6f || loot.Holder is not null || !(v.Hand == loot || loot.Worn)) yield break;
        // The dash. Something high is taken on the way past, in a leap.
        _firm = true;
        var goal = Where();
        Eye(Where, 2);
        while (Way.Busy) yield return true;
        if (Way.Going is Going.Walking) Way.Stop();
        foreach (var _ in Turn(goal, .35f)) yield return true;
        float high = goal.Y - At.Y;
        if (high > .95f)
        {
            var past = v.At - At;
            past = Unit(past.Flat(Vector3.UnitY), Vector3.UnitX);
            var across = Vector3.Cross(past, Vector3.UnitY) * (Chance(.5f) ? .42f : -.42f);
            var land = _troop.Floor(v.At + past * 1.5f + across) ?? At;
            Body.Amount = .9f;
            Body.Do(Act.Crouch, .06f);
            foreach (var _ in Wait(.17f)) yield return true;
            Way.Vault(land, Clamp(high - .30f, .4f, 1.45f));
            float nearest = 9;
            while (Way.Going is Going.Flying)
            {
                float d = Vector3.Distance(Body.Rig.At[(int)Joint.Chest], Where());
                if (Holds is null && (d < .30f || d > nearest + .02f && nearest < .75f)) Robbed(loot);
                nearest = Math.Min(nearest, d);
                yield return true;
            }
        }
        else
        {
            foreach (var _ in Go(goal, 3.6f, .62f, Where)) yield return true;
            if (Vector3.Distance(At with { Y = goal.Y }, Where()) < .95f)
            {
                Body.Work = Where();
                Body.Do(Act.Snatch, .05f);
                foreach (var _ in Wait(.14f)) { Body.Work = Where(); yield return true; }
                if (v.Hand == loot || loot.Worn) Robbed(loot);
                foreach (var _ in Wait(.08f)) yield return true;
            }
        }
        if (Holds is null) { Fear = MathF.Max(Fear, .7f); Threat = v.At; yield break; }
        _troop.Cry(this, Call.Bark);
        Threat = v.At;
        // Off with it, up to where nobody follows.
        for (int i = 0; i < 4; i++)
        {
            if (Pick(At, 17, 5, v.At) is not { } seat || Vector3.Distance(seat.At, v.At) < 6 && i < 3) continue;
            foreach (var _ in Go(seat.At, Roll(3.8f, 5.2f))) yield return true;
            if (_failed) continue;
            foreach (var _ in Turn(v.At, .8f)) yield return true;
            break;
        }
        _firm = false;
        foreach (var _ in Enjoyed(loot)) yield return true;
    }

    private void Robbed(Thing loot)
    {
        Give(loot);
        loot.Stolen = true;
        _troop.NextTheft = _troop.Time + Mix(75, 25, _troop.Tuning.Greed);
        _troop.Stole?.Invoke(this, loot);
    }

    // ------------------------------------------------------------------ fear and quarrels

    private IEnumerable<bool> Flee()
    {
        var from = Threat;
        if (Fear > .7f && Chance(.6f)) _troop.Cry(this, Role is Role.Infant ? Call.Girn : Call.Scream);
        _troop.Alarm(this, from, .55f * Math.Min(1, Fear));
        for (int i = 0; i < 4; i++)
        {
            if (Pick(At, 7 + i * 5, 3.5f, from) is not { } seat || Vector3.Distance(seat.At, from) < Far(from) + .5f && i < 3) continue;
            foreach (var _ in Go(seat.At, Mix(3.4f, 5.6f, Clamp(Fear)))) yield return true;
            if (!_failed) break;
        }
        while (Way.Busy) yield return true;
        // Safe, it turns round and watches until its heart is quiet.
        foreach (var _ in Turn(Threat, .9f)) yield return true;
        Body.Do(Chance(.5f) ? Act.Stand : Act.Sit, .13f);
        Eye(() => Threat + Vector3.UnitY * .8f, 4);
        foreach (var _ in Wait(Roll(2, 5))) yield return true;
        if (Nature.Fierce > .5f && _troop.Visitor.Here && Far(_troop.Visitor.At) < 9)
        {
            _troop.Cry(this, Call.Bark);
            Body.Do(Act.Threaten, .1f);
            foreach (var _ in Wait(1.6f)) yield return true;
        }
    }

    // Not worth running: it gets up and makes room, looking back.
    private IEnumerable<bool> Yield()
    {
        var from = Threat;
        for (int i = 0; i < 4; i++)
        {
            var way = Unit((At - from).Flat(Vector3.UnitY), Body.Ahead);
            way = Vector3.Transform(way, Quaternion.CreateFromAxisAngle(Vector3.UnitY, Roll(-1.1f, 1.1f)));
            if (_troop.Floor(At + way * Roll(1.8f, 3.6f)) is not { } spot || Vector3.Distance(spot, from) < Far(from)) continue;
            foreach (var _ in Go(spot, Roll(1.1f, 2.1f))) yield return true;
            break;
        }
        foreach (var _ in Turn(from, .9f)) yield return true;
        Body.Do(Chance(.4f) ? Act.Stand : Act.Sit, .15f);
        foreach (var _ in Wait(Roll(2, 5))) yield return true;
    }

    private IEnumerable<bool> Warn()
    {
        var v = _troop.Visitor;
        while (Way.Busy) yield return true;
        if (Way.Going is Going.Walking) Way.Stop();
        foreach (var _ in Turn(v.At, .5f)) yield return true;
        _firm = true;
        Eye(() => v.Eyes, 3);
        Body.Do(Act.Threaten, .09f);
        _troop.Cry(this, Call.Bark);
        _troop.Alarm(this, v.At, .18f);
        foreach (var _ in Wait(Roll(1.3f, 2.2f))) { Way.Face = v.At; yield return true; }
        if (Far(v.At) < 3.2f && v.Stared == this && Chance(.4f + .5f * Nature.Fierce))
        {
            // A rush that stops short. Nobody is bitten here.
            var way = Unit((v.At - At).Flat(Vector3.UnitY), Body.Ahead);
            if (_troop.Floor(At + way * Math.Max(0, Far(v.At) - 1.25f)) is { } spot) foreach (var _ in Go(spot, 3.8f)) yield return true;
            Body.Do(Act.Threaten, .05f);
            _troop.Lunged?.Invoke(this);
            foreach (var _ in Wait(Roll(.8f, 1.4f))) { Way.Face = v.At; yield return true; }
        }
        _firm = false;
        foreach (var _ in Turn(At + (At - v.At), .8f)) yield return true;
        foreach (var _ in Away(1, 5, .9f)) yield return true;
    }

    private IEnumerable<bool> Displace()
    {
        // Walks up to a lesser one's place; that one knows what to do.
        _chased = _troop.Time;
        if (_troop.Lesser(this, 9) is not { } other) yield break;
        foreach (var _ in Go(other.At, Roll(.7f, 1.1f), 1.0f, null)) yield return true;
        if (_failed) yield break;
        foreach (var _ in Turn(other.At, .6f)) yield return true;
        if (Far(other.At) < 1.5f)
        {
            Eye(() => other.At + Vector3.UnitY * .3f, 2);
            Body.Do(Act.Threaten, .1f);
            _troop.Cry(this, Call.Grunt);
            other.Bow(this);
            foreach (var _ in Wait(Roll(.8f, 1.6f))) yield return true;
            if (Far(other.At) < 1.4f || Chance(Nature.Fierce * _troop.Tuning.Aggression)) Rival = other;
        }
        Body.Do(Act.Sit, .2f);
        foreach (var _ in Wait(Roll(4, 10))) yield return true;
    }

    /// <summary>A mightier one is upon it: teeth bared, it cowers, and then goes.</summary>
    internal void Bow(Monkey mighty)
    {
        if (Carried || Way.Busy || _firm) return;
        End();
        if (Bond is { } bond) { bond.Over = true; Bond = null; }
        Aim = Aim.Yield;
        _doing = Bowing(mighty).GetEnumerator();
    }

    private IEnumerable<bool> Bowing(Monkey mighty)
    {
        if (Way.Going is Going.Walking) Way.Stop();
        Threat = mighty.At;
        Body.Do(Act.Cower, .1f);
        Eye(() => At + Body.Ahead + Vector3.UnitY * .1f, 1);
        if (Chance(.5f)) _troop.Cry(this, Call.Girn);
        foreach (var _ in Wait(Roll(.6f, 1.3f))) yield return true;
        foreach (var _ in Yield()) yield return true;
    }

    private IEnumerable<bool> Chase()
    {
        if (Rival is not { } other) yield break;
        _chased = _troop.Time;
        _troop.Cry(this, Call.Bark);
        other.Scare(1.0f, At);
        for (float end = _troop.Time + Roll(2, 4.5f); _troop.Time < end;)
        {
            foreach (var _ in Go(other.At, Roll(3.4f, 4.6f), .8f, () => other.At)) { if (_troop.Time > end) { Way.Stop(); break; } other.Threat = At; yield return true; }
            if (Far(other.At) < .9f) { other.Scare(.5f, At); break; }
            yield return true;
        }
        Rival = null;
        while (Way.Busy) yield return true;
        Body.Do(Act.Threaten, .1f);
        foreach (var _ in Wait(Roll(.6f, 1.2f))) yield return true;
        _troop.Cry(this, Call.Grunt);
        Body.Do(Act.Sit, .2f);
        foreach (var _ in Wait(Roll(3, 7))) yield return true;
    }
}
