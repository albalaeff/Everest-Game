using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>A junction's floor cut into half-metre squares.</summary>
internal sealed class Floor(Vector2 middle, float reach)
{
    internal const float Cell = .5f;
    internal readonly int Side = (int)MathF.Ceiling(reach * 2 / Cell);
    internal readonly Vector2 Corner = middle - new Vector2(reach);
    private readonly int[] _last = new int[(int)MathF.Ceiling(reach * 2 / Cell) * (int)MathF.Ceiling(reach * 2 / Cell)];
    private readonly int[] _first = new int[(int)MathF.Ceiling(reach * 2 / Cell) * (int)MathF.Ceiling(reach * 2 / Cell)];
    private readonly List<int> _touched = [];

    internal Vector2 At(int cell) => Corner + new Vector2(cell % Side + .5f, cell / Side + .5f) * Cell;

    /// <summary>Count the squares a footprint covers as taken until its nth step.</summary>
    internal void Stamp(Footprint box, float margin, int step)
    {
        float reach = box.Reach + margin;
        int x0 = Math.Max(0, (int)((box.Middle.X - reach - Corner.X) / Cell)), x1 = Math.Min(Side - 1, (int)((box.Middle.X + reach - Corner.X) / Cell));
        int y0 = Math.Max(0, (int)((box.Middle.Y - reach - Corner.Y) / Cell)), y1 = Math.Min(Side - 1, (int)((box.Middle.Y + reach - Corner.Y) / Cell));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int cell = y * Side + x;
                if (_last[cell] == step + 1 || !box.Holds(At(cell), margin)) continue;
                if (_last[cell] == 0)
                {
                    _touched.Add(cell);
                    _first[cell] = step;
                }
                _last[cell] = step + 1;
            }
    }

    /// <summary>Whether a footprint stands on any of these squares, besides those under another one.</summary>
    internal bool Under(Zones zones, Footprint box, float margin, Footprint? besides = null)
    {
        float reach = box.Reach + margin;
        for (float y = box.Middle.Y - reach; y <= box.Middle.Y + reach; y += Cell)
            for (float x = box.Middle.X - reach; x <= box.Middle.X + reach; x += Cell)
            {
                int i = (int)MathF.Floor((x - Corner.X) / Cell), j = (int)MathF.Floor((y - Corner.Y) / Cell);
                if (i < 0 || j < 0 || i >= Side || j >= Side) continue;
                int cell = j * Side + i;
                if (zones.Has(cell) && box.Holds(At(cell), margin) && besides?.Holds(At(cell), .4f) != true) return true;
            }
        return false;
    }

    /// <summary>Take what has been stamped, as zones let go of in the order of their last step.</summary>
    internal Zones Take()
    {
        var order = _touched.ToArray();
        var steps = Array.ConvertAll(order, cell => _last[cell] - 1);
        Array.Sort(steps, order);
        var first = Array.ConvertAll(order, cell => _first[cell]);
        foreach (int cell in order) _last[cell] = 0;
        _touched.Clear();
        return new Zones(Side * Side, order, first, steps);
    }
}

/// <summary>The squares of a junction one vehicle has to itself from before it goes in until its tail has left each.</summary>
internal sealed class Zones
{
    private readonly ulong[] _bits;
    private readonly int[] _order, _first, _steps;
    private int _freed;

    internal Zones(int cells, int[] order, int[] first, int[] steps)
    {
        _bits = new ulong[(cells + 63) / 64];
        (_order, _first, _steps) = (order, first, steps);
        foreach (int cell in order) _bits[cell >> 6] |= 1ul << cell;
    }

    internal IEnumerable<int> Held => new ArraySegment<int>(_order, _freed, _order.Length - _freed);
    internal bool Empty => _freed == _order.Length;

    internal bool Meets(Zones other)
    {
        for (int i = 0; i < _bits.Length; i++)
            if ((_bits[i] & other._bits[i]) != 0) return true;
        return false;
    }

    /// <summary>The first step that would set a wheel on a square somebody else still has.</summary>
    internal int Until(Zones other)
    {
        int least = int.MaxValue;
        for (int i = _freed; i < _order.Length; i++)
            if (_first[i] < least && other.Has(_order[i])) least = _first[i];
        return least;
    }

    internal bool Has(int cell) => (_bits[cell >> 6] >> cell & 1) != 0;

    /// <summary>Let go of everything only needed before this step.</summary>
    internal void Free(int step)
    {
        for (; _freed < _order.Length && _steps[_freed] < step; _freed++) _bits[_order[_freed] >> 6] &= ~(1ul << _order[_freed]);
    }
}
