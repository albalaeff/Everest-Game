using System;

namespace Everest.Core.Kathmandu;

/// <summary>Water available to feet, wheels and rain audio. Read the same fixed
/// texels as street_ground.gdshader, independently of the moving sky.</summary>
internal sealed class PuddleField(CloudNoise noise)
{
    internal float Coverage(float x, float z, float fill)
    {
        if (fill <= .035f) return 0;
        // Broad low areas bend the smaller basins. A finer, rotated sample
        // breaks their banks without repeating a silhouette from tile to tile.
        float u = x / 37, v = z / 37;
        float hollow = (float)noise.Sample(0, u, v);
        float dx = (float)noise.Sample(1, u, v) - .5f;
        float dz = (float)noise.Sample(3, u, v) - .5f;
        float basin = (float)noise.Sample(1, (x + 1.2f * dx) / 17, (z + 1.2f * dz) / 17);
        float edge = (float)noise.Sample(0, .28f * x + .19f * z, .28f * z - .19f * x);
        float depth = .32f * hollow + .47f * basin + .21f * edge;
        float bank = .90f - .25f * fill;
        return Smooth(bank - .07f, bank + .07f, depth) * Smooth(.035f, .45f, fill);
    }

    private static float Smooth(float from, float to, float value)
    {
        float t = Math.Clamp((value - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
