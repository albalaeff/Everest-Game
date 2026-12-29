using System;

namespace Everest.Core.Kathmandu;

/// <summary>Only a measured airborne descent ending in support counts. Reject
/// the small discontinuities of a kerb or a position reset after recovery.</summary>
internal sealed class StreetLanding
{
    private float _air, _drop;

    internal bool Advance(float dt, float rise, bool supported)
    {
        if (dt <= 0 || Math.Abs(rise) > dt * 14)
        {
            _air = _drop = 0;
            return false;
        }
        _drop = Math.Max(0, _drop - rise);
        if (!supported)
        {
            _air += dt;
            return false;
        }
        bool landed = _air >= .1f && _drop >= .15f;
        _air = _drop = 0;
        return landed;
    }
}
