using System;

namespace Everest.Core.Kathmandu;

/// <summary>Accumulate the fraction of a step actually travelled in contact with
/// the street. The camera's separate sway is much faster than the footfalls.</summary>
internal sealed class StreetStride
{
    private float _phase = .55f;

    internal bool Advance(float metres, float dt, bool grounded)
    {
        if (dt <= 0) return false;
        float speed = metres / dt;
        if (!grounded || speed is < .12f or > 8)
        {
            _phase = .55f;
            return false;
        }
        // At the city's brisk 2.55 m/s walk and 5.55 m/s run, about 2.3 and
        // 3.2 steps per second. Shorten the stride when inching around a shop.
        float length = Math.Clamp(.55f + .215f * speed, .55f, 1.74f);
        _phase += metres / length;
        if (_phase < 1) return false;
        _phase -= 1;
        return true;
    }
}
