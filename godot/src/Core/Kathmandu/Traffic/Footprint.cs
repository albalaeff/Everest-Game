using System;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>The ground something covers: a box turned any way.</summary>
internal readonly record struct Footprint(Vector2 Middle, Vector2 Along, float Long, float Wide)
{
    internal Vector2 Left => new(Along.Y, -Along.X);
    internal float Reach => MathF.Sqrt(Long * Long + Wide * Wide);

    internal static Footprint Of(Machine machine, Vector2 front, Vector2 rear)
    {
        var along = Vector2.Normalize(front - rear);
        return new((front + rear + along * (machine.Nose - machine.Tail)) / 2, along, machine.Length / 2, machine.Half);
    }

    /// <summary>The corners, the middle of each side and end: enough to tell what a line runs into.</summary>
    internal void Outline(Span<Vector2> points)
    {
        Vector2 l = Along * Long, w = Left * Wide;
        points[0] = Middle + l + w;
        points[1] = Middle + l - w;
        points[2] = Middle - l + w;
        points[3] = Middle - l - w;
        points[4] = Middle + w;
        points[5] = Middle - w;
        points[6] = Middle + l;
        points[7] = Middle - l;
    }

    internal bool Holds(Vector2 p, float margin = 0)
    {
        var d = p - Middle;
        return MathF.Abs(Vector2.Dot(d, Along)) <= Long + margin && MathF.Abs(Vector2.Dot(d, Left)) <= Wide + margin;
    }

    /// <summary>How deep two of them are in each other. Zero or less is the widest gap a straight line fits through.</summary>
    internal float Into(Footprint other)
    {
        var d = other.Middle - Middle;
        float c = MathF.Abs(Vector2.Dot(Along, other.Along)), s = MathF.Abs(Vector2.Dot(Along, other.Left));
        float a = Long + other.Long * c + other.Wide * s - MathF.Abs(Vector2.Dot(d, Along));
        float b = Wide + other.Long * s + other.Wide * c - MathF.Abs(Vector2.Dot(d, Left));
        float e = other.Long + Long * c + Wide * s - MathF.Abs(Vector2.Dot(d, other.Along));
        float f = other.Wide + Long * s + Wide * c - MathF.Abs(Vector2.Dot(d, other.Left));
        return Math.Min(Math.Min(a, b), Math.Min(e, f));
    }
}
