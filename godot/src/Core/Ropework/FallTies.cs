using System;
using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.Ropework;

/// <summary>
/// The cowstails' devices as a falling body is tied to them (#375, today's <c>FallTies</c>, #455):
/// each where its rope has it, but followed no faster than a rope drags a body, so that a device the
/// game puts somewhere else on its rope at once, as a fall's catch is settled, pulls the body after it
/// over a moment and doesn't throw it there in a frame.
/// </summary>
public sealed class FallTies
{
    /// <summary>How fast a device is followed, in m/s: about as fast as a body falls a few metres.</summary>
    public const double Speed = 5;

    private readonly V3[] _at = new V3[2];
    private readonly bool[] _on = new bool[2];
    private readonly List<FallAnchor> _tied = [];
    /// <summary>Where the belay loop was as the body was let go of the devices, if it was.</summary>
    private V3 _belay;
    private bool _fromBelay;

    /// <summary>Lets go of the devices: in the next frame, the body is tied to each where it is, or,
    /// given where the belay loop is, as near it as that device's cowstail reaches, so a device the
    /// rope holds further off pulls the body there over a moment rather than throwing it.</summary>
    public void Loose(V3? belay = null)
    {
        _on[0] = false;
        _on[1] = false;
        _fromBelay = belay is not null;
        if (belay is { } at)
        {
            _belay = at;
        }
    }

    /// <summary>A frame, <paramref name="seconds"/> after the last: what the body is tied to, each
    /// side's device, or none.</summary>
    public IReadOnlyList<FallAnchor> Follow(IReadOnlyList<FallAnchor?> devices, double seconds)
    {
        var most = Speed * Math.Max(seconds, 0);
        _tied.Clear();
        for (var side = 0; side < 2; side++)
        {
            if ((side < devices.Count ? devices[side] : null) is not { } device)
            {
                _on[side] = false;
                continue;
            }
            if (_on[side])
            {
                var off = device.At - _at[side];
                var away = off.Length;
                _at[side] += away > most ? off * (most / away) : off;
            }
            else if (_fromBelay)
            {
                _at[side] = _belay + ClampLength(device.At - _belay, device.Reach);
                _on[side] = true;
            }
            else
            {
                _at[side] = device.At;
                _on[side] = true;
            }
            _tied.Add(new FallAnchor(_at[side], device.Reach));
        }
        _fromBelay = false;
        return _tied;
    }

    /// <summary>A way no longer than <paramref name="most"/>, as three.js clamps one.</summary>
    private static V3 ClampLength(V3 way, double most)
    {
        var length = way.Length;
        return way * (1 / (length == 0 ? 1 : length)) * Math.Max(0, Math.Min(most, length));
    }
}
