using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

internal enum Gait { Lie, Stand, Walk }

/// <summary>A dog or a cow that lives in the street. Cows stand or lie where they please and everybody drives round
/// them. Dogs sleep by the kerb, trot along it, and cross when nothing is coming.</summary>
internal sealed partial class Stray
{
    internal readonly bool Cow;
    /// <summary>The piece of street it keeps to, by one of its ways.</summary>
    internal readonly Way Home;
    /// <summary>Whom it keeps to: a calf to its mother, a dog to the one it runs with.</summary>
    internal readonly Stray? Kin;
    /// <summary>How big it is, a grown one being 1.</summary>
    internal readonly float Size;
    private readonly Random _chance;
    private float _s, _left, _toS, _toLeft, _yaw, _rest, _rise, _held;
    private int _tries;

    internal Gait Gait { get; private set; }
    /// <summary>m/s it moves at just now.</summary>
    internal float Speed { get; private set; }
    internal Vector2 At => Home.At(_s, _left);
    /// <summary>The way its head points.</summary>
    internal Vector2 Heading { get; private set; }
    internal Footprint Box => new(At, Heading, (Cow ? 1.12f : .46f) * Size, (Cow ? .36f : .14f) * Size);
    private float Pace => Cow ? .62f : 1.75f;

    internal Stray(bool cow, Way home, float s, Random chance)
    {
        (Cow, Home, _s, _chance) = (cow, home, s, chance);
        _left = _toLeft = (chance.NextSingle() < .5f ? 1 : -1) * (Cow ? Spot(home, chance) : Kerb);
        _toS = s;
        _yaw = (chance.NextSingle() - .5f) * 1.1f + (chance.NextSingle() < .5f ? MathF.PI : 0);
        Turn();
        Settle();
        _rest *= chance.NextSingle();
        Size = 1;
    }

    /// <summary>One that belongs to another and lives beside it.</summary>
    internal Stray(Stray kin, float size, Random chance) : this(kin.Cow, kin.Home, kin._s + Aside(kin, chance), chance)
    {
        (Kin, Size) = (kin, size);
        _left = _toLeft = MathF.CopySign(Kerb, kin._left);
    }

    // Beside the other, not in it.
    private static float Aside(Stray kin, Random chance) => (chance.NextSingle() < .5f ? -1 : 1) * ((kin.Cow ? 2.6f : 1.3f) + 1.2f * chance.NextSingle());

    // By the kerb, or on the middle line, where the wheels go past on both sides.
    private static float Spot(Way home, Random chance) => chance.NextSingle() < .35f ? .6f * chance.NextSingle() : home.Half * (.74f + .16f * chance.NextSingle());

    private float Kerb => Home.Half - .45f;

    private void Turn() => Heading = Home.Along * MathF.Cos(_yaw) + Home.Left * MathF.Sin(_yaw);

    private void Settle()
    {
        Speed = 0;
        // Cows lie down on the warm asphalt, dogs only at the edge of it.
        Gait = _chance.NextSingle() < (Cow ? .45f : .6f) ? Gait.Lie : Gait.Stand;
        _rest = Gait == Gait.Lie ? 90 + 200 * _chance.NextSingle() : Cow ? 40 + 80 * _chance.NextSingle() : 4 + 12 * _chance.NextSingle();
    }

    private void Wander()
    {
        // It gets to its feet first.
        if (Gait == Gait.Lie) _rise = Cow ? 3.2f : 1.1f;
        Gait = Gait.Walk;
        float far = Cow ? 10 + 25 * _chance.NextSingle() : 12 + 45 * _chance.NextSingle(), way = _chance.NextSingle() < .5f ? -1 : 1;
        float low = Home.Start + 16, high = Home.End - 26;
        if (_s + way * far < low || _s + way * far > high) way = -way;
        _toS = Math.Clamp(_s + way * far, low, high);
        _toLeft = Cow ? (_left > 0 ? 1 : -1) * Spot(Home, _chance)
            : (_chance.NextSingle() < .3f ? -MathF.Sign(_left) : MathF.Sign(_left)) * Kerb;
        // To where the other is, or is on its way to.
        if (Kin == null) return;
        _toS = Math.Clamp((Kin.Gait == Gait.Walk ? Kin._toS : Kin._s) + Aside(Kin, _chance), low, high);
        _toLeft = MathF.CopySign(Kerb, Kin._toLeft);
    }

    /// <summary>Somebody has been leaning on the horn at it. Off to the kerb.</summary>
    internal void Shoo()
    {
        Hooted++;
        if (Led) Release();
        if (Gait == Gait.Walk && MathF.Abs(_toLeft) >= Kerb - .1f) return;
        Wander();
        _toLeft = (_left >= 0 ? 1 : -1) * Kerb;
    }

    internal void Step(CityTraffic city, float dt)
    {
        if (Led)
        {
            Follow(city, dt);
            return;
        }
        if (Gait != Gait.Walk)
        {
            if ((_rest -= dt) <= 0 || Kin != null && Vector2.DistanceSquared(Kin.At, At) > (Cow ? 49 : 144)) Wander();
            return;
        }
        // On its feet first: how long that takes is up to its body, if anyone sees it.
        if (Rooted ?? (_rise -= dt) > 0) return;
        // They wait for it to go and it waits for them: along the street first one way, then the other, then for a kerb.
        // Half a step and back again is no way out either.
        if (Vector2.DistanceSquared(At, _was) > .36f) (_was, _held) = (At, 0);
        else if (!_turns) _held += dt;
        if (_held > 1.5f) Edge(city, dt);
        if (_held > 4)
        {
            _held = 0;
            _toS = Math.Clamp(_s + (_tries % 2 == 0 ? 14 : -14), Home.Start + 16, Home.End - 26);
            _toLeft = (_tries % 6) switch { < 2 => _left, < 4 => Kerb, _ => -Kerb };
            _tries++;
        }
        float ds = _toS - _s, dl = _toLeft - _left;
        if (ds * ds + dl * dl < .09f)
        {
            // A cow beside a parked car would close the street.
            if (Cow && Home.Fixtures.Exists(f => _s > f.From - 4 && _s < f.To + 4)) Wander();
            else Settle();
            return;
        }
        // Straight across once it dares, along the kerb otherwise. Round whoever is in the way.
        bool round = Round(city, ds, ref dl);
        float want = MathF.Atan2(Math.Clamp(dl, -1.6f, 1.6f), MathF.Abs(ds) < 1.6f && !round ? ds : MathF.Sign(ds) * (MathF.Abs(dl) > 1 ? 1.1f : round ? .7f : 2.5f));
        float off = MathF.IEEERemainder(want - _yaw, MathF.Tau), most = (Cow ? .5f : 2.2f) * dt;
        // By the kerb it turns about by way of the road, not of the houses, and makes up its mind only once.
        if (MathF.Abs(off) < 2) _about = 0;
        else if (_about == 0) _about = MathF.Abs(_left) > Kerb - 1 && MathF.Sin(_yaw + off / 2) * _left > 0 ? -MathF.Sign(off) : MathF.Sign(off);
        if (_about * off < 0) off += _about * MathF.Tau;
        float yaw = _yaw + Math.Clamp(off, -most, most);
        _turns = MathF.Abs(off) > .2f;
        float goal = MathF.Abs(off) > 1.2f ? Pace * .2f : Pace;
        if (!Clear(city)) goal = 0;
        Speed += Math.Clamp(goal - Speed, -3 * dt, 1.2f * dt);
        var (was, s, left) = (_yaw, _s, _left);
        var box = Box;
        _yaw = yaw;
        Turn();
        var step = Heading * Speed * dt;
        _s += Vector2.Dot(step, Home.Along);
        _left += Vector2.Dot(step, Home.Left);
        // Never into anybody's side.
        foreach (var v in city.Near(At, 4))
            if (Box.Into(v.Box) is > -.12f and var into && into > box.Into(v.Box) + 1e-5f)
            {
                // The other way round, then.
                (_yaw, _s, _left, Speed, _turns, _about) = (was, s, left, 0, false, -_about);
                Turn();
                return;
            }
        // Nor into what is parked or piled up there, or another animal: it turns round, or goes past further out.
        if (Into(Box) is var deep && deep > -.08f && deep > Into(box) + 1e-5f || Among(city, box))
        {
            (_yaw, _s, _left, Speed, _turns) = (was, s, left, 0, false);
            Turn();
            if (_shut++ < 90) return;
            _shut = 0;
            Wander();
        }
        else if (Speed > .3f) _shut = 0;
    }

    // For how long something has been in its way that will not go.
    private int _shut;

    // Whether it is further in another animal than it was.
    private bool Among(CityTraffic city, Footprint was)
    {
        var box = Box;
        foreach (var a in city.Strays)
            if (a != this && Vector2.DistanceSquared(a.At, At) < 9 && box.Into(a.Box) - (a.Close == this ? .3f : 0) is > -.02f and var deep && deep > was.Into(a.Box) - (a.Close == this ? .3f : 0) + 1e-5f) return true;
        return false;
    }

    // Past the nearest of the others on the side it is on already, or on the road's when there is no room by the kerb.
    private bool Round(CityTraffic city, float ds, ref float dl)
    {
        float nearest = Cow ? 4.5f : 2.6f, way = MathF.Abs(ds) < .3f ? Vector2.Dot(Heading, Home.Along) : ds;
        bool found = false;
        foreach (var a in city.Strays)
        {
            if (a == this || a.Home != Home) continue;
            float on = (a._s - _s) * MathF.Sign(way), by = a._left - _left, c = MathF.Abs(MathF.Cos(a._yaw)), across = MathF.Abs(MathF.Sin(a._yaw));
            var box = a.Box;
            float room = across * box.Long + c * box.Wide + Box.Wide + .12f;
            if (on < -.2f || on - (c * box.Long + across * box.Wide) > nearest || MathF.Abs(by) > room || on > MathF.Abs(ds) + .6f) continue;
            float side = by > .01f ? -1 : by < -.01f ? 1 : MathF.Sign(way);
            if (MathF.Abs(a._left + side * room) > Kerb + .1f) side = -MathF.Sign(a._left);
            (nearest, dl, found) = (on, a._left + side * (room + .1f) - _left, true);
        }
        return found;
    }

    // How deep it would be in what stands there.
    private float Into(Footprint box)
    {
        float worst = -9;
        foreach (var f in Home.Fixtures)
            if (_s > f.From - 3 && _s < f.To + 3) worst = Math.Max(worst, box.Into(Home.Box(f)));
        return worst;
    }

    private Vector2 _was;
    private bool _turns;
    // Which way round it is turning about.
    private int _about;

    // Wedged between them, it edges out sideways or backwards to where there is more room.
    private void Edge(CityTraffic city, float dt)
    {
        var near = city.Near(At, 5).Where(v => v.Speed < .3f).ToList();
        float Worst(Footprint box)
        {
            float worst = Math.Max(-.5f, Into(box));
            foreach (var v in near) worst = Math.Max(worst, box.Into(v.Box));
            return worst;
        }
        var here = Box;
        float now = Worst(here);
        var side = new Vector2(Heading.Y, -Heading.X);
        // The nearest place with more room, unless it is tighter on the way there.
        var ways = new List<Vector2> { side, -side, Home.Left, -Home.Left, -Heading, Heading };
        for (float far = .3f * dt; far < 2.3f && ways.Count > 0; far += .2f)
        {
            float least = now - (far < .2f ? 1e-4f : .02f);
            var go = Vector2.Zero;
            foreach (var way in ways.ToList())
            {
                var by = way * far;
                float left = _left + Vector2.Dot(by, Home.Left), worst = Worst(here with { Middle = here.Middle + by });
                if (worst > now + .01f || MathF.Abs(left) > Home.Half - .2f) ways.Remove(way);
                else if (worst < least) (least, go) = (worst, way);
            }
            if (go == Vector2.Zero) continue;
            _s += Vector2.Dot(go, Home.Along) * .3f * dt;
            _left += Vector2.Dot(go, Home.Left) * .3f * dt;
            return;
        }
    }

    // Whether nothing on wheels will be where it is about to walk.
    private bool Clear(CityTraffic city)
    {
        float ahead = Cow ? 2.2f : 1.4f;
        // Walking along the edge of the road is safe enough. Stepping further out is not.
        bool out_ = MathF.Abs(_toLeft - _left) > .5f && MathF.Abs(_toLeft) < MathF.Abs(_left) + .1f || MathF.Sign(_toLeft) != MathF.Sign(_left);
        float look = out_ ? (Cow ? 3 : 2.6f) : .6f;
        var path = new Footprint(At + Heading * ahead, Heading, ahead, Cow ? .45f : .3f);
        // Past those who stand and wait, for it or for passengers, it picks its way.
        float reach = (Cow ? 1.12f : .46f) + .5f;
        var step = path with { Middle = At + Heading * (reach / 2), Long = reach / 2, Wide = path.Wide - .12f };
        foreach (var v in city.Near(path.Middle, 4 + 9 * look))
        {
            var box = v.Box;
            // Coming at it, or standing there.
            var swept = box with { Middle = box.Middle + v.Velocity * look / 2, Long = box.Long + v.Speed * look / 2 };
            if (swept.Into(v.Speed < .1f && (v.Waited > 2 || v.Dwell > 3) ? step : path) > 0 && box.Into(Box) < .1f) return false;
        }
        return true;
    }
}
