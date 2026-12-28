using Godot;

namespace Everest.Coaching;

/// <summary>Places the coach's off-screen marker on the safe inset around the viewport.</summary>
internal static class CoachMarkEdge
{
    internal static (Vector2 Edge, Vector2 Toward) Place(Rect2 screen, Rect2 inside,
        Vector2 projected, bool behind, Vector2 cameraSide)
    {
        var toward = cameraSide.LengthSquared() < 1e-6f ? Vector2.Down : cameraSide.Normalized();
        var centre = inside.GetCenter();
        var half = inside.Size / 2;
        var reach = Mathf.Min(
            Mathf.Abs(toward.X) < 1e-6f ? float.MaxValue : half.X / Mathf.Abs(toward.X),
            Mathf.Abs(toward.Y) < 1e-6f ? float.MaxValue : half.Y / Mathf.Abs(toward.Y));
        return (centre + toward * reach, toward);
    }
}
