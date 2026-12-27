using System;
using System.Collections.Generic;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using static Everest.Core.Kathmandu.Animals.Turns;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>How an animal holds itself while it does nothing in particular.</summary>
internal enum Stance { Stand, Sit, Lie, Flat, Curl }

/// <summary>Something it does that begins and ends, over whatever stance it is in.</summary>
/// <param name="Length">Seconds, or 0 for as long as it is wanted.</param>
/// <param name="From">The stance it is done in; null for any.</param>
/// <param name="Play">Changes the pose for a moment since it began.</param>
internal sealed record Act(string Name, float Length, Stance? From, Action<Body, float, PoseHolder> Play);

/// <summary>The pose being made, for an act to change.</summary>
internal sealed class PoseHolder
{
    internal Pose P;
}

/// <summary>One dog or cow as a body. Where it goes is its owner's business: here its feet stay where they were put down until
/// they are lifted, the trunk hangs on them, the head looks where it is told and all that is loose swings after.</summary>
internal sealed partial class Body
{
    private struct Foot
    {
        /// <summary>Where it stands on the plan of the city, or left the ground, in the model's metres.</summary>
        internal Vector2 At, From;
        internal bool Up;
        /// <summary>How far through the air it is, the beat it left on, how high it goes, which way it points.</summary>
        internal float Gone, Left, High, Way;
        /// <summary>How it is held: toes up, folded.</summary>
        internal float Toes, Fold, Lift;
    }

    internal readonly Breed Breed;
    internal readonly Looks Looks;
    internal readonly Rig Rig;
    private readonly Loose _loose = new();
    private readonly Foot[] _feet = new Foot[4];
    private readonly Random _chance;

    /// <summary>Seconds it has lived, and within this act.</summary>
    internal float Time { get; private set; }
    /// <summary>What happened this moment that can be heard: "step", "bark" and so on, and how loud.</summary>
    internal readonly List<(string What, float Loud)> Cues = [];

    /// <summary>Where it is on the plan of the city, in the model's metres.</summary>
    internal Vector2 Spot { get; private set; }
    internal Vector2 Heading { get; private set; } = -Vector2.UnitY;
    internal float Up { get; private set; }

    internal Body(Breed breed, Looks looks, int seed)
    {
        (Breed, Looks, _chance) = (breed, looks, new Random(seed));
        Rig = new Rig(breed, looks);
        Time = 50 * _chance.NextSingle();
        _blink = 2 * _chance.NextSingle();
        _poses = breed.Cow ? Stances.Cow : Stances.Dog;
        for (int i = 0; i < 3; i++) (_dice[i], _down[i]) = (_chance.NextSingle(), _chance.NextSingle());
    }

    // The plan of the city in the model's metres, from the point on the ground below it: x to its right, nose to -z.
    private Vector2 Out(float x, float z) => Spot + new Vector2(-Heading.Y, Heading.X) * x - Heading * z;
    private Vector2 In(Vector2 p) => new(Vector2.Dot(p - Spot, new(-Heading.Y, Heading.X)), -Vector2.Dot(p - Spot, Heading));

    /// <summary>Something in the world, metres and all, from the animal's own point of view.</summary>
    internal Vector3 Own(Vector3 world)
    {
        var p = In(new Vector2(world.X, world.Z) / Looks.Size);
        return new(p.X, world.Y / Looks.Size - Up, p.Y);
    }

    /// <summary>And back.</summary>
    internal Vector3 World(Vector3 own)
    {
        var p = Out(own.X, own.Z) * Looks.Size;
        return new(p.X, (own.Y + Up) * Looks.Size, p.Y);
    }

    /// <summary>Where it is in the world, for the drawing.</summary>
    internal Frame Root => new(new(-Heading.Y, 0, Heading.X), Vector3.UnitY, new(-Heading.X, 0, -Heading.Y), new(Spot.X * Looks.Size, Up * Looks.Size, Spot.Y * Looks.Size));
    internal Vector3 Skin(Joint bone, Vector3 model) => World(Rig.Skin(bone, model));
    internal Vector3 Nose => Skin(Joint.Head, Breed.Nose);

    /// <summary>Where a hand lies that goes over it from its brow (0) back (1), and which way is out of its skin there and which way onward.</summary>
    internal (Vector3 At, Vector3 Out, Vector3 On) Nap(float t)
    {
        float at = Math.Clamp(t, 0, 1) * (Breed.Nap.Length - 1);
        int i = Math.Min((int)at, Breed.Nap.Length - 2);
        var (a, b) = (Breed.Nap[i], Breed.Nap[i + 1]);
        var (p, q) = (Skin(a.On, a.At), Skin(b.On, b.At));
        Vector3 Out(Joint on, Vector3 way) => World(Rig[on].Point(way)) - World(Rig[on].At);
        return (Vector3.Lerp(p, q, at - i), Vector3.Normalize(Vector3.Lerp(Out(a.On, a.Out), Out(b.On, b.Out), at - i)), Vector3.Normalize(q - p + new Vector3(0, 0, 1e-6f)));
    }

    private Vector3 Home(int leg, in Paw paw)
    {
        var h = leg < 2 ? Breed.ForeHome : Breed.HindHome;
        return new((h.X + paw.Aside) * (leg % 2 == 0 ? 1 : -1), 0, h.Z + paw.Aft);
    }

    /// <summary>Puts it somewhere at once.</summary>
    internal void Place(Vector2 at, Vector2 heading, Stance stance, Func<Vector2, float> ground)
    {
        (Spot, Heading) = (at / Looks.Size, heading);
        Up = ground(at) / Looks.Size;
        (Stance, _way, _act, _set, _hipsUp, _chestUp) = (stance, null, null, true, 0, 0);
        _shown = _poses.Rest(stance, _down);
        _loose.Rests = Lying(_shown);
        (_off, _pace) = (default, default);
        for (int i = 0; i < 4; i++)
        {
            var home = Home(i, _shown.Paws[i]);
            _feet[i] = new Foot { At = Out(home.X, home.Z), Way = Bearing };
        }
    }

    private bool _set;
    private float Bearing => MathF.Atan2(Heading.X, -Heading.Y);

    /// <summary>On by a moment.</summary>
    /// <param name="at">Where it is on the plan of the city, m. heading: which way. speed: m/s.</param>
    /// <param name="ground">How high the ground is at a place in the city.</param>
    internal void Step(float dt, Vector2 at, Vector2 heading, float speed, Func<Vector2, float> ground)
    {
        float size = Looks.Size;
        if (!_set || Vector2.DistanceSquared(at / size, Spot) > 9) Place(at, heading, _set ? Stance : speed > .05f ? Stance.Stand : Stance, ground);
        float turn = MathF.Atan2(Heading.X * heading.Y - Heading.Y * heading.X, Vector2.Dot(Heading, heading)) / Math.Max(dt, 1e-3f);
        (Spot, Heading) = (at / size, heading);
        _turning += (Math.Clamp(turn, -4, 4) - _turning) * Ease.Near(7, dt);
        speed /= size;
        Time += dt;
        Cues.Clear();
        float Ground(float x, float z) => ground(Out(x, z) * size) / size;
        Up += (ground(at) / size - Up) * (_set && dt < .2f ? Ease.Near(14, dt) : 1);
        _hipsUp += (Ground(0, Breed.Shape[Joint.Hips].Z) - Up - _hipsUp) * Ease.Near(10, dt);
        _chestUp += (Ground(0, Breed.Shape[Joint.UpperArmR].Z) - Up - _chestUp) * Ease.Near(10, dt);

        Mood(dt, speed);
        var pose = Acting(dt);
        Go(ref pose, speed, dt);
        Look(ref pose, dt);
        Face(ref pose, dt);
        Swing(ref pose, dt);
        Span<Tread> treads = stackalloc Tread[4];
        for (int i = 0; i < 4; i++)
        {
            ref var f = ref _feet[i];
            ref var paw = ref pose.Paws[i];
            var own = In(f.At);
            var stood = new Vector3(own.X, Ground(own.X, own.Y) - Up + f.Lift, own.Y);
            float held = Math.Clamp(paw.Held, 0, 1);
            var tip = Vector3.Lerp(stood, paw.At, held);
            // Let go of, it comes down where it is, and is set right from there.
            if (held > .5f) (f.At, f.Up, f.Lift, f.Fold, f.Way) = (Out(paw.At.X, paw.At.Z), false, 0, 0, Bearing);
            treads[i] = new Tread
            {
                At = tip, Toes = f.Toes * (1 - held) + paw.Toes, Fold = f.Fold * (1 - held), Lean = paw.Lean, Firm = Math.Clamp(Math.Max(held, paw.Firm), 0, 1), Held = held, Out = paw.Out,
                Splay = paw.Splay + (i % 2 == 0 ? 1 : -1) * Math.Clamp(Ease.Turn(Bearing, f.Way), -.6f, .6f) * (1 - held)
            };
        }
        Rig.Solve(ref pose, treads, _hipsUp, _chestUp, _nose, _nosed.Now, _loose, _breath);
        Shown = pose;
    }

    private float _turning, _hipsUp, _chestUp;
    /// <summary>The pose as it was last drawn, gait and all.</summary>
    internal Pose Shown { get; private set; }
}
