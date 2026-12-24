using System;
using System.Numerics;

namespace Everest.Core.Kathmandu.Pigeons;

/// <summary>A place and three axes: where a bone is and how it is turned (and, for the neck, how thick).</summary>
public readonly record struct Frame(Vector3 X, Vector3 Y, Vector3 Z, Vector3 At)
{
    public static readonly Frame Identity = new(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, Vector3.Zero);

    /// <summary>A bone drawn as nothing: every point falls together.</summary>
    public static readonly Frame Gone = default;

    public Frame(Quaternion turn, Vector3 at) : this(Vector3.Transform(Vector3.UnitX, turn), Vector3.Transform(Vector3.UnitY, turn), Vector3.Transform(Vector3.UnitZ, turn), at) { }

    /// <summary>Z along <paramref name="way"/>, Y as near <paramref name="up"/> as that allows.</summary>
    public static Frame Along(Vector3 at, Vector3 way, Vector3 up)
    {
        var z = Vector3.Normalize(way);
        var x = Vector3.Cross(up, z);
        x = x.LengthSquared() < 1e-10f ? Vector3.Normalize(Vector3.Cross(new(.3f, .5f, .8f), z)) : Vector3.Normalize(x);
        return new(x, Vector3.Cross(z, x), z, at);
    }

    public Vector3 Turn(Vector3 way) => X * way.X + Y * way.Y + Z * way.Z;

    public Vector3 Point(Vector3 at) => Turn(at) + At;

    public static Frame operator *(Frame a, Frame b) => new(a.Turn(b.X), a.Turn(b.Y), a.Turn(b.Z), a.Point(b.At));

    /// <summary>Back out of a frame that only turns and moves.</summary>
    public Vector3 Into(Vector3 at)
    {
        at -= At;
        return new(Vector3.Dot(at, X), Vector3.Dot(at, Y), Vector3.Dot(at, Z));
    }

    /// <summary>The inverse of a frame that only turns and moves.</summary>
    public Frame Inverse()
    {
        Vector3 x = new(X.X, Y.X, Z.X), y = new(X.Y, Y.Y, Z.Y), z = new(X.Z, Y.Z, Z.Z);
        return new(x, y, z, -(x * At.X + y * At.Y + z * At.Z));
    }

    /// <summary>The same bone on the bird's other side.</summary>
    public Frame Mirror() => new(new(X.X, -X.Y, -X.Z), new(-Y.X, Y.Y, Y.Z), new(-Z.X, Z.Y, Z.Z), new(-At.X, At.Y, At.Z));

    public Frame Thick(float by) => this with { X = X * by, Y = Y * by };
}

/// <summary>The curves the bird is drawn and moved with.</summary>
internal static class Ease
{
    internal static float Step(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    internal static float Lerp(float a, float b, float t) => a + (b - a) * t;

    /// <summary>How much of the way to go this frame to close in on a target at <paramref name="rate"/> a second.</summary>
    internal static float Near(float rate, float dt) => 1 - MathF.Exp(-rate * dt);

    /// <summary>A smooth line through a table's rows, at a place between two of them.</summary>
    internal static float Through(ReadOnlySpan<float> rows, float at)
    {
        int i = Math.Clamp((int)at, 0, rows.Length - 2);
        float t = at - i, p1 = rows[i], p2 = rows[i + 1];
        float p0 = i > 0 ? rows[i - 1] : 2 * p1 - p2, p3 = i + 2 < rows.Length ? rows[i + 2] : 2 * p2 - p1;
        return p1 + .5f * t * (p2 - p0 + t * (2 * p0 - 5 * p1 + 4 * p2 - p3 + t * (3 * (p1 - p2) + p3 - p0)));
    }

    /// <summary>The difference between two headings, the short way round.</summary>
    internal static float Turn(float from, float to) => MathF.IEEERemainder(to - from, MathF.Tau);
}
