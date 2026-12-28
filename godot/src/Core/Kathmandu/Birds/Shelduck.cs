using System;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using static System.MathF;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>What a shelduck is busy with. From <see cref="Run"/> on it is on its wings.</summary>
public enum Paddling { Swim, Look, Dabble, Upend, Drink, Preen, Rest, Shake, Flee, Run, Fly, Ski }

/// <summary>One ruddy shelduck. It keeps its place in the stream by paddling, feeds, preens and sleeps beside its mate, minds
/// people, and flies up the river and back when they come too close.</summary>
public sealed class Shelduck : Winged
{
    internal Shelduck(Raft raft, Pair pair, Random chance, float seed, bool drake) : base(Fowl.Shelduck, chance, seed)
    {
        (_raft, _pair, Drake) = (raft, pair, drake);
        var river = raft.River;
        At = river.Clamp(new(river.X + (drake ? -.9f : .9f) + Any(-.4f, .4f), 0, river.Reaches[pair.Reach] + Any(-2, 2)));
        At = At with { Y = River.Water + Float };
        Yaw = PI + Any(-.6f, .6f);
        _goal = At;
        Head.Set(new(0, .128f, .150f));
        Begin(Paddling.Swim, Any(.5f, 5));
        Show();
    }

    // From the water up to the middle of a floating body.
    private const float Float = .021f;

    private readonly Raft _raft;
    private readonly Pair _pair;
    private River River => _raft.River;
    private Shelduck Mate => _pair.Other(this);
    private Vector3 Home => new(River.X, River.Water, River.Reaches[_pair.Reach]);

    public bool Drake { get; }
    public Paddling Doing { get; private set; }
    /// <summary>Seconds since it began that.</summary>
    public float Since { get; private set; }
    public override bool Flying => Doing >= Paddling.Run;
    /// <summary>How fast it goes through the water.</summary>
    public float Swimming => Flying ? 0 : _swim;
    /// <summary>0 at ease, 1 about to leave.</summary>
    public float Fear { get; private set; }

    private float _left;
    private Vector3 _goal;
    private float _hurry;
    private Spring _swim, _turn, _deep, _wag;
    private float _kick, _step;
    private int _side = 1, _spot;
    private float _spotLeft, _glance, _nextGlance, _used;

    private void Begin(Paddling doing, float seconds) => (Doing, _left, Since) = (doing, seconds, 0);

    internal void Step(float dt)
    {
        Tick(dt);
        Since += dt;
        _left -= dt;
        if (Flying) Air(dt);
        else Water(dt);
        Chat(dt);
        Show();
    }

    // ---------------------------------------------------------------- minding people

    private void Watch(float dt)
    {
        var (far, way, speed) = _raft.Nearest(At);
        // Who stands still long enough becomes a part of the bank.
        bool still = speed < .4f;
        _used = Math.Clamp(_used + (still && far < 16 ? dt / 40 : -dt / 60), 0, .35f);
        float rush = 1 + .5f * Ease.Step(2, 5, speed), near = far / rush / (1 - _used);
        float fear = Ease.Step(16, 3.2f, near);
        Fear += (fear - Fear) * Ease.Near(fear > Fear ? 4 : .35f, dt);
        if (near < 3.1f || near < 5.5f && speed > 3.4f) { Leave(way); return; }
        if (near < 6.2f && Doing != Paddling.Flee)
        {
            Begin(Paddling.Flee, Any(3, 5));
            Away(way);
            Honk(1, 3, .7f);
        }
        else if (near < 13 && still is false && Doing is Paddling.Dabble or Paddling.Upend or Paddling.Rest or Paddling.Preen or Paddling.Drink && Fear > .12f && Since > .8f)
            Begin(Paddling.Look, Any(2.5f, 5));
    }

    private void Away(Vector3 way)
    {
        // Off to the open side, and rather along the river than against its wall.
        var to = At - way * 5 + new Vector3(0, 0, way.Z > 0 ? -3 : 3);
        if (Abs(At.X - way.X * 5 - River.X) > River.Half) to.Z += way.Z > 0 ? -3 : 3;
        _goal = River.Clamp(to, .6f);
        _goal.Z = Math.Clamp(_goal.Z, Home.Z - River.Room, Home.Z + River.Room);
    }

    private void Leave(Vector3 threat)
    {
        if (Flying) return;
        var mate = Mate;
        if (!mate.Flying || mate.Doing == Paddling.Ski)
        {
            // The first of the two says where to.
            int reach = _raft.Quiet(_pair);
            float to = River.Reaches[reach] - At.Z;
            // Up from the water away from whoever comes; if their new place lies the other way they turn above the roofs.
            _pair.Along = Abs(threat.Z) > .25f ? -Sign(threat.Z) : Sign(to == 0 ? 1 : to);
            if (At.Z + _pair.Along * 60 > River.To) _pair.Along = -1;
            if (At.Z + _pair.Along * 60 < River.From) _pair.Along = 1;
            // Not into the traffic of a street that crosses there.
            if (River.Open(At.Z, _pair.Along) < 15 && River.Open(At.Z, -_pair.Along) > River.Open(At.Z, _pair.Along)) _pair.Along = -_pair.Along;
            _pair.Side = Odds(.5f) ? 1 : -1;
            _pair.Reach = reach;
            _pair.On = Pair.Stage.Out;
            _pair.High = 24;
            // One that is just coming down goes up again as soon as it lies on the water.
            mate._scare = Any(.12f, .45f);
        }
        TakeOff();
    }

    // ---------------------------------------------------------------- what they say

    private void Honk(int from, int to, float loud)
    {
        Call("shelduck", (int)Told(from, to + .999f), loud, .30f);
        Silence = Flying ? Told(3, 6.5f) : Told(25, 80);
    }

    // On the wing they call all the way. On the water one says a word now and then, and its mate may answer.
    private void Chat(float dt)
    {
        if (!Flying && (_raft.Day < .35f || Doing is not (Paddling.Swim or Paddling.Look))) return;
        if ((Silence -= dt) > 0) return;
        Honk(1, Flying ? 3 : 2, Flying ? .85f : .4f);
        if (!Flying && !Mate.Flying && Told(0, 1) < .5f) Mate.Silence = Min(Mate.Silence, Told(.8f, 1.8f));
    }

    // Seconds until it goes after its mate.
    private float _scare = -1;

    // ---------------------------------------------------------------- on the water

    private void Water(float dt)
    {
        if (_scare >= 0 && (_scare -= dt) < 0) { TakeOff(); return; }
        Watch(dt);
        if (Flying) return;
        if (_left < 0) Next();
        float speed = Doing switch
        {
            Paddling.Flee => .95f, Paddling.Swim => .34f + _hurry, Paddling.Dabble => .13f, Paddling.Look => .10f, _ => 0
        };
        Paddle(dt, speed);
        Blink(dt, Doing == Paddling.Rest ? Asleep() : 0);
        Carry(dt);
        Open = Max(0, Doing == Paddling.Shake ? Open : Open - dt / .55f);
        if (Doing != Paddling.Shake) Flap(dt, 3, 0);
        Legs.To(.5f, 5, dt);
        Draw.To(0, 6, dt);
    }

    private float Asleep()
    {
        // Now and then one eye opens.
        float t = (Clock * .13f + Seed) % 1;
        return Since < 2 ? 0 : t < .12f ? .15f : .92f;
    }

    // Swims to its goal over the ground, against what the stream carries it, and lies head to stream when it is there.
    private void Paddle(float dt, float speed)
    {
        var to = (_goal - At) with { Y = 0 };
        float far = to.Length();
        bool there = far < .25f;
        var want = there || speed <= 0 ? Vector3.Zero : to / far * Min(speed, .08f + far * .7f);
        var apart = Apart();
        want += apart;
        want.Z -= River.Flow * (Doing is Paddling.Rest or Paddling.Preen or Paddling.Shake ? .72f : 1);
        float pace = want.Length(), off = pace > .02f ? Ease.Turn(Yaw, Atan2(want.X, want.Z)) : 0;
        float quick = Doing == Paddling.Flee ? 2.4f : Doing is Paddling.Upend or Paddling.Rest or Paddling.Preen ? .25f : 1.1f;
        _turn.To(Math.Clamp(off * 1.6f, -quick, quick), 4, dt);
        Yaw += _turn * dt;
        _swim.To(pace * Max(.15f, Cos(off)), Doing == Paddling.Flee ? 3 : 1.5f, dt);
        _kick = (_kick + (.55f + 1.5f * _swim + .5f * Abs(_turn)) * dt) % 1;
        // Each push of a foot carries it on a little and swings the breast.
        float push = _swim * (1 + .16f * Sin(Tau * 2 * _kick));
        Going = Way(Yaw) * push + new Vector3(0, 0, River.Flow) + apart * .6f;
        var next = At + Going * dt;
        var kept = River.Clamp(next, .1f);
        if (kept.X != next.X) _goal.X = River.X + (kept.X - River.X) * .7f;
        float wave = .0035f * Sin(Clock * 1.9f + Seed) + .0025f * Sin(Clock * 3.1f + Seed * 5);
        At = kept with { Y = River.Water + Float + wave + _deep };
    }

    private Vector3 Apart()
    {
        var sum = Vector3.Zero;
        foreach (var other in _raft.Birds)
        {
            if (other == this || other.Flying) continue;
            var off = (At - other.At) with { Y = 0 };
            float far = off.Length();
            if (far is > .01f and < 1.35f) sum += off / far * ((1.35f - far) * .5f + Max(0, .8f - far) * 1.2f);
        }
        return sum;
    }

    private void Next()
    {
        LiftedSide = 0;
        _hurry = 0;
        var mate = Mate;
        // Not far from its mate, nor from the quiet middle of their stretch.
        float apart = Vector3.Distance(At, mate.At), off = Abs(At.Z - Home.Z);
        if (!mate.Flying && apart > 4.5f || off > River.Room - 1.5f)
        {
            _hurry = .12f;
            Swim(mate.Flying || off > River.Room - 1.5f ? Home + new Vector3(Any(-3, 3), 0, Any(-4, 4)) : mate.At + Left(mate.Yaw) * (1.5f * (Odds(.5f) ? 1 : -1)));
            return;
        }
        float x = Chance.NextSingle();
        // What one does the other soon does too.
        if (mate.Doing is Paddling.Dabble or Paddling.Upend or Paddling.Rest or Paddling.Preen && x < .35f) { Take(mate.Doing); return; }
        x = Chance.NextSingle();
        if (_raft.Day < .35f) Take(x < .72f ? Paddling.Rest : x < .82f ? Paddling.Preen : x < .92f ? Paddling.Look : Paddling.Swim);
        else Take(x < .27f ? Paddling.Swim : x < .50f ? Paddling.Dabble : x < .64f ? Paddling.Upend : x < .78f ? Paddling.Preen : x < .86f ? Paddling.Rest : x < .92f ? Paddling.Drink : x < .95f ? Paddling.Look : Paddling.Shake);
    }

    private void Swim(Vector3 to)
    {
        _goal = River.Clamp(to, .8f);
        Begin(Paddling.Swim, Any(5, 11));
    }

    private void Take(Paddling doing)
    {
        _goal = At;
        switch (doing)
        {
            case Paddling.Swim: Swim(Home + new Vector3(Any(-1, 1) * (River.Half - 1.2f), 0, Any(-.75f, .75f) * River.Room)); break;
            case Paddling.Dabble:
                _goal = River.Clamp(At + Way(Yaw + Any(-.8f, .8f)) * 3, .8f);
                Begin(doing, Any(6, 15));
                break;
            case Paddling.Upend: Begin(doing, Any(3.6f, 6.5f)); break;
            case Paddling.Drink: Begin(doing, 2 * Swallow); break;
            case Paddling.Preen:
                _side = Odds(.5f) ? 1 : -1;
                (_spot, _spotLeft) = (Chance.Next(4), Any(1.6f, 3.2f));
                Begin(doing, Any(9, 24));
                break;
            case Paddling.Rest:
                _side = Odds(.5f) ? 1 : -1;
                Begin(doing, _raft.Day < .35f ? Any(60, 160) : Any(18, 50));
                break;
            case Paddling.Shake: Begin(doing, 2.7f); break;
            default: Begin(Paddling.Look, Any(2, 6)); break;
        }
    }

    private const float Swallow = 2.3f;

    // How the body lies and where the head is in each occupation.
    private void Carry(float dt)
    {
        float nose = .045f + .010f * Sin(Clock * 1.7f + Seed), roll = .018f * Sin(Tau * _kick) * Min(1, _swim * 4) - .05f * _turn, deep = 0, puff = 1, tail = .04f, fan = .04f, gape = 0;
        float gaze = 0, nod = .08f, tilt = 0, quick = 6, lift = 0, body = 5;
        Vector3 head = new(0, .128f, .150f + .005f * Sin(Tau * 2 * _kick) * Min(1, _swim * 3));
        Glance(dt);
        switch (Doing)
        {
            case Paddling.Swim: gaze = _glance * .5f; break;
            case Paddling.Look:
                (head, nod, gaze, puff) = (new(0, .160f, .138f), .02f, _glance, .96f);
                break;
            case Paddling.Flee:
                (head, nod, gaze, puff) = (new(0, .150f, .150f), .04f, _glance * .35f, .95f);
                break;
            case Paddling.Dabble:
                {
                    // The bill skims from side to side; every few seconds the head goes under.
                    float round = Since % 4.7f, under = Ease.Step(2.7f, 3.1f, round) * Ease.Step(4.6f, 4.1f, round);
                    float sweep = Sin(Clock * 2.3f + Seed);
                    head = Vector3.Lerp(new(.030f * sweep, .046f, .200f), new(.012f * sweep, -.050f, .186f), under);
                    (nod, gaze) = (Ease.Lerp(.74f, 1.28f, under), .22f * sweep * (1 - under));
                    gape = .07f * Max(0, Sin(Clock * 21)) * (1 - under);
                    nose -= .05f + .09f * under;
                    tail += .10f * under;
                    quick = 9;
                    if (round < 2.75f && round + dt >= 2.75f) Splash(.105f, .25f);
                    break;
                }
            case Paddling.Upend:
                {
                    float down = Ease.Step(0, .8f, Since) * Ease.Step(0, .75f, _left);
                    nose = Ease.Lerp(nose, -1.28f + .05f * Sin(Clock * 2.6f), down);
                    head = Vector3.Lerp(new(0, .046f, .200f), new(.020f * Sin(Clock * 1.9f), -.205f, .058f), down);
                    (nod, deep, tail, fan) = (Ease.Lerp(.74f, 1.46f, down), -.016f * down, .10f * down, .04f + .22f * down);
                    roll = .06f * Sin(Clock * 3.3f) * down;
                    (quick, body) = (9, 7);
                    if (Since < .42f && Since + dt >= .42f) Splash(.09f, .5f);
                    if (_left > .3f && _left - dt <= .3f) { Splash(.12f, .5f); _wag.Rate += 9; }
                    break;
                }
            case Paddling.Drink:
                {
                    // Dips the bill, then lifts it for the water to run down.
                    float t = Since % Swallow, dip = Ease.Step(0, .35f, t) * Ease.Step(1, .7f, t), up = Ease.Step(.8f, 1.2f, t) * Ease.Step(2.2f, 1.8f, t);
                    head = new Vector3(0, .128f, .150f) + dip * new Vector3(0, -.080f, .050f) + up * new Vector3(0, .030f, -.006f);
                    nod = .08f + .66f * dip - .62f * up;
                    gape = .06f * up * Max(0, Sin(Clock * 16));
                    quick = 10;
                    break;
                }
            case Paddling.Preen:
                {
                    if ((_spotLeft -= dt) < 0)
                    {
                        (_spot, _spotLeft) = ((_spot + 1 + Chance.Next(3)) % 4, Any(1.5f, 3.4f));
                        if (Odds(.4f)) _side = -_side;
                    }
                    float s = _side, nibble = Sin(Clock * 41) * .0022f * Ease.Step(-.2f, .6f, Sin(Clock * 1.3f + Seed));
                    (head, gaze, nod) = _spot switch
                    {
                        0 => (new Vector3(.012f * s, .066f, .152f), .10f * s, 1.42f),
                        1 => (new Vector3(.052f * s, .096f, .076f), 2.05f * s, .58f),
                        2 => (new Vector3(.046f * s, .112f, .030f), 2.72f * s, .42f),
                        _ => (new Vector3(.078f * s, .062f, .082f), 1.80f * s, .92f)
                    };
                    head += new Vector3(nibble, nibble * .6f, nibble);
                    lift = _spot == 3 ? .30f : 0;
                    LiftedSide = _side;
                    gape = .05f + .05f * Sin(Clock * 41);
                    (puff, roll, quick) = (1.06f, roll - .05f * s, 6.5f);
                    tail += _spot == 2 ? .12f : 0;
                    break;
                }
            case Paddling.Rest:
                (head, gaze, nod, puff, quick) = (new(.022f * _side, .101f + .0015f * Sin(Clock * 1.5f), .048f), 2.78f * _side, .34f, 1.10f, 2.6f);
                break;
            case Paddling.Shake:
                {
                    // Up on its tail with beating wings, then a shake of the tail.
                    float up = Ease.Step(0, .45f, Since) * Ease.Step(2.1f, 1.65f, Since);
                    (nose, deep) = (Ease.Lerp(nose, .92f, up), .040f * up);
                    head = Vector3.Lerp(head, new(0, .185f, .075f), up);
                    Open = Ease.Step(.22f, .5f, Since) * Ease.Step(2.35f, 1.85f, Since);
                    Flap(dt, 3.3f, .85f * up, 9);
                    fan = .5f * up;
                    (quick, body) = (9, 8);
                    if (Since < 2.2f && Since + dt >= 2.2f) _wag.Rate += 14;
                    if (up > .8f && (Since * 3.3f + dt * 3.3f) % 1 < dt * 3.3f) Splash(-.05f, .35f);
                    break;
                }
        }
        _deep.To(deep, body, dt);
        Nose.To(nose, body, dt);
        Roll.To(roll, 5, dt);
        Head.To(head, quick, dt);
        Gaze.To(gaze, quick, dt);
        Nod.To(nod, quick, dt);
        Tilt.To(tilt, 5, dt);
        Puff.To(puff, 3, dt);
        Gape.To(gape, 30, dt);
        Fan.To(fan, 6, dt);
        TailUp.To(tail, 6, dt);
        Lifted.To(lift, 5, dt);
        Wag(dt);
    }

    // A tail that has been set shaking.
    private void Wag(float dt)
    {
        for (float left = dt; left > 0; left -= .008f)
        {
            float h = Min(left, .008f);
            _wag.Rate += (-1500 * _wag.Value - 7 * _wag.Rate) * h;
            _wag.Value += _wag.Rate * h;
        }
        TailTwist.Set(Math.Clamp(_wag, -.4f, .4f));
    }

    private void Glance(float dt)
    {
        if ((_nextGlance -= dt) > 0) return;
        _nextGlance = Any(.7f, 2.8f);
        _glance = Any(-1.1f, 1.1f);
        if (Fear <= .1f) return;
        // One eye on whoever is near: birds look sideways.
        var (_, way, _) = _raft.Nearest(At);
        float to = Ease.Turn(Yaw, Atan2(way.X, way.Z));
        _glance = Math.Clamp(to > 0 ? to - .9f : to + .9f, -1.7f, 1.7f);
    }

    private void Splash(float ahead, float loud) => Cues.Add(new("splash", (At + Way(Yaw) * ahead) with { Y = River.Water }, loud));

    // ---------------------------------------------------------------- the air

    // Distance to fly past the landing place before banking back towards it.
    private float _turnBeyond;

    private void TakeOff()
    {
        _turnBeyond = 34;
        _scare = -1;
        LiftedSide = 0;
        Launch(Max(.6f, _swim), 0);
        Begin(Paddling.Run, 1.25f);
        (Beat, _step) = (0, 0);
        _wag.Set(0);
        Honk(3, 5, 1);
    }

    // Its own lane beside its mate.
    private float Lane => River.X + (Drake ? -1.15f : 1.15f) * _pair.Side;
    private bool Leads => _pair.Drake == this;

    private void Air(float dt)
    {
        Lifted.To(0, 8, dt);
        _deep.To(0, 6, dt);
        TailTwist.To(0, 6, dt);
        Blink(dt);
        switch (Doing)
        {
            case Paddling.Run: Patter(dt); break;
            case Paddling.Fly: Cruise(dt); break;
            default: Ski(dt); break;
        }
    }

    // Runs along the water with beating wings until they carry it.
    private void Patter(float dt)
    {
        float t = Since, up = Ease.Step(.55f, 1.2f, t);
        Open = Min(1, Open + dt / .16f);
        float course = _pair.Along > 0 ? 0 : PI, shift = Math.Clamp((Lane - At.X) * .05f * _pair.Along, -.3f, .3f);
        Yaw += Math.Clamp(Ease.Turn(Yaw, course + shift) * Ease.Near(4.5f, dt), -5 * dt, 5 * dt);
        Pace += (8.6f - Pace) * Ease.Near(2.1f, dt);
        Rise = 1.9f * up;
        Move(dt);
        At = At with { Y = Max(At.Y, River.Water + Ease.Lerp(Float, .115f, Ease.Step(0, .5f, t))) };
        Flap(dt, 5.2f, 1, 16);
        // A foot strikes the water some nine times a second.
        _step += dt * 9;
        if (_step >= 1)
        {
            _step -= 1;
            _kick = (_kick + .5f) % 1;
            if (t < 1) Cues.Add(new("splash", (At + Left(Yaw) * (_kick < .5f ? .05f : -.05f)) with { Y = River.Water }, .85f - .5f * t));
        }
        Stretch(dt, .34f - .16f * up, new(0, .055f, .215f), .02f);
        Legs.To(1, 12, dt);
        Fan.To(.5f, 8, dt);
        if (_left < 0) Begin(Paddling.Fly, 99);
    }

    private void Stretch(float dt, float nose, Vector3 head, float nod)
    {
        Nose.To(nose, 6, dt);
        Roll.To(-Bank, 12, dt);
        Head.To(head, 6, dt);
        Gaze.To(0, 7, dt);
        Nod.To(nod, 6, dt);
        // The eyes stay nearer to level than the wings.
        Tilt.To(-Bank * .35f, 8, dt);
        Puff.To(.95f, 5, dt);
        Gape.To(0, 9, dt);
    }

    private void Cruise(float dt)
    {
        float high = At.Y - River.Water, down = River.Reaches[_pair.Reach], along = _pair.Along;
        // What is left to the place where it comes down, past the middle of the stretch.
        float left = (down + along * 6 - At.Z) * along - (Leads ? 0 : 1.6f), fall = high / Slope + 7;
        float yaw, pace = 13.2f, want = 15, most = .62f;
        var mate = Mate;
        if (Leads || !mate.Flying) Plan(left, high, fall);
        // Keep beside the mate.
        if (mate.Doing == Paddling.Fly && _pair.On != Pair.Stage.Final)
        {
            float gap = Vector3.Dot(mate.At - At, Way(Yaw));
            pace += Math.Clamp((gap - (Leads ? 1.3f : -1.3f)) * .5f, -1.4f, 1.4f);
        }
        Vector3 head = new(0, .022f, .228f);
        float nose = .05f + .55f * Rise / Max(6, Pace), nod = .02f, legs = 0, fan = .06f + .35f * Abs(Bank), effort, beats = 4.4f;
        if (_pair.On == Pair.Stage.Turn)
        {
            // Round above the houses, wing tip down.
            yaw = Yaw + 1.2f * _pair.Side;
            (want, most) = (_pair.High, .86f);
        }
        else yaw = Course(along);
        if (_pair.On == Pair.Stage.Out && Return(left) || _pair.On == Pair.Stage.Back && Abs(At.X - Lane) > 3) want = _pair.High;
        if (_pair.On == Pair.Stage.Final)
        {
            // Who comes after its mate from far off flies level until the way down begins.
            float level = Max(want, high), lead = Pace * .30f, path = Min(level, Down(left)), soon = Min(level, Down(left - lead));
            pace = Math.Clamp(6.6f + left * .16f, 6.6f, 13);
            float close = Ease.Step(20, 7, left), brake = Ease.Step(6, 2, left);
            Steer(dt, yaw, pace, Min(3.6f, (soon - path) / .30f + (path + .03f - high) * 1.6f), .35f, push: 3.2f);
            At = At with { Y = Max(At.Y, River.Water + .06f) };
            (nose, legs, fan, nod) = (.04f + .20f * close + .30f * brake, Ease.Step(17, 9, left), .2f + 1.0f * close, .22f + .12f * close);
            head = Vector3.Lerp(new(0, .032f, .226f), new(0, .082f, .205f), close);
            // Down on bowed wings, a few beats to steady it, hard ones to stop.
            effort = Max(brake * .9f, Sin(Since * 2.1f + Seed) > .55f && left > 12 ? .42f : 0);
            beats = 4.9f;
            Draw.To(.10f * (1 - close), 4, dt);
            _bowed.To(1, 3, dt);
            if (left < .15f || At.Y <= River.Water + .061f && left < 1.5f) { Touch(); return; }
        }
        else
        {
            Steer(dt, yaw, pace, Math.Clamp((want + 1.5f * (Leads ? 0 : .4f) - high) * .8f, -2.5f, 3.6f), most);
            effort = Math.Clamp(.62f + .12f * Rise, .3f, 1);
            Draw.To(.05f, 4, dt);
            _bowed.To(0, 3, dt);
        }
        Open = 1;
        Flap(dt, beats, effort);
        Stretch(dt, nose, head, nod);
        Legs.To(legs, 5, dt);
        Fan.To(fan, 6, dt);
        TailUp.To(-.03f - .12f * legs, 5, dt);
    }

    private const float Slope = .42f;
    // How high over the water the way down is, so far before its end: straight, then flatter and flatter.
    private static float Down(float left) => left > 14 ? Slope * (left - 7) : left > 0 ? Slope * left * left / 28 : 0;
    private Spring _bowed;

    // Whether the way on leads past its place, so that it must turn.
    private static bool Return(float left) => left < 42;

    private const float LookAhead = 26;

    private float Course(float along)
    {
        // Along the middle of the river: towards its lane some way ahead.
        float off = Math.Clamp((Lane - At.X) / LookAhead, -.8f, .8f);
        return along > 0 ? Atan(off) : PI - Atan(off);
    }

    // The highest roof below the turn that it would fly from here, over the water.
    private float Roofs()
    {
        float top = 0;
        for (int i = 0; i < 8; i++) top = Max(top, _raft.Under(At + Way(Yaw) * (4 + 17 * Sin(i * PI / 7)) + Left(Yaw) * (_pair.Side * 17 * (1 - Cos(i * PI / 7)))) - River.Water);
        return top;
    }

    private void Plan(float left, float high, float fall)
    {
        switch (_pair.On)
        {
            case Pair.Stage.Out:
                if (Return(left))
                {
                    _pair.High = Max(_pair.High, Roofs() + 6);
                    // High enough over the roofs, and far enough past the place to line up for it.
                    if (left > -_turnBeyond) break;
                    if (high > _pair.High - 3) _pair.On = Pair.Stage.Turn;
                }
                else if (left < fall + 2) _pair.On = Pair.Stage.Final;
                break;
            case Pair.Stage.Turn:
                if (Vector3.Dot(Way(Yaw), new(0, 0, -_pair.Along)) > .82f) (_pair.On, _pair.Along) = (Pair.Stage.Back, -_pair.Along);
                break;
            case Pair.Stage.Back:
                if (left < 20)
                {
                    // A tight turn can leave the pair too far abeam to descend.
                    // Repeating it draws the same loop forever. Leave three
                    // steering distances to line up before the glide starts.
                    _turnBeyond = fall + 3 * LookAhead;
                    _pair.On = Pair.Stage.Out;
                }
                else if (left < fall + 2 && Abs(At.X - Lane) < 2.5f) _pair.On = Pair.Stage.Final;
                break;
        }
    }

    private void Touch()
    {
        Splash(.05f, 1);
        Begin(Paddling.Ski, 1.9f);
        _step = 0;
    }

    // Feet first, throwing up water, until the breast lies on it.
    private void Ski(float dt)
    {
        float t = Since;
        Pace = Max(.3f, Pace - (2.4f + Pace * .75f) * dt);
        Yaw += Math.Clamp(Ease.Turn(Yaw, _pair.Along > 0 ? 0 : PI), -.6f, .6f) * dt;
        Rise = 0;
        Move(dt);
        At = At with { X = Math.Clamp(At.X, River.X - River.Half + .1f, River.X + River.Half - .1f), Y = River.Water + Ease.Lerp(.060f, Float, Ease.Step(.1f, 1.1f, t)) };
        float fast = Ease.Step(.8f, 5, Pace);
        _step += dt * 14;
        if (_step >= 1 && fast > .05f) { _step -= 1; Splash(.08f, .2f + .7f * fast); }
        Flap(dt, 4.6f, t < .35f ? .7f : 0, 8);
        Open = Ease.Step(1.45f, .75f, t);
        Draw.To(0, 6, dt);
        _bowed.To(0, 4, dt);
        Stretch(dt, .06f + .36f * fast, new(0, .150f, .160f), .05f);
        Legs.To(fast, 6, dt);
        Fan.To(.04f + .9f * fast, 6, dt);
        TailUp.To(.05f, 6, dt);
        if (t < 1.3f && t + dt >= 1.3f) _wag.Rate += 16;
        Wag(dt);
        if (_left > 0) return;
        _swim.Set(Pace);
        _turn.Set(0);
        _goal = River.Clamp(At + Way(Yaw) * 2.5f, .8f);
        Honk(1, 2, .5f);
        Open = 0;
        Begin(Odds(.4f) ? Paddling.Shake : Paddling.Swim, 2.7f);
    }

    protected override Stroke Style => new(.10f, Doing == Paddling.Run ? .78f : .60f, Doing == Paddling.Shake ? .30f : .46f, Ease.Lerp(.07f, -.16f, _bowed));

    protected override FootPose Foot(int side, Quaternion body)
    {
        Vector3 Turn(float x, float y, float z) => Vector3.Transform(new(x, y, z), body);
        float phase = Tau * (_kick + (side > 0 ? 0 : .5f)), out1 = Clamp01(Legs);
        if (!Flying)
        {
            // Under water: one foot pushes back with its web spread while the other comes forward shut.
            // They stay below it when it stands up on its tail.
            if (Nose > .15f) body = Quaternion.Concatenate(body, Quaternion.CreateFromAxisAngle(Left(Yaw), .7f * (Nose - .15f)));
            float swing = Cos(phase), shut = Max(0, Sin(phase));
            return new() { At = Turn(side * .046f, -.128f + .014f * shut, -.012f + .050f * swing), Up = Vector3.Normalize(Turn(0, 1, -.5f * swing)), Way = Vector3.Normalize(Turn(0, -.5f - .3f * shut, .8f)), Curl = .9f * shut };
        }
        var tucked = Turn(side * .030f, -.052f, -.138f);
        bool feet = Doing == Paddling.Run;
        float beat = _step * PI, step = side > 0 == _kick < .5f ? Sin(beat) : 0;
        var ready = feet ? Way(Yaw) * (.045f - .11f * step) + Left(Yaw) * (side * .045f) - Vector3.UnitY * (.150f - .035f * (1 - step))
            : Way(Yaw) * .088f + Left(Yaw) * (side * .050f) - Vector3.UnitY * .118f;
        var toes = Vector3.Normalize(Vector3.Lerp(Turn(0, -.10f, -1), feet ? Way(Yaw) - Vector3.UnitY * .5f * step : Way(Yaw) + Vector3.UnitY * .62f, out1));
        var sole = Vector3.Normalize(Vector3.Lerp(Turn(0, 1, -.12f), feet ? Vector3.UnitY + Way(Yaw) * .4f * step : Vector3.UnitY - Way(Yaw) * .62f, out1));
        return new() { At = Vector3.Lerp(tucked, ready, out1), Up = sole, Way = toes, Curl = .85f * (1 - out1) };
    }

    private static float Clamp01(float v) => Math.Clamp(v, 0, 1);
}
