using System.Numerics;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>A value that follows another without a jerk and without swinging past it.</summary>
public struct Spring(float value)
{
    public float Value = value, Rate;

    /// <summary>On towards <paramref name="want"/>; most of the way takes some 3 / <paramref name="quick"/> seconds.</summary>
    public float To(float want, float quick, float dt)
    {
        float f = 1 + 2 * dt * quick, pull = dt * quick * quick, share = 1 / (f + dt * pull);
        float value = (f * Value + dt * Rate + dt * pull * want) * share;
        Rate = (Rate + pull * (want - Value)) * share;
        return Value = value;
    }

    public void Set(float value) => (Value, Rate) = (value, 0);

    public static implicit operator float(Spring s) => s.Value;
}

/// <summary>The same for a place.</summary>
public struct Tether(Vector3 value)
{
    public Vector3 Value = value, Rate;

    public Vector3 To(Vector3 want, float quick, float dt)
    {
        float f = 1 + 2 * dt * quick, pull = dt * quick * quick, share = 1 / (f + dt * pull);
        var value = (f * Value + dt * Rate + dt * pull * want) * share;
        Rate = (Rate + pull * (want - Value)) * share;
        return Value = value;
    }

    public void Set(Vector3 value) => (Value, Rate) = (value, Vector3.Zero);
}
