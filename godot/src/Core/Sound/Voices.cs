using System;
using System.Collections.Generic;

namespace Everest.Core.Sound;

/// <summary>How a take is played (#371): how loud; how far to the right, from −1 on the left to 1
/// on the right; above what pitch the air and the snow have taken it, in Hz; how fast, 1 as
/// recorded; how much of it goes into the Icefall's echo; and how many seconds from now.</summary>
public readonly record struct Mix(double Gain, double Pan, double Cutoff, double Rate, double Echo, double After = 0);

/// <summary>A loop that plays on: how loud it is, how bright, to which side, each set as it changes
/// and coming to it over <c>smoothing</c> seconds, so it swells and falls away rather than jumping.</summary>
public interface ILoop
{
    void Set(double gain, double cutoff, double pan, double smoothing);
}

/// <summary>What the sounds play their takes and loops through: <see cref="Voices"/>, and in the
/// tests a fake.</summary>
public interface IPlayer
{
    /// <summary>Plays a take of <paramref name="kind"/>: true if it sounded, false while sound
    /// isn't on or its sprite isn't ready.</summary>
    bool Play(TakeKind kind, Mix mix);

    /// <summary>The loop of <paramref name="kind"/>, started the first time it's asked for, silent
    /// till it's set; <paramref name="wide"/>, it's played twice half its cycle apart, to the left
    /// and to the right, as wind is all round. None while sound isn't on or its sprite isn't ready.</summary>
    ILoop? Loop(LoopKind kind, bool wide);
}

/// <summary>
/// The one way the game's sounds are played (#371, #404): a take of the kind asked for, picked at
/// random from its sprite, never the one played last, so no two steps sound alike; through its
/// level, a low-pass for the air and the snow between, its side, and as much into the Icefall's echo
/// as its distance asks. A loop is started once and plays on, at the level it's set to. What it
/// decides goes to the sound out (<see cref="ISoundOut"/>, the <see cref="Mixer"/>) to be played.
/// </summary>
public sealed class Voices(ISoundOut sound, SeededRandom random) : IPlayer
{
    /// <summary>How quiet a take may be and still be played; from what pitch up nothing is taken
    /// off it.</summary>
    private const double Quiet = 0.002;
    private const double Open = 18000;
    /// <summary>How little of a take into the echo isn't sent there at all.</summary>
    private const double Dry = 0.01;

    private readonly Dictionary<TakeKind, int> _last = [];
    private readonly Dictionary<LoopKind, LoopVoice> _loops = [];
    private readonly Dictionary<string, int> _counts = [];

    /// <summary>How many takes of each kind have been played, and which loops started, by today's
    /// names: for the tests and the log.</summary>
    public IReadOnlyDictionary<string, int> Played => _counts;

    public bool Play(TakeKind kind, Mix mix)
    {
        if (!sound.On || !Playable(mix))
        {
            return false;
        }
        var set = Takes.Of(kind);
        // Picked before the sprite is looked at, as today's game does, so the same seed draws alike.
        var take = set.Takes[Pick(kind, set.Takes.Count)];
        if (!sound.Ready(set.Sprite))
        {
            return false;
        }
        sound.Play(new TakePlay(
            set.Sprite,
            take.Start,
            take.Length,
            mix.Rate,
            mix.Gain,
            mix.Cutoff < Open ? Math.Max(mix.Cutoff, 40) : null,
            Math.Min(Math.Max(mix.Pan, -1), 1),
            mix.Echo > Dry ? mix.Echo : 0,
            Math.Max(mix.After, 0)));
        Count(Takes.Name(kind));
        return true;
    }

    public ILoop? Loop(LoopKind kind, bool wide)
    {
        if (_loops.TryGetValue(kind, out var playing))
        {
            return playing;
        }
        var stretch = Takes.Of(kind);
        if (!sound.On || !sound.Ready(stretch.Sprite))
        {
            return null;
        }
        var voice = new LoopVoice(sound, sound.Loop(stretch, wide, random.Fraction()));
        _loops[kind] = voice;
        _counts[Takes.Name(kind)] = 1;
        return voice;
    }

    /// <summary>Whether a take mixed so is heard: loud enough, and every setting a number, since a
    /// frame that went wrong upstream mustn't stop the sound.</summary>
    private static bool Playable(Mix mix) =>
        double.IsFinite(mix.Gain) && double.IsFinite(mix.Pan) && double.IsFinite(mix.Cutoff)
        && double.IsFinite(mix.Rate) && double.IsFinite(mix.Echo) && double.IsFinite(mix.After)
        && mix.Gain >= Quiet;

    /// <summary>Which of a kind's <paramref name="count"/> takes to play: any at random, but the one
    /// played last.</summary>
    private int Pick(TakeKind kind, int count)
    {
        int index;
        if (!_last.TryGetValue(kind, out var last) || count < 2)
        {
            index = random.Between(0, Math.Max(count - 1, 0));
        }
        else
        {
            index = random.Between(0, count - 2);
            if (index >= last)
            {
                index += 1;
            }
        }
        _last[kind] = index;
        return index;
    }

    private void Count(string name) => _counts[name] = _counts.GetValueOrDefault(name) + 1;

    /// <summary>A loop as the game's side sees it: its settings sent on to the sound out only when
    /// they change enough to hear, not every frame.</summary>
    private sealed class LoopVoice(ISoundOut sound, int id) : ILoop
    {
        private const double StillGain = 0.002;
        private const double StillCutoff = 0.01;
        private const double StillPan = 0.01;

        private double _gain = double.NaN;
        private double _cutoff = double.NaN;
        private double _pan = double.NaN;

        public void Set(double gain, double cutoff, double pan, double smoothing)
        {
            if (!(double.IsFinite(gain) && double.IsFinite(cutoff) && double.IsFinite(pan) && double.IsFinite(smoothing)))
            {
                return;
            }
            var level = Math.Max(gain, 0);
            var bright = Math.Min(Math.Max(cutoff, 40), 20000);
            var side = Math.Min(Math.Max(pan, -1), 1);
            if (Math.Abs(level - _gain) < StillGain && Math.Abs(bright - _cutoff) < StillCutoff * _cutoff && Math.Abs(side - _pan) < StillPan)
            {
                return;
            }
            (_gain, _cutoff, _pan) = (level, bright, side);
            sound.Set(id, level, bright, side, Math.Max(smoothing, 0.01));
        }
    }
}
