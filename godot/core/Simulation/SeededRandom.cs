namespace Everest.Simulation;

/// <summary>
/// The simulation's only chance (docs/conventions.md → Time and chance): xoshiro128**, its four
/// words filled by SplitMix32's mixing. It's all 32-bit integer arithmetic, which comes out the
/// same in every browser, in Node, on the room server and here, so a seed means one expedition
/// everywhere. Changing it breaks every saved replay: its tests pin its draws. A saved state is
/// its four words as JavaScript keeps them, signed.
/// </summary>
public sealed class SeededRandom
{
    private const double Words = 4294967296.0;

    private readonly int[] _state;

    private SeededRandom(int[] state) => _state = state;

    public static SeededRandom FromSeed(double seed) =>
        new([Spread(seed, 1), Spread(seed, 2), Spread(seed, 3), Spread(seed, 4)]);

    public static SeededRandom Restore(IReadOnlyList<double> state)
    {
        if (state.Count != 4)
        {
            throw new ArgumentException($"A generator's state is four words, not {state.Count}", nameof(state));
        }
        return new([.. state.Select(JsMath.ToInt32)]);
    }

    public IReadOnlyList<double> Save() => [.. _state.Select(word => (double)word)];

    /// <summary>A raw draw: a whole number from 0 up to 2^32 − 1.</summary>
    public uint Word()
    {
        var state = _state;
        var word = unchecked(Rotated(state[1] * 5, 7) * 9);
        var shifted = state[1] << 9;
        state[2] ^= state[0];
        state[3] ^= state[1];
        state[1] ^= state[2];
        state[0] ^= state[3];
        state[2] ^= shifted;
        state[3] = Rotated(state[3], 11);
        return unchecked((uint)word);
    }

    /// <summary>A fraction from 0 up to, and not including, 1.</summary>
    public double Fraction() => Word() / Words;

    /// <summary>Whether something of this probability happens.</summary>
    public bool Chance(double probability) => Fraction() < probability;

    /// <summary>A whole number from <paramref name="low"/> to <paramref name="high"/>, both included.</summary>
    public double Between(double low, double high) => low + Math.Floor(Fraction() * (high - low + 1));

    private static int Spread(double seed, int index)
    {
        // JavaScript adds the seed to the word as numbers, then takes the sum's low 32 bits.
        var word = JsMath.ToInt32(seed + unchecked(index * (int)0x9e3779b9));
        var mixed = unchecked((word ^ (int)((uint)word >> 16)) * (int)0x85ebca6b);
        var scrambled = unchecked((mixed ^ (int)((uint)mixed >> 13)) * (int)0xc2b2ae35);
        return scrambled ^ (int)((uint)scrambled >> 16);
    }

    private static int Rotated(int word, int bits) => (word << bits) | (int)((uint)word >> (32 - bits));
}
