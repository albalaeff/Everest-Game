using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>Who said a line on the radio: the climber, Base Camp, or nobody, only static.</summary>
public enum RadioWho
{
    You,
    BaseCamp,
    Static,
}

/// <summary>What the radio is doing: sending, hearing a voice, or neither.</summary>
public enum RadioAir
{
    Idle,
    Tx,
    Rx,
}

/// <summary>A line of the radio's talk: who said it, and its words, or none while Base Camp's answer
/// is still on its way.</summary>
public sealed class RadioLine(RadioWho who, string? words)
{
    public RadioWho Who { get; } = who;

    public string? Words { get; internal set; } = words;
}

/// <summary>
/// The radio's talk with Base Camp (#486, today's <c>RadioFace</c>, #284): the ready phrase the climber
/// has picked, said into the radio as the push-to-talk is pressed and held while it's said; Base
/// Camp's answer a moment later, from the mountain as it was when the phrase was said; and the last
/// lines of what was said. The radio's last lines are its own: the climb keeps the calls.
/// </summary>
public sealed class RadioTalk
{
    /// <summary>The seconds of play the push-to-talk is held for a phrase, Base Camp takes to answer,
    /// and its answer is heard; and the lines the talk keeps. The screen's numbers, not the mountain's.</summary>
    public const double TalkSeconds = 1;
    public const double AnswerSeconds = 1.2;
    public const double HeardSeconds = 2.4;
    public const int LogLines = 6;

    private readonly BaseCampCalls _baseCamp;
    private readonly List<(string Phrase, CallScene Scene)> _asked = [];
    private readonly List<Answer> _answers = [];
    private readonly List<RadioLine> _lines = [];
    private int _answered;
    private double _talking;
    private double _hearing;

    /// <summary>A radio that has heard <paramref name="answered"/> of the climber's calls already.</summary>
    public RadioTalk(BaseCampCalls baseCamp, int answered)
    {
        _baseCamp = baseCamp;
        _answered = answered;
    }

    /// <summary>The phrase picked, by its place in <see cref="BaseCampCalls.Phrases"/>.</summary>
    public int Picked { get; private set; }

    public string Phrase => BaseCampCalls.Phrases[Picked];

    /// <summary>The lines said, the latest last.</summary>
    public IReadOnlyList<RadioLine> Lines => _lines;

    public RadioAir Air => _talking > 0 ? RadioAir.Tx : _hearing > 0 ? RadioAir.Rx : RadioAir.Idle;

    /// <summary>Whether the push-to-talk is held down while a phrase is said.</summary>
    public bool Talking => _talking > 0;

    /// <summary>The next phrase down, or up, round and round.</summary>
    public void Pick(int by)
    {
        var count = BaseCampCalls.Phrases.Count;
        Picked = ((Picked + by) % count + count) % count;
    }

    /// <summary>The picked phrase into the radio, where the climber stands: the push-to-talk held
    /// while it's said, their words in the talk; the phrase, for the climb's call.</summary>
    public string Say(CallScene scene)
    {
        var phrase = Phrase;
        _talking = TalkSeconds;
        _hearing = 0;
        Line(RadioWho.You, _baseCamp.Said(phrase, scene));
        _asked.Add((phrase, scene));
        return phrase;
    }

    /// <summary>The calls the climb has heard since the last frame, <paramref name="seconds"/> ago, get
    /// Base Camp's answer, a moment later, from the mountain as it was when the phrase was said (or as
    /// it is now, <paramref name="now"/>, for a call this radio didn't make). Whether or not the radio
    /// is out. Whether a voice was heard this frame, which lights the screen.</summary>
    public bool Hear(IReadOnlyList<RadioCall> calls, Func<CallScene> now, double seconds)
    {
        for (; _answered < calls.Count; _answered++)
        {
            var call = calls[_answered];
            var at = _asked.FindIndex(asked => asked.Phrase == call.Phrase);
            CallScene scene;
            if (at < 0)
            {
                scene = now();
            }
            else
            {
                scene = _asked[at].Scene;
                _asked.RemoveAt(at);
            }
            var words = string.Join(" ", _baseCamp.Answer(call, scene));
            _answers.Add(new Answer(Line(call.Heard ? RadioWho.BaseCamp : RadioWho.Static, null), words, call.Heard) { Left = AnswerSeconds });
        }
        _talking = Math.Max(0, _talking - seconds);
        _hearing = Math.Max(0, _hearing - seconds);
        var heard = false;
        foreach (var answer in _answers)
        {
            answer.Left -= seconds;
            if (answer.Left <= 0)
            {
                answer.Line.Words = answer.Words;
                // Static opens no squelch: only a voice lights the receive light.
                if (answer.Heard)
                {
                    _hearing = HeardSeconds;
                    heard = true;
                }
            }
        }
        _answers.RemoveAll(answer => answer.Left <= 0);
        return heard;
    }

    private RadioLine Line(RadioWho who, string? words)
    {
        var line = new RadioLine(who, words);
        _lines.Add(line);
        while (_lines.Count > LogLines)
        {
            _lines.RemoveAt(0);
        }
        return line;
    }

    private sealed record Answer(RadioLine Line, string Words, bool Heard)
    {
        public double Left { get; set; }
    }
}
