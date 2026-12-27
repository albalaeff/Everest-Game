using static System.MathF;

namespace Everest.Core.Kathmandu;

/// <summary>The wind that comes across the square of the stupa. The flags' shader moves them by the same gusts
/// (shaders/boudha_flag.gdshader), so that what is heard of cloth is what is seen of it.</summary>
internal static class Breeze
{
    /// <summary>How hard it blows at a place in the city, nought to one, at a moment of the flags' clock. Rain weighs cloth down.</summary>
    internal static float Gust(float x, float z, float seconds, float rain)
    {
        float t = seconds * .9f - (x * .082f + z * .038f);
        return (.5f + .25f * Sin(t) + .15f * Sin(t * 2.7f + 1.1f) + .10f * Sin(t * .31f)) * (1 - .45f * rain);
    }
}
