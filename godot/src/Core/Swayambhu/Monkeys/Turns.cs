using System.Numerics;
using static System.MathF;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>Turning and easing. Pitch lifts the nose, yaw turns to the left, roll drops the left side.</summary>
public static class Turns
{
    public static Quaternion Euler(float pitch, float yaw, float roll) =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll);

    /// <summary>The turn that brings -z to a direction, with y as near to up as it can be.</summary>
    public static Quaternion Look(Vector3 forward, Vector3 up)
    {
        var z = -Unit(forward, -Vector3.UnitZ);
        var x = Vector3.Cross(up, z);
        x = x.LengthSquared() < 1e-8f ? Unit(Vector3.Cross(Abs(z.Y) < .9f ? Vector3.UnitY : Vector3.UnitX, z), Vector3.UnitX) : Vector3.Normalize(x);
        return Basis(x, Vector3.Cross(z, x), z);
    }

    public static Quaternion Basis(Vector3 x, Vector3 y, Vector3 z) =>
        Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1)));

    public static Vector3 Unit(Vector3 v, Vector3 or) => v.LengthSquared() > 1e-10f ? Vector3.Normalize(v) : or;
    public static Vector3 Of(this Quaternion q, Vector3 v) => Vector3.Transform(v, q);
    public static Vector3 Back(this Quaternion q, Vector3 v) => Vector3.Transform(v, Quaternion.Conjugate(q));
    public static Vector3 Flat(this Vector3 v, Vector3 up) => v - up * Vector3.Dot(v, up);

    public static float Clamp(float v, float a = 0, float b = 1) => v < a ? a : v > b ? b : v;
    public static float Mix(float a, float b, float t) => a + (b - a) * t;
    public static float Ease(float a, float b, float x)
    {
        float t = Clamp((x - a) / (b - a));
        return t * t * (3 - 2 * t);
    }
    /// <summary>How far to go this step towards something reached in about so many seconds.</summary>
    public static float Toward(float dt, float seconds) => 1 - Exp(-dt / Max(1e-4f, seconds));
    /// <summary>The short way round from one angle to another.</summary>
    public static float Round(float from, float to)
    {
        float d = (to - from) % Tau;
        return d > PI ? d - Tau : d < -PI ? d + Tau : d;
    }
    /// <summary>A slow wandering value from -1 to 1, its own for each seed.</summary>
    public static float Drift(float t, float seed) => (Sin(t * 1.0f + seed * 12.9f) + Sin(t * .617f + seed * 7.23f) + Sin(t * 1.713f + seed * 3.71f) * .6f) / 2.6f;
}
