using System;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Kathmandu.Pigeons;

/// <summary>What a pigeon is busy with.</summary>
public enum Doing { Walk, Peck, Look, Preen, Strut, Rest, Crouch, Climb, Wheel, Come, Land }

/// <summary>One pigeon: where it is, what it is doing, and how that looks. On the ground it steps from
/// planted foot to planted foot and holds its head still between thrusts. In the air it beats, glides,
/// banks and brakes by the speed it needs. Kinematics after Berg and Biewener (2010) and Troje and Frost (2000).</summary>
public sealed class Pigeon
{
    internal Pigeon(PigeonFlock flock, int home, float seed)
    {
        (_flock, Home, Seed) = (flock, home, seed);
        _size = .94f + .12f * (seed * 7.3f % 1);
    }

    private readonly PigeonFlock _flock;
    private readonly float _size;
    private PigeonPlace Place => _flock.Place;
    private Random Chance => _flock.Chance;
    private float Any(float from, float to) => Ease.Lerp(from, to, Chance.NextSingle());

    /// <summary>The flock it belongs to, and with it the site where it feeds.</summary>
    public int Home { get; }
    public float Seed { get; }
    public Doing Doing { get; private set; } = Doing.Look;
    /// <summary>Seconds since it began that.</summary>
    public float Since => _time;
    /// <summary>The middle of its body.</summary>
    public Vector3 At { get; private set; }
    public Vector3 Going { get; private set; }
    public float Yaw { get; private set; }
    public bool Flying => Doing >= Doing.Climb;
    /// <summary>Its place on a roof, if it has one.</summary>
    internal int Roof { get; private set; } = -1;
    /// <summary>Where it is about to come down, or stands.</summary>
    internal Vector3 Spot { get; private set; }
    /// <summary>How the air bends its open feathers, and how far its lids are shut.</summary>
    public float Load { get; private set; }
    public float Lid { get; private set; }
    public ref readonly PigeonPose Pose => ref _pose;
    /// <summary>Where its feet are, and whether each stands: for the tests.</summary>
    internal ((Vector3 At, bool Stands) Left, (Vector3 At, bool Stands) Right) Feet =>
        ((_leftFoot.At, !Flying && _leftFoot.Swing >= 1), (_rightFoot.At, !Flying && _rightFoot.Swing >= 1));

    private PigeonPose _pose;
    private float _left, _time;        // of what it is doing, and since it began
    private float _pitch = .42f, _roll, _height = Anatomy.Stand, _puff = 1;
    private float _speed, _turn;
    private Vector3 _ground = Vector3.UnitY;

    // What it walks to, pecks at or courts.
    private Vector3 _goal;
    private int _pecks;
    private Pigeon? _hen;
    private float _fear = -1, _hurry;

    // The feet.
    private struct Foot
    {
        internal Vector3 At, From, To;
        internal float Yaw, Swing, Long;
    }

    private Foot _leftFoot, _rightFoot;
    private float _sway;

    // The head: held in the world, then thrust to the next place.
    private Vector3 _head, _headFrom, _headTo;
    private float _headTime = 1, _headLong = .1f;
    private float _gaze, _gazeFrom, _gazeTo, _gazeTime = 1, _nod, _tilt, _glance, _nextGlance, _nextBlink = 2;

    // The wings and the way down.
    private float _beat, _effort, _open, _spread;
    private Vector3 _from, _launch, _rush;
    private float _long;
    private float _legs;
    private float _tail, _fan;

    /// <summary>Puts it down somewhere to start with.</summary>
    internal void Start(Vector3 spot, float yaw, int roof)
    {
        (Spot, Yaw, Roof) = (spot, yaw, roof);
        _ground = roof >= 0 ? Place.Perches[roof].Up : Vector3.UnitY;
        At = spot + Vector3.UnitY * _height;
        _gaze = _gazeFrom = _gazeTo = yaw;
        _head = _headTo = _headFrom = Neutral();
        Plant();
        Begin(Doing.Look, Any(.2f, 5));
        Show();
    }

    private static Vector3 Way(float yaw) => new(Sin(yaw), 0, Cos(yaw));
    private static Vector3 Side(float yaw) => new(Cos(yaw), 0, -Sin(yaw));

    private float Floor(Vector3 p) => Roof < 0 ? Place.Floor(p.X, p.Z) : Spot.Y - ((p.X - Spot.X) * _ground.X + (p.Z - Spot.Z) * _ground.Z) / _ground.Y;

    private void Begin(Doing doing, float seconds) => (Doing, _left, _time) = (doing, seconds, 0);

    // ---------------------------------------------------------------- deciding

    /// <summary>Something frightens it: up it goes after so many seconds.</summary>
    internal void Alarm(float after)
    {
        if (Flying || Doing == Doing.Crouch) return;
        if (_fear < 0 || after < _fear) _fear = after;
    }

    internal bool Alarmed => _fear >= 0;

    /// <summary>Calls it down from the wheel, or up into it.</summary>
    internal void Send(bool down, float after)
    {
        if (down && Doing == Doing.Wheel) _left = after;
        else if (!down) Alarm(after);
    }

    internal void Step(float dt)
    {
        _time += dt;
        _left -= dt;
        if (_fear >= 0 && (_fear -= dt) < 0) Leave(null);
        if (Flying) Fly(dt);
        else Ground(dt);
        Blink(dt);
        Show();
    }

    private void Ground(float dt)
    {
        float want = 0, turn = Yaw;
        bool dodging = false;
        _hurry = Max(0, _hurry - dt);
        if (Doing != Doing.Crouch && Roof < 0)
        {
            var (near, way, quick) = _flock.Threat(At);
            if (near < (quick ? 2.1f : .62f)) Fright(way, quick);
            else if (near < 1.5f)
            {
                // Hurry out of the way on foot, watching.
                dodging = true;
                if (Doing is not Doing.Walk) Begin(Doing.Walk, 1);
                var flee = -way + Place.Away(At.X, At.Z) * 1.2f + _flock.Apart(this) * .5f;
                turn = Atan2(flee.X, flee.Z);
                want = Ease.Lerp(.75f, .3f, Ease.Step(.7f, 1.5f, near));
                _hurry = .5f;
                _goal = At + Vector3.Normalize(flee) * .5f;
            }
        }
        if (Doing != Doing.Crouch && !dodging) (want, turn) = Act(dt);
        if (Doing == Doing.Crouch) Crouch(dt);
        else Settle(dt);
        if (Flying) return;
        Walk(dt, want, turn);
        Look(dt);
        if (Roof < 0 && Doing != Doing.Crouch) Spot = At with { Y = Floor(At) };
    }

    private (float Speed, float Yaw) Act(float dt)
    {
        switch (Doing)
        {
            case Doing.Walk:
                var to = (_goal - At) with { Y = 0 };
                float far = to.Length();
                if (_left < 0 || far < .02f) { Arrive(); return (0, Yaw); }
                var steer = to / far + _flock.Apart(this) * .7f;
                if (Place.Room(At.X, At.Z) < .3f) steer += Place.Away(At.X, At.Z) * 2.5f;
                float yaw = Atan2(steer.X, steer.Z), off = Abs(Ease.Turn(Yaw, yaw));
                return (Min(.2f + .12f * Seed + _hurry * .5f, far * 3 + .05f) * Max(0, 1 - off * .9f), yaw);
            case Doing.Peck:
                if (_time > _long) Again();
                return (0, Yaw);
            case Doing.Strut:
                if (_hen is null || _hen.Flying || _left < 0) { Next(); return (0, Yaw); }
                var her = (_hen.At - At) with { Y = 0 };
                float gap = her.Length();
                // Round and round behind her, bowing.
                bool spin = _time % 3.4f > 2.1f;
                if (spin) return (.05f, Yaw + 1.2f * (Seed > .5f ? 1 : -1));
                return (gap > .2f ? .34f : .04f, Atan2(her.X, her.Z) + .35f * Sin(_time * 1.7f));
            default:
                if (_left < 0) Next();
                // Turn on the spot now and then, or away from a neighbour's bill.
                var apart = Roof < 0 && Doing == Doing.Look ? _flock.Apart(this) : Vector3.Zero;
                if (apart.LengthSquared() > .35f) { Go(At + Vector3.Normalize(apart) * .16f); return (.1f, Yaw); }
                return (0, Roof >= 0 ? Place.Perches[Roof].Sit + .9f * (Seed - .5f) : Yaw);
        }
    }

    private void Go(Vector3 goal)
    {
        _goal = goal;
        Begin(Doing.Walk, 4);
    }

    private void Arrive()
    {
        if (_hurry > 0 || _pecks <= 0) { Begin(Doing.Look, Any(.3f, 1.2f)); return; }
        Dip();
    }

    // One peck at the grain in front of it, if there is one in reach.
    private void Dip()
    {
        var ahead = At + Way(Yaw) * .125f;
        _goal = _flock.Grain(Home, ahead, .05f) ?? ahead + new Vector3(Any(-.02f, .02f), 0, Any(-.02f, .02f));
        _goal.Y = Floor(_goal) + .003f;
        Begin(Doing.Peck, 9);
        _long = Any(.42f, .62f);
    }

    private void Again()
    {
        if (--_pecks > 0 && Chance.NextSingle() < .7f) Dip();
        else Next();
    }

    private void Next()
    {
        _hen = null;
        float x = Chance.NextSingle();
        if (Roof >= 0)
        {
            if (x < .25f) Begin(Doing.Preen, Any(3, 9));
            else if (x < .5f) Begin(Doing.Rest, Any(15, 50));
            else Begin(Doing.Look, Any(2, 8));
            return;
        }
        var site = Place.Sites[Home];
        float off = Vector3.Distance(site, At with { Y = site.Y });
        if (x < .8f || off > PigeonFlock.Ring)
        {
            // On to the next grain, mostly ahead, drifting with the flock.
            _pecks = Chance.Next(1, 5);
            var near = At + Way(Yaw + Any(-1.1f, 1.1f)) * Any(.14f, .42f) + (_flock.Middle(Home) - At) with { Y = 0 } * (off > PigeonFlock.Ring * .8f ? .5f : .06f);
            var grain = _flock.Grain(Home, near, .4f) ?? near;
            var to = (grain - At) with { Y = 0 };
            float far = to.Length();
            var stop = far > .15f ? grain - to / far * .125f : At + to * .2f;
            if (Place.Room(stop.X, stop.Z) < .14f) stop = At + (site - At) with { Y = 0 } * .2f;
            Go(stop);
        }
        else if (x < .92f) Begin(Doing.Look, Any(.6f, 2.4f));
        else if (x < .96f) Begin(Doing.Preen, Any(3, 7));
        else if (Seed > .45f && _flock.Neighbour(this) is { } hen) { _hen = hen; Begin(Doing.Strut, Any(5, 11)); }
        else Begin(Doing.Look, Any(1, 3));
    }

    // ---------------------------------------------------------------- standing and walking

    /// <summary>The carriage each occupation asks for: nose up, height, and where the head rests ahead of and above the body.</summary>
    private (float Pitch, float High, float Ahead, float Above, float Puff) Carriage() => Doing switch
    {
        Doing.Peck => (Ease.Lerp(.12f, -.3f, Dipping()), Anatomy.Stand - .012f * Dipping(), .1f, .055f, 1),
        Doing.Walk when _hurry <= 0 && _pecks > 0 => (.2f, Anatomy.Stand - .003f, .094f, .082f, 1),
        Doing.Walk => (.36f, Anatomy.Stand, .077f, .108f, 1),
        Doing.Preen => (.5f, Anatomy.Stand - .004f, .06f, .09f, 1.08f),
        Doing.Strut => (.42f - .3f * Bow(), Anatomy.Stand - .006f * Bow(), .078f, .105f - .035f * Bow(), 1.24f),
        Doing.Rest => (.36f, .064f, .064f, .076f, 1.16f),
        Doing.Crouch => (.15f, Anatomy.Stand - .022f, .09f, .085f, 1),
        _ => _hurry > 0 ? (.58f, Anatomy.Stand + .003f, .058f, .132f, .95f) : (.42f, Anatomy.Stand, .068f, .114f, 1)
    };

    private float Bow() => Ease.Step(-.2f, .8f, Sin(_time * 5.2f));

    // Down in a twelfth of a second, a moment on the ground, and up more slowly to swallow.
    private float Dipping()
    {
        const float sight = .1f, down = .09f, hold = .05f, up = .15f;
        float t = _time - sight;
        return t < down ? Ease.Step(0, down, t) : t < down + hold ? 1 : 1 - Ease.Step(0, up, t - down - hold);
    }

    private void Settle(float dt)
    {
        var (pitch, high, _, _, puff) = Carriage();
        float quick = Ease.Near(Doing == Doing.Peck ? 26 : 7, dt);
        _pitch = Ease.Lerp(_pitch, pitch, quick);
        _height = Ease.Lerp(_height, high, quick);
        _puff = Ease.Lerp(_puff, puff, Ease.Near(5, dt));
        _roll = Ease.Lerp(_roll, _sway, Ease.Near(12, dt));
        _tail = Ease.Lerp(_tail, Doing == Doing.Strut ? -.28f * Bow() : Doing == Doing.Peck ? .1f : -.02f, Ease.Near(8, dt));
        _fan = Ease.Lerp(_fan, Doing == Doing.Strut ? .35f + .5f * Bow() : 0, Ease.Near(8, dt));
        // Wings go away in a fifth of a second, with a last shrug.
        if (_open > 0) _open = Max(0, _open - dt / .24f);
        _spread = Max(0, _spread - dt / .5f);
        Load = Ease.Lerp(Load, 0, Ease.Near(14, dt));
        _effort = Ease.Lerp(_effort, 0, Ease.Near(16, dt));
    }

    private void Walk(float dt, float want, float turn)
    {
        float off = Ease.Turn(Yaw, turn), most = _hurry > 0 ? 9 : 5;
        _turn = Ease.Lerp(_turn, Math.Clamp(off * 7, -most, most), Ease.Near(14, dt));
        Yaw += Abs(_turn * dt) > Abs(off) && off * _turn > 0 ? off : _turn * dt;
        _speed += Math.Clamp(want - _speed, -4 * dt, 2.6f * dt);
        var going = Way(Yaw) * _speed;
        if (Roof < 0 && _speed > 0)
        {
            // Shouldered aside by whoever it would walk into.
            var next = At + (going + _flock.Apart(this) * .16f) * dt;
            // Never through a wall or on to a stall's cloth.
            if (Place.Room(next.X, next.Z) >= Min(.1f, Place.Room(At.X, At.Z))) At = next;
            else { _speed = 0; if (Doing == Doing.Walk) _left = Min(_left, .1f); }
        }
        Going = going;
        At = At with { Y = Floor(At) + _height * _size };
        // Both feet carry it in turn: one swings while the other stands where it was put.
        float s = .03f + .055f * _speed;
        Carry(ref _leftFoot, 1, _rightFoot.Swing < 1, dt, s);
        Carry(ref _rightFoot, -1, _leftFoot.Swing < 1, dt, s);
        _sway = _leftFoot.Swing < 1 ? .055f : _rightFoot.Swing < 1 ? -.055f : 0;
    }

    private Vector3 Under(int side, float ahead) => At + Side(Yaw) * (side * .0185f * _size) + Way(Yaw) * (ahead + .004f);

    private void Carry(ref Foot foot, int side, bool other, float dt, float s)
    {
        if (foot.Swing < 1)
        {
            foot.Swing = Min(1, foot.Swing + dt / foot.Long);
            // Reach for where the body will be.
            float left = (1 - foot.Swing) * foot.Long;
            foot.To = Under(side, Ease.Step(.02f, .1f, _speed) * s + _speed * left);
            foot.To.Y = Floor(foot.To);
            float t = Ease.Step(0, 1, foot.Swing);
            foot.At = Vector3.Lerp(foot.From, foot.To, t) + Vector3.UnitY * (.021f * Sin(PI * Pow(foot.Swing, .8f)));
            foot.Yaw += Ease.Turn(foot.Yaw, Yaw + side * .14f + _turn * left) * Ease.Near(20, dt);
            if (foot.Swing >= 1 && _speed > .06f) Thrust(.085f, _speed);
            return;
        }
        var off = (Under(side, 0) - foot.At) with { Y = 0 };
        float lag = Vector3.Dot(off, Way(Yaw)), twist = Abs(Ease.Turn(foot.Yaw, Yaw + side * .14f));
        bool step = _speed > .03f ? lag > s : off.Length() > .016f;
        if (other || !(step || twist > .38f || off.Length() > s + .02f)) return;
        foot.From = foot.At;
        foot.Swing = 0;
        foot.Long = Math.Clamp(s * 1.05f / Max(_speed, .16f), .085f, .17f);
    }

    private void Plant()
    {
        foreach (int side in new[] { 1, -1 })
        {
            var p = Under(side, 0);
            p.Y = Floor(p);
            var foot = new Foot { At = p, From = p, To = p, Yaw = Yaw + side * .14f, Swing = 1, Long = .1f };
            if (side > 0) _leftFoot = foot;
            else _rightFoot = foot;
        }
    }

    // ---------------------------------------------------------------- the head

    private Vector3 Neutral()
    {
        var (_, _, ahead, above, _) = Carriage();
        return At + (Way(Yaw) * ahead + Vector3.UnitY * above) * _size;
    }

    /// <summary>Throws the head forward to where it will hang still while the body walks up to it.</summary>
    private void Thrust(float seconds, float speed)
    {
        _headFrom = _head;
        _headTime = 0;
        _headLong = seconds;
        _headTo = Way(Yaw) * (speed * seconds + Min(.024f, speed * .1f));
    }

    private void Look(float dt)
    {
        var home = Neutral();
        float nod = Doing == Doing.Rest ? .02f : Doing == Doing.Strut ? .25f + .4f * Bow() : Doing == Doing.Walk && _pecks > 0 && _hurry <= 0 ? .3f : .08f;
        float quick = 16;
        if (Doing == Doing.Peck)
        {
            // Over the grain, a look, and the bill's tip goes exactly to it.
            float dip = Dipping(), deep = 1.12f;
            var tip = Vector3.Transform(Anatomy.BillTip * _size, Quaternion.CreateFromYawPitchRoll(Yaw, deep, 0));
            var over = At + (Way(Yaw) * .108f + Vector3.UnitY * .012f) * _size;
            over = Vector3.Lerp(home, over, Ease.Step(0, .1f, _time) * (1 - Ease.Step(.27f, .5f, _time)));
            var to = Vector3.Lerp(over, _goal - tip, dip);
            _head = Vector3.Lerp(_head, to, Ease.Near(_time < .1f ? 24 : 70, dt));
            (_headTime, _headTo, _headFrom) = (1, _head, _head);
            Gaze(Yaw);
            _nod = Ease.Lerp(_nod, Ease.Lerp(.55f, deep, dip), Ease.Near(45, dt));
            _tilt = Ease.Lerp(_tilt, 0, Ease.Near(20, dt));
        }
        else if (Doing == Doing.Preen)
        {
            // Down into the breast, or round to the shoulder, nibbling.
            int where = (int)(Seed * 17 + MathF.Floor(_time / 2.6f)) % 3;
            float side = where == 0 ? 1 : -1, nibble = Sin(_time * 31) * .0022f, ease = Ease.Step(0, .3f, _time) * Ease.Step(0, .3f, _left);
            var to = where == 2 ? (Way(Yaw) * .098f + Vector3.UnitY * (.062f + nibble)) : (Way(Yaw) * (.066f + nibble) + Side(Yaw) * side * .05f + Vector3.UnitY * .064f);
            _head = Vector3.Lerp(_head, Vector3.Lerp(home, At + to * _size, ease), Ease.Near(11, dt));
            (_headTime, _headTo, _headFrom) = (1, _head, _head);
            _gazeTo = Yaw + (where == 2 ? 0 : side * 1.75f * ease);
            _gaze += Ease.Turn(_gaze, _gazeTo) * Ease.Near(11, dt);
            (_gazeFrom, _gazeTime) = (_gaze, 1);
            nod = where == 2 ? 1.75f * ease : .85f * ease;
            quick = 11;
            _nod = Ease.Lerp(_nod, nod, Ease.Near(quick, dt));
            _tilt = Ease.Lerp(_tilt, 0, Ease.Near(8, dt));
        }
        else
        {
            var lag = home - _head;
            if (_headTime < 1)
            {
                _headTime = Min(1, _headTime + dt / _headLong);
                // The end moves on with the body until the thrust is done.
                var end = home + (_speed > .06f ? Way(Yaw) * Min(.026f, _speed * .11f) : Vector3.Zero);
                _head = Vector3.Lerp(_headFrom, end, Ease.Step(0, 1, _headTime));
            }
            else if (_speed < .06f) _head = Vector3.Lerp(_head, home, Ease.Near(Doing == Doing.Strut ? 14 : 9, dt));
            else if (lag.Length() > .04f || Abs(lag.Y) > .02f) Thrust(.085f, _speed);
            Glance(dt);
            _nod = Ease.Lerp(_nod, nod, Ease.Near(quick, dt));
        }
        Reach();
    }

    // The neck is only so long.
    private void Reach()
    {
        var root = At + (Way(Yaw) * .05f + Vector3.UnitY * .03f) * _size;
        var neck = _head - root;
        float far = neck.Length(), most = .152f * _size;
        if (far > most) _head = root + neck * (most / far);
    }

    private void Gaze(float to)
    {
        if (Abs(Ease.Turn(_gazeTo, to)) > .02f) (_gazeFrom, _gazeTo, _gazeTime) = (_gaze, to, 0);
    }

    // Eyes on the sides of its head: it looks with one, then the other, in quick turns.
    private void Glance(float dt)
    {
        _nextGlance -= dt;
        bool idle = Doing is Doing.Look or Doing.Crouch;
        if (_nextGlance < 0)
        {
            _nextGlance = Doing == Doing.Rest ? Any(2, 7) : idle ? Any(.35f, 1.6f) : Any(.8f, 2.2f);
            _glance = idle ? Any(-1.15f, 1.15f) : Doing == Doing.Rest ? Any(-.6f, .6f) : Any(-.22f, .22f);
        }
        if (_gazeTime >= 1 && Abs(Ease.Turn(_gazeTo, Yaw + _glance)) > (idle ? .12f : .3f)) Gaze(Yaw + _glance);
        _gazeTime = Min(1, _gazeTime + dt / .085f);
        _gaze = _gazeFrom + Ease.Turn(_gazeFrom, _gazeTo) * Ease.Step(0, 1, _gazeTime);
        _tilt = Ease.Lerp(_tilt, idle ? Math.Clamp(_glance, -1, 1) * .14f : 0, Ease.Near(12, dt));
    }

    private void Blink(float dt)
    {
        _nextBlink -= dt;
        if (_nextBlink < -.16f) _nextBlink = Any(1.5f, 6);
        float shut = _nextBlink < 0 ? Sin(PI * -_nextBlink / .16f) : 0;
        Lid = Doing == Doing.Rest ? Max(shut, .55f * Ease.Step(1, 4, _time)) : shut;
    }

    // ---------------------------------------------------------------- the air

    // Feet too close: a flutter to the far side of the site, or up and away with everybody.
    private void Fright(Vector3 way, bool quick)
    {
        _flock.Frightened(this, quick);
        if (!quick && Chance.NextSingle() < .75f && _flock.Clearing(this, -way) is { } spot) Leave(spot);
        else Leave(null);
        _leap = Outward(-way + Way(Yaw) * .4f);
    }

    /// <summary>Off the ground: over to a spot near by, or up to the wheel.</summary>
    private void Leave(Vector3? hop)
    {
        _fear = -1;
        _hen = null;
        _hop = hop;
        _leap = hop is { } to ? Vector3.Normalize((to - At) with { Y = 0 }) : Roof >= 0 ? Way(Place.Perches[Roof].Yaw) : Outward(Way(Yaw));
        Begin(Doing.Crouch, .13f);
    }

    // Not into a stall: where there is too little paving ahead, it turns to where there is more.
    private Vector3 Outward(Vector3 way)
    {
        way = Vector3.Normalize(way);
        var ahead = At + way * .8f;
        var away = Place.Away(At.X, At.Z);
        return Place.Room(ahead.X, ahead.Z) > .35f || away.LengthSquared() < 1e-6f ? way : Vector3.Normalize(way * .3f + Vector3.Normalize(away));
    }

    private Vector3? _hop;
    private Vector3 _leap;

    // Knees bend, wings go up, and it jumps as they come down.
    private void Crouch(float dt)
    {
        float t = _time / .13f;
        _pitch = Ease.Lerp(_pitch, t < .55f ? .1f : .6f, Ease.Near(22, dt));
        _height = Ease.Lerp(_height, t < .55f ? Anatomy.Stand - .026f : Anatomy.Stand + .008f, Ease.Near(30, dt));
        _open = Ease.Step(.3f, 1, t);
        _beat = 0;
        _effort = _open;
        Yaw += Ease.Turn(Yaw, Atan2(_leap.X, _leap.Z)) * Ease.Near(8, dt);
        _fan = Ease.Lerp(_fan, .8f, Ease.Near(14, dt));
        _puff = Ease.Lerp(_puff, .97f, Ease.Near(14, dt));
        if (_left > 0) return;
        Going = _leap * 1.15f + Vector3.UnitY * 1.75f;
        _legs = 1;
        _open = 1;
        _beat = .02f;
        _speed = 0;
        if (_hop is { } spot && Descend(spot, .95f + .1f * Vector3.Distance(spot, At), true)) (Roof, _time) = (-1, 0);
        else
        {
            Roof = -1;
            Begin(Doing.Climb, 9);
        }
    }

    private void Fly(float dt)
    {
        var before = Going;
        if (Doing == Doing.Land) Alight(dt);
        else Cross(dt);
        if (!Flying) return;
        var push = (Going - before) / Max(dt, 1e-4f);
        _rush = Vector3.Lerp(_rush, push, Ease.Near(9, dt));
        Attitude(dt);
    }

    // Free flight: the way ahead, neighbours, walls, and no more push than wings give.
    private void Cross(float dt)
    {
        float speed = Going.Length(), clear = Place.Clear(At), pace;
        Vector3 way;
        if (Doing == Doing.Climb)
        {
            way = Place.Way(At, -1);
            pace = Ease.Lerp(3.1f, 6.5f, Ease.Step(.2f, 1.8f, _time)) * Ease.Lerp(.7f, 1, Ease.Step(1, 3, clear));
            if (At.Y > Place.Wheel - 1.5f || _left < 0) Begin(Doing.Wheel, _flock.Airtime(Home) + Any(0, 1.5f));
        }
        else if (Doing == Doing.Wheel)
        {
            // Round over the square together.
            var from = At - _flock.Hub with { Y = At.Y };
            float r = Max(from.Length(), .1f), side = _flock.Spin(Home);
            var round = Vector3.Cross(Vector3.UnitY, from / r) * side;
            float wide = 8.6f + 2.6f * Sin(Seed * 40), high = Place.Wheel + .9f * Sin(Seed * 71 + _time * .8f);
            way = round + from / r * Math.Clamp((wide - r) * .35f, -1.2f, 1.2f) + Vector3.UnitY * Math.Clamp((high - At.Y) * .5f, -.6f, .6f);
            way = Vector3.Normalize(way);
            pace = 9.2f + .5f * Sin(_time * .9f + Seed * 9);
            if (_left < 0) Choose();
        }
        else
        {
            var goal = Spot + Vector3.UnitY * (Roof >= 0 ? 1.3f : .9f);
            var to = goal - At;
            float far = to.Length();
            bool seen = far < 5.5f && Sight(goal);
            way = Roof >= 0 && At.Y < goal.Y + 1 && !seen ? Place.Way(At, -1) : Roof >= 0 || seen ? to / Max(far, .01f) : Place.Way(At, Home);
            pace = Math.Clamp(1.9f + far * .75f, 2.6f, 8) * Ease.Lerp(.62f, 1, Ease.Step(1, 4, clear));
            if (far < 2.9f && seen && (Roof >= 0 || _flock.Threat(Spot).Near > .8f) && Descend(Spot, Math.Clamp(Vector3.Distance(At, Spot) / Max(1.7f, speed * .62f), .75f, 1.5f), false)) { _time = dt; Alight(dt); return; }
            if (_left < 0) { Quit(); return; }
        }
        // Off a ledge it first jumps clear of the roof under it.
        float off = Doing == Doing.Climb && _leap != Vector3.Zero ? 1 - Ease.Step(.15f, .45f, _time) : 0;
        way = Vector3.Lerp(way, Vector3.Normalize(_leap + Vector3.UnitY * .8f), off);
        // Close to a wall the open side pulls.
        var shy = Place.Shy(At + Going * .16f);
        float near = 1 - Ease.Step(.8f, 2.6f, Place.Clear(At + Going * .16f));
        if (shy.LengthSquared() > 1e-6f) way += Vector3.Normalize(shy) * near * 1.5f * (1 - off);
        // And it goes round people, not through their hats.
        if (At.Y < Place.Floor(At.X, At.Z) + 2.2f && _flock.Threat(At) is { Near: < 1.1f } who) way -= who.Way * (1.1f - who.Near) * 2.2f;
        var (apart, along, together) = _flock.Fellows(this);
        way += apart * .9f;
        if (Doing != Doing.Come) way += along * .35f + together * .1f;
        var want = Vector3.Normalize(way) * pace;
        var push = (want - Going) * 3.4f;
        float most = Ease.Lerp(13, 10, Ease.Step(3, 8, speed));
        if (push.Length() > most) push *= most / push.Length();
        Going += push * dt;
        At += Going * dt;
        // Whatever happens, never into anything.
        if (off > 0 || Place.Open(At)) return;
        var free = Place.Shy(At);
        free = free.LengthSquared() < 1e-6f ? Vector3.UnitY : Vector3.Normalize(free);
        Going -= free * Min(0, Vector3.Dot(Going, free));
        At += free * (3 * dt);
    }

    private bool Sight(Vector3 goal)
    {
        int n = (int)(Vector3.Distance(At, goal) / .3f) + 1;
        for (int i = 1; i <= n; i++) if (!Place.Open(Vector3.Lerp(At, goal, i / (float)n))) return false;
        return true;
    }

    // Back to the feeding place, or up on a ledge.
    private void Choose()
    {
        if (_flock.Room(this, out var spot, out int roof))
        {
            (Spot, Roof) = (spot, roof);
            Begin(Doing.Come, 14);
        }
        else Begin(Doing.Wheel, Any(2, 4));
    }

    private void Quit()
    {
        Roof = -1;
        _leap = Vector3.Zero;
        Begin(Doing.Climb, 9);
    }

    /// <summary>One smooth curve from here down to a spot, if the air on it is clear.</summary>
    private bool Descend(Vector3 spot, float seconds, bool hop)
    {
        var to = (spot - At) with { Y = 0 };
        var way = to.LengthSquared() > .01f ? Vector3.Normalize(to) : Way(Yaw);
        float high = (Anatomy.Stand + .004f) * _size;
        var (from, start) = (At, Going);
        var (end, last) = (spot + Vector3.UnitY * high, way * .42f - Vector3.UnitY * .5f);
        if (hop) start = Going with { Y = 2.3f + .12f * to.Length() };
        for (int i = 1; i < 14; i++)
        {
            var p = Curve(from, start, end, last, seconds, i / 14f);
            if (p.Y < Place.Floor(p.X, p.Z) + .1f || i < 11 && !Place.Open(p)) return false;
        }
        (_from, _launch, _landing, _last, _long) = (from, start, end, last, seconds);
        Going = start;
        Spot = spot;
        _ground = Roof >= 0 && !hop ? Place.Perches[Roof].Up : Vector3.UnitY;
        Begin(Doing.Land, seconds);
        return true;
    }

    private Vector3 _landing, _last;

    private static Vector3 Curve(Vector3 a, Vector3 u, Vector3 b, Vector3 v, float seconds, float t)
    {
        float s = t * t, c = s * t;
        return a * (2 * c - 3 * s + 1) + u * (seconds * (c - 2 * s + t)) + b * (3 * s - 2 * c) + v * (seconds * (c - s));
    }

    private void Alight(float dt)
    {
        float t = Min(1, _time / _long);
        var next = Curve(_from, _launch, _landing, _last, _long, t);
        // Somebody walked in underneath: go round again.
        if (Roof < 0 && t < .72f && _long - _time > .3f && _flock.Threat(_landing).Near < .55f) { At += Going * dt; Quit(); return; }
        Going = (next - At) / Max(dt, 1e-4f);
        At = next;
        if (t < 1) return;
        _speed = Roof < 0 ? .36f : 0;
        _height = (At.Y - Floor(At)) / _size;
        _hurry = .35f;
        _pecks = 0;
        foreach (int side in new[] { 1, -1 })
        {
            var p = Toe(side);
            var foot = new Foot { At = p, From = p, To = p, Yaw = Yaw + side * .14f, Swing = 1, Long = .1f };
            if (side > 0) _leftFoot = foot;
            else _rightFoot = foot;
        }
        (_headTime, _headTo, _headFrom) = (1, _head, _head);
        (_gazeFrom, _gazeTo, _gazeTime) = (_gaze, _gaze, 1);
        _turn = 0;
        if (Roof < 0) { _goal = At + Way(Yaw) * Any(.1f, .3f); Begin(Doing.Walk, 1); }
        else Begin(Doing.Look, Any(2, 6));
    }

    private Vector3 Toe(int side)
    {
        var p = _landing + Side(Yaw) * (side * .0185f * _size) + Way(Yaw) * .012f;
        p.Y = Floor(p);
        return p;
    }

    // Body, wings, tail and legs follow from how it moves.
    private void Attitude(float dt)
    {
        float speed = Going.Length(), over = Sqrt(Going.X * Going.X + Going.Z * Going.Z);
        bool landing = Doing == Doing.Land;
        float left = landing ? _long - _time : 9;
        if (over > .5f)
        {
            float off = Ease.Turn(Yaw, Atan2(Going.X, Going.Z));
            Yaw += Math.Clamp(off * Ease.Near(9, dt), -9 * dt, 9 * dt);
        }
        else if (landing && Roof >= 0) Yaw += Ease.Turn(Yaw, Place.Perches[Roof].Sit) * Ease.Near(5, dt);
        float slow = 1 - Ease.Step(2.2f, 6.5f, speed), climb = speed > .1f ? Going.Y / speed : 0;
        float brake = landing ? Ease.Step(.7f, .16f, left) : 0;
        // Nose up when slow, more to brake; level and quick.
        float pitch = .06f + .42f * slow + .3f * climb + brake * .62f;
        _pitch = Ease.Lerp(_pitch, pitch, Ease.Near(brake > 0 ? 11 : 7, dt));
        float bank = Math.Clamp(-Atan(Vector3.Dot(_rush, Side(Yaw)) / 9.81f) * 1.1f, -1.15f, 1.15f) * (1 - slow * .6f) * (1 - brake);
        _roll = Ease.Lerp(_roll, bank, Ease.Near(8, dt));
        // Beats: hard and wide to take off and to brake, shallow at speed, none going down.
        float along = speed > .1f ? Vector3.Dot(_rush, Going / speed) : 0;
        float need = Math.Clamp(.42f + .55f * slow + .55f * climb + .035f * along + brake * .35f, 0, 1);
        if (Doing == Doing.Climb && _time < .9f) need = 1;
        if (Doing == Doing.Wheel && Sin(_time * 1.1f + Seed * 30) > .72f) need = 0;
        if ((Doing == Doing.Come || landing && brake < .1f) && climb < -.12f && speed > 2.6f) need = Sin(_time * 5 + Seed * 9) > .55f ? .5f : 0;
        _effort = Ease.Lerp(_effort, need, Ease.Near(10, dt));
        float beats = Ease.Lerp(5.6f, 8.4f, Max(slow, brake)) * (.96f + .08f * Seed);
        // A glide holds the wings level: the beat stops at its middle.
        bool still = _effort < .08f && need == 0;
        if (!still) _beat = (_beat + beats * dt) % 1;
        _open = 1;
        Load = Ease.Lerp(Load, _effort * Sin(Tau * _beat) * (_beat < .5f ? 1 : .45f) + (1 - _effort) * .35f, Ease.Near(40, dt));
        _fan = Ease.Lerp(_fan, .16f + .75f * slow + 1.5f * brake + .4f * Abs(_roll), Ease.Near(9, dt));
        _tail = Ease.Lerp(_tail, -.05f - .28f * slow + .1f * brake, Ease.Near(8, dt));
        // Legs trail, tuck under the tail, and come forward for the ground.
        _legs = landing ? Max(_legs, Ease.Step(.55f, .2f, left)) : Max(0, _legs - dt / .45f);
        if (landing && _time < .3f && left > .55f) _legs = Max(0, _legs - dt / .45f);
        _puff = Ease.Lerp(_puff, .97f, Ease.Near(5, dt));
        _height = Anatomy.Stand;
        // The head rides level on a short neck and looks where it goes.
        var turn = Facing();
        var place = Vector3.Lerp(new(0, .046f, .121f), new(0, .088f, .098f), Max(slow * .5f, brake));
        var head = At + Vector3.Transform(place * _size, turn);
        _head = Vector3.Lerp(_flown ? _head + Going * dt : _head, head, Ease.Near(22, dt));
        _flown = true;
        _gaze += Ease.Turn(_gaze, Yaw) * Ease.Near(14, dt);
        _nod = Ease.Lerp(_nod, landing ? .45f * Ease.Step(1, .3f, left) : .05f - climb * .2f, Ease.Near(8, dt));
        _tilt = Ease.Lerp(_tilt, _roll * .35f, Ease.Near(10, dt));
    }

    private bool _flown;

    // ---------------------------------------------------------------- showing it

    private Quaternion Facing() => Quaternion.CreateFromYawPitchRoll(Yaw, -_pitch, _roll);

    private WingPose Wing(int side)
    {
        if (_open <= 0) return new() { Shut = true, Raise = Doing == Doing.Preen ? .05f : 0 };
        float wave = Cos(Tau * _beat), up = _beat > .5f ? Sin(PI * (_beat - .5f) * 2) : 0, down = _beat < .5f ? Sin(Tau * _beat) : 0;
        float speed = Flying ? Going.Length() : 1, slow = 1 - Ease.Step(2.2f, 6.5f, speed);
        float middle = Ease.Lerp(.2f, .3f, slow), reach = Ease.Lerp(.72f, 1.2f, slow);
        float glide = Ease.Lerp(.16f, .5f, slow) + .16f * Max(0, -Going.Y) / Max(1, speed);
        var wing = new WingPose
        {
            Raise = Ease.Lerp(glide, middle + reach * wave, _effort) + side * .1f * _roll,
            Reach = Ease.Lerp(.02f, .1f - Ease.Lerp(.16f, .34f, slow) * wave, _effort),
            Tilt = Ease.Lerp(.05f, .34f * up - .12f * down, _effort),
            Twist = Ease.Lerp(0, Ease.Lerp(.4f, .95f, slow) * up - .22f * down, _effort),
            Fold = Ease.Lerp(.2f - .1f * slow, .04f + Ease.Lerp(.42f, .62f, slow) * up, _effort)
        };
        if (_open >= 1) return wing;
        // Opening or going away.
        float shut = 1 - _open;
        wing.Fold = Ease.Lerp(wing.Fold, 1, Ease.Step(0, .85f, shut));
        wing.Raise = Ease.Lerp(wing.Raise, 0, Ease.Step(.15f, 1, shut));
        wing.Reach *= _open;
        wing.Tilt *= _open;
        wing.Twist *= _open;
        return wing;
    }

    private void Show()
    {
        var body = Facing();
        if (!Flying) _flown = false;
        _pose.Body = body;
        _pose.Head = Quaternion.CreateFromYawPitchRoll(_gaze, _nod, _tilt);
        // Drawn at its own size about the middle of the body: places shrink to fit.
        _pose.HeadAt = (_head - At) / _size;
        _pose.Puff = _puff;
        _pose.Left = Wing(1);
        _pose.Right = Wing(-1);
        (_pose.TailRaise, _pose.TailFan, _pose.TailRoll) = (_tail, _fan, -_roll * .4f);
        _pose.LeftFoot = Leg(_leftFoot, 1, body);
        _pose.RightFoot = Leg(_rightFoot, -1, body);
    }

    private FootPose Leg(in Foot foot, int side, Quaternion body)
    {
        if (!Flying)
        {
            float lift = foot.Swing < 1 ? Sin(PI * foot.Swing) : 0, pitch = foot.Swing < 1 ? .7f * Sin(PI * Pow(foot.Swing, .6f)) * (1 - foot.Swing) : 0;
            var up = Vector3.Normalize(Vector3.Lerp(_ground, Vector3.UnitY, lift));
            var way = Way(foot.Yaw);
            return new() { At = (foot.At - At) / _size, Up = Vector3.Normalize(up + way * pitch), Way = Vector3.Normalize(way - Vector3.UnitY * pitch), Curl = lift * .75f };
        }
        Vector3 Turn(float x, float y, float z) => Vector3.Transform(new(x, y, z), body);
        // Tucked back under the tail, or hanging ready.
        var tucked = Turn(side * .015f, -.047f, -.056f);
        bool landing = Doing == Doing.Land;
        var ready = landing ? Way(Yaw) * .042f + Side(Yaw) * (side * .02f) - Vector3.UnitY * .078f : Turn(side * .017f, -.095f, -.03f);
        var at = Vector3.Lerp(tucked, ready, _legs);
        var toes = Vector3.Normalize(Vector3.Lerp(Turn(0, -.35f, -1), landing ? Way(Yaw) : Turn(0, -1, .3f), _legs));
        var sole = Vector3.Normalize(Vector3.Lerp(Turn(0, 1, -.3f), landing ? Vector3.UnitY - Way(Yaw) * .35f : Turn(0, .4f, 1), _legs));
        float curl = 1 - .8f * _legs;
        if (landing)
        {
            // The last tenth of a second belongs to the ground.
            float touch = Ease.Step(.16f, .02f, _long - _time);
            at = Vector3.Lerp(at, (Toe(side) - At) / _size, touch);
            sole = Vector3.Normalize(Vector3.Lerp(sole, _ground, touch));
            toes = Vector3.Normalize(Vector3.Lerp(toes, Way(Yaw + side * .14f), touch));
            curl *= 1 - touch;
        }
        return new() { At = at, Up = sole, Way = toes, Curl = curl };
    }

    /// <summary>How big it is beside a middling bird.</summary>
    public float Size => _size;
}
