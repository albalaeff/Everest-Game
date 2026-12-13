using System;
using System.Numerics;

namespace Everest.Core.Sound;

/// <summary>
/// A sound convolved with a two-channel impulse (#404), as Web Audio's <c>ConvolverNode</c> does it
/// (unnormalised, one channel in and two out): what puts the Icefall's echo round what's sent into
/// it. Worked a block at a time in the frequency domain, the impulse cut into blocks of its own
/// (uniformly partitioned overlap-save), so a two-second echo costs little.
/// <para>
/// The impulse's first block has to be silent, as the echo's first 35 ms are: it convolves with the
/// impulse a block earlier and gives each block's echo during the next, so the echo comes exactly
/// when it should, however few samples are asked for at a time.
/// </para>
/// </summary>
public sealed class Convolver
{
    private readonly int _block;
    private readonly int _bins;
    private readonly Fft _fft;
    /// <summary>Each block of the impulse in the frequency domain, left and right, real and
    /// imaginary, the bins from 0 to the block's size; and which blocks are all silent.</summary>
    private readonly float[][] _leftReal;
    private readonly float[][] _leftImaginary;
    private readonly float[][] _rightReal;
    private readonly float[][] _rightImaginary;
    private readonly bool[] _silentPart;
    /// <summary>The spectra of the last blocks in, newest at <see cref="_head"/>, and which were silent.</summary>
    private readonly float[][] _inReal;
    private readonly float[][] _inImaginary;
    private readonly bool[] _silentIn;
    private int _head;
    /// <summary>The last two blocks of what was sent in, the newest filling.</summary>
    private readonly float[] _window;
    private int _fill;
    /// <summary>Whether anything but silence came in in the newest block, and in the one before.</summary>
    private bool _heard;
    private bool _heardBefore;
    /// <summary>The echo of the last block, played during this one.</summary>
    private readonly float[] _outLeft;
    private readonly float[] _outRight;
    private readonly float[] _real;
    private readonly float[] _imaginary;
    private readonly float[] _sumLeftReal;
    private readonly float[] _sumLeftImaginary;
    private readonly float[] _sumRightReal;
    private readonly float[] _sumRightImaginary;

    public Convolver(float[] left, float[] right, int block)
    {
        if (left.Length != right.Length)
        {
            throw new ArgumentException("An impulse's two channels are as long as each other.", nameof(right));
        }
        for (var index = 0; index < Math.Min(block, left.Length); index++)
        {
            if (left[index] != 0 || right[index] != 0)
            {
                throw new ArgumentException($"The impulse has to be silent for its first {block} samples.", nameof(left));
            }
        }
        _block = block;
        _bins = block + 1;
        _fft = new Fft(2 * block);
        var parts = Math.Max((left.Length - block + block - 1) / block, 1);
        _leftReal = new float[parts][];
        _leftImaginary = new float[parts][];
        _rightReal = new float[parts][];
        _rightImaginary = new float[parts][];
        _silentPart = new bool[parts];
        _inReal = new float[parts][];
        _inImaginary = new float[parts][];
        _silentIn = new bool[parts];
        _real = new float[2 * block];
        _imaginary = new float[2 * block];
        for (var part = 0; part < parts; part++)
        {
            (_leftReal[part], _leftImaginary[part], var silentLeft) = Spectrum(left, block + part * block);
            (_rightReal[part], _rightImaginary[part], var silentRight) = Spectrum(right, block + part * block);
            _silentPart[part] = silentLeft && silentRight;
            _inReal[part] = new float[_bins];
            _inImaginary[part] = new float[_bins];
            _silentIn[part] = true;
        }
        _window = new float[2 * block];
        _outLeft = new float[block];
        _outRight = new float[block];
        _sumLeftReal = new float[_bins];
        _sumLeftImaginary = new float[_bins];
        _sumRightReal = new float[_bins];
        _sumRightImaginary = new float[_bins];
    }

    /// <summary>Convolves <paramref name="input"/> and adds its echo, times
    /// <paramref name="gain"/>, to <paramref name="left"/> and <paramref name="right"/>.</summary>
    public void Process(ReadOnlySpan<float> input, Span<float> left, Span<float> right, float gain)
    {
        for (var index = 0; index < input.Length; index++)
        {
            var sample = input[index];
            _window[_block + _fill] = sample;
            _heard |= sample != 0;
            left[index] += _outLeft[_fill] * gain;
            right[index] += _outRight[_fill] * gain;
            if (++_fill == _block)
            {
                Convolve();
                _fill = 0;
            }
        }
    }

    /// <summary>A block's echo, from the block that has just come in and those before it.</summary>
    private void Convolve()
    {
        var parts = _silentIn.Length;
        _head = (_head + 1) % parts;
        var block = _block;
        if (_heard || _heardBefore)
        {
            _window.AsSpan().CopyTo(_real);
            Array.Clear(_imaginary);
            _fft.Forward(_real, _imaginary);
            Array.Copy(_real, _inReal[_head], _bins);
            Array.Copy(_imaginary, _inImaginary[_head], _bins);
            _silentIn[_head] = false;
        }
        else
        {
            _silentIn[_head] = true;
        }
        Array.Copy(_window, block, _window, 0, block);
        _heardBefore = _heard;
        _heard = false;
        Array.Clear(_sumLeftReal);
        Array.Clear(_sumLeftImaginary);
        Array.Clear(_sumRightReal);
        Array.Clear(_sumRightImaginary);
        var any = false;
        for (var part = 0; part < parts; part++)
        {
            var slot = (_head - part + parts) % parts;
            if (_silentIn[slot] || _silentPart[part])
            {
                continue;
            }
            any = true;
            Accumulate(_inReal[slot], _inImaginary[slot], _leftReal[part], _leftImaginary[part], _sumLeftReal, _sumLeftImaginary);
            Accumulate(_inReal[slot], _inImaginary[slot], _rightReal[part], _rightImaginary[part], _sumRightReal, _sumRightImaginary);
        }
        if (!any)
        {
            Array.Clear(_outLeft);
            Array.Clear(_outRight);
            return;
        }
        // Both channels at once: left in the real part, right in the imaginary, each half mirrored
        // from the bins kept, as a real signal's spectrum is.
        var size = 2 * block;
        for (var bin = 0; bin <= block; bin++)
        {
            _real[bin] = _sumLeftReal[bin] - _sumRightImaginary[bin];
            _imaginary[bin] = _sumLeftImaginary[bin] + _sumRightReal[bin];
        }
        for (var bin = block + 1; bin < size; bin++)
        {
            var mirror = size - bin;
            _real[bin] = _sumLeftReal[mirror] + _sumRightImaginary[mirror];
            _imaginary[bin] = -_sumLeftImaginary[mirror] + _sumRightReal[mirror];
        }
        _fft.Inverse(_real, _imaginary);
        Array.Copy(_real, block, _outLeft, 0, block);
        Array.Copy(_imaginary, block, _outRight, 0, block);
    }

    /// <summary>Adds the product of two spectra to a sum, eight bins at a time where it can.</summary>
    private static void Accumulate(float[] xr, float[] xi, float[] hr, float[] hi, float[] sr, float[] si)
    {
        var count = xr.Length;
        var lanes = Vector<float>.Count;
        var index = 0;
        if (Vector.IsHardwareAccelerated)
        {
            for (; index <= count - lanes; index += lanes)
            {
                var ar = new Vector<float>(xr, index);
                var ai = new Vector<float>(xi, index);
                var br = new Vector<float>(hr, index);
                var bi = new Vector<float>(hi, index);
                (new Vector<float>(sr, index) + ar * br - ai * bi).CopyTo(sr, index);
                (new Vector<float>(si, index) + ar * bi + ai * br).CopyTo(si, index);
            }
        }
        for (; index < count; index++)
        {
            sr[index] += xr[index] * hr[index] - xi[index] * hi[index];
            si[index] += xr[index] * hi[index] + xi[index] * hr[index];
        }
    }

    /// <summary>A block of the impulse from <paramref name="from"/>, in the frequency domain, padded
    /// with silence to twice its size; and whether it's all silent.</summary>
    private (float[] Real, float[] Imaginary, bool Silent) Spectrum(float[] impulse, int from)
    {
        var real = new float[2 * _block];
        var imaginary = new float[2 * _block];
        var silent = true;
        for (var index = 0; index < _block && from + index < impulse.Length; index++)
        {
            real[index] = impulse[from + index];
            silent &= real[index] == 0;
        }
        _fft.Forward(real, imaginary);
        return (real[.._bins], imaginary[.._bins], silent);
    }
}
