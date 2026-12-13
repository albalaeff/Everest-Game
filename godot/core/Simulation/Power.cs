using System.Globalization;

namespace Everest.Simulation;

/// <summary>
/// A number raised to a fixed power from 0 up to 1 (#272), from square roots and products alone:
/// the power's binary digits pick which of the number's square root, fourth root, eighth root and
/// so on to multiply together. So it gives the same digits in every game, where <c>Math.Pow</c>
/// may not (docs/conventions/simulation-core.md → The same result everywhere). It keeps the power's
/// first sixteen binary digits, so the power it raises to is off by less than 2^-16: a few parts
/// in a hundred thousand of the result, for the winds a climber meets. The wind chill's 0.16 is
/// the power it was made for.
/// </summary>
public sealed class Power
{
    private const int Digits = 16;

    /// <summary>Whether each of the power's binary digits after the point is a one, the first first.</summary>
    private readonly bool[] _digits;

    public Power(double power)
    {
        if (!(power >= 0 && power <= 1))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"A power from 0 to 1 is raised to with roots, not {power}"));
        }
        Exponent = power;
        _digits = new bool[Digits];
        var left = power;
        for (var digit = 0; digit < Digits; digit += 1)
        {
            // Doubling a number is exact, so its digits come out the same everywhere.
            left *= 2;
            var one = left >= 1;
            _digits[digit] = one;
            if (one)
            {
                left -= 1;
            }
        }
    }

    /// <summary>The power it raises to.</summary>
    public double Exponent { get; }

    /// <summary><paramref name="value"/> raised to the power: none of nought, and all of it at a power of 1.</summary>
    public double Of(double value)
    {
        if (!(value >= 0))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"Only a number from nought up has a root, not {value}"));
        }
        if (Exponent == 1)
        {
            return value;
        }
        var root = value;
        var raised = 1.0;
        foreach (var one in _digits)
        {
            root = Math.Sqrt(root);
            if (one)
            {
                raised *= root;
            }
        }
        return raised;
    }
}
