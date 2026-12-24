using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>The policeman in the middle of a big junction. He holds one street with a raised palm and waves another
/// on, by who has waited longest and in what numbers, never by a clock.</summary>
internal sealed class Officer
{
    private readonly Crossroad _junction;
    private readonly List<Way> _waved = [];
    private readonly float[] _wait;
    private float _held, _pause;

    /// <summary>From early morning until the evening traffic thins out. Nights, drivers sort it out themselves.</summary>
    internal bool OnDuty { get; private set; } = true;
    /// <summary>Everyone held for a moment while the junction empties.</summary>
    internal bool Holding => _pause > 0;
    internal IReadOnlyList<Way> Waved => _waved;
    /// <summary>The street whose drivers he looks at: the one he is stopping, then the one he calls on.</summary>
    internal Way Watched { get; private set; }
    /// <summary>Seconds since he last changed.</summary>
    internal float Since { get; private set; }

    internal Officer(Crossroad junction)
    {
        _junction = junction;
        _wait = new float[junction.In.Count];
        Watched = junction.In[0];
        _waved.Add(Watched);
    }

    internal bool Lets(Turn turn) => !OnDuty || !Holding && _waved.Contains(turn.From);

    private static float Queue(Way way)
    {
        float sum = 0;
        foreach (var v in way.Riders)
            if (!v.Crossing && v.Pass == null && v.S > way.End - 55 && v.Dwell <= 0) sum += v.Machine.Slight ? .5f : v.Machine.Rank == Rank.Heavy ? 2 : 1;
        return sum;
    }

    // How much a street deserves its turn: by its queue, and by how long that has stood.
    private float Due(Way way)
    {
        float queue = Queue(way), wait = _wait[_junction.In.IndexOf(way)] / 22;
        return queue == 0 ? 0 : (queue + 1) * (1 + wait * wait);
    }

    internal void Step(float dt, bool duty)
    {
        OnDuty = duty;
        if (!duty) return;
        Since += dt;
        for (int i = 0; i < _wait.Length; i++)
            _wait[i] = _waved.Contains(_junction.In[i]) || Queue(_junction.In[i]) == 0 ? 0 : _wait[i] + dt;
        if (_pause > 0)
        {
            _pause -= dt;
            if (_pause <= 0) Call();
            return;
        }
        _held += dt;
        if (_held < 11 && (int)_held != (int)(_held - dt)) Add(_junction.In.Where(w => !_waved.Contains(w)).OrderByDescending(Due));
        float most = 0, going = _waved.Sum(Queue);
        foreach (var way in _junction.In)
            if (!_waved.Contains(way)) most = Math.Max(most, Due(way));
        // A dying stream is cut off soon, a full one gets its turn, and nobody is left for long.
        if (most == 0 || !(_held > 3 && going == 0 || _held > 9 && most > going * 1.4f || _held > 19)) return;
        Watched = _waved.MaxBy(Queue)!;
        _pause = 1.6f;
        Since = 0;
    }

    // The street that has waited longest, and any other whose drivers at the line would keep out of its way.
    private void Call()
    {
        var rest = _junction.In.Where(w => !_waved.Contains(w)).OrderByDescending(Due).Concat(_waved.OrderByDescending(Queue)).ToList();
        _waved.Clear();
        _waved.Add(rest[0]);
        Watched = rest[0];
        Add(rest);
        _held = Since = 0;
    }

    private void Add(IEnumerable<Way> ways)
    {
        var asking = _junction.Asking;
        foreach (var way in ways.ToList())
            if (!_waved.Contains(way) && asking.Exists(v => v.Way == way)
                && asking.TrueForAll(v => v.Way != way || !_junction.Passes.Exists(p => p.Zones.Meets(v.Request!.Zones)) && !asking.Exists(o => _waved.Contains(o.Way) && v.Request!.Zones.Meets(o.Request!.Zones)))) _waved.Add(way);
    }
}
