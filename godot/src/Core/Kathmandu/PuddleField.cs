using System;

namespace Everest.Core.Kathmandu;

internal sealed class PuddleField
{
    internal float Coverage(float x, float z, float fill)
    {
        float a = MathF.Sin(x * 1.69f + MathF.Sin(z * .87f)) * MathF.Cos(z * 1.31f - x * .54f);
        float b = MathF.Sin(3.5f*x + 2.3f*z) * MathF.Sin(-2.3f*x + 4.1f*z);
        return Smooth(.54f, .83f, .48f + .39f*a + .15f*b) * Smooth(.035f, .82f, fill);
    }

    private static float Smooth(float from, float to, float value)
    {
        float t = Math.Clamp((value - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
