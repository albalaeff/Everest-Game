using System;
using System.Linq;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Godot;

namespace Everest.Kathmandu.Crowds;

/// <summary>What people are heard to say to somebody who comes through among them or greets them: short words, from where
/// the speaker's mouth is. Who says one, and what, is told by the rules (Core/Kathmandu/Crowds/Remarks.cs).</summary>
internal sealed class Mouths
{
    // As loud as talk is within arm's reach, and lost in the street a few steps on.
    private const float Level = -8, Mouth = 1.5f;

    private readonly Remarks _remarks = new(7);
    private readonly AudioStream[] _words = [.. Enum.GetNames<Speaker>().Select(name => CityRecordings.Load($"voice{name}"))];
    private readonly AudioStreamPlayer3D _source = new() { Name = "Voice", UnitSize = 1.5f, MaxDistance = 16, MaxDb = Level + 3 };
    private Passer? _who;
    private readonly bool _silent = AudioServer.GetDriverName() == "Dummy";
    private int _word;
    private float _elapsed, _heard, _muffle, _level;
    private double _latency;

    /// <summary>How often somebody has said something, and the last of it, for a check.</summary>
    internal int Said { get; private set; }
    internal string Last { get; private set; } = "";

    internal Mouths(Node3D root) => root.AddChild(_source);

    /// <summary>What somebody sounds like, by the look of them.</summary>
    internal static void Give(Passer who, Look look, float any)
    {
        bool Is(Role role) => (look.Role & role) != 0;
        bool woman = look.Rig.Woman, child = Is(Role.Pupil);
        who.Voice = Is(Role.Visitor) ? woman ? Speaker.Guest : Speaker.Fellow
            : Is(Role.Elder) ? woman ? Speaker.OldWoman : Speaker.OldMan
            : woman ? Speaker.Woman
            : child || any < .5f && !Is(Role.Monk) ? Speaker.Lad : Speaker.Man;
        who.Pitch = (child ? 1.1f : .95f) + .1f * (any * 7.3f % 1);
        who.Mild = Is(Role.Monk);
    }

    /// <summary>Decibels lost to the walls of a shop or the windows of the car.</summary>
    internal void Hear(bool inside, bool cabin) => _muffle = inside ? -5 : cabin ? -8 : 0;

    internal void Pause(bool pause) => _source.StreamPaused = pause;

    internal void Step(float dt, Passage among)
    {
        if (_source.StreamPaused) return;
        if (_remarks.Step(dt, among.People) is { } remark) Say(remark);
        if (_who is null) return;

        // Sample in source seconds. A silent, fixed-step capture has no speaker clock.
        // See docs.godotengine.org/en/stable/tutorials/audio/sync_with_audio.html
        _elapsed += dt * _source.PitchScale;
        float cursor = _silent ? _elapsed : (float)_source.GetPlaybackPosition() - _word * Remarks.Slot;
        // Stop at the end of the *source* slot, also for the higher pitched voices.
        // The elapsed limit releases a dropped or inaudible stream if its cursor stalls.
        if (_who.Voicing == Meant.None || cursor >= Remarks.Slot - .1f || _elapsed > Remarks.Slot + .25f)
        {
            Release();
            return;
        }
        double delay = _silent ? 0 : AudioServer.GetTimeSinceLastMix() - _latency;
        _heard = MathF.Max(_heard, cursor + (float)delay * _source.PitchScale);
        if (_heard >= Viseme.End(_who.Voice, _word) + .04f)
        {
            Release();
            return;
        }
        _who.Lips = Viseme.Sample(_who.Voice, _word, _heard);
        _source.Position = among.World(_who.Here, Mouth);
        _source.VolumeDb = _level + _muffle;
    }

    /// <summary>A word of their own accord: a greeting, or an invitation to look inside.</summary>
    internal void Speak(Passer who, Meant what)
    {
        if (_remarks.Speak(who, what) is { } remark) Say(remark);
    }

    private void Release()
    {
        if (_who is null) return;
        _source.Stop();
        (_who.Lips, _who.Voicing) = (default, Meant.None);
        _who = null;
    }

    private void Say(Remarks.Remark remark)
    {
        Release();
        _who = remark.Who;
        _level = Level + remark.Level;
        _word = remark.Word;
        _who.Voicing = Remarks.Words[(int)_who.Voice][_word].For;
        _elapsed = _heard = 0;
        _latency = _silent ? 0 : AudioServer.GetOutputLatency();
        _source.Stream = _words[(int)_who.Voice];
        _source.PitchScale = _who.Pitch;
        _source.Play(remark.Word * Remarks.Slot);
        Said++;
        Last = $"{_who.Voice}: {Remarks.Words[(int)_who.Voice][remark.Word].Text}";
    }
}
