using System;
using Everest.Core.Ropes;

namespace Everest.Core.Ropework;

/// <summary>
/// A number going after where it's wanted as a critically damped spring goes (#365, today's
/// <c>Sprung</c>): it sets off from still and comes to rest smoothly, as a body bending or turning
/// does, never past where it goes while that stays put, and the same at any frame rate (each step is
/// the spring's own motion over it, not a guess at it). It lags a steady move by twice the spring's
/// time (<see cref="Lag"/>): a caller that knows where it will be wanted can ask for that ahead by so
/// much.
/// </summary>
/// <param name="quick">How quick the spring is, a second; it takes about five times its time,
/// <c>1 / quick</c>, to come to rest.</param>
public sealed class Sprung(double quick)
{
    private double _speed;

    /// <summary>Where it is now.</summary>
    public double Value { get; private set; }

    /// <summary>How far behind a steady move it goes, in seconds.</summary>
    public double Lag => 2 / quick;

    /// <summary>Puts it at <paramref name="value"/> at once, still: where a body is put somewhere, not
    /// moved there (#373).</summary>
    public void Put(double value)
    {
        Value = value;
        _speed = 0;
    }

    /// <summary>Goes <paramref name="seconds"/> after <paramref name="wanted"/>, and says where it got to.</summary>
    public double Go(double wanted, double seconds)
    {
        var off = Value - wanted;
        var kick = _speed + quick * off;
        var fade = JsTrig.Exp(-quick * seconds);
        Value = wanted + (off + kick * seconds) * fade;
        _speed = (_speed - quick * kick * seconds) * fade;
        return Value;
    }
}
