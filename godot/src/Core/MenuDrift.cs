using System;
using System.Numerics;

namespace Everest.Core;

/// <summary>
/// How the main menu looks at the mountain (#406): the eyes drift slowly from one spot to another
/// and back, eased at each end, and so does the point they look at, as from a helicopter holding
/// over Base Camp at dawn. In the world's metres: -z up the valley, y up.
/// </summary>
public sealed class MenuDrift
{
    /// <summary>Where the eyes are, and the point they look at.</summary>
    public readonly record struct Shot(Vector3 Eyes, Vector3 Target);

    private readonly Shot _from;
    private readonly Shot _to;

    /// <param name="seconds">How long the drift takes one way.</param>
    public MenuDrift(Shot from, Shot to, double seconds)
    {
        _from = from;
        _to = to;
        Seconds = seconds;
    }

    public double Seconds { get; }

    /// <summary>The shot <paramref name="time"/> seconds after the menu opened.</summary>
    public Shot At(double time)
    {
        var leg = Math.Abs(time) / Seconds;
        var back = (int)Math.Floor(leg) % 2 == 1;
        var share = leg - Math.Floor(leg);
        if (back)
        {
            share = 1 - share;
        }
        // Smootherstep: no jolt where the drift turns.
        var eased = (float)(share * share * share * (share * (share * 6 - 15) + 10));
        return new Shot(Vector3.Lerp(_from.Eyes, _to.Eyes, eased), Vector3.Lerp(_from.Target, _to.Target, eased));
    }
}
