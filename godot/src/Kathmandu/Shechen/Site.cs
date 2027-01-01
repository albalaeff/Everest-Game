using Godot;
using Everest.Core.Kathmandu;
using static Everest.Core.Kathmandu.ShechenPlan;
using Flat = System.Numerics.Vector2;

namespace Everest.Kathmandu.Shechen;

internal static class Site
{
    internal static readonly float Yaw = Mathf.Atan2(Outward.X, Outward.Y);
    internal static readonly Basis Axes = new(Vector3.Up, Yaw);
    internal static Vector3 World(Flat v) => Streets.Stupa + Streets.P(v.X, v.Y);
    internal static Vector3 Point(float x, float z) => World(At(x,z));
    private static Flat Relative(Vector3 p) => new(p.X - Streets.Stupa.X, p.Z - Streets.Stupa.Z);
    internal static bool Protected(Vector3 p) => p.Z < -660 && ShechenPlan.Protected(Relative(p));
    internal static float Inside(Vector3 p) => p.Z < -660 ? Enclosure(Relative(p)) : 0;
    internal static float PoolScale(Vector3 p) => p.Z < -655 ? Retention(Relative(p)) : 1;
    internal static float Raised(Vector3 p) => p.Z < -628 ? WalkLevel(Relative(p)) : 0;
    internal static float HalfWidth(int i) => i switch { < 5 => 2.15f, < 9 => 2.7f, < 15 => 1.9f, _ => 1.45f };

    internal static bool NearBuilding(Vector3 p, float margin)
    {
        if (p.X < 437 || p.X > 622 || p.Z > -485 || p.Z < -685) return false;
        var at = Relative(p);
        foreach (var plot in Buildings)
            if (Lots.Outside(plot.Site, at.X, at.Y) < margin) return true;
        return false;
    }

    internal static bool OnWay(Vector3 p, float margin)
    {
        if (p.X < 440 || p.X > 640 || p.Z > -470) return false;
        var v = Relative(p);
        for (int i = 1; i < Approach.Length; i++)
        {
            var a = Approach[i - 1];
            var d = Approach[i] - a;
            float t = Mathf.Clamp(Flat.Dot(v - a, d) / d.LengthSquared(), 0, 1);
            if (Flat.Distance(v, a + d * t) < HalfWidth(i) + margin) return true;
        }
        return false;
    }
}
