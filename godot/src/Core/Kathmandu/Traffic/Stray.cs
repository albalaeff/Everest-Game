using System;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

internal enum Gait { Lie, Stand, Walk }

/// <summary>A dog or a cow that lives in the street. Cows stand or lie where they please and everybody drives round
/// them. Dogs sleep by the kerb, trot along it, and cross when nothing is coming.</summary>
internal sealed class Stray
{
    internal readonly bool Cow;
    /// <summary>The piece of street it keeps to, by one of its ways.</summary>
    internal readonly Way Home;
    private readonly Random _chance;
    private float _s, _left, _toS, _toLeft, _yaw, _rest, _rise, _held;
    private int _tries;

    internal Gait Gait { get; private set; }
    /// <summary>m/s it moves at just now.</summary>
    internal float Speed { get; private set; }
    internal Vector2 At => Home.At(_s, _left);
    /// <summary>The way its head points.</summary>
    internal Vector2 Heading { get; private set; }
    internal Footprint Box => new(At, Heading, Cow ? 1.12f : .46f, Cow ? .36f : .14f);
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
    }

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
    }

    /// <summary>Somebody has been leaning on the horn at it. Off to the kerb.</summary>
    internal void Shoo()
    {
        if (Gait == Gait.Walk && MathF.Abs(_toLeft) >= Kerb - .1f) return;
        Wander();
        _toLeft = (_left >= 0 ? 1 : -1) * Kerb;
    }

    internal void Step(CityTraffic city, float dt)
    {
        if (Gait != Gait.Walk)
        {
            if ((_rest -= dt) <= 0) Wander();
            return;
        }
        if ((_rise -= dt) > 0) return;
        // They wait for it to go and it waits for them: along the street first one way, then the other, then for a kerb.
        _held = Speed < .02f ? _held + dt : 0;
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
            Settle();
            return;
        }
        // Straight across once it dares, along the kerb otherwise.
        float want = MathF.Atan2(Math.Clamp(dl, -1.6f, 1.6f), MathF.Abs(ds) < 1.6f ? ds : MathF.Sign(ds) * (MathF.Abs(dl) > 1 ? 1.1f : 2.5f));
        float off = MathF.IEEERemainder(want - _yaw, MathF.Tau), most = (Cow ? .5f : 2.2f) * dt;
        float yaw = _yaw + Math.Clamp(off, -most, most);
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
                (_yaw, _s, _left, Speed) = (was, s, left, 0);
                Turn();
                return;
            }
        foreach (var f in Home.Fixtures)
            if (_s > f.From - .6f && _s < f.To + .6f && _left > f.Right - .3f && _left < f.Left + .3f)
            {
                (_s, _left, Speed) = (s, left, 0);
                (_toS, _toLeft) = (_s, _left);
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
        foreach (var v in city.Near(path.Middle, 4 + 9 * look))
        {
            var box = v.Box;
            // Coming at it, or standing there.
            var swept = box with { Middle = box.Middle + v.Velocity * look / 2, Long = box.Long + v.Speed * look / 2 };
            if (swept.Into(path) > 0 && box.Into(Box) < .1f) return false;
        }
        return true;
    }
}
