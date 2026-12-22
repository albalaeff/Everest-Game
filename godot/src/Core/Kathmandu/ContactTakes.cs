using System;

namespace Everest.Core.Kathmandu;

/// <summary>One shuffled round of a contact's recordings, kept separately for the
/// listener and the pavement so a passing crowd cannot cause a repeated boot.</summary>
internal sealed class ContactTakes
{
    private readonly int[] _order;
    private int _next, _previous = -1;

    internal ContactTakes(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 2);
        _order = new int[count];
        for (int i = 0; i < count; i++) _order[i] = i;
        _next = count;
    }

    internal int Next(Random random)
    {
        if (_next == _order.Length)
        {
            random.Shuffle(_order);
            if (_order[0] == _previous)
            {
                int other = random.Next(1, _order.Length);
                (_order[0], _order[other]) = (_order[other], _order[0]);
            }
            _next = 0;
        }
        _previous = _order[_next++];
        return _previous;
    }
}
