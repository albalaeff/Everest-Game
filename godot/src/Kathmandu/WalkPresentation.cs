using Godot;

namespace Everest.Kathmandu;

internal readonly record struct WalkPose(Vector3 Feet, float Phase, float Stride)
{
    internal Vector3 Eye => Feet + Vector3.Up * (1.63f + .006f * Stride * Mathf.Sin(Phase));
    internal bool SamePlanarPosition(WalkPose other) => Feet.X == other.Feet.X && Feet.Z == other.Feet.Z;
}

/// <summary>One accepted MoveAndSlide interval. Draw the traveler and eyes from the same sample.</summary>
internal sealed class WalkPresentation
{
    private WalkPose _from, _to;
    private bool _starting;

    internal void Reset()
    {
        _from = _to = default;
        _starting = false;
    }

    internal void Accept(WalkPose from, WalkPose to)
    {
        _starting = _to == from && _from.SamePlanarPosition(from) && !from.SamePlanarPosition(to);
        _from = from;
        _to = to;
    }

    internal WalkPose Sample(WalkPose actual, double fraction)
    {
        // A reset or an out-of-band placement has no continuous interval to draw.
        if (actual != _to || _from == _to) return actual;
        float t = Mathf.Clamp((float)fraction, 0, 1);
        // At locked 60 Hz the fraction can stay zero. Show half the first accepted
        // stride immediately, then finish it continuously without predicting motion.
        if (_starting) t = .5f + .5f * t;
        return new(_from.Feet.Lerp(_to.Feet, t), Mathf.Lerp(_from.Phase, _to.Phase, t),
            Mathf.Lerp(_from.Stride, _to.Stride, t));
    }
}
