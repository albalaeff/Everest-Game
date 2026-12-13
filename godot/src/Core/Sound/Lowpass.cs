using System;

namespace Everest.Core.Sound;

/// <summary>
/// A low-pass filter as Web Audio's <c>BiquadFilterNode</c> makes one (#404): the Audio EQ
/// Cookbook's two-pole low-pass at a pitch, its resonance 1 dB as the node's default Q is, worked
/// in doubles on float samples as Chromium does. What takes the high notes off a sound the snow and
/// the air have dulled, and off the wind in a tent.
/// </summary>
public struct Lowpass
{
    /// <summary>Web Audio's default Q for a low-pass: a resonance in dB.</summary>
    public const double Resonance = 1;

    private double _b0;
    private double _b1;
    private double _b2;
    private double _a1;
    private double _a2;
    private double _x1;
    private double _x2;
    private double _y1;
    private double _y2;

    /// <summary>Sets the pitch above which it takes the sound off, in Hz, at
    /// <paramref name="rate"/> samples a second, keeping what it's filtering.</summary>
    public void Tune(double frequency, double rate)
    {
        var cutoff = Math.Clamp(frequency / (rate / 2), 0, 1);
        if (cutoff >= 1)
        {
            (_b0, _b1, _b2, _a1, _a2) = (1, 0, 0, 0, 0);
            return;
        }
        if (cutoff <= 0)
        {
            (_b0, _b1, _b2, _a1, _a2) = (0, 0, 0, 0, 0);
            return;
        }
        var resonance = Math.Pow(10, Resonance / 20);
        var theta = Math.PI * cutoff;
        var alpha = Math.Sin(theta) / (2 * resonance);
        var cos = Math.Cos(theta);
        var beta = (1 - cos) / 2;
        var a0 = 1 + alpha;
        (_b0, _b1, _b2, _a1, _a2) = (beta / a0, 2 * beta / a0, beta / a0, -2 * cos / a0, (1 - alpha) / a0);
    }

    /// <summary>The next sample through the filter.</summary>
    public float Next(float sample)
    {
        var y = _b0 * sample + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
        _x2 = _x1;
        _x1 = sample;
        _y2 = _y1;
        _y1 = y;
        return (float)y;
    }

    /// <summary>Whether what it was given has died away in it: nothing left to hear.</summary>
    public readonly bool Quiet =>
        Math.Abs(_x1) < 1e-9 && Math.Abs(_x2) < 1e-9 && Math.Abs(_y1) < 1e-9 && Math.Abs(_y2) < 1e-9;

    /// <summary>Lets a filter that has died away rest at nought, not in numbers too small to work
    /// with quickly.</summary>
    public void Settle()
    {
        if (Math.Abs(_y1) < 1e-15 && Math.Abs(_y2) < 1e-15 && Math.Abs(_x1) < 1e-15 && Math.Abs(_x2) < 1e-15)
        {
            (_x1, _x2, _y1, _y2) = (0, 0, 0, 0);
        }
    }
}
