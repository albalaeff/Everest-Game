using System;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using Everest.Core.Kathmandu.Traffic;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>One dog or cow as a body: each foot stays where it was put down until it is lifted, and the rest of it
/// hangs on the four of them. Where it goes and whether it lies is up to its <see cref="Stray"/>.</summary>
internal sealed partial class Beast
{
    private struct Foot
    {
        /// <summary>Where it stands, or left the ground.</summary>
        internal Vector2 At, From;
        internal bool Up;
        /// <summary>How far through the air it is, and the beat it left the ground on.</summary>
        internal float Gone, Left;
        internal float Tilt;
    }

    private readonly Build _build;
    private readonly Random _chance;
    private readonly Foot[] _feet = new Foot[4];
    private float _phase, _time, _fore, _hind;
    private bool _set;

    /// <summary>Every bone, in the model's own order, from the point on the ground between its feet.</summary>
    internal readonly Frame[] Bones = new Frame[Build.Names.Length];
    internal Vector2 At { get; private set; }
    internal Vector2 Heading { get; private set; }
    /// <summary>How far down it is, 0 on its feet and 1 lying.</summary>
    internal float Down => (_fore + _hind) / 2;
    /// <summary>The point where a foot touches the ground, and whether it does.</summary>
    internal (Vector2 At, bool Down) Print(int leg) => (_feet[leg].At, !_feet[leg].Up);

    internal Beast(Build build, int seed)
    {
        (_build, _chance) = (build, new Random(seed));
        _headDown = _chance.NextSingle() < .7f;
        _time = 50 * _chance.NextSingle();
    }

    // From its own axes, x to its right and nose to -z, to the plan of the city and back.
    private Vector2 Out(float x, float z) => At + new Vector2(-Heading.Y, Heading.X) * x - Heading * z;
    private Vector2 In(Vector2 p) => new(Vector2.Dot(p - At, new(-Heading.Y, Heading.X)), -Vector2.Dot(p - At, Heading));

    /// <summary>Put it somewhere at once.</summary>
    internal void Place(Vector2 at, Vector2 heading, bool lying)
    {
        (At, Heading, _set) = (at, heading, true);
        _fore = _hind = _downFor = lying ? 1 : 0;
        for (int i = 0; i < 4; i++)
        {
            var toe = _build.Toe(i);
            _feet[i] = new Foot { At = Out(toe.X, toe.Z) };
        }
    }

    /// <summary>On by a moment. <paramref name="look"/> is something it would like to see, if there is anything,
    /// and <paramref name="ground"/> how high the ground is.</summary>
    internal void Step(float dt, Vector2 at, Vector2 heading, float speed, Gait gait, Vector2? look, Func<Vector2, float> ground)
    {
        if (!_set || Vector2.DistanceSquared(at, At) > 4) Place(at, heading, gait == Gait.Lie);
        float turn = MathF.Atan2(Heading.X * heading.Y - Heading.Y * heading.X, Vector2.Dot(Heading, heading)) / Math.Max(dt, 1e-3f);
        (At, Heading) = (at, heading);
        _time += dt;
        Lower(gait == Gait.Lie, dt);
        // Shorter steps when it is slow, and no less than half of one.
        float usual = _build.Cow ? .62f : 1.75f, stride = _build.Stride * Math.Clamp(.45f + .55f * speed / usual, .5f, 1.15f);
        if (speed > .06f) Go(speed * dt / stride, stride, dt);
        else Stop(dt);
        Mood(dt, speed, gait, look);
        Hang(dt, speed, stride, turn, ground);
    }

    private void Go(float on, float stride, float dt)
    {
        _phase = (_phase + on) % 1;
        float duty = _build.Duty;
        for (int i = 0; i < 4; i++)
        {
            ref var f = ref _feet[i];
            float beat = (_phase + 1 - _build.Beat[i]) % 1;
            var toe = _build.Toe(i);
            if (!f.Up)
            {
                // Setting off, the one that has been left behind goes first.
                float trails = (In(f.At).Y - toe.Z) / _build.Stride;
                // It pushes off over the toe at the end.
                f.Tilt = -.38f * Math.Max(Ease.Step(duty - .16f, duty, beat), Ease.Step(duty / 2 - .16f, duty / 2, trails));
                if (beat < duty && trails < duty * .51f * Math.Max(1, stride / _build.Stride) || _fore + _hind > .1f) continue;
                (f.Up, f.From, f.Gone, f.Left) = (true, f.At, 0, beat);
            }
            // One that was already in the air when it set off comes down first.
            float gone = beat < duty ? f.Gone + dt / .25f : Math.Max(f.Gone, (beat - f.Left) / Math.Max(1 - f.Left, .05f));
            // The body goes on for as long as the foot is in the air, and half a step past it after that.
            Swing(ref f, gone, Out(toe.X, toe.Z - stride * ((1 - Math.Min(1, gone)) * (1 - duty) + duty / 2)));
        }
    }

    private void Stop(float dt)
    {
        int next = -1;
        float worst = _build.Cow ? .09f : .035f;
        bool busy = false;
        for (int i = 0; i < 4; i++)
        {
            ref var f = ref _feet[i];
            var toe = _build.Toe(i);
            var home = Out(toe.X, toe.Z);
            if (f.Up)
            {
                Swing(ref f, f.Gone + dt / (_build.Cow ? .5f : .22f), home);
                busy |= f.Up;
                continue;
            }
            f.Tilt = Ease.Lerp(f.Tilt, 0, 1 - MathF.Exp(-9 * dt));
            float off = Vector2.Distance(f.At, home);
            if (off > worst) (worst, next) = (off, i);
        }
        if (busy || next < 0 || _fore + _hind > .1f) return;
        ref var g = ref _feet[next];
        (g.Up, g.From, g.Gone, g.Left) = (true, g.At, 0, 0);
    }

    private static void Swing(ref Foot f, float gone, Vector2 to)
    {
        f.Gone = Math.Min(1, gone);
        f.At = Vector2.Lerp(f.From, to, Ease.Step(0, 1, f.Gone));
        f.Tilt = -.38f * (1 - Ease.Step(0, .3f, f.Gone)) - .75f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(f.Gone, .75f)), 2);
        if (f.Gone >= 1) (f.Up, f.Tilt) = (false, 0);
    }

    // A cow goes down on its knees first and gets up from behind. A dog sits back and stretches out.
    private float _downFor;

    private void Lower(bool lie, float dt)
    {
        // Not with its nose to the ground: up with the head first.
        if (lie && _downFor == 0 && _aim[0] < -.4f)
        {
            (_whim, _whimFor) = (Whim.Rest, Math.Max(_whimFor, 1));
            return;
        }
        _downFor = Math.Clamp(_downFor + (lie ? dt : -dt) / (_build.Cow ? lie ? 4.2f : 2.6f : lie ? 1.5f : .8f), 0, 1);
        (_fore, _hind) = _build.Cow ? (Ease.Step(0, .62f, _downFor), Ease.Step(.38f, 1, _downFor)) : (Ease.Step(.3f, 1, _downFor), Ease.Step(0, .75f, _downFor));
    }
}
