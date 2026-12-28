using System;
using Everest.Kathmandu.Asan;
using Godot;

namespace Everest.Kathmandu.Crowds;

// The street and the square use different social clocks. Only the visible response belongs here.
internal static class ConversationBeat
{
    internal static bool Expressive(Clip clip) => clip is Clip.Greet or Clip.Tell or Clip.Explain or Clip.Point;

    // A new turn starts after the previous speaker has begun putting their hand down.
    internal static float Delay(Figure f, float variation) => .23f + .17f * (f.Seed % 1) + .14f * variation;

    internal static bool Strap(Figure f) => f.Look.PassageBack > .2f || f.Look.Cut is 's' or 'e' or 'h';

    // Keep the two-palm greeting at the shrine. Elsewhere some sellers give a brief
    // chin dip or lift one hand. All three start from the same resting pose.
    internal static int Greeting(Figure f) => f.Clip != Clip.Greet || f.CounterHeight <= 0
        ? 0 : ((int)(f.Seed * 71) + f.Greeting) % 3;

    internal static bool Crowded(Figure f) => f.Passer is { Jolt: > .22f } or { Tuck: > .55f };

    // Release to a moving base on interruption. A speaker waiting for the next beat may still make eye contact.
    internal static void Release(Figure f)
    {
        f.Direction = null;
        if (Expressive(f.Clip)) f.Begin(Clip.Stand);
    }

    // The shop entrance, first turn beyond the palace or stupa must be in reach of a natural shoulder turn.
    internal static bool Point(Figure f, Vector3 target)
    {
        if (f.Live is null || f.Hand > 0 || Crowded(f)) return false;
        var to = (target - f.Here) with { Y = 0 };
        var ahead = Vector3.Back.Rotated(Vector3.Up, f.Yaw + (f.Passer?.Swivel ?? 0));
        if (to.LengthSquared() < 1 || to.Normalized().Dot(ahead) < .616f) return false;
        f.Direction = target;
        return true;
    }

    // During a short break in eye contact, look a little below the partner's shoulder, then up again.
    internal static Vector3 Glance(Figure f, Vector3 eyes, float remaining)
    {
        if (remaining >= 0) return eyes;
        float side = f.Seed % 1 < .5f ? -.18f : .18f;
        var down = new Vector3(side, -.32f, 0).Rotated(Vector3.Up, f.Yaw);
        return eyes + down * MathF.Sin(MathF.PI * Math.Clamp(-remaining / .62f, 0, 1));
    }
}
