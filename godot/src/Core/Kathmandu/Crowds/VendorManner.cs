using System;

namespace Everest.Core.Kathmandu.Crowds;

internal enum SalesBeat { Sweep, Mark, Detail, DrawIn, Settle, Width }
internal enum SalesRest { Still, Easy, Listen, Lean, Browse }

/// <summary>One seller's habits. Hands draw once per thought, never per frame.
/// Watching the street, even for hours, doesn't consume the next reply.</summary>
internal sealed class VendorManner
{
    internal readonly float Energy, Warmth, Brow, Pace, Tilt, Focus;
    internal readonly int Side;
    internal float Rate { get; private set; }
    internal int Greeting { get; private set; } = -1;
    private readonly SalesBeat[] _beats;
    private readonly int _favourite;
    private int _last = -1, _before = -1;
    private uint _speech, _idle;

    internal VendorManner(float x, float z, int trade)
    {
        // The storefront survives streaming. Neither a rig shared by neighbours
        // nor the order in which their shops appear identifies its owner.
        _speech = unchecked((uint)(int)MathF.Round(x * 100) * 73856093u
            ^ (uint)(int)MathF.Round(z * 100) * 19349663u ^ (uint)trade * 83492791u);
        _idle = _speech ^ 0x93da7b41u;
        float Trait() => Draw(ref _speech);
        Energy = .7f + .3f * Trait();
        Warmth = Trait();
        Brow = 2 * Trait() - 1;
        Focus = Trait();
        Pace = Rate = .89f + .22f * Trait();
        Tilt = (Trait() - .5f) * .115f;
        Side = Trait() < .24f ? 0 : 1;
        _favourite = (int)(3 * Trait());
        Span<SalesBeat> bag = [SalesBeat.Sweep, SalesBeat.Mark, SalesBeat.Detail, SalesBeat.DrawIn, SalesBeat.Settle, SalesBeat.Width];
        _beats = new SalesBeat[Trait() < .5f ? 4 : 5];
        for (int i = 0; i < _beats.Length; i++)
        {
            int pick = i + (int)(Trait() * (bag.Length - i));
            _beats[i] = bag[pick];
            bag[pick] = bag[i];
        }
    }

    private static float Draw(ref uint state)
    {
        state = unchecked(state * 1664525u + 1013904223u);
        return (state >> 8) / 16777216f;
    }

    internal void Greet()
    {
        int next = Draw(ref _speech) < .52f ? _favourite : (int)(3 * Draw(ref _speech));
        Greeting = next == Greeting ? (next + 1 + (int)(2 * Draw(ref _speech))) % 3 : next;
    }

    internal SalesBeat Reply(bool question = false)
    {
        // A familiar beat is more likely to return after two different ones.
        // For a question prefer a small inward invitation to answer.
        int preferred = question ? Array.IndexOf(_beats, SalesBeat.DrawIn) : 0;
        int pick = preferred >= 0 && preferred != _last && preferred != _before && Draw(ref _speech) < .42f
            ? preferred : -1;
        if (pick < 0)
        {
            int choices = _beats.Length - (_last >= 0 ? 1 : 0) - (_before >= 0 ? 1 : 0);
            int skip = (int)(Draw(ref _speech) * choices);
            for (pick = 0; pick < _beats.Length; pick++)
                if (pick != _last && pick != _before && skip-- == 0) break;
        }
        (_before, _last) = (_last, pick);
        Rate = Pace + .12f * (Draw(ref _speech) - .5f);
        return _beats[pick];
    }

    internal SalesRest Rest(bool listening, bool counter, bool open = false)
    {
        float r = Draw(ref _idle);
        if (listening && r < .36f + .31f * Focus) return SalesRest.Listen;
        if (counter && r < .24f + .44f * (1 - Focus)) return SalesRest.Lean;
        if (open && !listening && r < .12f + .18f * Focus) return SalesRest.Browse;
        return Draw(ref _idle) < .34f + .36f * Energy ? SalesRest.Easy : SalesRest.Still;
    }
}
