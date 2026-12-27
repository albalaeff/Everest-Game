using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Everest.Core.Kathmandu.Pigeons;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>What one leg is asked for. Metres and radians, at the size of the model.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Paw
{
    /// <summary>How far to the outside and behind of where it stands at ease the foot is wanted.</summary>
    internal float Aside, Aft;
    /// <summary>1: the foot isn't stood on, but held or laid at a place of its own, from the point on the ground below the animal.</summary>
    internal float Held;
    internal Vector3 At;
    /// <summary>How far the toes point up; how far the cannon leans forward; whether that is all of its lean (1) or on top of
    /// what comes by itself; the knee or elbow out; the toes turned out.</summary>
    internal float Toes, Lean, Firm, Out, Splay;
}

/// <summary>Everything a dog or a cow can do with itself, as numbers to be mixed. Up, right and forward are positive.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Pose
{
    /// <summary>How far down the hips and the chest have come, and how far the hips have moved back and to the right.</summary>
    internal float Rump, Breast, Aft, Aside;
    /// <summary>The trunk over on its right side; the chest further than the hips; the back humped; the spine curving right;
    /// the hips turned right and their nose end up.</summary>
    internal float Roll, Twist, Arch, Bend, Turn, Tuck;
    /// <summary>The neck's lower and upper half and the head against the horizon, as far as they are from standing at ease.</summary>
    internal float Neck, Crest, Head;
    internal float NeckTurn, HeadTurn, NeckRoll, HeadRoll;
    /// <summary>The jaw down, in radians, and to the right, as it grinds; the tongue out, and up to the nose; the lips drawn up; eyes shut (1) or wide (-.3).</summary>
    internal float Jaw, Grind, Tongue, Lick, Lips, Lids;
    /// <summary>Ears laid back (1), pricked (-.3), turned out sideways.</summary>
    internal float EarsBack, EarsOut;
    /// <summary>The tail raised, rolled in, to the right, and how wide it wags.</summary>
    internal float Tail, Curl, TailSide, Wag;
    /// <summary>How deep it breathes, against at rest.</summary>
    internal float Breath;
    /// <summary>How much the back muscles, the belly and the loose skin hang to the side it lies on.</summary>
    internal float Sag;
    internal Paw ForeR, ForeL, HindR, HindL;

    internal const int Width = 31 + 4 * 11;

    [System.Diagnostics.CodeAnalysis.UnscopedRef]
    internal Span<float> All => MemoryMarshal.CreateSpan(ref Rump, Width);
    [System.Diagnostics.CodeAnalysis.UnscopedRef]
    internal Span<Paw> Paws => MemoryMarshal.CreateSpan(ref ForeR, 4);

    internal static Pose Mix(Pose a, Pose b, float t)
    {
        Span<float> to = a.All, from = b.All;
        for (int i = 0; i < Width; i++) to[i] += (from[i] - to[i]) * t;
        return a;
    }

    static Pose()
    {
        if (Unsafe.SizeOf<Pose>() != Width * sizeof(float)) throw new InvalidOperationException($"a pose is {Unsafe.SizeOf<Pose>() / sizeof(float)} numbers");
    }
}

/// <summary>Poses at their times, and an even way through them: nothing overshoots, nothing stops between two that go on.</summary>
internal sealed class Motion
{
    private readonly float[] _at;
    private readonly Pose[] _keys;
    private readonly float[][] _slopes;
    internal float Length => _at[^1];

    internal Motion(params (float At, Pose Pose)[] keys)
    {
        _at = Array.ConvertAll(keys, k => k.At);
        _keys = Array.ConvertAll(keys, k => k.Pose);
        // A foot that is stood on has no place of its own: it is on its way to the next, or from the last.
        for (int leg = 0; leg < 4; leg++)
        {
            for (int i = _keys.Length - 2; i >= 0; i--) Lend(ref _keys[i].Paws[leg], _keys[i + 1].Paws[leg]);
            for (int i = 1; i < _keys.Length; i++) Lend(ref _keys[i].Paws[leg], _keys[i - 1].Paws[leg]);
        }
        _slopes = new float[_keys.Length][];
        for (int k = 0; k < _keys.Length; k++)
        {
            var slope = _slopes[k] = new float[Pose.Width];
            if (k == 0 || k == _keys.Length - 1) continue;
            float before = _at[k] - _at[k - 1], after = _at[k + 1] - _at[k];
            for (int i = 0; i < Pose.Width; i++)
            {
                float a = (_keys[k].All[i] - _keys[k - 1].All[i]) / before, b = (_keys[k + 1].All[i] - _keys[k].All[i]) / after;
                if (a * b <= 0) continue;
                float w1 = 2 * after + before, w2 = after + 2 * before;
                slope[i] = (w1 + w2) / (w1 / a + w2 / b);
            }
        }
    }

    private static void Lend(ref Paw to, Paw from)
    {
        if (to.Held > 0 || from.Held <= 0 && from.At == default) return;
        to.At = from.At;
    }

    internal Pose this[float t]
    {
        get
        {
            if (t <= 0) return _keys[0];
            if (t >= Length) return _keys[^1];
            int k = 1;
            while (_at[k] < t) k++;
            float wide = _at[k] - _at[k - 1], u = (t - _at[k - 1]) / wide, v = u * u, w = v * u;
            var out_ = new Pose();
            Span<float> to = out_.All, a = _keys[k - 1].All, b = _keys[k].All;
            for (int i = 0; i < Pose.Width; i++)
                to[i] = a[i] * (2 * w - 3 * v + 1) + b[i] * (3 * v - 2 * w) + wide * (_slopes[k - 1][i] * (w - 2 * v + u) + _slopes[k][i] * (w - v));
            return out_;
        }
    }
}

/// <summary>Turns about an animal's own axes: nose up, nose to the right, over on its right side.</summary>
internal static class Turns
{
    internal static Quaternion Pitch(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, a);
    internal static Quaternion Yaw(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, -a);
    internal static Quaternion Roll(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -a);
    internal static Quaternion Of(float pitch, float yaw, float roll) => Yaw(yaw) * Pitch(pitch) * Roll(roll);
    internal static Vector3 On(this Quaternion q, Vector3 v) => Vector3.Transform(v, q);

    /// <summary>The least turn that takes one way to another.</summary>
    internal static Quaternion Between(Vector3 from, Vector3 to)
    {
        from = Vector3.Normalize(from);
        to = Vector3.Normalize(to);
        float d = Vector3.Dot(from, to);
        if (d < -.9999f) return Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI);
        var c = Vector3.Cross(from, to);
        return Quaternion.Normalize(new(c, 1 + d));
    }

    /// <summary>Up between the first two, down between the last two.</summary>
    internal static float Hump(float a, float b, float c, float d, float x) => Ease.Step(a, b, x) * (1 - Ease.Step(c, d, x));
}

/// <summary>A number that follows another as a weight on a spring does.</summary>
internal struct Spring
{
    internal float Now, Pace;

    /// <param name="quick">Radians a second of its own swing.</param>
    /// <param name="damp">1: it comes to rest without swinging past.</param>
    internal float Step(float to, float quick, float damp, float dt)
    {
        // Small enough steps never blow up, however long the frame was.
        int n = Math.Clamp((int)MathF.Ceiling(dt * quick * 2.5f), 1, 12);
        dt = Math.Min(dt / n, .4f / quick);
        for (int i = 0; i < n; i++)
        {
            Pace += (quick * quick * (to - Now) - 2 * damp * quick * Pace) * dt;
            Now += Pace * dt;
        }
        return Now;
    }

    internal void Put(float at) => (Now, Pace) = (at, 0);
}
