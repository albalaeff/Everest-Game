namespace Everest.Core.Sound;

/// <summary>
/// Today's game's only chance, `src/simulation/seeded-random.ts`, for the sounds' own draws (#404):
/// xoshiro128**, its four words filled by SplitMix32's mixing, all in 32-bit integers, so a seed
/// draws the same numbers in C# as in the browser. The core's port (#399) has the same generator,
/// `godot/core/Simulation/SeededRandom.cs`; this copy is for the sounds while `src/Core` and its
/// tests build without the core, and goes when the game's code moves onto it.
/// </summary>
public sealed class SeededRandom
{
    private const double Words = 4294967296.0;

    private uint _a;
    private uint _b;
    private uint _c;
    private uint _d;

    private SeededRandom(uint a, uint b, uint c, uint d)
    {
        (_a, _b, _c, _d) = (a, b, c, d);
    }

    /// <summary>The generator a seed starts, as today's `SeededRandom.fromSeed` does: only the
    /// seed's low 32 bits count.</summary>
    public static SeededRandom FromSeed(long seed) =>
        new(Spread(seed, 1), Spread(seed, 2), Spread(seed, 3), Spread(seed, 4));

    /// <summary>The generator in a state of four words, as today's `SeededRandom.restore`.</summary>
    public static SeededRandom Restore(uint a, uint b, uint c, uint d) => new(a, b, c, d);

    /// <summary>A raw draw: a whole number from 0 up to 2^32 − 1.</summary>
    public uint Word()
    {
        var word = unchecked(Rotated(_b * 5, 7) * 9);
        var shifted = _b << 9;
        _c ^= _a;
        _d ^= _b;
        _b ^= _c;
        _a ^= _d;
        _c ^= shifted;
        _d = Rotated(_d, 11);
        return word;
    }

    /// <summary>A fraction from 0 up to, and not including, 1.</summary>
    public double Fraction() => Word() / Words;

    /// <summary>Whether something of this probability happens.</summary>
    public bool Chance(double probability) => Fraction() < probability;

    /// <summary>A whole number from <paramref name="low"/> to <paramref name="high"/>, both included.</summary>
    public int Between(int low, int high) => low + (int)System.Math.Floor(Fraction() * (high - low + 1));

    private static uint Spread(long seed, int index)
    {
        var word = unchecked((uint)seed + (uint)index * 0x9E3779B9u);
        var mixed = unchecked((word ^ (word >> 16)) * 0x85EBCA6Bu);
        var scrambled = unchecked((mixed ^ (mixed >> 13)) * 0xC2B2AE35u);
        return scrambled ^ (scrambled >> 16);
    }

    private static uint Rotated(uint word, int bits) => (word << bits) | (word >> (32 - bits));
}
