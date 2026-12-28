using System;
using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>Two linked masses on a strip hanging from a moving seam. Offsets are
/// horizontal metres in world axes. A short strip follows the chest and a longer
/// strip follows the hips. Only the free part of a garment samples them.</summary>
internal struct Cloth
{
    internal Vector2 Fold { get; private set; }
    internal Vector2 Tip { get; private set; }

    private Vector2 _first, _last, _speed;
    private bool _ready;

    internal void Step(float dt, Vector2 speed, Vector2 wind, float rain, bool shortCut = false)
    {
        if (dt <= 0) return;
        if (dt > .15f) { this = default; return; }
        // A newly visible walker is already in motion. Don't kick the hem on entry.
        Vector2 change = _ready ? Limit((speed - _speed) / dt, 14) : default;
        _speed = speed;
        _ready = true;
        float stiffness = shortCut ? 1.55f : 1;
        float drag = 1 - .4f * rain;
        Vector2 air = Limit(wind - speed, 2.5f) * (.82f * drag);
        // The restoring force includes gravity on the hanging lengths and the
        // stiffness of the folds. Limit the excursion under a shove or sharp turn.
        int steps = Math.Max(1, (int)MathF.Ceiling(dt * 120));
        float h = dt / steps;
        float damping = MathF.Exp(-(shortCut ? 22 : 16) * h - 6 * rain * h);
        for (int i = 0; i < steps; i++)
        {
            Vector2 link = (Tip - Fold) * (320 * stiffness);
            _first = (_first + h * (link - Fold * (520 * stiffness) + air * .52f - change * .42f)) * damping;
            _last = (_last + h * (-link + air - change * .68f)) * damping;
            Vector2 next = Limit(Fold + h * _first, .015f);
            Vector2 end = next + Limit(Tip + h * _last - next, .022f);
            // Project velocities too so a taut strip can't store up a snap.
            _first = (next - Fold) / h;
            _last = (end - Tip) / h;
            Fold = next;
            Tip = end;
        }
    }

    private static Vector2 Limit(Vector2 v, float length) =>
        v.LengthSquared() <= length * length ? v : v * (length / v.Length());
}
