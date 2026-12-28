using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Crowds;

/// <summary>How far an elbow or a hand is pushed out of somebody else. Where the nearer way out of them changes sides it goes
/// over to the other one, but not in a single jump.</summary>
internal struct Aside
{
    private Vector3 _to, _rest;

    internal Vector3 Go(Vector3 to, float dt)
    {
        if (_to.DistanceTo(to) > .03f) _rest += _to - to;
        _to = to;
        _rest *= Exp(-dt * 12);
        if (_rest.LengthSquared() < 1e-6f) _rest = default;
        return to + _rest;
    }
}
