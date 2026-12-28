using Godot;

namespace Everest.Coaching;

/// <summary>Places the coach's off-screen marker on the safe inset around the viewport.</summary>
internal static class CoachMarkEdge
{
    internal static (Vector2 Edge, Vector2 Toward) Place(Rect2 screen, Rect2 inside,
        Vector2 projected, bool behind, Vector2 cameraSide)
    {
        // A visible target and its edge marker belong to the same screen ray.
        var viewportCentre = screen.GetCenter();
        var projectedRay = projected - viewportCentre;
        bool onScreenRay = !behind && Usable(projectedRay);
        var centre = onScreenRay ? viewportCentre : inside.GetCenter();
        var ray = onScreenRay ? projectedRay : cameraSide;
        var toward = Usable(ray)
            ? (ray / Mathf.Max(Mathf.Abs(ray.X), Mathf.Abs(ray.Y))).Normalized()
            : Vector2.Down;
        var x = toward.X < 0 ? inside.Position.X : inside.End.X;
        var y = toward.Y < 0 ? inside.Position.Y : inside.End.Y;
        var reach = Mathf.Min(
            Mathf.Abs(toward.X) < 1e-6f ? float.MaxValue : (x - centre.X) / toward.X,
            Mathf.Abs(toward.Y) < 1e-6f ? float.MaxValue : (y - centre.Y) / toward.Y);
        return (centre + toward * reach, toward);
    }

    private static bool Usable(Vector2 ray) =>
        float.IsFinite(ray.X) && float.IsFinite(ray.Y) && ray.LengthSquared() >= 1e-6f;
}
