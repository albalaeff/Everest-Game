using System;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>Rudi's ride in elapsed play seconds. Each nap lasts a minute or two.
/// Opening the door wakes him independently of how much of the nap is left.</summary>
internal sealed class Passenger
{
    private readonly Random _timing = new(741);
    private float _time, _settle = 19, _up = 113, _rest;
    internal float Lie => Ease(_rest);
    internal float Asleep => Ease((_rest - .66f) * 3);
    // Start each wake-up looking straight ahead. The next look starts
    // after the paws are under him, including when the nap ends early.
    private float Alert => _time < _up ? _time : 0;

    internal float Watch
    {
        get
        {
            // Follow something past the side window, check the driver,
            // then look out along the road. Pause between changes of gaze.
            float t = Alert % 17.8f;
            float window = Turns.Hump(.3f, 1.2f, 3.7f, 4.6f, t);
            float driver = Turns.Hump(5.3f, 6.1f, 8.2f, 9.4f, t);
            float road = Turns.Hump(11, 12.4f, 14.6f, 16.8f, t);
            return (1 - Lie) * ((.60f + .09f * t) * window - .85f * driver
                + .39f * road + .054f * MathF.Sin(1.45f * Alert));
        }
    }

    internal float Shift => -.58f * Watch + (1 - Lie) * .34f * MathF.Sin(.88f * Alert);

    internal void Step(float dt, bool riding)
    {
        if (!riding) _time = 0;
        else if ((_time += dt) >= _up + 2)
        {
            _time = 0;
            _settle = _timing.Next(12, 37);
            _up = _settle + _timing.Next(68, 147);
        }
        bool down = _time >= _settle && _time < _up;
        _rest = Math.Clamp(_rest + (down ? dt / 2.2f : riding ? -dt / 1.6f : -dt / .82f), 0, 1);
    }

    private static float Ease(float x)
    {
        float t = Math.Clamp(x, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
