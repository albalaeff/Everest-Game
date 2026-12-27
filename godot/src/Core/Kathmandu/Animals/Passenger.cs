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
    internal float Shift => (1 - Lie) * MathF.Sin(_time * .88f) + Lie * .54f;
    internal float Watch => (1 - Lie) * (.74f * MathF.Sin(_time * .72f) + .28f * MathF.Sin(_time * 1.43f))
        + Lie * .18f;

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
