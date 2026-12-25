using System;
using System.Collections.Generic;
using System.Numerics;
using static System.MathF;
using static Everest.Core.Swayambhu.Monkeys.Turns;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>How a monkey is getting along just now.</summary>
public enum Going { Still, Walking, Gathering, Flying, Climbing, Sliding, Hanging, Carried }

/// <summary>A rail to slide down or a line to hang from, from its upper end to its lower.</summary>
public sealed record Thread(Vector3[] Points, bool Rail)
{
    public readonly float Length = Measure(Points);

    private static float Measure(Vector3[] p)
    {
        float l = 0;
        for (int i = 1; i < p.Length; i++) l += Vector3.Distance(p[i - 1], p[i]);
        return l;
    }

    public Vector3 At(float s, out Vector3 along)
    {
        for (int i = 1; ; i++)
        {
            float l = Vector3.Distance(Points[i - 1], Points[i]);
            if (s <= l || i == Points.Length - 1)
            {
                along = Unit(Points[i] - Points[i - 1], Vector3.UnitX);
                return Points[i - 1] + along * Math.Clamp(s, 0, l);
            }
            s -= l;
        }
    }
}

/// <summary>Takes a body along a route: walks and runs in easy curves, gathers itself and leaps, goes up walls and trunks,
/// slides down rails, hangs under lines. It never cuts through anything the route goes round.</summary>
public sealed class Traveller(Body body, Ground ground, Solids solids, Random dice)
{
    private List<Knot> _route = [];
    private int _next;
    private float _speed, _wait, _s, _yaw, _handAt;
    private Leap _leap;
    private Vector3 _land, _drag;
    private Quaternion _turnFrom, _turnBy;
    private Thread? _thread;
    private bool _stopping, _off;
    private float _tight;
    private float _lay;
    private readonly float _lean = dice.NextSingle() * 100;

    public Body Body => body;
    public int Patch { get; private set; } = -1;
    public Going Going { get; private set; }
    public Vector3 At => body.Root;
    /// <summary>Metres a second it means to go; it goes slower round bends and in crowds.</summary>
    public float Pace = 1;
    /// <summary>A push from others who are too near.</summary>
    public Vector3 Aside;
    /// <summary>It has nowhere left to go.</summary>
    public bool There => _next >= _route.Count && Going is Going.Still;
    public bool Busy => Going is Going.Gathering or Going.Flying or Going.Climbing or Going.Sliding;
    public float Speed => _speed;
    /// <summary>Which way to turn when it stands still; none if that doesn't matter.</summary>
    public Vector3? Face;
    /// <summary>What is left of the route, for the overlay.</summary>
    public string Left => _next < _route.Count ? $"{_route.Count - _next} {_route[_next].By} {Vector3.Distance(At, _route[_next].At):0.00} at {_route[_next].At}" : "-";
    /// <summary>Metres still to go.</summary>
    public float Remaining
    {
        get
        {
            float d = 0;
            for (int i = _next; i < _route.Count; i++) d += Vector3.Distance(i == _next ? At : _route[i - 1].At, _route[i].At);
            return d;
        }
    }
    public Vector3 Goal => _route.Count > 0 ? _route[^1].At : At;
    /// <summary>A foot has left the ground for a leap, or come down from one: how hard.</summary>
    public Action<bool, float>? Sprang;

    public bool Appear(Vector3 at, float yaw)
    {
        Patch = ground.Find(at, out var on, 2, 2);
        body.Root = Patch >= 0 ? on : at;
        _yaw = yaw;
        body.Heading = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        body.Look = At + body.Ahead * 4 + Vector3.UnitY * .3f;
        if (solids.Find(body.Root, Vector3.UnitY, .3f, .4f, out var floor, out _)) body.Root = floor;
        body.Appear(solids);
        Going = Going.Still;
        return Patch >= 0;
    }

    public void Follow(List<Knot> route, int patch)
    {
        (_route, Patch) = (route, patch);
        _next = 1;
        _stopping = false;
        if (Going is Going.Still) Going = Going.Walking;
    }

    /// <summary>Stops at the next place where it can.</summary>
    public void Stop()
    {
        _stopping = true;
        if (Going is Going.Walking)
        {
            (_next, Going) = (_route.Count, Going.Still);
            _stopping = false;
        }
    }

    private static float Yaw(Vector3 v) => Atan2(-v.X, -v.Z);

    /// <summary>Where along a way of walking it should look and go: the point so far ahead on the line it follows.</summary>
    private Vector3 Ahead(float far, out float left)
    {
        var from = At;
        left = 0;
        Vector3? at = null;
        for (int i = _next; i < _route.Count; i++)
        {
            var knot = _route[i];
            if (i > _next && knot.By != By.Walk) break;
            float d = Vector3.Distance(from, knot.At);
            if (at is null && left + d >= far) at = Vector3.Lerp(from, knot.At, (far - left) / Max(d, 1e-4f));
            left += d;
            from = knot.At;
        }
        return at ?? from;
    }

    public void Step(float dt)
    {
        switch (Going)
        {
            case Going.Still: Still(dt); break;
            case Going.Walking: Walk(dt); break;
            case Going.Gathering: Gather(dt); break;
            case Going.Flying: if (_lowered > 0) Sink(dt); else Fly(dt); break;
            case Going.Climbing: Climb(dt); break;
            case Going.Sliding: Slide(dt); break;
            case Going.Hanging: Hang(dt); break;
        }
    }

    // ------------------------------------------------------------------ on the ground

    private void Still(float dt)
    {
        _speed = Max(0, _speed - 6 * dt);
        var ahead = body.Ahead.Flat(Vector3.UnitY);
        float turn = 0;
        if (Face is { } face && (face - At).Flat(Vector3.UnitY) is var way && way.LengthSquared() > .01f)
        {
            float off = Round(_yaw, Yaw(way));
            turn = Clamp(off * 3.2f, -2.6f, 2.6f);
            if (Abs(off) < .05f) turn = 0;
        }
        _yaw += turn * dt;
        Move(dt, ahead * _speed, turn);
        body.Velocity = ahead * _speed;
        body.Turning = turn;
    }

    private void Walk(float dt)
    {
        if (_next >= _route.Count) { Going = Going.Still; return; }
        if (_route[_next].By == By.Hop) { Going = Going.Gathering; _wait = _speed > 2 ? .10f : .16f + .2f * dice.NextSingle(); return; }
        if (_route[_next].By == By.Climb) { Mount(); return; }
        if (_stopping) { Stop(); return; }
        // Knots already reached are left behind; a bend is cut a little.
        bool last = _next == _route.Count - 1 || _route[_next + 1].By != By.Walk;
        float near = (_route[_next].At - At).Flat(Vector3.UnitY).Length(), close = last ? .07f + _speed * .045f : .22f + _speed * .10f;
        if (near < close || !last && near < .9f && Vector3.Dot((_route[_next].At - At).Flat(Vector3.UnitY), (_route[_next + 1].At - _route[_next].At).Flat(Vector3.UnitY)) < 0)
        {
            _next++;
            return;
        }
        var aim = Ahead(.30f + .32f * _speed, out float left);
        var way = (aim - At).Flat(Vector3.UnitY);
        // Nobody walks a ruled line: it strays to one side and the other, less as it comes near.
        _lay += dt * (.35f + .25f * _speed);
        var side = Vector3.Cross(Unit(way, body.Ahead), Vector3.UnitY);
        way += side * ((1 - Clamp(_tight * 2)) * .30f * Drift(_lay, _lean) * Ease(.5f, 2.2f, left) * Min(1, way.Length() * 1.2f));
        way += Aside * (.6f * Ease(.2f, .9f, left));
        float off = Round(_yaw, Yaw(way));
        // Slower round a bend, into the last metre, and until it faces the way it goes.
        float pace = Pace * (1 - .75f * Ease(.35f, 1.7f, Abs(off)));
        bool stop = last && (_next == _route.Count - 1 || _route[_next + 1].By == By.Climb);
        if (stop) pace = Min(pace, .30f + left * (Pace > 2.5f ? 2.6f : 1.5f));
        else if (last) pace = Min(pace, 1.2f + left * 2.4f);
        _speed += Clamp(pace - _speed, -(5 + _speed * 2.2f) * dt, (Pace > 2.5f ? 11 : 3.2f) * dt);
        float turn = Clamp(off * (4.5f + _speed), -1, 1) * Min(Abs(off) * (5 + 2 * _speed), 2.6f + 1.6f * Min(_speed, 3));
        _yaw += turn * dt;
        var forward = new Vector3(-Sin(_yaw), 0, -Cos(_yaw));
        Move(dt, forward * _speed, turn);
        body.Velocity = forward * _speed + Vector3.UnitY * _rise;
        body.Turning = turn;
    }

    private float _high, _rise, _feltAt;
    private Vector3 _slope = Vector3.UnitY;

    // Over the ground and along it: the height and the lean come from what lies under the shoulders and the hips.
    private void Move(float dt, Vector3 velocity, float turn)
    {
        var to = body.Root + velocity * dt;
        if (Patch >= 0)
        {
            int patch = Patch;
            var on = ground.Slide(ref patch, to);
            float off = (on - to).Flat(Vector3.UnitY).Length();
            if (off > .012f && ground.Find(to with { Y = body.Root.Y }, out var other, .02f, .30f) is >= 0 and var next && next != patch)
                // Another piece of the same floor lies against this one.
                (patch, on, off) = (next, other, 0);
            Patch = patch;
            _tight = Max(0, _tight - dt);
            if (off > .012f)
            {
                // Never over an edge; along a wall there is a little give, for links begin there.
                bool drop = !solids.Find(to, Vector3.UnitY, .35f, .24f, out _, out _);
                float give = drop ? 0 : .09f;
                // Whoever comes to stand beyond the edge is not put back at once, but steps back.
                if (off > give)
                {
                    float back = Min(1 - give / off, (velocity.Length() + 2) * dt / off);
                    (to.X, to.Z) = (to.X + (on.X - to.X) * back, to.Z + (on.Z - to.Z) * back);
                }
                _tight = 1.2f;
            }
            to.Y = body.Root.Y;
        }
        _feltAt -= dt;
        if (_feltAt < 0 || velocity.LengthSquared() > .01f)
        {
            _feltAt = .3f;
            float size = body.Size;
            var flat = new Vector3(-Sin(_yaw), 0, -Cos(_yaw));
            Vector3 fore = to + flat * (.13f * size), hind = to - flat * (.14f * size);
            bool f = solids.Find(fore, Vector3.UnitY, .30f, .80f, out var a, out _), h = solids.Find(hind, Vector3.UnitY, .30f, .80f, out var b, out _);
            // One end over an edge is not the ground it stands on.
            if (f && h && Abs(a.Y - b.Y) > .34f) { if (Abs(a.Y - to.Y) < Abs(b.Y - to.Y)) h = false; else f = false; }
            if (f || h)
            {
                if (!f) a = b with { X = fore.X, Z = fore.Z };
                if (!h) b = a with { X = hind.X, Z = hind.Z };
                _high = (a.Y + b.Y) / 2;
                _slope = Unit(Vector3.Cross(Vector3.Cross(flat, Vector3.UnitY), a - b), Vector3.UnitY);
            }
            else _high = to.Y;
        }
        float before = to.Y;
        // Down a high step it lets itself down, no faster than it could.
        float most = 3.4f * dt;
        to.Y += Clamp((_high - to.Y) * Toward(dt, velocity.LengthSquared() > .01f ? .075f : .12f), -most, most);
        _rise = Clamp((to.Y - before) / dt, -3, 3);
        body.Root = to;
        Upright(dt, turn, velocity.Length());
    }

    private Vector3 _up = Vector3.UnitY;

    private void Upright(float dt, float turn, float speed)
    {
        // Leans half into a slope and into a bend at speed.
        var flat = new Vector3(-Sin(_yaw), 0, -Cos(_yaw));
        var side = Vector3.Cross(flat, Vector3.UnitY);
        var want = Unit(Vector3.Lerp(Vector3.UnitY, _slope, body.Act is Act.Sit or Act.Doze or Act.Eat ? .25f : .85f) - side * Clamp(turn * speed * .045f, -.28f, .28f), Vector3.UnitY);
        _up = Unit(_up + (want - _up) * Toward(dt, .10f), Vector3.UnitY);
        var heading = Look(flat.Flat(_up), _up);
        // What it was turned by when this began fades. Kept against the new heading, it doesn't change its mind on the way.
        if (_turnBack >= 1) _turnBy = Quaternion.Conjugate(heading) * _turnFrom;
        body.Heading = _turnBack > 0 ? heading * Quaternion.Slerp(Quaternion.Identity, _turnBy, Ease(0, 1, _turnBack -= dt / _turnTime)) : heading;
        if (_turnBack <= 0) _turnTime = .22f;
        if (_drag.LengthSquared() > 1e-8f)
        {
            var kept = Fade(_drag, .07f, dt);
            body.Root -= _drag - kept;
            _drag = kept;
        }
    }

    private float _turnBack, _turnTime = .22f;

    // What it is off its way by dies out in so many seconds, but no faster than a body can move.
    private static Vector3 Fade(Vector3 off, float time, float dt)
    {
        float far = off.Length();
        return far < 1e-5f ? Vector3.Zero : off * Max(Exp(-dt / time), 1 - 3 * dt / far);
    }

    // ------------------------------------------------------------------ leaping

    private void Gather(float dt)
    {
        var goal = _route[_next].At;
        var way = (goal - At).Flat(Vector3.UnitY);
        float off = way.LengthSquared() > .0025f ? Round(_yaw, Yaw(way)) : 0, turn = Clamp(off * 9, -7, 7);
        _yaw += turn * dt;
        _speed *= Exp(-dt * 3);
        var forward = new Vector3(-Sin(_yaw), 0, -Cos(_yaw));
        float up = goal.Y - At.Y, flat = way.Length();
        body.Amount = Clamp(.25f + .5f * Max(0, up) + .18f * flat);
        body.Do(Act.Crouch, .06f);
        body.Look = goal + Vector3.UnitY * .1f;
        Move(dt, forward * _speed * .4f, turn);
        (body.Velocity, body.Turning) = (forward * _speed * .4f, turn);
        _wait -= dt;
        if (_wait > 0 || Abs(off) > .45f) return;
        // Small steps up and down need no flight, only a quick spring.
        Throw(goal);
        _next++;
    }

    private void Throw(Vector3 goal, bool floored = true, float top = 0)
    {
        _land = goal;
        if (floored && solids.Find(goal, Vector3.UnitY, .25f, .35f, out var floor, out _)) _land = floor;
        _leap = Leap.Between(At, _land, top);
        (_wait, Going) = (0, Going.Flying);
        body.Work = new(0, Atan2(_leap.Speed.Y, Max(.3f, new Vector2(_leap.Speed.X, _leap.Speed.Z).Length())) * .5f, 0);
        body.Amount = 0;
        body.Do(Act.Fly, .05f);
        body.Feet.Release();
        Sprang?.Invoke(true, _leap.Speed.Length());
    }

    private void Fly(float dt)
    {
        _wait += dt;
        float k = Min(1, _wait / _leap.Time);
        body.Amount = k;
        var to = _leap.At(Min(_wait, _leap.Time));
        var going = _leap.Going(_wait);
        body.Root = to;
        body.Velocity = going;
        body.Turning = 0;
        _slope = Vector3.UnitY;
        Upright(dt, 0, 0);
        if (k < 1) return;
        if (_boarding is { } thread)
        {
            _boarding = null;
            Take(thread, _boardAt);
            return;
        }
        body.Root = _land;
        _high = _land.Y;
        Patch = ground.Find(_land, out _, .6f, .5f) is >= 0 and var p ? p : Patch;
        _speed = Min(new Vector2(going.X, going.Z).Length() * .75f, _next < _route.Count ? 3 : .5f);
        float hard = Max(0, -going.Y);
        body.Jolt(Min(2.6f, hard * .42f));
        body.Do(_speed > .8f && _next < _route.Count ? Act.Go : Act.Stand, .09f);
        Sprang?.Invoke(false, hard);
        Going = _next < _route.Count ? Going.Walking : Going.Still;
        if (_off) (_off, Going) = (false, Going.Still);
    }

    // ------------------------------------------------------------------ up walls and trunks

    private int _wallTo;
    private float _wallLong;

    private void Mount()
    {
        _wallTo = _next;
        while (_wallTo + 1 < _route.Count && _route[_wallTo + 1].By == By.Climb) _wallTo++;
        _wallLong = 0;
        for (int i = _next; i <= _wallTo; i++) _wallLong += Vector3.Distance(_route[i - 1].At, _route[i].At);
        _s = 0;
        _drag = At - _route[_next - 1].At;
        (_turnFrom, _turnBack) = (body.Heading, 1);
        Going = Going.Climbing;
        _speed = Max(_speed, .3f);
    }

    private (Vector3 At, Vector3 Up, Vector3 Along) OnWall(float s)
    {
        s = Clamp(s, 0, _wallLong - 1e-4f);
        for (int i = _next; ; i++)
        {
            Knot a = _route[i - 1], b = _route[i];
            float l = Vector3.Distance(a.At, b.At);
            if (s <= l || i == _wallTo) return (Vector3.Lerp(a.At, b.At, Clamp(s / Max(l, 1e-4f))), Unit(Vector3.Lerp(a.Up, b.Up, Clamp(s / Max(l, 1e-4f))), Vector3.UnitY), Unit(b.At - a.At, Vector3.UnitY));
            s -= l;
        }
    }

    // Turns towards a bearing no faster than so far.
    private static Quaternion Nearer(Quaternion from, Quaternion to, float most)
    {
        float angle = 2 * Acos(Min(1, Abs(Quaternion.Dot(from, to))));
        return angle < 1e-3f ? to : Quaternion.Slerp(from, to, Min(1, Min(most, angle * .35f) / angle));
    }

    private void Climb(float dt)
    {
        float most = Clamp(Pace * .95f, .85f, 2.4f);
        // In bursts, as climbers go, and slower over the lip.
        most *= .8f + .35f * Sin(_s * 5 + _lean);
        _speed += Clamp(most - _speed, -4 * dt, 4 * dt);
        _s += _speed * dt;
        var here = OnWall(_s);
        var behind = OnWall(_s - .12f * body.Size);
        var front = OnWall(_s + .12f * body.Size);
        var up = Unit(here.Up + front.Up * .5f + behind.Up * .5f, here.Up);
        var along = Unit(front.At - behind.At, here.Along);
        var kept = Fade(_drag, .09f, dt);
        _drag = kept;
        body.Root = here.At + kept;
        var heading = Look(along.Flat(up), up);
        _turnBack = Max(0, _turnBack - dt / .28f);
        body.Heading = Nearer(body.Heading, heading, (3 + 5 * _speed) * dt);
        body.Velocity = along * _speed;
        body.Turning = 0;
        bool steep = up.Y < .82f;
        body.Do(steep ? Act.Climb : Act.Go, .14f);
        body.Look = here.At + along * 1.2f + up * .15f;
        if (_s < _wallLong) return;
        _next = _wallTo + 1;
        _yaw = Yaw(along.Flat(Vector3.UnitY) is var flat && flat.LengthSquared() > .02f ? flat : body.Ahead);
        (_turnFrom, _turnBack, _up, _slope) = (body.Heading, 1, up, Vector3.UnitY);
        _high = body.Root.Y;
        Patch = ground.Find(_route[_wallTo].At, out _, .6f, .6f) is >= 0 and var p ? p : Patch;
        Going = _next < _route.Count ? Going.Walking : Going.Still;
        _drag = Vector3.Zero;
        if (_stopping) Stop();
    }

    // ------------------------------------------------------------------ rails and lines

    private Thread? _boarding;
    private float _boardAt;

    /// <summary>Where on a line it hangs, or in how many seconds it will.</summary>
    public (Vector3 At, float In)? Grip => (Going, _thread, _boarding) switch
    {
        (Going.Hanging, { } held, _) => (held.At(_s, out _), 0),
        (Going.Flying, _, { Rail: false } next) => (next.At(_boardAt, out _), Max(0, _leap.Time - _wait)),
        _ => null
    };

    /// <summary>Leaps onto a rail near its upper end and rides it down, or up to a line and hangs there.</summary>
    public void Board(Thread thread, float at)
    {
        var goal = thread.At(at, out _);
        if (!thread.Rail) goal -= Vector3.UnitY * (.55f * body.Size);
        (_boarding, _boardAt) = (thread, at);
        (_route, _next) = ([], 0);
        _yaw = Yaw((goal - At).Flat(Vector3.UnitY));
        Throw(goal, false);
    }

    /// <summary>Leaps over or past something, rising at least so high on the way.</summary>
    public void Vault(Vector3 land, float top)
    {
        (_route, _next, _off) = ([], 0, true);
        _yaw = Yaw((land - At).Flat(Vector3.UnitY));
        Throw(land, true, top);
    }

    private void Take(Thread thread, float from)
    {
        (_thread, _s, _wait) = (thread, from, 0);
        (_route, _next) = ([], 0);
        var at = thread.At(from, out var along);
        _drag = At - at;
        (_turnFrom, _turnBack) = (body.Heading, 1);
        _speed = thread.Rail ? .5f : 0;
        Going = thread.Rail ? Going.Sliding : Going.Hanging;
        body.Amount = 0;
        body.Do(thread.Rail ? Act.Slide : Act.Hang, .16f);
        body.Feet.Release();
        _yaw = Yaw(along);
        _handAt = 0;
    }

    private void Slide(float dt)
    {
        var thread = _thread!;
        var at = thread.At(_s, out var along);
        // Fur on steel: it runs away on a steep rail and slows on a level one.
        float pull = -along.Y * 9.8f - 1.7f - .09f * _speed * _speed;
        _speed = Clamp(_speed + pull * dt, 0, 5.2f);
        if (_s < .5f) _speed = Max(_speed, .5f);
        _s += _speed * dt;
        at = thread.At(_s, out along);
        _drag = Fade(_drag, .08f, dt);
        body.Root = at + _drag;
        body.Amount = _speed;
        var up = Unit(Vector3.UnitY.Flat(along), Vector3.UnitY);
        var heading = Look(along, up);
        _turnBack = Max(0, _turnBack - dt / .3f);
        body.Heading = Quaternion.Slerp(Quaternion.Slerp(body.Heading, heading, Toward(dt, .07f)), _turnFrom, _turnBack * .8f);
        body.Velocity = along * _speed;
        body.Turning = 0;
        body.Look = at + along * 4 + Vector3.UnitY * .4f;
        if (_s < thread.Length - .1f && _speed > .05f) return;
        Leave(along);
    }

    /// <summary>Lets go: jumps down to the ground beside or ahead.</summary>
    public void Leave(Vector3? toward = null)
    {
        if (_thread is null) return;
        var way = Unit((toward ?? body.Ahead).Flat(Vector3.UnitY), body.Ahead.Flat(Vector3.UnitY));
        var side = Vector3.Cross(way, Vector3.UnitY);
        // From a line it drops from where its feet hang, not from its hands.
        var from = At - (Going is Going.Hanging ? Vector3.UnitY * (.80f * body.Size) : Vector3.Zero);
        Vector3? best = null;
        foreach (float far in (ReadOnlySpan<float>)[.7f, .45f, 1.1f, .1f])
            foreach (float across in (ReadOnlySpan<float>)[.35f, -.35f, .7f, -.7f, 0])
            {
                var p = from + way * far + side * across;
                if (!solids.Ray(p + Vector3.UnitY * .3f, -Vector3.UnitY, 9, out float deep, out _)) continue;
                var floor = p + Vector3.UnitY * (.3f - deep);
                if (ground.Find(floor, out var on, .3f, .4f) >= 0) { best ??= on; break; }
            }
        _thread = null;
        body.Feet.Held[0] = body.Feet.Held[1] = null;
        body.Rebase(from - At);
        _drag = Vector3.Zero;
        _off = true;
        _yaw = Yaw(way);
        Throw(best ?? from);
    }

    private void Hang(float dt)
    {
        var thread = _thread!;
        _wait += dt;
        // Hand over hand now and then, towards the middle of the line.
        var at = thread.At(_s, out var along);
        var level = Unit(along.Flat(Vector3.UnitY), Vector3.UnitX);
        float wantS = thread.Length * .5f, step = Clamp(wantS - _s, -.32f, .32f) * Ease(1.2f, 1.6f, _wait) * Max(0, Sin(_wait * 1.9f));
        _s += step * dt;
        at = thread.At(_s, out _);
        _drag = Fade(_drag, .10f, dt);
        body.Root = at + _drag;
        body.Amount = .45f + .55f * Drift(_wait * .5f, _lean);
        var facing = Vector3.Cross(level, Vector3.UnitY);
        if (Vector3.Dot(facing, body.Ahead) < 0) facing = -facing;
        var heading = Look(facing, Vector3.UnitY);
        _turnBack = Max(0, _turnBack - dt / .35f);
        body.Heading = _turnBack > 0 ? Quaternion.Slerp(heading, _turnFrom, Ease(0, 1, _turnBack)) : Quaternion.Slerp(body.Heading, heading, Toward(dt, .1f));
        body.Velocity = Vector3.Zero;
        body.Turning = 0;
        // Each hand keeps its hold until the body has gone past it.
        _handAt += dt;
        var right = body.Heading.Of(Vector3.UnitX);
        for (int i = 0; i < 2; i++)
        {
            float s = (i == 0 ? -1 : 1) * .052f * body.Size * Sign(Vector3.Dot(right, level));
            if (_drag.LengthSquared() > .0004f) { body.Feet.Held[i] = null; continue; }
            var hold = thread.At(_s + s, out _);
            var turn = body.Heading * Euler(1.35f, 0, 0);
            if (body.Feet.Held[i] is not { } held || Vector3.Distance(held.At, hold) > .07f && _handAt > .4f)
            {
                body.Feet.Held[i] = (hold, turn);
                body.Feet.Loosen((Paw)i);
                _handAt = 0;
            }
        }
    }

    /// <summary>Put on another's body, or let down from it.</summary>
    public void Carry(Vector3 at, Quaternion heading, float dt, bool begin)
    {
        // What it is turned by against its bearer fades: kept so, it never changes its mind which way round to go.
        if (begin) (_drag, _turnFrom, _turnBack, Going) = (At - at, Quaternion.Conjugate(heading) * body.Heading, 1, Going.Carried);
        _turnBack = Max(0, _turnBack - dt / .45f);
        body.Root = at + _drag * Ease(0, 1, _turnBack);
        body.Heading = _turnBack > 0 ? heading * Quaternion.Slerp(Quaternion.Identity, _turnFrom, Ease(0, 1, _turnBack)) : heading;
        (body.Velocity, body.Turning, _speed) = (Vector3.Zero, 0, 0);
    }

    public void Drop(Vector3 beside)
    {
        Patch = ground.Find(beside, out var on, 1.2f, .8f);
        _yaw = Yaw(body.Ahead.Flat(Vector3.UnitY));
        (_route, _next, _off) = ([], 0, true);
        // It rights itself on the way down and on its feet.
        (_turnFrom, _turnBack, _turnTime, _drag) = (body.Heading, 1, .5f, Vector3.Zero);
        Throw(Patch >= 0 ? on : beside);
    }

    // Of its size: how high its middle is over its own floor, on its mother and on its feet.
    private const float Held = .13f, Standing = .31f;
    private const float Lowering = .55f;
    private float _lowered;
    private Vector3 _middle;

    /// <summary>Let down from one who keeps still: it turns upright about its own middle and puts its feet to the ground.</summary>
    public void Lower(Vector3 spot)
    {
        Patch = ground.Find(spot, out _land, .6f, .5f);
        if (Patch < 0) _land = spot;
        // Upright by the shortest turn, so that one at the breast comes down facing her. From wholly upside down it rolls.
        var lies = body.Heading;
        _yaw = lies.Y * lies.Y + lies.W * lies.W > .02f ? 2 * Atan2(lies.Y, lies.W) : Yaw(body.Ahead.Flat(Vector3.UnitY));
        (_route, _next, _speed, _drag, _slope, _up) = ([], 0, 0, Vector3.Zero, Vector3.UnitY, Vector3.UnitY);
        (_turnFrom, _turnBack, _turnTime) = (lies, 1, Lowering * .8f);
        _middle = At + body.Up * Held * body.Size;
        (_lowered, Going) = (1, Going.Flying);
        body.Feet.Release();
    }

    private void Sink(float dt)
    {
        _lowered = Max(0, _lowered - dt / Lowering);
        float k = Ease(0, 1, 1 - _lowered);
        Upright(dt, 0, 0);
        float high = (Held + (Standing - Held) * k) * body.Size;
        var middle = Vector3.Lerp(_middle, _land + Vector3.UnitY * Standing * body.Size, k);
        body.Root = middle - body.Up * high;
        (body.Velocity, body.Turning) = (Vector3.Zero, 0);
        body.Amount = 1 - _lowered;
        if (_lowered < .85f && body.Act is not Act.Down) body.Do(Act.Down, .13f);
        if (_lowered > 0) return;
        body.Do(Act.Stand, .09f);
        (body.Root, _high, Going) = (_land, _land.Y, Going.Still);
    }

    /// <summary>Held where a playmate has it.</summary>
    public void Set(Vector3 at, float yaw, float dt)
    {
        body.Root += (at - body.Root) * Toward(dt, .12f);
        _yaw += Round(_yaw, yaw) * Toward(dt, .15f);
        (_high, _speed) = (body.Root.Y, 0);
        (body.Velocity, body.Turning) = (Vector3.Zero, 0);
        Upright(dt, 0, 0);
    }
}
