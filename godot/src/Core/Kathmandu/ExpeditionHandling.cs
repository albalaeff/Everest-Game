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
        // A correction may pass through neutral partway through a tick.
        // Only spend the fast return rate on the old side of the rack.
        if (turn * current < 0)
        {
            float toCentre = MathF.Abs(current) / unwind;
            if (dt < toCentre) return current + turn * unwind * dt;
            dt -= toCentre;
            current = 0;
        }
        float step = dt * (turn == 0 ? unwind : wind);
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

    private const float MaxLoss = .13f;

    // Space still brakes on every surface. Only a moving, steered low-grip
    // turn can request extra breakaway. Fade in over 3–7 m/s and the first
    // 0.16 rad of lock, fitted to the 14 m/s, 0.75 s handbrake turn (#606).
    internal static float RearGrip(float grip, float speed, float steer)
    {
        if (grip != OffRoadGrip) return grip;
        float rolling = Math.Clamp((speed - 3) / 4, 0, 1);
        float turning = Math.Clamp(MathF.Abs(steer) / .16f, 0, 1);
        return grip * (1 - MaxLoss * rolling * turning);
    }

    // #606, 2026-12-29. Let a tap use less of the 13% allowance than a hold.
    // Match the 1/6 s steering build at road speed. Only limit the onset:
    // release, straightening and better ground restore grip without a delay.
    internal struct RearSlip
    {
        private float _loss;

        internal float Apply(float grip, bool eligible, float speed, float steer, float dt)
        {
            float target = eligible ? 1 - RearGrip(OffRoadGrip, speed, steer) / OffRoadGrip : 0;
            _loss = MathF.Min(target, _loss + 6 * MaxLoss * dt);
            return grip * (1 - _loss);
        }
    }
}
