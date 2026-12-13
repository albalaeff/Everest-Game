using System;

namespace Everest.Core.Sound;

/// <summary>
/// The Icefall's echo (#371), as today's game makes it (`src/sound/echo.ts`, #404): what the ice's
/// walls and towers all round throw back of a sound, a few walls near at first, each its own way,
/// then the whole valley's, dying away over a second and a half and duller as it goes, as the snow
/// takes the high notes first. Heard more of a sound the farther off it's made, it tells how far.
/// Made once, in code, as an impulse response to convolve with, from the same seed and the same
/// numbers as today's, so it's the same echo.
/// </summary>
public sealed class Echo
{
    /// <summary>The echo's own seed: the same walls on every climb.</summary>
    private const int Seed = 371;
    /// <summary>How long the echo lasts, in seconds, and how long it takes to die away by 60 dB.</summary>
    private const double Seconds = 2;
    private const double Dies = 1.5;
    /// <summary>How long before the first wall answers, in seconds, and when the nearest walls do:
    /// each the seconds after the sound, how loud, and on which side, 0 left or 1 right.</summary>
    private const double First = 0.012;
    private static readonly (double Time, double Loud, int Side)[] Walls =
    [
        (0.029, 0.45, 0),
        (0.041, 0.38, 1),
        (0.063, 0.3, 1),
        (0.087, 0.26, 0),
        (0.112, 0.2, 0),
        (0.139, 0.17, 1),
    ];
    /// <summary>When the valley's echo comes in, after the sound, and how long it takes to swell.</summary>
    public const double ValleyFrom = 0.035;
    private const double ValleySwell = 0.07;
    /// <summary>How bright the echo is at first, and at its end: how much of the change a sample lets
    /// through, of a low-pass that closes as the echo goes on, by the same share each moment.</summary>
    private const double BrightFirst = 0.75;
    private const double BrightLast = 0.03;

    /// <summary>The echo at <paramref name="rate"/> samples a second.</summary>
    public Echo(int rate)
    {
        Rate = rate;
        (Left, Right) = Impulse(rate);
    }

    public int Rate { get; }

    /// <summary>The echo's two channels, left then right.</summary>
    public float[] Left { get; }

    public float[] Right { get; }

    private static (float[], float[]) Impulse(int rate)
    {
        var random = SeededRandom.FromSeed(Seed);
        var length = (int)Math.Floor(Seconds * rate + 0.5);
        float[][] channels = [new float[length], new float[length]];
        foreach (var channel in channels)
        {
            var dull = 0.0;
            for (var index = 0; index < length; index++)
            {
                var time = (double)index / rate;
                if (time < ValleyFrom)
                {
                    continue;
                }
                var left = Math.Exp(-6.91 * time / Dies) * Math.Min((time - ValleyFrom) / ValleySwell, 1);
                var open = BrightFirst * Math.Pow(BrightLast / BrightFirst, time / Seconds);
                dull += open * ((random.Fraction() * 2 - 1) * left - dull);
                channel[index] = (float)dull;
            }
        }
        foreach (var (time, loud, side) in Walls)
        {
            var index = (int)Math.Floor((time + First) * rate + 0.5);
            // A wall answers with a short burst, not a click: a few samples, dying fast.
            for (var tap = 0; tap < 24 && index + tap < length; tap++)
            {
                var sample = (random.Fraction() * 2 - 1) * loud * Math.Exp(-tap / 6.0);
                channels[side][index + tap] = (float)(channels[side][index + tap] + sample);
            }
        }
        // As loud, all told, as the sound itself.
        var energy = 0.0;
        foreach (var channel in channels)
        {
            foreach (var sample in channel)
            {
                energy += (double)sample * sample;
            }
        }
        var scale = 1 / Math.Sqrt(Math.Max(energy, 1e-12));
        foreach (var channel in channels)
        {
            for (var index = 0; index < length; index++)
            {
                channel[index] = (float)(channel[index] * scale);
            }
        }
        return (channels[0], channels[1]);
    }
}
