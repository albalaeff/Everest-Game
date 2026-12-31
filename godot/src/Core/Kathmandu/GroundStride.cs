using System;
using System.Numerics;

namespace Everest.Core.Kathmandu;

/// <summary>Horizontal intent before the crowd and world sweeps. Use the
/// last resolved velocity so a wall cannot store up a burst of speed.</summary>
internal static class GroundStride
{
    // The hips can face into a forward diagonal. A shuffle or backpedal
    // leaves less room for the recovering leg to pass the other.
    internal static float RunSpeed(float forward) =>
        3.9f + 1.65f * Math.Clamp(forward / .70f, 0, 1) + .9f * Math.Min(0, forward);

    internal static Vector2 Steer(Vector2 velocity, Vector2 wish, float dt)
    {
        if (dt <= 0) return velocity;
        float speed = velocity.Length(), target = wish.Length();
        float budget = 22 * dt;
        if (target < .001f)
        {
            // One stopping step at full pace. The trailing shoe can
            // come home without displacing the controller any further.
            float stop = dt * (22 + 6 * Math.Clamp((speed - 2.55f) / 3, 0, 1));
            return speed <= stop ? default : velocity * (1 - stop / speed);
        }
        if (speed > 3.1f)
        {
            // First absorb incoming momentum over the supporting leg.
            // Allow some steering from the very first tick of a hard cut.
            float cosine = Vector2.Dot(velocity, wish) / (speed * target);
            float cut = Math.Clamp((.45f - cosine) / .55f, 0, 1) * Math.Clamp((speed - 3.1f) / 1.3f, 0, 1);
            wish *= 1 - .72f * cut;
            budget += 5 * dt * cut;
        }
        var delta = wish - velocity;
        float distance = delta.Length();
        return distance <= budget ? wish : velocity + delta * (budget / distance);
    }
}
