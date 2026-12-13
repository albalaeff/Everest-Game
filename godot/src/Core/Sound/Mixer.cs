using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Everest.Core.Sound;

/// <summary>
/// The game's sound out (#352, #371, #404): everything the game sounds, mixed in C# as today's game
/// has Web Audio mix it, for Godot to play (<c>ClimbSound</c> feeds it to an
/// <c>AudioStreamGenerator</c> from a thread of its own). Each take is played from its sprite at its
/// rate, through its level, a low-pass if the air and the snow take anything off it and its side,
/// and as much as it asks into the Icefall's echo (<see cref="Echo"/>, convolved); each loop goes
/// round its stretch of a sprite, wide ones twice half a cycle apart, its level, low-pass and side
/// gliding to what they're set to. Everything goes through one limiter (<see cref="Compressor"/>),
/// the echo coming back into it at 0.6. The game's thread only queues what to play
/// (<see cref="ISoundOut"/>); the mixing thread renders 128 samples at a time, as Web Audio does.
/// </summary>
public sealed class Mixer : ISoundOut
{
    /// <summary>How many samples are mixed at a time: Web Audio's render quantum.</summary>
    public const int Quantum = 128;

    /// <summary>How much of the echo comes back into the mix (everything else at its own level).</summary>
    private const float EchoBack = 0.6f;
    /// <summary>How many samples a block of the echo's convolution is: the echo's first 35 ms are
    /// silent, so a block of up to 1,024 samples at 44.1 kHz delays nothing.</summary>
    private const int EchoBlock = 512;
    /// <summary>How many takes may sound at once, and how many requests may wait: past them, the
    /// newest is dropped rather than the game kept waiting.</summary>
    private const int MostTakes = 64;
    private const int MostWaiting = 4096;
    /// <summary>A loop's low-pass before it's first set: Web Audio's default, 350 Hz.</summary>
    private const double FirstCutoff = 350;
    /// <summary>How many samples a loop's low-pass and side are worked out for at a time.</summary>
    private const int Glide = 32;

    private readonly float[]?[] _sprites = new float[]?[Enum.GetValues<Sprite>().Length];
    private readonly ConcurrentQueue<Request> _requests = new();
    private int _loopsAskedFor;
    private volatile bool _on = true;

    private readonly TakeVoice[] _takes = new TakeVoice[MostTakes];
    private int _sounding;
    private readonly List<LoopVoice?> _loops = [];
    private readonly float[] _left = new float[Quantum];
    private readonly float[] _right = new float[Quantum];
    private readonly float[] _send = new float[Quantum];
    private readonly Convolver _echo;
    private readonly Compressor _limit;

    /// <summary>A mixer at <paramref name="rate"/> samples a second, the sprites given to it at that
    /// rate.</summary>
    public Mixer(int rate)
    {
        Rate = rate;
        var echo = new Echo(rate);
        _echo = new Convolver(echo.Left, echo.Right, EchoBlock);
        _limit = new Compressor(rate, threshold: -10, knee: 8, ratio: 12, attack: 0.003f, release: 0.25f);
    }

    public int Rate { get; }

    /// <summary>Whether sound is on; off, <see cref="Voices"/> plays nothing.</summary>
    public bool On
    {
        get => _on;
        set => _on = value;
    }

    /// <summary>Whether the mix goes through the limiter: off only to check the mix against Web
    /// Audio's without it.</summary>
    internal bool Limited { get; set; } = true;

    /// <summary>How many takes are sounding, as of the last block mixed.</summary>
    public int Sounding => _sounding;

    /// <summary>Gives the mixer a sprite, decoded to mono samples at its rate: from any thread.</summary>
    public void Add(Sprite sprite, float[] samples) => Volatile.Write(ref _sprites[(int)sprite], samples);

    public bool Ready(Sprite sprite) => Volatile.Read(ref _sprites[(int)sprite]) is not null;

    public void Play(TakePlay play) => Ask(new PlayRequest(play));

    public int Loop(LoopStretch stretch, bool wide, double offset)
    {
        var loop = _loopsAskedFor++;
        Ask(new LoopRequest(loop, stretch, wide, offset));
        return loop;
    }

    public void Set(int loop, double gain, double cutoff, double pan, double smoothing) =>
        Ask(new SetRequest(loop, gain, cutoff, pan, smoothing));

    /// <summary>Mixes the next stretch of sound into <paramref name="left"/> and
    /// <paramref name="right"/>, a multiple of <see cref="Quantum"/> samples long: on the mixing
    /// thread only.</summary>
    public void Render(Span<float> left, Span<float> right)
    {
        if (left.Length % Quantum != 0 || right.Length != left.Length)
        {
            throw new ArgumentException($"The mixer renders whole blocks of {Quantum} samples, both sides alike.");
        }
        for (var at = 0; at < left.Length; at += Quantum)
        {
            RenderBlock();
            _left.AsSpan().CopyTo(left.Slice(at, Quantum));
            _right.AsSpan().CopyTo(right.Slice(at, Quantum));
        }
    }

    private void Ask(Request request)
    {
        if (_requests.Count < MostWaiting)
        {
            _requests.Enqueue(request);
        }
    }

    private void RenderBlock()
    {
        Array.Clear(_left);
        Array.Clear(_right);
        Array.Clear(_send);
        while (_requests.TryDequeue(out var request))
        {
            Take(request);
        }
        for (var index = 0; index < _sounding;)
        {
            if (_takes[index].Mix(_left, _right, _send))
            {
                index++;
            }
            else
            {
                _takes[index] = _takes[--_sounding];
                _takes[_sounding] = default;
            }
        }
        foreach (var loop in _loops)
        {
            loop?.Mix(_left, _right);
        }
        _echo.Process(_send, _left, _right, EchoBack);
        if (Limited)
        {
            _limit.Process(_left, _right);
        }
    }

    private void Take(Request request)
    {
        switch (request)
        {
            case PlayRequest { Play: var play }:
                if (_sounding < MostTakes && Volatile.Read(ref _sprites[(int)play.Sprite]) is { } sprite)
                {
                    _takes[_sounding++] = new TakeVoice(sprite, play, Rate);
                }
                break;
            case LoopRequest loop:
                while (_loops.Count <= loop.Loop)
                {
                    _loops.Add(null);
                }
                if (Volatile.Read(ref _sprites[(int)loop.Stretch.Sprite]) is { } samples)
                {
                    _loops[loop.Loop] = new LoopVoice(samples, loop.Stretch, loop.Wide, loop.Offset, Rate);
                }
                break;
            case SetRequest set when set.Loop < _loops.Count:
                _loops[set.Loop]?.Head(set.Gain, set.Cutoff, set.Pan, set.Smoothing);
                break;
        }
    }

    /// <summary>The sample a time in a buffer falls on, the nearest, as Chromium rounds where a
    /// loop starts.</summary>
    private static double Frame(double seconds, int rate) => Math.Round(seconds * rate, MidpointRounding.AwayFromZero);

    /// <summary>The gains of a mono sound put to a side, −1 left to 1 right, as Web Audio's
    /// <c>StereoPannerNode</c> puts one: equal power, each side at 0.71 in the middle.</summary>
    internal static (float Left, float Right) Side(double pan)
    {
        var x = (Math.Clamp(pan, -1, 1) + 1) / 2;
        return ((float)Math.Cos(x * Math.PI / 2), (float)Math.Sin(x * Math.PI / 2));
    }

    private abstract record Request;

    private sealed record PlayRequest(TakePlay Play) : Request;

    private sealed record LoopRequest(int Loop, LoopStretch Stretch, bool Wide, double Offset) : Request;

    private sealed record SetRequest(int Loop, double Gain, double Cutoff, double Pan, double Smoothing) : Request;

    /// <summary>A take sounding: where in its sprite it is and where it ends, how fast it goes, how
    /// long before it starts, its low-pass if it has one, and its level put to each side and into the
    /// echo.</summary>
    private struct TakeVoice
    {
        private readonly float[] _samples;
        private readonly double _end;
        private readonly double _rate;
        private readonly bool _filtered;
        private readonly float _left;
        private readonly float _right;
        private readonly float _send;
        private double _position;
        private int _wait;
        private Lowpass _filter;

        public TakeVoice(float[] samples, TakePlay play, int rate)
        {
            _samples = samples;
            // From and to where the take is in its sprite, between samples too: Chromium plays a
            // stretch of a buffer from where it's told, unlike a loop (see LoopVoice).
            _position = play.Start * rate;
            _end = Math.Min((play.Start + play.Length) * rate, samples.Length - 1);
            _rate = play.Rate;
            _wait = (int)Math.Round(play.After * rate);
            _filtered = play.Cutoff is not null;
            if (play.Cutoff is { } cutoff)
            {
                _filter.Tune(cutoff, rate);
            }
            var (left, right) = Side(play.Pan);
            var gain = (float)play.Gain;
            (_left, _right, _send) = (gain * left, gain * right, gain * (float)play.Echo);
        }

        /// <summary>Mixes a block of the take in: false once it's over, its low-pass too, which
        /// rings on a moment after the take's last sample as Web Audio's filter does.</summary>
        public bool Mix(float[] left, float[] right, float[] send)
        {
            for (var index = 0; index < Quantum; index++)
            {
                if (_wait > 0)
                {
                    _wait--;
                    continue;
                }
                float sample;
                if (_position < _end)
                {
                    var at = (int)_position;
                    var share = (float)(_position - at);
                    sample = _samples[at] + (_samples[at + 1] - _samples[at]) * share;
                    _position += _rate;
                }
                else if (_filtered && !_filter.Quiet)
                {
                    sample = 0;
                }
                else
                {
                    return false;
                }
                if (_filtered)
                {
                    sample = _filter.Next(sample);
                }
                left[index] += sample * _left;
                right[index] += sample * _right;
                send[index] += sample * _send;
            }
            _filter.Settle();
            return true;
        }
    }

    /// <summary>A loop playing: its stretch of its sprite, round and round, once or twice half a
    /// cycle apart, each put to its side; its level, low-pass and side, each gliding towards what
    /// it's set to as Web Audio's <c>setTargetAtTime</c> glides.</summary>
    private sealed class LoopVoice
    {
        /// <summary>How far to each side a wide loop's two plays are.</summary>
        private const double Wide = 0.7;

        private readonly float[] _samples;
        private readonly double _end;
        private readonly double _cycle;
        private readonly int _rate;
        private readonly double[] _positions;
        private readonly float[] _apartLeft;
        private readonly float[] _apartRight;
        private double _gain;
        private double _gainTo;
        private double _cutoff = FirstCutoff;
        private double _cutoffTo = FirstCutoff;
        private double _pan;
        private double _panTo;
        /// <summary>How much of the way still to go is left after a sample: e^(−1/(τ·rate)).</summary>
        private double _keep;
        private Lowpass _filterLeft;
        private Lowpass _filterRight;

        public LoopVoice(float[] samples, LoopStretch stretch, bool wide, double offset, int rate)
        {
            _samples = samples;
            _rate = rate;
            // Held within its sprite, as Web Audio holds a loop's end to its buffer's.
            var last = samples.Length - 1;
            var start = Math.Clamp(stretch.From * rate, 0, last);
            _end = Math.Clamp((stretch.From + stretch.Length) * rate, start, last);
            _cycle = _end - start;
            double[] sides = _cycle >= 1 ? (wide ? [-Wide, Wide] : [0]) : [];
            _positions = new double[sides.Length];
            _apartLeft = new float[sides.Length];
            _apartRight = new float[sides.Length];
            for (var index = 0; index < sides.Length; index++)
            {
                // From a whole sample, as Web Audio starts a buffer's play.
                var into = (offset + (double)index / sides.Length) % 1;
                _positions[index] = Math.Clamp(Frame(stretch.From + into * stretch.Length, rate), start, _end - 1);
                (_apartLeft[index], _apartRight[index]) = Side(sides[index]);
            }
            _filterLeft.Tune(_cutoff, rate);
            _filterRight.Tune(_cutoff, rate);
        }

        /// <summary>Sends the loop towards a level, a low-pass and a side over a time constant.</summary>
        public void Head(double gain, double cutoff, double pan, double smoothing)
        {
            (_gainTo, _cutoffTo, _panTo) = (gain, cutoff, pan);
            _keep = Math.Exp(-1 / (Math.Max(smoothing, 1e-3) * _rate));
        }

        public void Mix(float[] left, float[] right)
        {
            if (_gain == 0 && _gainTo == 0)
            {
                Skip();
                return;
            }
            var keepGlide = Math.Pow(_keep, Glide);
            for (var from = 0; from < Quantum; from += Glide)
            {
                _cutoff = _cutoffTo + (_cutoff - _cutoffTo) * keepGlide;
                _pan = _panTo + (_pan - _panTo) * keepGlide;
                _filterLeft.Tune(_cutoff, _rate);
                _filterRight.Tune(_cutoff, _rate);
                var p = Math.Clamp(_pan, -1, 1);
                // Two channels put to a side, as Web Audio's panner puts a stereo sound: each play
                // of the loop is made two channels by its own panner first, today's chain.
                var x = p <= 0 ? p + 1 : p;
                var sideLeft = (float)Math.Cos(x * Math.PI / 2);
                var sideRight = (float)Math.Sin(x * Math.PI / 2);
                for (var index = from; index < from + Glide; index++)
                {
                    var l = 0f;
                    var r = 0f;
                    for (var play = 0; play < _positions.Length; play++)
                    {
                        var sample = Read(ref _positions[play]);
                        l += sample * _apartLeft[play];
                        r += sample * _apartRight[play];
                    }
                    var level = (float)_gain;
                    _gain = _gainTo + (_gain - _gainTo) * _keep;
                    l = _filterLeft.Next(l * level);
                    r = _filterRight.Next(r * level);
                    if (p <= 0)
                    {
                        left[index] += l + r * sideLeft;
                        right[index] += r * sideRight;
                    }
                    else
                    {
                        left[index] += l * sideLeft;
                        right[index] += r + l * sideRight;
                    }
                }
            }
            if (Math.Abs(_gain - _gainTo) < 1e-6)
            {
                _gain = _gainTo;
            }
            _filterLeft.Settle();
            _filterRight.Settle();
        }

        /// <summary>A silent block: the loop goes on round its stretch, unheard, its low-pass and
        /// side still gliding.</summary>
        private void Skip()
        {
            var keep = Math.Pow(_keep, Quantum);
            _cutoff = _cutoffTo + (_cutoff - _cutoffTo) * keep;
            _pan = _panTo + (_pan - _panTo) * keep;
            for (var play = 0; play < _positions.Length; play++)
            {
                _positions[play] += Quantum;
                while (_positions[play] >= _end)
                {
                    _positions[play] -= _cycle;
                }
            }
        }

        private float Read(ref double position)
        {
            var at = (int)position;
            var share = (float)(position - at);
            var sample = _samples[at] + (_samples[at + 1] - _samples[at]) * share;
            position += 1;
            if (position >= _end)
            {
                position -= _cycle;
            }
            return sample;
        }
    }
}
