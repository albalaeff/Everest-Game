using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Devices;

/// <summary>What a cap did this frame: came down, came up after a short press, or was held long
/// enough for what it does when held.</summary>
public enum CapPress
{
    Down,
    Up,
    Long,
}

/// <summary>
/// A device's caps under the thumb (#486, today's <c>DeviceFace</c> presses, #284): which came down
/// this frame, which came up after a short press, and which have been held for their long press, as an
/// SOS is, or a meter's ◐ to switch it off. A cap whose long press is done does nothing more as it
/// comes up. One long press at a time, as a thumb holds one cap.
/// </summary>
public sealed class CapPresses
{
    private readonly Dictionary<string, double> _longs;
    private readonly HashSet<string> _held = [];
    private (string Cap, double Seconds)? _holding;
    private string? _done;

    /// <summary>Caps that do something when held, and for how many seconds.</summary>
    public CapPresses(IReadOnlyDictionary<string, double>? longs = null)
    {
        _longs = longs?.ToDictionary(pair => pair.Key, pair => pair.Value) ?? [];
    }

    /// <summary>The cap held for its long press, and the share of it held so far.</summary>
    public (string Cap, double Share)? Holding => _holding is { } holding ? (holding.Cap, holding.Seconds / _longs[holding.Cap]) : null;

    /// <summary>Forgets an interrupted press without reporting it as released.</summary>
    public void Cancel()
    {
        _held.Clear();
        _holding = null;
        _done = null;
    }

    /// <summary>What the caps did this frame, <paramref name="seconds"/> after the last, held down as
    /// <paramref name="down"/> says. Losing readiness cancels without sending a release.</summary>
    public IReadOnlyList<(string Cap, CapPress Press)> Step(IReadOnlySet<string> down, double seconds, bool ready = true)
    {
        if (!ready)
        {
            Cancel();
            return [];
        }
        var presses = new List<(string Cap, CapPress Press)>();
        foreach (var cap in down.Where(cap => !_held.Contains(cap)).Order())
        {
            _held.Add(cap);
            presses.Add((cap, CapPress.Down));
            if (_holding is null && _longs.ContainsKey(cap))
            {
                _holding = (cap, 0);
                _done = null;
            }
        }
        foreach (var cap in _held.Where(cap => !down.Contains(cap)).Order().ToList())
        {
            _held.Remove(cap);
            if (_holding?.Cap == cap)
            {
                _holding = null;
            }
            if (_done == cap)
            {
                _done = null;
                continue;
            }
            presses.Add((cap, CapPress.Up));
        }
        if (_holding is { } holding)
        {
            var held = holding.Seconds + seconds;
            if (held >= _longs[holding.Cap])
            {
                _holding = null;
                _done = holding.Cap;
                presses.Add((holding.Cap, CapPress.Long));
            }
            else
            {
                _holding = (holding.Cap, held);
            }
        }
        return presses;
    }
}
