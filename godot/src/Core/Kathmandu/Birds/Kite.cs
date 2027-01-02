using System;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using static System.MathF;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>What a kite is busy with. Up to <see cref="Land"/> it is on its wings.</summary>
public enum Soaring { Soar, Glide, Patrol, Stoop, Climb, Eat, Come, Land, Perch, Preen, Rouse, Sleep, Leave }

/// <summary>One black kite. It circles in rising air without a beat, glides off on bent wings, quarters the roofs with
/// its forked tail twisting, takes scraps off the river with its feet and eats them on the wing, and rests on poles.</summary>
public sealed class Kite : Winged
{
    internal Kite(Airspace sky, Vector3 home, Random chance, float seed) : base(Fowl.Kite, chance, seed)
    {
        (_sky, _home) = (sky, home);
        _side = Odds(.5f) ? 1 : -1;
        float a = Any(-PI, PI);
        _thermal = home;
        (_radius, Yaw) = (Any(20, 30), a);
        At = home + Left(a) * -_side * _radius + Vector3.UnitY * Any(-6, 14);
        Launch(8.8f, 0);
        Open = 1;
        Head.Set(new(0, .012f, .150f));
        Begin(Soaring.Soar, Any(6, 40));
        Show();
    }

    private readonly Airspace _sky;
    private readonly Vector3 _home;

    public Soaring Doing { get; private set; }
    public float Since { get; private set; }
    public override bool Flying => Doing <= Soaring.Land || Doing == Soaring.Leave;
    /// <summary>1 while it holds something in its feet.</summary>
    public bool Holding { get; private set; }

    private float _left;
    private int _side;
    private Vector3 _thermal, _goal;
    private float _radius, _under, _look;
    // It beats a few times and then sails: beats left, and seconds to the next.
    private float _beats, _rest = 2;
    private Spring _twist;
    private float _swing, _saccade;
    private (float Gaze, float Nod) _eye;
    private Pole? _perch;
    private float _into;
    private int _way;
    private bool _lined, _missed;
    private (Vector3 At, Vector3 Going, float Yaw) _from;
    private Vector3 _foot;
    private Spring _crouch;
    private int _spot;
    private float _spotLeft, _shiver;

    private void Begin(Soaring doing, float seconds) => (Doing, _left, Since) = (doing, seconds, 0);

    internal void Step(float dt)
    {
        Tick(dt);
        Since += dt;
        _left -= dt;
        if ((_look -= dt) < 0 && Flying)
        {
            // What lies below, and what comes in three seconds.
            _look = .2f;
            float turn = 9.81f * Tan(Bank) / Max(4, Pace);
            _under = _sky.Under(At);
            for (float t = .7f; t < 3.2f; t += .8f) _under = Max(_under, _sky.Under(At + Way(Yaw + turn * t * .5f) * (Pace * t)));
            // A patrol can reverse its bank over an open street or the river.
            // Look around as well as ahead: 22 m gives nearly three seconds to
            // climb at patrol speed, even if the bank changes direction.
            if (Doing == Soaring.Patrol)
            {
                for (int i = 0; i < 12; i++) _under = Max(_under, _sky.Under(At + Way(Yaw + i * PI / 6) * 22));
                // A short roof can pass entirely inside the outer ring in
                // the middle of a turn. Sample halfway in at the same spacing.
                for (int i = 0; i < 6; i++) _under = Max(_under, _sky.Under(At + Way(Yaw + i * PI / 3) * 11));
            }
            // Rising from a street or the river it stays over that until it is above the roofs around.
            if (Doing is Soaring.Climb or Soaring.Leave)
                for (int i = 0; i < 8; i++) _under = Max(_under, _sky.Under(At + Way(i * PI / 4) * 28));
        }
        switch (Doing)
        {
            case Soaring.Soar: Circle(dt); break;
            case Soaring.Glide: Sail(dt); break;
            case Soaring.Patrol: Quarter(dt); break;
            case Soaring.Stoop: Stoop(dt); break;
            case Soaring.Climb: Climb(dt); break;
            case Soaring.Eat: Eat(dt); break;
            case Soaring.Come: Come(dt); break;
            case Soaring.Land: Land(dt); break;
            case Soaring.Leave: Leave(dt); break;
            default: Sit(dt); break;
        }
        // The thin whinny that is heard over the whole city.
        if (!_sky.Roost && Doing is Soaring.Soar or Soaring.Glide or Soaring.Patrol or Soaring.Perch && (Silence -= dt) < 0)
        {
            Call("kite", 1, Doing == Soaring.Perch ? .7f : 1, 1.7f);
            Silence = Told(35, 110);
        }
        Show();
    }

    // ---------------------------------------------------------------- on its wings

    private void Next()
    {
        if (_sky.Roost) { Down(600); return; }
        float x = Chance.NextSingle();
        if (Doing == Soaring.Soar)
        {
            // From the top of the lift: away over the roofs, or down to them.
            if (x < .30f && Down(160)) return;
            if (x < .75f) { Off(Soaring.Patrol, Any(18, 36)); return; }
            Off(Soaring.Glide, Any(8, 16));
            return;
        }
        if (Doing is Soaring.Glide or Soaring.Climb && x < .3f) { Off(Soaring.Patrol, Any(18, 36)); return; }
        Lift();
    }

    // Finds rising air at the edge of where it is, and turns into it.
    private void Lift()
    {
        var home = (_home - At) with { Y = 0 };
        float far = home.Length();
        _side = far > 40 ? Vector3.Dot(Left(Yaw), home) > 0 ? 1 : -1 : Odds(.5f) ? 1 : -1;
        _radius = Any(18, 27);
        _thermal = At + Left(Yaw) * (_side * _radius) + (far > 30 ? home / far * 12 : Vector3.Zero);
        Begin(Soaring.Soar, Any(35, 75));
    }

    private void Off(Soaring doing, float seconds)
    {
        // Out over its quarter, and home again when it is far.
        var to = _home + Way(Any(-PI, PI)) * Any(35, 85);
        _goal = to with { Y = 0 };
        Begin(doing, seconds);
    }

    private bool Down(float reach)
    {
        if (_sky.Pick(this, At, reach, .1f) is not { } pick)
        {
            Off(Soaring.Glide, 12);
            return false;
        }
        // Repeated short hops can lead the next patrol out of its quarter.
        // Keep daytime poles within reach of home as well as of the bird.
        if (!_sky.Roost && ((_home - pick.Perch.At) with { Y = 0 }).LengthSquared() > reach * reach) return false;
        (_perch, _way) = pick;
        _perch.Taken = this;
        _into = _perch.Heading(_way, -Aslant);
        _lined = _missed = false;
        Begin(Soaring.Come, 150);
        return true;
    }

    // Beats in short runs with long sails between; how hard it must work says how short the sails are.
    private void Work(float dt, float need, float beats = 2.7f)
    {
        if (_beats <= 0 && (_rest -= dt * (1 + 3 * need)) < 0 && need > .05f) (_beats, _rest) = (Chance.Next(2, 5) + Round(6 * need), Any(1.2f, 3.4f));
        bool on = _beats > 0;
        if (on) _beats -= beats * dt;
        Flap(dt, beats, on ? Math.Clamp(.45f + .5f * need, 0, 1) : 0, 5);
    }

    private void Air(float dt, float draw, float fan, float gaze, float nod, Vector3? head = null, float nose = 0, float legs = 0)
    {
        Open = 1;
        // The tail steers: it twists against the wings and never keeps still.
        if ((_swing -= dt) < 0) (_swing, _twist.Rate) = (Any(.35f, 1.5f), _twist.Rate + Any(-2.6f, 2.6f));
        _twist.To(Math.Clamp(-Bank * .55f + .10f * Sin(Clock * 1.3f + Seed * 4), -.6f, .6f), 3.2f, dt);
        TailTwist.Set(_twist);
        Fan.To(fan + .25f * Abs(_twist), 3, dt);
        TailUp.To(-.02f - .05f * Rise * .2f - .2f * legs, 4, dt);
        Draw.To(draw, 2.5f, dt);
        Nose.To(.03f + .5f * Atan(Rise / Max(6, Pace)) + nose, 4, dt);
        Roll.To(-Bank, 14, dt);
        Head.To(head ?? new Vector3(0, .012f - .03f * nod, .152f), 7, dt);
        Gaze.To(gaze, 16, dt);
        Nod.To(nod, 14, dt);
        Tilt.To(-Bank * .25f, 7, dt);
        Puff.To(.97f, 3, dt);
        Gape.To(0, 9, dt);
        Legs.To(legs, 6, dt);
        Lifted.To(0, 8, dt);
        _crouch.To(0, 6, dt);
        LiftedSide = 0;
        Blink(dt);
    }

    // The head moves in quick jumps from one thing below to the next.
    private void Search(float dt, float wide, float down)
    {
        if ((_saccade -= dt) > 0) return;
        _saccade = Any(.35f, 1.6f);
        _eye = (Any(-wide, wide), Any(down * .4f, down));
    }

    // How fast it must climb to keep so far above them.
    private float Clear(float over) => (_under + over - At.Y) * .9f;

    private void Circle(float dt)
    {
        // The lift drifts with the wind, and is weaker at its edge.
        _thermal += new Vector3(.35f, 0, .22f) * dt;
        var off = (At - _thermal) with { Y = 0 };
        float far = Max(1, off.Length()), pull = Math.Clamp((far - _radius) / _radius, -.8f, .8f);
        float tangent = Atan2(off.X, off.Z) + _side * (PI / 2 + pull * .9f);
        float top = _home.Y + 42, lift = 1.7f * Ease.Step(_radius * 2.4f, _radius, far) * Ease.Step(top, top - 25, At.Y) - .1f + .35f * Sin(Clock * .7f + Seed);
        float pace = 8.8f;
        Steer(dt, tangent + _side * .27f, pace, Max(lift, Min(3.8f, Clear(14))), .55f, 1.6f, 1.2f);
        Search(dt, .7f, .55f);
        Work(dt, Clear(14) > 1.4f ? .8f : 0);
        Air(dt, 0, .85f, _eye.Gaze, _eye.Nod);
        if (_left < 0 || At.Y > top - 6 || _sky.Roost && Since > 3) Next();
    }

    private void Sail(float dt)
    {
        var to = (_goal - At) with { Y = 0 };
        float need = Min(3.8f, Clear(17));
        Steer(dt, Atan2(to.X, to.Z), 11.5f, Max(-1.0f, need), .5f, 1.8f, 1.4f);
        Search(dt, .6f, .4f);
        Work(dt, need > .3f ? Min(1, need * .4f) : 0);
        Air(dt, need > .3f ? .05f : .30f, .25f, _eye.Gaze, _eye.Nod);
        if (_left < 0 || to.Length() < 12) Next();
    }

    // Low over the roofs, looking down for scraps.
    private void Quarter(float dt)
    {
        var to = (_goal - At) with { Y = 0 };
        float weave = .55f * Sin(Clock * .45f + Seed * 9) + .25f * Sin(Clock * 1.1f + Seed);
        float over = 9.5f + 2 * Sin(Clock * .3f + Seed), need = Clear(over);
        Steer(dt, Atan2(to.X, to.Z) + weave, 7.8f, Math.Clamp(need, -2.2f, 3.8f), .62f, 2.6f, 1.6f);
        Search(dt, .9f, 1.15f);
        Work(dt, need > -.4f ? .15f + Min(.8f, Max(0, need) * .4f) : 0);
        Air(dt, .16f, .55f, _eye.Gaze, _eye.Nod);
        if (to.Length() < 10) _goal = (_home + Way(Any(-PI, PI)) * Any(25, 80)) with { Y = 0 };
        if (Since > 5 && !_sky.Roost && Abs(At.X - _sky.River.X) < 90 && Since % 3 < dt && Odds(.6f) && Prey()) return;
        if (_left < 0) Next();
    }

    // Something floats on a quiet stretch of the river: it comes down along the stream.
    private bool Prey()
    {
        var river = _sky.River;
        foreach (float reach in river.Reaches)
        {
            var at = new Vector3(river.X + Any(-2.5f, 2.5f), river.Water, reach + Any(-6, 6));
            if (Abs(at.Z - At.Z) is < 26 or > 120 || _sky.Near(at) < 9) continue;
            (_goal, _side) = (at, at.Z > At.Z ? 1 : -1);
            Begin(Soaring.Stoop, 30);
            return true;
        }
        return false;
    }

    // Start the pull-up early enough to stop just above the water.
    private const float Lowest = .135f, Braking = 9;

    private void Stoop(float dt)
    {
        var river = _sky.River;
        float left = (_goal.Z - At.Z) * _side, high = At.Y - river.Water, off = _goal.X - At.X;
        // First over the river and in line with it, then down.
        bool lined = Abs(off) < 2.5f + left * .06f;
        float course = _side > 0 ? 0 : PI, way = course + Math.Clamp(off / 16, -1.1f, 1.1f) * _side;
        if (left < 20 && !lined || left < -2) { Climbing(); return; }
        float room = Max(0, high - Lowest);
        float want = Min((left - 6.5f) * .72f + .165f, river.Water + 40);
        float rise = Math.Clamp(_under + 12 - At.Y, -3, 3);
        if (lined)
        {
            // A constant pull-up uses half the current descent speed on
            // average. Aim to use the remaining height by the time we pass
            // the scrap, but never descend faster than we can arrest.
            rise = left > 10 ? (want - high) * 1.6f - (want - high < 1.5f ? .72f * Pace : 0)
                : -2 * room * Pace / Max(.1f, left);
            rise = Math.Clamp(rise, Max(-9.5f, -Sqrt(2 * Braking * room)), 3);
        }
        float dive = Ease.Step(-1.5f, -6, Rise), pace = Ease.Lerp(9, 13.5f, dive);
        Steer(dt, way, pace, rise, .7f, 2.4f, 4);
        // Falling faster than wings alone would let it.
        if (lined) Rise += Math.Clamp(rise - Rise, -9 * dt, 14 * dt);
        if (lined && At.Y < river.Water + Lowest) (At, Rise) = (At with { Y = river.Water + Lowest }, Max(0, Rise));
        float reach = Ease.Step(14, 5, left);
        Work(dt, 0);
        Air(dt, .10f + .50f * dive, .2f + .7f * reach, 0, Ease.Lerp(.55f, 1.0f, reach), new(0, -.012f, .150f), .22f * reach, reach);
        if (left < 2 && !Holding && lined)
        {
            var body = Facing;
            var a = Foot(1, body).At;
            var b = Foot(-1, body).At;
            var foot = a.Y < b.Y ? a : b;
            // The same pose is drawn a little smaller or larger for each kite.
            var tip = At + foot * Size;
            if (At.Y + foot.Y <= river.Water && tip.Y <= river.Water && Abs(tip.X - river.X) < river.Half)
            {
                Holding = true;
                Cues.Add(new("splash", tip with { Y = river.Water }, .8f));
                Climbing();
            }
        }
        if (_left < 0) Next();
    }

    private void Climbing()
    {
        _goal = At + Way(Yaw) * 60;
        _look = 0;
        Begin(Soaring.Climb, 30);
    }

    // Up again along the river with deep beats.
    private void Climb(float dt)
    {
        // Out of a dive it pulls hard.
        if (Rise < 0)
        {
            // A late catch can leave downward speed. Limit it to what the
            // pull-up can arrest before the feet reach the water again.
            float room = Max(0, At.Y - _sky.River.Water - Lowest);
            Rise = Max(-Sqrt(2 * Braking * room), Min(0, Rise + Braking * dt));
        }
        float need = _under + 13 - At.Y, up = Math.Clamp(need, .3f, 2.8f);
        Steer(dt, Abs(At.X - _sky.River.X) < 8 && need > 5 ? Way(Yaw).Z > 0 ? 0 : PI : Yaw, 8.8f, up, .4f, 2, 3);
        Flap(dt, 2.9f, Ease.Step(0, .3f, Since) * Math.Clamp(need * .3f, .3f, 1), 6);
        Air(dt, .06f, .5f, 0, .2f, legs: .55f * Ease.Step(1.6f, .4f, Since));
        // An aborted dive can start high enough but still be falling fast.
        // Finish the pull-up before banking back over the roofs.
        if ((Rise < 0 || need > .6f) && _left > 0) return;
        _beats = 0;
        if (Holding) Begin(Soaring.Eat, Any(7, 11));
        else Next();
    }

    // The feet come forward to the bill, and it eats while it circles.
    private void Eat(float dt)
    {
        float need = Min(3.8f, Clear(20)), t = Since % 1.9f, bite = Ease.Step(.1f, .45f, t) * Ease.Step(1.25f, .95f, t) * Ease.Step(.2f, .9f, _left);
        Steer(dt, Yaw + _side * .22f, 8.4f, Max(-.5f, need), .5f, 1.5f);
        Work(dt, need > .2f ? .4f : 0);
        Air(dt, .04f, .7f, 0, Ease.Lerp(.25f, 1.55f, bite), Vector3.Lerp(new(0, .008f, .150f), new(0, -.052f, .118f), bite), .05f * bite, .15f + .6f * bite);
        Gape.To(.16f * bite * (.5f + .5f * Sin(Clock * 19)), 25, dt);
        if (_left > 0) return;
        Holding = false;
        Next();
    }

    // ---------------------------------------------------------------- coming down

    internal const float Approach = 26, Aslant = .16f;
    /// <summary>How far over its perch it is when it has so far to go: it comes down steeply over the wires and levels out at the last.</summary>
    internal static float Above(float left) => left < 9 ? -.2f * Sin(PI * Ease.Step(0, 9, left)) : (left - 9) * Slope;
    private const float Slope = .42f;

    // Round to the end of the street, and then along it.
    private void Come(float dt)
    {
        var way = Way(_into);
        var rel = At - _perch!.At;
        float along = -Vector3.Dot(rel, way), aside = Vector3.Dot(rel, Left(_into));
        if (_sky.Near(_perch.At) < 9 || _left < 0) { Quit(); return; }
        float high = At.Y - _perch.At.Y - .118f;
        // Between the houses it must be on the street's line; if it isn't, up along the street and round again.
        if (_lined) _missed = along < 9 || Abs(aside) > 1 + .22f * Max(0, along - 20);
        else if (_missed) _missed = high < 15 || At.Y < _under + 6;
        _lined = !_missed && (_lined || along is > 34 and < Approach + 36 && Abs(high - Above(along)) < 4 && Abs(aside) < .7f + .11f * (along - 20) && Vector3.Dot(Way(Yaw), way) > .95f);
        bool lined = _lined;
        float rise, yaw, pace = 8.6f;
        if (lined)
        {
            yaw = _into - Math.Clamp(aside / Math.Clamp(along * .4f, 9, 14), -.7f, .7f);
            rise = Math.Clamp((Above(along) - high) * 1.2f - (along > 9 ? Slope * Pace : 0), -5, 2);
            pace = Ease.Lerp(6.4f, 8.6f, Ease.Step(9, 24, along));
        }
        else if (_missed) (yaw, rise) = (_perch.Heading(_way, 0), 3.2f);
        else
        {
            // A place beyond the end of the approach, high enough to clear the houses.
            var start = _perch.At - way * (Approach + 34);
            var to = (start - At) with { Y = 0 };
            // Turning in: keep off it by the width of a turn until the heading fits.
            float far = to.Length(), fit = Ease.Turn(Atan2(to.X, to.Z), _into);
            yaw = Atan2(to.X, to.Z) - Math.Clamp(fit, -1.1f, 1.1f) * Ease.Step(60, 14, far);
            if (far < 10) yaw = _into;
            float need = Max(_under + 8, _perch.At.Y + Above(Approach + 26)) - At.Y;
            rise = Math.Clamp(need * .7f, -3.2f, 2.8f);
        }
        Steer(dt, yaw, pace, rise, .7f, lined ? 5 : 2.8f, 2.4f);
        Work(dt, rise > .4f ? .5f : 0);
        Search(dt, .3f, .3f);
        Air(dt, lined ? .16f : .1f, lined ? .75f : .5f, lined ? 0 : _eye.Gaze, lined ? .25f : _eye.Nod, legs: lined ? Ease.Step(16, 9, along) * .5f : 0);
        if (!lined || along > 10.5f || Abs(high) > 3) return;
        _from = (At, Going, Yaw);
        Begin(Soaring.Land, 2 * along / (Pace + 1.2f));
    }

    private void Quit()
    {
        if (_perch is not null) _perch.Taken = null;
        _perch = null;
        Off(Soaring.Glide, 9);
    }

    // The last metres: a swoop up to the perch, stalling on spread wings and tail with the feet ahead.
    private void Land(float dt)
    {
        float whole = Since + Max(0, _left), t = Math.Clamp(Since / whole, 0, 1), s = t * t, c = s * t;
        var to = _perch!.At + Vector3.UnitY * Kind.Stand;
        var end = Way(_into) * 1.1f + Vector3.UnitY * -.25f;
        var at = _from.At * (2 * c - 3 * s + 1) + _from.Going * (whole * (c - 2 * s + t)) + to * (3 * s - 2 * c) + end * (whole * (c - s));
        Going = dt > 0 ? (at - At) / dt : Going;
        At = at;
        (Pace, Rise) = (Max(1, (Going with { Y = 0 }).Length()), Going.Y);
        Yaw += Ease.Turn(Yaw, _perch.Heading(_way, 0)) * Ease.Near(5, dt);
        Steady(dt);
        float flare = Ease.Step(.42f, .92f, t);
        Flap(dt, 3.6f, .85f * Ease.Step(.60f, .80f, t), 9);
        Air(dt, .05f, .5f + .9f * flare, 0, .25f + .35f * flare, new(0, .012f + .060f * flare, Ease.Lerp(.152f, .075f, flare)), .85f * flare, Ease.Step(.35f, .85f, t));
        if (t < 1) return;
        _foot = _perch.At;
        _crouch.Set(.022f);
        _crouch.Rate = -.05f;
        _beats = 0;
        Begin(Soaring.Perch, _sky.Roost ? 5 : Any(5, 9));
    }

    // Wings level whatever turn it was in.
    private void Steady(float dt)
    {
        var (at, yaw, pace, rise) = (At, Yaw, Pace, Rise);
        Steer(dt, Yaw, Pace, Rise, .3f);
        (At, Yaw, Pace, Rise) = (at, yaw, pace, rise);
    }

    // ---------------------------------------------------------------- on a pole

    private void Sit(float dt)
    {
        // Balance is caught with half-open wings, which then shut.
        Open = Max(0, Open - dt / .75f);
        Flap(dt, 3, 0);
        Going = Vector3.Zero;
        float near = _sky.Near(At);
        if (near < 6.5f || !_sky.Roost && _left < 0 && Doing != Soaring.Sleep && Odds(.35f)) { Go(); return; }
        if (_left < 0 || Doing == Soaring.Sleep && !_sky.Roost) Settle();
        float nose = .98f, puff = 1, fan = .05f, tail = -.06f, gaze = _eye.Gaze, nod = .12f + _eye.Nod, lift = 0, gape = 0, quick = 12, roll = .015f * Sin(Clock * .9f + Seed), sleepy = 0;
        Vector3 head = new(0, .150f, .060f);
        // The wind moves it a little; it keeps its head still.
        nose += .018f * Sin(Clock * 1.1f + Seed) + .010f * Sin(Clock * 2.7f + Seed * 3);
        switch (Doing)
        {
            case Soaring.Perch: Search(dt, 1.9f, .45f); break;
            case Soaring.Preen:
                {
                    if ((_spotLeft -= dt) < 0)
                    {
                        (_spot, _spotLeft) = ((_spot + 1 + Chance.Next(2)) % 3, Any(1.8f, 4));
                        if (Odds(.4f)) _side = -_side;
                    }
                    float s = _side, nibble = Sin(Clock * 34) * .0020f * Ease.Step(-.2f, .6f, Sin(Clock * 1.2f + Seed));
                    (head, gaze, nod) = _spot switch
                    {
                        0 => (new Vector3(.010f * s, .106f, .078f), .12f * s, 1.50f),
                        1 => (new Vector3(.046f * s, .118f, .030f), 2.35f * s, .75f),
                        _ => (new Vector3(.062f * s, .100f, .046f), 1.55f * s, 1.10f)
                    };
                    head += new Vector3(nibble, nibble, 0);
                    (puff, quick, lift, LiftedSide) = (1.07f, 6, _spot == 2 ? .30f : 0, _side);
                    gape = .06f + .06f * Sin(Clock * 34);
                    nose += _spot == 1 ? -.10f : 0;
                    break;
                }
            case Soaring.Rouse:
                {
                    // All its feathers up, then a shake from head to tail.
                    float up = Ease.Step(0, .7f, Since) * Ease.Step(2.2f, 1.5f, Since), shake = up * Ease.Step(.6f, .8f, Since) * Ease.Step(1.45f, 1.2f, Since);
                    (puff, nose) = (1 + .15f * up, nose - .16f * up);
                    _shiver = shake * Sin(Clock * 52);
                    (gaze, nod, fan, lift) = (.10f * _shiver, .2f, .05f + .3f * up, .10f * up);
                    roll += .055f * _shiver;
                    break;
                }
            case Soaring.Sleep:
                (head, gaze, nod, puff, quick) = (new(.018f * _side, .118f, .034f), 2.7f * _side, .30f, 1.10f, 2.4f);
                sleepy = Since < 3 ? .5f : .95f;
                break;
        }
        // Rain makes it hunch.
        head.Y -= .018f * _sky.Rain;
        Nose.To(nose, Since < 1 && Doing == Soaring.Perch ? 9 : 4, dt);
        Roll.To(roll, 14, dt);
        Head.To(head, quick, dt);
        Gaze.To(gaze, quick, dt);
        Nod.To(nod, quick, dt);
        Tilt.To(0, 6, dt);
        Puff.To(puff, 6, dt);
        Gape.To(gape, 25, dt);
        Fan.To(fan, 6, dt);
        TailUp.To(tail, 5, dt);
        TailTwist.To(.22f * (Doing == Soaring.Rouse ? _shiver : 0), 20, dt);
        Draw.To(0, 6, dt);
        Lifted.To(lift, 6, dt);
        Legs.To(1, 10, dt);
        _crouch.To(0, 7, dt);
        Blink(dt, sleepy);
        At = _foot + new Vector3(0, Kind.Stand - _crouch, 0);
    }

    private void Settle()
    {
        LiftedSide = 0;
        _side = Odds(.5f) ? 1 : -1;
        if (_sky.Roost && Since > 4) { Begin(Soaring.Sleep, 1e9f); return; }
        float x = Chance.NextSingle();
        if (Doing == Soaring.Preen && x < .7f) Begin(Soaring.Rouse, 2.3f);
        else if (x < .45f) { (_spot, _spotLeft) = (Chance.Next(3), Any(1.8f, 4)); Begin(Soaring.Preen, Any(8, 18)); }
        else if (x < .55f) Begin(Soaring.Rouse, 2.3f);
        else Begin(Soaring.Perch, Any(6, 20));
    }

    private void Go()
    {
        // Along the street and out over it.
        Begin(Soaring.Leave, 14);
        LiftedSide = 0;
        _into = _perch!.Heading(_way, .22f);
    }

    private void Leave(float dt)
    {
        const float crouch = .30f;
        float t = Since;
        if (t < crouch)
        {
            // It leans forward, sinks on its legs and opens its wings.
            _crouch.To(.036f, 14, dt);
            Open = Min(1, Open + dt / crouch);
            Flap(dt, 3, 0);
            Nose.To(.42f, 8, dt);
            Roll.To(0, 10, dt);
            Head.To(new(0, .070f, .118f), 9, dt);
            Gaze.To(0, 10, dt);
            Nod.To(.1f, 10, dt);
            Puff.To(.97f, 9, dt);
            Gape.To(0, 9, dt);
            Lifted.To(0, 14, dt);
            TailTwist.To(0, 9, dt);
            Blink(dt);
            Yaw += Ease.Turn(Yaw, _into) * Ease.Near(8, dt);
            At = _foot + new Vector3(0, Kind.Stand - _crouch, 0);
            if (t + dt < crouch) return;
            if (_perch is not null) _perch.Taken = null;
            _perch = null;
            Launch(2.6f, .7f);
            (Beat, _look) = (0, 0);
            return;
        }
        float need = _under + 11 - At.Y;
        // Off with deep beats, a little down at first.
        Steer(dt, _into, 8.4f, Ease.Lerp(-.2f, 2.3f, Ease.Step(.5f, 1.4f, t)), t < 2 ? .1f : .4f, 2, 4.5f);
        Flap(dt, 3.3f, Ease.Lerp(1, .6f, Ease.Step(1, 3, t)), 12);
        Air(dt, .04f, .6f, 0, .15f, nose: .25f * Ease.Step(1.2f, .3f, t), legs: Ease.Step(1.3f, .5f, t));
        if (t < 2 || need > 0 && _left > 0) return;
        _beats = 0;
        Lift();
    }

    protected override Stroke Style => new(.08f, Doing is Soaring.Leave or Soaring.Climb or Soaring.Land ? .72f : .50f, .34f, Ease.Lerp(.085f, -.02f, Draw * 2.2f) + .02f * Sin(Clock * 1.7f + Seed));

    protected override FootPose Foot(int side, Quaternion body)
    {
        Vector3 Turn(float x, float y, float z) => Vector3.Transform(new(x, y, z), body);
        var forward = Way(Yaw);
        var stand = new FootPose
        {
            At = _foot + Left(Yaw) * (side * .026f) + forward * .010f - At, Up = Vector3.UnitY, Way = Vector3.Normalize(forward + Left(Yaw) * (side * .14f)), Curl = .30f
        };
        if (!Flying || Doing == Soaring.Leave && Since < .30f) return stand;
        float out1 = Math.Clamp(Legs, 0, 1);
        bool eating = Doing == Soaring.Eat;
        // Tucked under the tail; let down for a scrap; up to the bill.
        var tucked = Turn(side * .017f, -.050f, -.086f);
        var ready = eating ? Turn(side * .010f, -.082f, .092f) : Turn(side * .030f, -.128f, .058f);
        // Straighten the legs as the water comes within reach. Keep the
        // same pose through the first beat of the pull-up.
        if (Doing is Soaring.Stoop or Soaring.Climb)
            ready = Vector3.Lerp(ready, Turn(side * .030f, -.154f, .030f), Ease.Step(1, Lowest, At.Y - _sky.River.Water));
        var foot = new FootPose
        {
            At = Vector3.Lerp(tucked, ready, out1), Up = Vector3.Normalize(Vector3.Lerp(Turn(0, .9f, -.5f), eating ? Turn(0, -.2f, -1) : Turn(0, .8f, -.6f), out1)),
            Way = Vector3.Normalize(Vector3.Lerp(Turn(0, -.5f, -.9f), Turn(side * .1f, .5f, .85f), out1)), Curl = Holding ? .95f : Ease.Lerp(.95f, .05f, out1)
        };
        if (Doing != Soaring.Land) return foot;
        // The last moment of a landing: down on the pole.
        float on = Ease.Step(.72f, 1, Since / (Since + Max(0, _left)));
        foot.At = Vector3.Lerp(foot.At, _perch!.At + Left(Yaw) * (side * .026f) + forward * .010f - At, on);
        foot.Up = Vector3.Normalize(Vector3.Lerp(foot.Up, stand.Up, on));
        foot.Way = Vector3.Normalize(Vector3.Lerp(foot.Way, stand.Way, on));
        foot.Curl = Ease.Lerp(foot.Curl, .30f, on);
        return foot;
    }
}
