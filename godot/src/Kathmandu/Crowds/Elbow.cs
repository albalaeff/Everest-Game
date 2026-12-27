using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Crowds;

/// <summary>Elbows and knees kept to one's own side, and out of other people's.</summary>
internal static class Elbow
{
    // How thick a leg is about the knee, above it and below it.
    private const float Thigh = .066f, Shin = .052f;

    /// <summary>How far a knee has to go aside to be out of somebody else's legs, given from hip to ankle one after the other.</summary>
    internal static Vector3 Out(Vector3 hip, Vector3 knee, Vector3 ankle, System.ReadOnlySpan<Vector3> legs)
    {
        Vector3 most = default;
        for (int i = 0; i + 2 < legs.Length; i += 3)
            for (int k = 0; k < 4; k++)
            {
                bool shin = (k & 1) != 0, theirs = (k & 2) != 0;
                var (way, along) = Between(shin ? ankle : hip, knee, theirs ? legs[i + 2] : legs[i], legs[i + 1]);
                float deep = (shin ? Shin : Thigh) + (theirs ? Shin : Thigh) - way.Length();
                if (deep <= 0) continue;
                way.Y = 0;
                if (way.LengthSquared() < 1e-6f) way = (knee - legs[i + 1]) with { Y = 0 };
                // Near the hip or the ankle the knee has little say in it.
                var by = way.Normalized() * Min(.11f, deep / Max(.4f, along));
                if (by.LengthSquared() > most.LengthSquared()) most = by;
            }
        return most;
    }

    // The shortest way from one bone to another, and how far along the first one that is.
    private static (Vector3 Way, float Along) Between(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Vector3 u = b - a, v = d - c, w = a - c;
        float uu = u.Dot(u), uv = u.Dot(v), vv = v.Dot(v), uw = u.Dot(w), vw = v.Dot(w), n = uu * vv - uv * uv;
        float s = n > 1e-7f ? Mathf.Clamp((uv * vw - vv * uw) / n, 0, 1) : .5f;
        float t = Mathf.Clamp((uv * s + vw) / Max(1e-7f, vv), 0, 1);
        s = Mathf.Clamp((uv * t - uw) / Max(1e-7f, uu), 0, 1);
        return (a + u * s - c - v * t, s);
    }

    /// <summary>Which way an elbow points from the shoulder so that it goes no further <paramref name="outward"/> than
    /// <paramref name="limit"/>: it swings about the line from the shoulder to the wrist, and only as far as it has to. The
    /// same goes for a knee, which swings <paramref name="rather"/> ahead.</summary>
    internal static Vector3 Within(Vector3 shoulder, Vector3 wrist, float upper, float lower, Vector3 elbow, Vector3 outward, float limit, Vector3? rather = null)
    {
        var way = shoulder.DirectionTo(wrist);
        float d = Mathf.Clamp(shoulder.DistanceTo(wrist), Abs(upper - lower) + .001f, upper + lower - .0001f);
        float along = (upper * upper + d * d - lower * lower) / (2 * d), round = Sqrt(Max(0, upper * upper - along * along));
        Vector3 pole = elbow.Slide(way), side = outward.Slide(way);
        float slant = side.Length();
        if (round * slant < .004f || pole.LengthSquared() < 1e-8f) return elbow;
        pole = pole.Normalized();
        side /= slant;
        float most = (limit - (shoulder + way * along).Dot(outward)) / (round * slant);
        if (pole.Dot(side) <= most) return elbow;
        most = Mathf.Clamp(most, -.98f, 1);
        // Down and back, where an elbow goes, unless it is already well up.
        var over = way.Cross(side);
        if (over.Dot(rather ?? Vector3.Down) < 0) over = -over;
        if (pole.Dot(over) < -.35f) over = -over;
        return side * most + over * Sqrt(1 - most * most);
    }
}
