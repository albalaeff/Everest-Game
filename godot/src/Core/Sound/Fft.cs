using System;

namespace Everest.Core.Sound;

/// <summary>
/// A fast Fourier transform of a fixed size, a power of two (#404): the echo's convolution works in
/// it. Radix two, in place, on the real and imaginary parts kept apart, its twiddles and its
/// bit-reversed order worked out once.
/// </summary>
public sealed class Fft
{
    private readonly int[] _reversed;
    private readonly float[] _cos;
    private readonly float[] _sin;

    public Fft(int size)
    {
        if (size < 2 || (size & (size - 1)) != 0)
        {
            throw new ArgumentException($"An FFT's size is a power of two, not {size}.", nameof(size));
        }
        Size = size;
        _reversed = new int[size];
        var bits = (int)Math.Log2(size);
        for (var index = 0; index < size; index++)
        {
            var reversed = 0;
            for (var bit = 0; bit < bits; bit++)
            {
                reversed |= ((index >> bit) & 1) << (bits - 1 - bit);
            }
            _reversed[index] = reversed;
        }
        _cos = new float[size / 2];
        _sin = new float[size / 2];
        for (var index = 0; index < size / 2; index++)
        {
            var angle = -2 * Math.PI * index / size;
            _cos[index] = (float)Math.Cos(angle);
            _sin[index] = (float)Math.Sin(angle);
        }
    }

    public int Size { get; }

    /// <summary>The transform of <paramref name="real"/> and <paramref name="imaginary"/>, in their place.</summary>
    public void Forward(Span<float> real, Span<float> imaginary) => Transform(real, imaginary, 1);

    /// <summary>The inverse transform, in place, scaled so that it undoes <see cref="Forward"/>.</summary>
    public void Inverse(Span<float> real, Span<float> imaginary)
    {
        Transform(real, imaginary, -1);
        var scale = 1f / Size;
        for (var index = 0; index < Size; index++)
        {
            real[index] *= scale;
            imaginary[index] *= scale;
        }
    }

    private void Transform(Span<float> real, Span<float> imaginary, int sign)
    {
        var size = Size;
        for (var index = 0; index < size; index++)
        {
            var other = _reversed[index];
            if (other > index)
            {
                (real[index], real[other]) = (real[other], real[index]);
                (imaginary[index], imaginary[other]) = (imaginary[other], imaginary[index]);
            }
        }
        for (var span = 2; span <= size; span <<= 1)
        {
            var half = span >> 1;
            var step = size / span;
            for (var start = 0; start < size; start += span)
            {
                for (var at = 0; at < half; at++)
                {
                    var wr = _cos[at * step];
                    var wi = sign * _sin[at * step];
                    var even = start + at;
                    var odd = even + half;
                    var tr = real[odd] * wr - imaginary[odd] * wi;
                    var ti = real[odd] * wi + imaginary[odd] * wr;
                    real[odd] = real[even] - tr;
                    imaginary[odd] = imaginary[even] - ti;
                    real[even] += tr;
                    imaginary[even] += ti;
                }
            }
        }
    }
}
