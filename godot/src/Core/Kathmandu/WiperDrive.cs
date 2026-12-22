using System;

namespace Everest.Core.Kathmandu;

/// <summary>One linkage and a self-parking motor. A light shower lengthens the rest
/// at the bottom of the glass, never the stroke partway through its travel.</summary>
internal sealed class WiperDrive
{
    internal const float RestAngle = .108f, Throw = 1.325f;
    private float _elapsed, _duration = 1, _delay;
    private bool _moving;
    internal float Phase => _moving ? _elapsed / _duration : 0f;
    internal float Angle => RestAngle + Throw * (.5f - .5f * MathF.Cos(MathF.Tau * Phase));
    internal float SincePark { get; private set; } = 8f;

    internal void Step(float dt, bool powered, float rain)
    {
        if (dt <= 0) return;
        if (!_moving)
        {
            SincePark = MathF.Min(8, SincePark + dt);
            _delay -= dt;
            if (!powered || rain < .05f || _delay > 0) return;
            _moving = true;
            _duration = 1.38f - .49f * rain;
        }
        _elapsed += dt;
        if (_elapsed < _duration) return;
        _elapsed = 0;
        _moving = false;
        SincePark = 0;
        _delay = 2.4f * (1 - rain) * (1 - rain);
    }
}
