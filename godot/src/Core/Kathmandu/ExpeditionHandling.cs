using System;

namespace Everest.Core.Kathmandu;

internal static class ExpeditionHandling
{
    internal const float OffRoadGrip = .57f;

    // The dry road stays at its original limit. A wet road retains more purchase
    // than a loose shoulder and never qualifies for the off-road handbrake boost.
    internal static float PavedGrip(float rain) => .94f - .18f * Math.Clamp(rain, 0f, 1f);

    // #606, 2026-12-21. Fitted to the stock 6/14/22 m/s steering runs on 0120e00.
    // Keep the parking lock. At road speed spread the smaller steering range
    // over at least 1/6 s from centre, with quicker unwinding for a correction.
    internal static float Steer(float current, int turn, float speed, float dt)
    {
        float road = MathF.Max(0, speed - 3);
        float blend = road * road / (100 + road * road);
        float angle = .586f / (1 + (.0078f + .015f * blend) * speed * speed);
        float wind = MathF.Min(1.34f, angle * 6);
        float unwind = MathF.Min(2.45f, angle * 10);
        float rate = turn == 0 || turn * current < 0 ? unwind : wind;
        float step = dt * rate;
        return current + Math.Clamp(turn * angle - current, -step, step);
    }

    // Keep straight braking unchanged over uneven ground. As lock builds,
    // taper the rear request to the contact load so an unloading tyre keeps
    // cornering authority. Tyre.Forces still shares one circle (4800 N per pedal).
    internal static float ServiceBrake(bool rear, float load, float grip, float steer)
    {
        if (!rear) return 1;
        float available = MathF.Min(.71f, grip * load / 4800);
        float corner = Math.Clamp(MathF.Abs(steer) / .06f, 0, 1);
        return .71f + (available - .71f) * corner;
    }

    // Space still brakes on every surface. Only a moving, steered low-grip
    // turn can request extra breakaway. Fade in over 3–7 m/s and the first
    // 0.16 rad of lock, fitted to the 14 m/s, 0.75 s handbrake turn (#606).
    internal static float RearGrip(float grip, float speed, float steer)
    {
        if (grip != OffRoadGrip) return grip;
        float rolling = Math.Clamp((speed - 3) / 4, 0, 1);
        float turning = Math.Clamp(MathF.Abs(steer) / .16f, 0, 1);
        return grip * (1 - .13f * rolling * turning);
    }
}
