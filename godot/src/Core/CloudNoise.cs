using System;
using System.Linq;

namespace Everest.Core;

/// <summary>
/// The cloud's shapes (#450): one square of noise that repeats seamlessly, made once at load and
/// drawn by the sky shader from a texture, four kinds in its four colours: the deck's masses (red),
/// their billows (green), the cirrus's long streaks (blue) and the breaks in them (alpha). The
/// masses and the billows are spread evenly over 0 to 1, so the share of the sky a deck covers is
/// the share it's asked to. <see cref="Deck"/> is the sky shader's own sum, done here the same way,
/// so the sun can be dimmed as the deck drifts over it in the sky as it's drawn.
/// </summary>
public sealed class CloudNoise
{
    /// <summary>How soft a cloud's edge is, in the masses' 0 to 1.</summary>
    public const double Soft = 0.12;

    /// <summary>How much the billows add to the masses or take from them.</summary>
    public const double Billowing = 0.3;

    /// <summary>How many times smaller the billows are than the masses, and where their square
    /// starts in the masses', so the two never line up.</summary>
    public const double BillowScale = 4;
    public const double BillowOffsetU = 0.37;
    public const double BillowOffsetV = 0.61;

    private readonly float[] _texels;

    public int Size { get; }

    /// <summary>Makes the noise, <paramref name="size"/> texels a side, from <paramref name="seed"/>.</summary>
    public CloudNoise(int size, int seed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 16);
        Size = size;
        _texels = new float[size * size * 4];
        var random = new Random(seed);
        Fill(0, Even(Layer(random, periodU: 4, periodV: 4, octaves: 5)));
        Fill(1, Even(Layer(random, periodU: 8, periodV: 8, octaves: 4)));
        // Streaks: long along u, narrow across it, as cirrus is drawn out by the wind.
        Fill(2, Stretched(Layer(random, periodU: 2, periodV: 24, octaves: 4)));
        Fill(3, Stretched(Layer(random, periodU: 6, periodV: 6, octaves: 4)));
    }

    /// <summary>The texels, red, green, blue and alpha in bytes, row by row: the sky shader's texture.</summary>
    public byte[] Rgba8() => [.. _texels.Select(value => (byte)Math.Round(value * 255))];

    /// <summary>One kind of the noise at (<paramref name="u"/>, <paramref name="v"/>), in squares
    /// of the noise from its corner, read between the four nearest texels as the graphics card does.</summary>
    public double Sample(int channel, double u, double v)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(channel);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(channel, 3);
        // Texel centres sit half a texel in from their corners, as in a texture.
        var x = u * Size - 0.5;
        var y = v * Size - 0.5;
        var x0 = (int)Math.Floor(x);
        var y0 = (int)Math.Floor(y);
        var fx = x - x0;
        var fy = y - y0;
        double At(int ix, int iy) => _texels[((Wrap(iy) * Size) + Wrap(ix)) * 4 + channel];
        var top = At(x0, y0) + (At(x0 + 1, y0) - At(x0, y0)) * fx;
        var bottom = At(x0, y0 + 1) + (At(x0 + 1, y0 + 1) - At(x0, y0 + 1)) * fx;
        return top + (bottom - top) * fy;
    }

    /// <summary>How thick the deck is at (<paramref name="u"/>, <paramref name="v"/>), in squares
    /// of the noise, where it covers <paramref name="cover"/> of the sky: 0 in a gap, 1 in the
    /// cloud, the sky shader's sum.</summary>
    public double Deck(double u, double v, double cover) =>
        Density(Sample(0, u, v) + Billowing * (Sample(1, u * BillowScale + BillowOffsetU, v * BillowScale + BillowOffsetV) - 0.5), cover);

    /// <summary>How thick a deck covering <paramref name="cover"/> of the sky is where its masses
    /// and billows add up to <paramref name="sum"/>: none at all with no cover, solid with all of
    /// it, and between, a soft edge round the share it covers.</summary>
    public static double Density(double sum, double cover)
    {
        var edge = 1 - cover;
        var density = SmoothStep(edge - Soft, edge + Soft, sum);
        density += (1 - density) * SmoothStep(0.9, 1, cover);
        return density * SmoothStep(0, 0.05, cover);
    }

    private static double SmoothStep(double from, double to, double value)
    {
        var share = Math.Clamp((value - from) / (to - from), 0, 1);
        return share * share * (3 - 2 * share);
    }

    private int Wrap(int index) => ((index % Size) + Size) % Size;

    /// <summary>Puts a kind into its colour, in the texture's 256 steps, so what's read here is
    /// what the graphics card reads.</summary>
    private void Fill(int channel, float[] values)
    {
        for (var i = 0; i < values.Length; i++)
        {
            _texels[i * 4 + channel] = (float)(Math.Clamp(Math.Round(values[i] * 255), 0, 255) / 255);
        }
    }

    /// <summary>Fractal noise that repeats over the square: octaves of gradient noise, each twice
    /// as fine and half as strong, on lattices that fit the square a whole number of times.</summary>
    private float[] Layer(Random random, int periodU, int periodV, int octaves)
    {
        var values = new float[Size * Size];
        var amplitude = 1.0;
        for (var octave = 0; octave < octaves; octave++)
        {
            var lattice = new Lattice(random, periodU << octave, periodV << octave);
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    values[y * Size + x] += (float)(amplitude * lattice.At((x + 0.5) / Size, (y + 0.5) / Size));
                }
            }
            amplitude *= 0.5;
        }
        return values;
    }

    /// <summary>The same noise, its values spread evenly over 0 to 1 by their rank: the shapes kept,
    /// and a threshold at 1 − c leaving c of the square over it.</summary>
    private static float[] Even(float[] values)
    {
        var order = Enumerable.Range(0, values.Length).OrderBy(i => values[i]).ToArray();
        var even = new float[values.Length];
        for (var rank = 0; rank < order.Length; rank++)
        {
            even[order[rank]] = (rank + 0.5f) / order.Length;
        }
        return even;
    }

    /// <summary>The same noise put into 0 to 1 by its lowest and highest.</summary>
    private static float[] Stretched(float[] values)
    {
        var (low, high) = (values.Min(), values.Max());
        return [.. values.Select(value => (value - low) / Math.Max(high - low, 1e-6f))];
    }

    /// <summary>Gradient noise on a lattice of <c>periodU</c> by <c>periodV</c> cells over the square,
    /// wrapping round: a unit gradient at each corner.</summary>
    private sealed class Lattice
    {
        private readonly int _u;
        private readonly int _v;
        private readonly double[] _gradients;

        public Lattice(Random random, int periodU, int periodV)
        {
            (_u, _v) = (periodU, periodV);
            _gradients = new double[periodU * periodV * 2];
            for (var i = 0; i < periodU * periodV; i++)
            {
                var angle = random.NextDouble() * 2 * Math.PI;
                _gradients[i * 2] = Math.Cos(angle);
                _gradients[i * 2 + 1] = Math.Sin(angle);
            }
        }

        /// <summary>The noise at (u, v) in the square's 0 to 1, about −0.7 to 0.7.</summary>
        public double At(double u, double v)
        {
            var x = u * _u;
            var y = v * _v;
            var x0 = (int)Math.Floor(x);
            var y0 = (int)Math.Floor(y);
            var fx = x - x0;
            var fy = y - y0;
            var sx = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
            var sy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            var a = Corner(x0, y0, fx, fy);
            var b = Corner(x0 + 1, y0, fx - 1, fy);
            var c = Corner(x0, y0 + 1, fx, fy - 1);
            var d = Corner(x0 + 1, y0 + 1, fx - 1, fy - 1);
            var top = a + (b - a) * sx;
            var bottom = c + (d - c) * sx;
            return top + (bottom - top) * sy;
        }

        private double Corner(int ix, int iy, double dx, double dy)
        {
            var i = ((((iy % _v) + _v) % _v) * _u + (((ix % _u) + _u) % _u)) * 2;
            return _gradients[i] * dx + _gradients[i + 1] * dy;
        }
    }
}
