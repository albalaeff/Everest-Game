using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Crowds;

/// <summary>Elbows kept to one's own side.</summary>
internal static class Elbow
{
    /// <summary>Which way an elbow points from the shoulder so that it goes no further <paramref name="outward"/> than
    /// <paramref name="limit"/>: it swings about the line from the shoulder to the wrist, and only as far as it has to.</summary>
    internal static Vector3 Within(Vector3 shoulder, Vector3 wrist, float upper, float lower, Vector3 elbow, Vector3 outward, float limit)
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
        if (over.Y > 0) over = -over;
        if (pole.Dot(over) < -.35f) over = -over;
        return side * most + over * Sqrt(1 - most * most);
    }
}
