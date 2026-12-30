using System;
using System.Numerics;
using Everest.Core.Kathmandu.Crowds;

namespace Everest.Core.Kathmandu;

/// <summary>One fitted panel on the traveller. The supporting seam follows the solved
/// limb, including a pivot on the spot. All offsets are horizontal world metres.</summary>
internal struct TravellerCloth
{
    private Cloth _strip;
    private Vector2 _last, _speed;
    private bool _ready;
    private float _ease;

    internal readonly Vector2 Fold => _strip.Fold * _ease;
    internal readonly Vector2 Edge => _strip.Tip * _ease;

    internal void Step(float dt, Vector2 travel, Vector2 anchor, Vector2 wind, float wet, bool fitted = false)
    {
        if (dt <= 0) return;
        if (dt > .15f) { this = default; return; }

        // Travel is measured at the physics step. Only differentiate the animated
        // part of the motion, since two draws can share a single foot position.
        Vector2 speed = travel + (_ready ? (anchor - _last) / dt : default);
        _last = anchor;
        _speed = _ready ? Vector2.Lerp(_speed, speed, 1 - MathF.Exp(-28 * dt)) : speed;
        _ready = true;
        _strip.Step(dt, _speed, wind, wet, fitted);
        // Limit the loose 37 mm strip to 10.9 mm at the jacket and 5.2 mm
        // over a limb. Scale both links together, including their velocities.
        _ease = fitted ? .14f : .295f;
    }
}
