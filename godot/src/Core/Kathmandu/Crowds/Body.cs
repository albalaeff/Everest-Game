using System;
using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>How much room a person takes, seen from above, in metres: from the spine to the middle of a shoulder, and
/// how far flesh and clothes go from that line. What hangs on the back reaches further behind, and the head of whoever is
/// bent under it further ahead.</summary>
internal readonly record struct Build(float Half, float Deep, float Pack = 0, float Head = 0)
{
    /// <summary>The player with the arms by the sides: 54 cm from elbow to elbow, 31 from chest to back.</summary>
    internal static readonly Build Traveller = new(.115f, .155f);

    /// <summary>From the middle to one side of a doorway, with the shoulders turned so far out of its plane.</summary>
    internal float Across(float turned) => Half * MathF.Abs(MathF.Cos(turned)) + Deep;

    /// <summary>How far the shoulders have to turn to reach no further than this to either side.</summary>
    internal float Turn(float side) => MathF.Acos(Math.Clamp((side - Deep) / Half, 0, 1));
}

/// <summary>Somebody standing somewhere, seen from above: x east, y south. Yaw 0 looks south and grows to the left, as a
/// figure's own does. The body is everything within <see cref="Build.Deep"/> of the line between the shoulders.</summary>
internal readonly record struct Body(Vector2 At, float Yaw, Build Build)
{
    /// <summary>How far a face is thrust ahead of the middle, whichever way the shoulders are turned, and the room it takes there.
    /// Nobody lets a stranger come nearer to their eyes than that. Nothing unless told.</summary>
    internal Vector2 Face { get; init; }
    internal const float Cheek = .09f;

    internal static Vector2 Ahead(float yaw) => new(MathF.Sin(yaw), MathF.Cos(yaw));
    internal static Vector2 Left(float yaw) => new(MathF.Cos(yaw), -MathF.Sin(yaw));
    /// <summary>What lies to the left of one who goes that way.</summary>
    internal static Vector2 LeftOf(Vector2 way) => new(way.Y, -way.X);
    internal static float Heading(Vector2 way) => MathF.Atan2(way.X, way.Y);

    /// <summary>The shorter way from one heading round to another.</summary>
    internal static float Between(float from, float to)
    {
        float d = (to - from) % MathF.Tau;
        return d > MathF.PI ? d - MathF.Tau : d < -MathF.PI ? d + MathF.Tau : d;
    }

    /// <summary>How far the body reaches one way from its middle.</summary>
    internal float Reach(Vector2 way) => Build.Half * MathF.Abs(Vector2.Dot(Left(Yaw), way)) + Build.Deep
        + MathF.Max(0, Vector2.Dot(Ahead(Yaw), way) is > 0 and var ahead ? ahead * Build.Head : -Vector2.Dot(Ahead(Yaw), way) * Build.Pack);

    /// <summary>The space between two bodies, less than nothing when they are in each other, the way from the other to
    /// this one where they are nearest, and that place on the other.</summary>
    internal (float Gap, Vector2 Away, Vector2 Touch) From(in Body other)
    {
        if (Plain && other.Plain) return Trunk(other);
        Span<Body> mine = stackalloc Body[5], theirs = stackalloc Body[5];
        int m = Lines(mine), n = other.Lines(theirs);
        var near = mine[0].Trunk(theirs[0]);
        for (int i = 0; i < m; i++)
            for (int j = 0; j < n; j++)
                if (i + j > 0 && mine[i].Trunk(theirs[j]) is var then && then.Gap < near.Gap) near = then;
        return near;
    }

    private bool Plain => Face == default && Build.Pack + Build.Head <= 0;

    // The lines that it is all within Deep of: the shoulders, or with a load, which is as wide as the back that carries it, its
    // two ends and its two sides. Then the face.
    private int Lines(Span<Body> into)
    {
        int n = 1;
        var bare = this with { Build = new(Build.Half, Build.Deep), Face = default };
        into[0] = bare;
        if (Build.Pack + Build.Head is > 0 and var length)
        {
            Vector2 ahead = Ahead(Yaw), left = Left(Yaw) * Build.Half, middle = At + ahead * ((Build.Head - Build.Pack) / 2);
            var side = new Body(middle, Yaw + MathF.PI / 2, new(length / 2, Build.Deep));
            into[0] = bare with { At = At + ahead * Build.Head };
            into[1] = bare with { At = At - ahead * Build.Pack };
            into[2] = side with { At = middle + left };
            into[3] = side with { At = middle - left };
            n = 4;
        }
        if (Face != default) into[n++] = new(At + Face, 0, new(0, Cheek));
        return n;
    }

    private (float Gap, Vector2 Away, Vector2 Touch) Trunk(in Body other)
    {
        Vector2 a = Left(Yaw) * Build.Half, b = Left(other.Yaw) * other.Build.Half;
        var (p, q) = Nearest(At - a, At + a, other.At - b, other.At + b);
        var away = p - q;
        float far = away.Length();
        if (far > 1e-4f) away /= far;
        else
        {
            // One in the other: out the way their middles lie.
            away = At - other.At;
            away = away.LengthSquared() > 1e-8f ? Vector2.Normalize(away) : Ahead(other.Yaw);
            far = 0;
        }
        return (far - Build.Deep - other.Build.Deep, away, q + away * other.Build.Deep);
    }

    /// <summary>The nearest points of two lines.</summary>
    internal static (Vector2 A, Vector2 B) Nearest(Vector2 a0, Vector2 a1, Vector2 b0, Vector2 b1)
    {
        Vector2 u = a1 - a0, v = b1 - b0, w = a0 - b0;
        float a = u.LengthSquared(), e = v.LengthSquared(), f = Vector2.Dot(v, w), c = Vector2.Dot(u, w), b = Vector2.Dot(u, v);
        float s, t, below = a * e - b * b;
        if (a < 1e-9f) (s, t) = (0, e < 1e-9f ? 0 : Math.Clamp(f / e, 0, 1));
        else if (e < 1e-9f) (s, t) = (Math.Clamp(-c / a, 0, 1), 0);
        else
        {
            s = below > 1e-6f * a * e ? Math.Clamp((b * f - c * e) / below, 0, 1) : Side(a, b, c, e, f);
            t = (b * s + f) / e;
            if (t is < 0 or > 1)
            {
                t = Math.Clamp(t, 0, 1);
                s = Math.Clamp((b * t - c) / a, 0, 1);
            }
        }
        return (a0 + u * s, b0 + v * t);
    }

    // Lines side by side touch along a stretch. Its middle is where they push.
    private static float Side(float a, float b, float c, float e, float f)
    {
        float s0 = -c / a, s1 = (b - c) / a;
        return Math.Clamp((MathF.Max(0, MathF.Min(s0, s1)) + MathF.Min(1, MathF.Max(s0, s1))) / 2, 0, 1);
    }
}

/// <summary>What is solid about the place: walls, stalls, parked things.</summary>
internal interface IGround
{
    /// <summary>How far a body of some width gets from a place one way, no further than asked, before something solid.</summary>
    float Clear(Vector2 from, Vector2 way, float far, float radius);
}
