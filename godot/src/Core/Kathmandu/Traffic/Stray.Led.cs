using System;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

// One that somebody looks at has a mind of its own (Animals/Mind.cs), which may send it wherever it likes for a while:
// straight there, over the footway too, round whatever stands or walks in between, and never in front of a wheel.
internal sealed partial class Stray
{
    private static readonly float[] _ways = [0, .35f, -.35f, .7f, -.7f, 1.15f, -1.15f, 1.7f, -1.7f, 2.4f, -2.4f];

    private Vector2 _to;
    private float _close, _pace, _look, _aim, _stuck, _spin;
    private Vector2? _face;

    /// <summary>Its mind has sent it somewhere, or keeps it where it is.</summary>
    internal bool Led { get; private set; }
    /// <summary>It is where it was sent, or as near as it gets.</summary>
    internal bool There { get; private set; }
    /// <summary>It can't get there.</summary>
    internal bool Lost => _stuck > 2.5f;
    /// <summary>Its body isn't on its feet, or busy; null when nobody sees it.</summary>
    internal bool? Rooted;
    /// <summary>One it may crowd in on: a calf under its mother.</summary>
    internal Stray? Close;
    /// <summary>How often it has been hooted at.</summary>
    internal int Hooted { get; private set; }

    /// <summary>How far from the middle of its street it goes: over the footway, up to the houses.</summary>
    internal float Verge => Home.Half + (Cow ? .1f : 1.55f);

    /// <summary>The nearest place to one that is still in its own street.</summary>
    internal Vector2 Within(Vector2 p)
    {
        var (s, left) = Home.Local(p);
        return Home.At(Math.Clamp(s, Home.Start + 3, Home.End - 3), Math.Clamp(left, -Verge, Verge));
    }

    /// <summary>Whether a place is in its own street.</summary>
    internal bool Holds(Vector2 p, float margin = .5f) => Vector2.DistanceSquared(Within(p), p) < margin * margin;

    /// <summary>Off to a place at so many metres a second, to within so many metres of it. May be told anew every moment.</summary>
    internal void Go(Vector2 to, float pace, float close = .3f)
    {
        if (!Led || Vector2.DistanceSquared(to, _to) > 4) _stuck = 0;
        (Led, _to, _pace, _close, _spin, _face) = (true, Within(to), pace, close, 0, null);
        There = Vector2.Distance(_to, At) < _close + (There ? .3f : 0);
    }

    /// <summary>Stay where it is, turning on the spot by so many radians a second.</summary>
    internal void Stay(float spin = 0)
    {
        (Led, _to, _pace, _close, _spin, _face, There, _stuck) = (true, At, 0, .3f, spin, null, true, 0);
    }

    /// <summary>Stay where it is and turn to a place.</summary>
    internal void Face(Vector2 at)
    {
        Stay();
        if (Vector2.DistanceSquared(at, At) > .01f) _face = at - At;
    }

    /// <summary>Whether it is about the way it was told to turn.</summary>
    internal bool Faces => _face is not { } way || Vector2.Dot(Vector2.Normalize(way), Heading) > .93f;

    /// <summary>Its own ways again, from where it is now.</summary>
    internal void Release(bool walk = false)
    {
        if (!Led) return;
        (Led, _held, _shut, _was) = (false, 0, 0, At);
        Settle();
        if (Gait == Gait.Lie) (Gait, _rest) = (Gait.Stand, 5 + 10 * _chance.NextSingle());
        if (walk || MathF.Abs(_left) > Kerb + .3f || _s < Home.Start + 8 || _s > Home.End - 8) Wander();
    }

    /// <summary>On with the walk it was stopped on.</summary>
    internal void Resume() => (Led, Gait, _rise, _held, _was) = (false, Gait.Walk, 0, 0, At);

    /// <summary>Lies down here, by its own wish, for a good while.</summary>
    internal void Bed()
    {
        Release();
        (Gait, _rest) = (Gait.Lie, 90 + 200 * _chance.NextSingle());
    }

    private void Follow(CityTraffic city, float dt)
    {
        var to = _to - At;
        float far = to.Length(), goal = 0;
        if (Rooted == true) There = far < _close;
        else if (_spin != 0) _yaw += _spin * dt;
        else if (There && _face is { } way)
        {
            float off = MathF.IEEERemainder(MathF.Atan2(Vector2.Dot(way, Home.Left), Vector2.Dot(way, Home.Along)) - _yaw, MathF.Tau), most = (Cow ? .75f : 2.6f) * dt;
            if (!Faces) _yaw += Math.Clamp(off, -most, most);
        }
        else if (!There && (There = far < _close) == false)
        {
            if ((_look -= dt) <= 0) (_look, _aim) = (.1f, Way(city, MathF.Atan2(Vector2.Dot(to, Home.Left), Vector2.Dot(to, Home.Along)), far));
            float off = float.IsNaN(_aim) ? 0 : MathF.IEEERemainder(_aim - _yaw, MathF.Tau);
            // On the spot as quick as its feet can follow, going no quicker than it can lean.
            float most = Math.Min(Cow ? .8f : 3.4f, (Cow ? 1.6f : 7) / Math.Max(Speed, .1f)) * dt;
            _yaw += Math.Clamp(off, -most, most);
            if (!float.IsNaN(_aim) && Safe(city, far))
                goal = Math.Min(_pace * Math.Clamp(1.25f - MathF.Abs(off) / 1.3f, .12f, 1), .22f + MathF.Sqrt(2 * (Cow ? .7f : 2.6f) * Math.Max(0, far - _close * .8f)));
            // No quicker than it can stop or turn before the houses.
            float outward = Vector2.Dot(Heading, Home.Left) * MathF.Sign(_left);
            if (outward > .05f) goal = Math.Min(goal, .3f + MathF.Sqrt(2 * (Cow ? 1.2f : 4) * Math.Max(0, Verge - MathF.Abs(_left)) / outward));
            _stuck = goal < .05f || Speed < .05f && MathF.Abs(off) < .3f ? _stuck + dt : Math.Max(0, _stuck - 2 * dt);
        }
        Speed += Math.Clamp(goal - Speed, -(Cow ? 2.6f : 6) * dt, (Cow ? .9f : _pace > 4.5f ? 9 : 3.6f) * dt);
        if (Speed < .02f && goal == 0) Speed = 0;
        Turn();
        Gait = Speed > 0 ? Gait.Walk : Gait.Stand;
        if (Speed == 0) return;
        var box = Box;
        var step = Heading * Speed * dt;
        var next = box with { Middle = box.Middle + step };
        // Never into anybody, however it was sent.
        if (Deep(city, next, null) is var deep && deep > -.05f && deep > Deep(city, box, null) + 1e-5f) { (Speed, _look) = (0, 0); return; }
        _s += Vector2.Dot(step, Home.Along);
        _left += Vector2.Dot(step, Home.Left);
    }

    // How deep a box is in whatever is there. The player is left out for one that is on its way to them.
    private float Deep(CityTraffic city, Footprint box, float? soon)
    {
        float worst = -9;
        foreach (var v in city.Near(box.Middle, 3))
            worst = Math.Max(worst, box.Into(soon is { } t ? v.Box with { Middle = v.Box.Middle + v.Velocity * t } : v.Box));
        foreach (var f in city.Solids(box.Middle, 2)) worst = Math.Max(worst, box.Into(f));
        foreach (var a in city.Strays)
            if (a != this && Vector2.DistanceSquared(a.At, box.Middle) < 9) worst = Math.Max(worst, box.Into(a.Box) - (a == Close ? .6f : 0));
        foreach (var p in city.Passers)
            if (p.Kind is not (PasserKind.Dog or PasserKind.Cow or PasserKind.Door) && Vector2.DistanceSquared(p.Box.Middle, box.Middle) < 25)
                worst = Math.Max(worst, box.Into(p.Box with { Middle = p.Box.Middle + p.Going * (soon ?? 0) }));
        return worst;
    }

    // Which way to go, as near to the straight one as there is room: a yaw, or not a number when there is none.
    private float Way(CityTraffic city, float straight, float far)
    {
        float best = 6, found = float.NaN, long_ = Cow ? 1.1f : .5f;
        foreach (float off in _ways)
        {
            float yaw = straight + off, cost = MathF.Abs(off) + .22f * MathF.Abs(MathF.IEEERemainder(yaw - _yaw, MathF.Tau));
            if (cost >= best) continue;
            var way = Home.Along * MathF.Cos(yaw) + Home.Left * MathF.Sin(yaw);
            var box = Box with { Along = way };
            for (int i = 1; i <= 3 && cost < best; i++)
            {
                float on = Math.Min(long_ * i * (1 + .12f * Speed), far);
                if (Deep(city, box with { Middle = At + way * on }, on / Math.Max(_pace, .5f)) > (i == 1 ? -.02f : -.06f)) cost += i == 1 ? 9 : i == 2 ? 2.4f : .9f;
                if (on >= far) break;
            }
            var end = At + way * Math.Min(far, long_ * 2.4f);
            // A step up to a doorway or a stall is as good as a wall; and it stays out of other people's streets.
            if (cost < best && !(city.Open?.Invoke(At, end) ?? true)) cost += 9;
            if (cost < best && !Holds(end, .3f) && Vector2.Distance(Within(end), end) > Vector2.Distance(Within(At), At)) cost += 9;
            if (cost < best) (best, found) = (cost, yaw);
        }
        return found;
    }

    // Whether nothing on wheels will be where it steps out on to the road. Once out there it goes on.
    private bool Safe(CityTraffic city, float far)
    {
        if (MathF.Abs(_left) < Home.Half - 1.1f) return true;
        float reach = Math.Min(far, 2 * Home.Half), outward = _left + reach * Vector2.Dot(Heading, Home.Left);
        if (MathF.Abs(outward) > Home.Half - .5f && MathF.Sign(outward) == MathF.Sign(_left)) return true;
        float look = Math.Min(5, 1 + reach / Math.Max(_pace, .4f));
        var path = new Footprint(At + Heading * reach / 2, Heading, reach / 2, .5f);
        return !city.Near(path.Middle, reach / 2 + 11 * look).Any(v => v.Speed > .3f && path.Into(v.Box with { Middle = v.Box.Middle + v.Velocity * look / 2, Long = v.Box.Long + v.Speed * look / 2 }) > 0 && v.Box.Into(Box) < .1f);
    }
}
