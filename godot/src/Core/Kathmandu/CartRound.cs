using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu;

/// <summary>What a cart man does, in the order he does it at one stall.</summary>
internal enum CartStep
{
    /// <summary>Between the shafts, on the way to a stall or out of the market.</summary>
    Pull,
    /// <summary>The shafts go down on their props, and he steps out from between them.</summary>
    Park, StepOut,
    /// <summary>A crate at a time: to the cart, up, over to the stall, down.</summary>
    ToLoad, Lift, Carry, SetDown,
    /// <summary>A breath, and a hand across the brow.</summary>
    Rest,
    /// <summary>The stall's empties go back on the cart.</summary>
    ToEmpties, PickUp, CarryBack, Stow,
    /// <summary>Back in between the shafts, and up with them.</summary>
    ToShafts, BackIn, TakeUp
}

internal enum Crate { None, Full, Empty }

/// <summary>A place on the deck: left (0) or right (1) of the middle, along it from the front, and how high.</summary>
internal readonly record struct Berth(int Side, int Column, int Layer);

/// <summary>What stands where on a handcart. Nothing is taken from under anything, or put on nothing.</summary>
internal sealed class CartLoad
{
    internal const int Sides = 2, Columns = 3, Layers = 2, Berths = Sides * Columns * Layers;
    private readonly Crate[] _on = new Crate[Berths];

    internal static int Index(Berth b) => (b.Side * Columns + b.Column) * Layers + b.Layer;
    internal static Berth At(int index) => new(index / (Columns * Layers), index / Layers % Columns, index % Layers);

    internal Crate this[Berth b] => _on[Index(b)];

    internal int Count(Crate what)
    {
        int n = 0;
        foreach (var c in _on) if (c == what) n++;
        return n;
    }

    /// <summary>A morning's load: the bottom full, and <paramref name="top"/> more on it from the front.</summary>
    internal void Fill(int top)
    {
        for (int i = 0; i < Berths; i++)
        {
            var b = At(i);
            _on[i] = b.Layer == 0 || b.Column * Sides + b.Side < top ? Crate.Full : Crate.None;
        }
    }

    /// <summary>The next full crate to come down on one side: the upper ones first.</summary>
    internal Berth? Next(int side)
    {
        for (int layer = Layers - 1; layer >= 0; layer--)
            for (int column = 0; column < Columns; column++)
            {
                var b = new Berth(side, column, layer);
                if (this[b] == Crate.Full && (layer == Layers - 1 || this[b with { Layer = layer + 1 }] == Crate.None)) return b;
            }
        return null;
    }

    /// <summary>How many full crates can come down on one side, one after another.</summary>
    internal int Ready(int side)
    {
        int n = 0;
        for (int column = 0; column < Columns; column++)
            for (int layer = Layers - 1; layer >= 0; layer--)
            {
                var what = this[new(side, column, layer)];
                if (what == Crate.Empty) break;
                if (what == Crate.Full) n++;
            }
        return n;
    }

    /// <summary>Where empties go on one side: as low as there is room.</summary>
    internal Berth? Room(int side)
    {
        for (int layer = 0; layer < Layers; layer++)
            for (int column = Columns - 1; column >= 0; column--)
            {
                var b = new Berth(side, column, layer);
                if (this[b] == Crate.None && (layer == 0 || this[b with { Layer = layer - 1 }] != Crate.None)) return b;
            }
        return null;
    }

    internal void Take(Berth b)
    {
        if (this[b] == Crate.None || b.Layer < Layers - 1 && this[b with { Layer = b.Layer + 1 }] != Crate.None)
            throw new InvalidOperationException($"nothing to take at {b}");
        _on[Index(b)] = Crate.None;
    }

    internal void Put(Berth b, Crate what)
    {
        if (this[b] != Crate.None || b.Layer > 0 && this[b with { Layer = b.Layer - 1 }] == Crate.None)
            throw new InvalidOperationException($"no room at {b}");
        _on[Index(b)] = what;
    }
}

/// <summary>One cart man's round of the market: he comes in laden, takes crates off at the stalls that want them,
/// carries their empties back to the cart, and goes out light. Sold out, he goes round for the empties alone. Says only what comes next. When each step is
/// done, how long it takes and where it happens is the crowd's business.</summary>
internal sealed class CartRound
{
    /// <summary>As many crates as a stall takes at once, one on another.</summary>
    internal const int Stack = 3;

    internal readonly CartLoad Load = new();
    internal CartStep Step { get; private set; } = CartStep.Pull;
    /// <summary>The side of the cart he is working at, and the berth he's lifting from or setting down on.</summary>
    internal int Side { get; private set; }
    internal Berth Berth { get; private set; }
    internal Crate Hands { get; private set; }
    /// <summary>Full crates still to come down here, and whether empties wait to go back.</summary>
    internal int Due { get; private set; }
    internal bool Returns { get; private set; }
    internal int Stops { get; private set; }

    internal void Begin(int top)
    {
        Load.Fill(top);
        (Step, Hands, Due, Returns, Stops) = (CartStep.Pull, Crate.None, 0, false, 0);
    }

    /// <summary>At a stall on the cart's <paramref name="side"/> that has <paramref name="standing"/> full crates already.
    /// With nothing it wants he still takes its empties. False if there is nothing to do.</summary>
    internal bool Arrive(int side, int standing, bool empties)
    {
        if (Step != CartStep.Pull) throw new InvalidOperationException($"arrived while at {Step}");
        // What's left on the far side is worth a few steps round.
        if (Load.Ready(side) == 0 && Load.Ready(1 - side) > 0) side = 1 - side;
        Due = Math.Clamp(Stack - standing, 0, Load.Ready(side));
        if (Due == 0)
        {
            if (Load.Room(side) is null) side = 1 - side;
            if (!empties || Load.Room(side) is null) return false;
        }
        (Step, Side, Returns) = (CartStep.Park, side, empties);
        Stops++;
        return true;
    }

    /// <summary>The step he was at is done. What is next?</summary>
    internal CartStep Next()
    {
        switch (Step)
        {
            case CartStep.Park: Step = CartStep.StepOut; break;
            case CartStep.StepOut:
                if (Due > 0) Fetch();
                else Step = CartStep.ToEmpties;
                break;
            case CartStep.ToLoad: Step = CartStep.Lift; break;
            case CartStep.Lift:
                Load.Take(Berth);
                (Step, Hands) = (CartStep.Carry, Crate.Full);
                break;
            case CartStep.Carry: Step = CartStep.SetDown; break;
            case CartStep.SetDown:
                (Hands, Due) = (Crate.None, Due - 1);
                if (Due > 0) Fetch();
                else Step = CartStep.Rest;
                break;
            case CartStep.Rest: Step = Returns && Load.Room(Side) is not null ? CartStep.ToEmpties : CartStep.ToShafts; break;
            case CartStep.ToEmpties: Step = CartStep.PickUp; break;
            case CartStep.PickUp:
                (Step, Hands, Returns, Berth) = (CartStep.CarryBack, Crate.Empty, false, Load.Room(Side)!.Value);
                break;
            case CartStep.CarryBack: Step = CartStep.Stow; break;
            case CartStep.Stow:
                Load.Put(Berth, Hands);
                (Step, Hands) = (CartStep.ToShafts, Crate.None);
                break;
            case CartStep.ToShafts: Step = CartStep.BackIn; break;
            case CartStep.BackIn: Step = CartStep.TakeUp; break;
            case CartStep.TakeUp: Step = CartStep.Pull; break;
        }
        return Step;

        void Fetch() => (Step, Berth) = (CartStep.ToLoad, Load.Next(Side)!.Value);
    }
}

/// <summary>The way on foot round something long and narrow, such as a cart: straight if it isn't in between,
/// else by one or two of its corners. X runs across the thing and Y along it.</summary>
internal static class Rounding
{
    /// <summary>The corners to pass, nearest first. The thing reaches from <paramref name="low"/> to <paramref name="high"/>.
    /// Corners are taken <paramref name="wide"/> metres off, and no leg comes nearer than <paramref name="near"/>.</summary>
    internal static List<Vector2> Legs(Vector2 from, Vector2 to, Vector2 low, Vector2 high, float wide, float near)
    {
        Vector2 a = low - new Vector2(near), b = high + new Vector2(near), c = low - new Vector2(wide), d = high + new Vector2(wide);
        // In order round it, so that neighbours are one side apart.
        Vector2[] corner = [c, new(d.X, c.Y), d, new(c.X, d.Y)];
        List<Vector2> best = [];
        if (!Crosses(from, to, a, b)) return best;
        float least = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            if (Crosses(from, corner[i], a, b)) continue;
            if (!Crosses(corner[i], to, a, b)) Offer(Vector2.Distance(from, corner[i]) + Vector2.Distance(corner[i], to), [corner[i]]);
            for (int step = 1; step <= 3; step += 2)
            {
                var next = corner[(i + step) % 4];
                if (!Crosses(next, to, a, b)) Offer(Vector2.Distance(from, corner[i]) + Vector2.Distance(corner[i], next) + Vector2.Distance(next, to), [corner[i], next]);
            }
        }
        return best;

        void Offer(float length, List<Vector2> legs) { if (length < least) (least, best) = (length, legs); }
    }

    // Does the leg from p to q run through the inside of the box?
    private static bool Crosses(Vector2 p, Vector2 q, Vector2 low, Vector2 high)
    {
        float enter = 0, leave = 1;
        for (int k = 0; k < 2; k++)
        {
            float s = k == 0 ? p.X : p.Y, way = (k == 0 ? q.X : q.Y) - s, a = k == 0 ? low.X : low.Y, b = k == 0 ? high.X : high.Y;
            if (MathF.Abs(way) < 1e-6f)
            {
                if (s <= a || s >= b) return false;
                continue;
            }
            float t0 = (a - s) / way, t1 = (b - s) / way;
            (enter, leave) = (MathF.Max(enter, MathF.Min(t0, t1)), MathF.Min(leave, MathF.Max(t0, t1)));
        }
        return leave - enter > 1e-5f;
    }
}
