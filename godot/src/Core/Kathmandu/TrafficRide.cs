using System;

namespace Everest.Core.Kathmandu;

/// <summary>Visual suspension and wheel angles for through traffic only. The route
/// controller owns travel and speed. No spring impulses feed back into the car.</summary>
internal sealed class TrafficRide
{
    internal sealed class Wheel(float x, bool front, float radius = .38f, float wheelbase = 2.78f)
    {
        internal float Spin { get; private set; }
        internal float Steer { get; private set; }

        internal void Step(float along, float across, float travel, float turn, float dt)
        {
            if (travel == 0) return;
            float old = Steer;
            if (front && MathF.Abs(travel) >= .001f) Aim(turn / travel, dt);
            // Roll only the signed distance along the tyre. Sideways scrub at
            // a tight corner is not another turn of the tread.
            float mid = (old + Steer) * .5f;
            float rolled = along * MathF.Cos(mid) - across * MathF.Sin(mid);
            Spin = (Spin + rolled / radius) % MathF.Tau;
        }

        private void Aim(float curvature, float dt)
        {
            float lockAngle = MathF.Atan2(wheelbase * curvature, 1 + x * curvature);
            float desired = Math.Clamp(lockAngle, -.56f, .56f);
            float change = (desired - Steer) * (1 - MathF.Exp(-14 * dt));
            Steer += Math.Clamp(change, -2.5f * dt, 2.5f * dt);
        }
    }

    private float _speed, _indicator, _phase;
    internal float TurnSignal => _phase < .36f ? _indicator : 0;
    internal bool Braking { get; private set; }
    internal float Pitch { get; private set; }
    internal float Roll { get; private set; }

    // Left lock is positive yaw, but the left lamps sit on negative X.
    // Hysteresis keeps small corrections from retriggering the first flash.
    internal void Indicate(float steer, float dt)
    {
        float side = MathF.Abs(steer) >= .12f ? -MathF.Sign(steer)
            : MathF.Abs(steer) < .06f ? 0 : _indicator;
        _phase = side == _indicator ? (_phase + dt) % .72f : 0;
        _indicator = side;
    }

    internal void Step(float speed, float turn, float dt)
    {
        if (dt <= 0) return;
        float acceleration = (speed - _speed) / dt;
        float lateral = speed * turn / dt;
        _speed = speed;
        Braking = acceleration < -.5f;
        // #654. With the 2.78 m wheelbase, 1.80 m track and stock 8 m/s² stop,
        // displace either arch by less than 25 mm even under combined loads.
        float blend = 1 - MathF.Exp(-9 * dt);
        Pitch += (Math.Clamp(acceleration * .0012f, -.0096f, .0096f) - Pitch) * blend;
        Roll += (Math.Clamp(-lateral * .0032f, -.012f, .012f) - Roll) * blend;
    }
}
