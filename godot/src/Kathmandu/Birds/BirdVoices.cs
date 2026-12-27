using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Birds;
using Godot;
using static Everest.Kathmandu.PigeonLoft;

namespace Everest.Kathmandu.Birds;

/// <summary>What the river's ducks and the city's kites are heard by, each where it is. The birds themselves say when
/// (<see cref="Winged.Cues"/>), so that a call is never a moment beside the bill.</summary>
internal sealed class BirdVoices
{
    // How loud a clip is, at how many metres it is that loud, and how far it carries.
    private readonly record struct Sound(string Clip, int Takes, float Level, float Size, float Reach, float Pitch = 1);

    private static readonly Sound _duck = new("shelduck", 8, -10, 5, 140, 1.12f), _kite = new("kite", 4, -7, 14, 260),
        _patter = new("patter", 8, -15, 2.5f, 45), _landing = new("landing", 2, -10, 3, 60);

    private sealed class Voice
    {
        internal AudioStreamPlayer3D Player = null!;
        internal Winged? From;
        internal float Level;
    }

    private readonly Dictionary<string, AudioStream[]> _clips = [];
    // Feet have players of their own: a duck that patters off must not take the breath from one that calls.
    private readonly Voice[] _bills, _feet;
    private readonly Random _dice = new(9);

    /// <summary>What walls or a car's doors keep out, in decibels.</summary>
    internal float Muffled { get; set; }

    internal BirdVoices(Node3D root)
    {
        foreach (var s in new[] { _duck, _kite, _patter, _landing })
            _clips[s.Clip] = [.. Enumerable.Range(1, s.Takes).Select(i => GD.Load<AudioStreamOggVorbis>($"res://sounds/birds/{s.Clip}{i}.ogg")
                ?? throw new InvalidOperationException($"Missing recording: {s.Clip}{i}"))];
        Voice[] Pool(string name, int count) => [.. Enumerable.Range(0, count).Select(i =>
        {
            var player = new AudioStreamPlayer3D { Name = $"Bird{name}{i}", MaxDb = 0, ProcessMode = Node.ProcessModeEnum.Pausable, AttenuationFilterCutoffHz = 6500 };
            root.AddChild(player);
            return new Voice { Player = player };
        })];
        (_bills, _feet) = (Pool("Bill", 5), Pool("Foot", 6));
    }

    /// <summary>Whoever calls moves on while calling.</summary>
    internal void Step()
    {
        foreach (var voice in _bills)
        {
            if (!voice.Player.Playing) voice.From = null;
            else if (voice.From is { } caller) voice.Player.Position = G(caller.At);
        }
    }

    internal void Play(Winged bird, Cue cue, Vector3 ear)
    {
        bool call = cue.What != "splash";
        // A duck on its heels strikes the water harder than any foot.
        var sound = cue.What switch { "shelduck" => _duck, "kite" => _kite, _ => bird is Kite || bird is Shelduck { Doing: Paddling.Ski } && cue.Loud >= 1 ? _landing : _patter };
        var at = G(cue.At);
        float far = at.DistanceTo(ear);
        if (far > sound.Reach) return;
        float level = sound.Level + 10 * MathF.Log10(Math.Clamp(cue.Loud, .05f, 1)) - Muffled, heard = level - 20 * MathF.Log10(Math.Max(far, sound.Size) / sound.Size);
        // The quietest gives way to a louder one.
        var pool = call ? _bills : _feet;
        var voice = Array.Find(pool, v => !v.Player.Playing) ?? pool.MinBy(v => v.Level)!;
        if (voice.Player.Playing && voice.Level > heard - 4) return;
        (voice.From, voice.Level) = (call ? bird : null, heard);
        var takes = _clips[sound.Clip];
        var player = voice.Player;
        player.Stream = takes[_dice.Next(takes.Length)];
        (player.UnitSize, player.MaxDistance, player.VolumeDb, player.Position) = (sound.Size, sound.Reach, level, at);
        // Each has its own voice, a drake's higher than its mate's.
        float own = call ? (bird is Shelduck { Drake: true } ? 1.14f : 1) * (1 + .06f * (bird.Seed * 3.7f % 1 - .5f)) : 1;
        player.PitchScale = sound.Pitch * own * (.97f + .06f * _dice.NextSingle());
        player.Play();
    }
}
