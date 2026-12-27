using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Animals;
using Godot;

namespace Everest.Kathmandu;

/// <summary>What the dogs and cows are heard by, each where its head or its foot is. Their bodies say when
/// (<see cref="Body.Cues"/>), so that a bark is never a moment beside the jaws.</summary>
internal sealed class HerdVoices
{
    // How loud a clip is, at how many metres it is that loud, and how far it carries.
    private readonly record struct Sound(string Clip, int Takes, float Level, float Size, float Reach, float Pitch = 1);

    private static readonly Dictionary<string, Sound> _dog = new()
    {
        ["bark"] = new("dogBark", 5, -9, 5, 110), ["howl"] = new("dogHowl", 2, -12, 7, 150), ["yip"] = new("dogYelp", 3, -13, 3.5f, 50),
        ["pant"] = new("dogPant", 3, -23, 1, 9), ["shake"] = new("dogShake", 2, -17, 1.2f, 15), ["yawn"] = new("dogYawn", 1, -25, 1, 8, 1.25f),
        ["scratch"] = new("dogScratch", 4, -23, 1, 10), ["sniff"] = new("dogSniff", 3, -24, 1, 9), ["lick"] = new("dogLick", 4, -26, 1, 7),
        ["chew"] = new("dogLick", 4, -20, 1, 9, .86f), ["paw"] = new("dogPaw", 6, -25, 1, 9)
    };
    private static readonly Dictionary<string, Sound> _pup = new(_dog) { ["bark"] = new("pupBark", 5, -14, 3, 45), ["yip"] = new("pupBark", 5, -16, 3, 40, 1.15f) };
    private static readonly Dictionary<string, Sound> _cow = new()
    {
        ["moo"] = new("cowMoo", 3, -11, 5, 90), ["snort"] = new("cowSnort", 4, -15, 2.2f, 30), ["snuff"] = new("cowSnort", 4, -24, 1.4f, 11, 1.12f),
        ["chew"] = new("cowChew", 4, -17, 1.2f, 9), ["tear"] = new("cowTear", 2, -21, 1.2f, 11), ["lick"] = new("cowLick", 3, -21, 1.2f, 10),
        ["ears"] = new("dogShake", 2, -25, 1.2f, 10, .72f), ["hoof"] = new("cowHoof", 5, -17, 1.8f, 24)
    };
    private static readonly Dictionary<string, Sound> _calf = new(_cow) { ["moo"] = new("calfMoo", 2, -13, 3.5f, 65), ["hoof"] = new("cowHoof", 5, -22, 1.4f, 16, 1.25f) };

    private sealed class Voice
    {
        internal AudioStreamPlayer3D Player = null!;
        internal Herd.Animal? From;
        internal float Level;
    }

    private readonly Dictionary<string, AudioStream[]> _clips = [];
    // Steps have players of their own: a dog that trots by must not take the breath from one that barks.
    private readonly Voice[] _mouths, _feet;
    private readonly Random _dice = new(5);

    /// <summary>What walls or a car's doors keep out, in decibels.</summary>
    internal float Muffled { get; set; }

    internal HerdVoices(Node3D root)
    {
        foreach (var s in _dog.Values.Concat(_pup.Values).Concat(_cow.Values).Concat(_calf.Values))
            _clips.TryAdd(s.Clip, [.. Enumerable.Range(1, s.Takes).Select(i => GD.Load<AudioStreamOggVorbis>($"res://sounds/animals/{s.Clip}{i}.ogg")
                ?? throw new InvalidOperationException($"Missing recording: {s.Clip}{i}"))]);
        Voice[] Pool(string name, int count) => [.. Enumerable.Range(0, count).Select(i =>
        {
            var player = new AudioStreamPlayer3D { Name = $"Animal{name}{i}", MaxDb = 0, ProcessMode = Node.ProcessModeEnum.Pausable, AttenuationFilterCutoffHz = 5200 };
            root.AddChild(player);
            return new Voice { Player = player };
        })];
        (_mouths, _feet) = (Pool("Mouth", 8), Pool("Foot", 6));
    }

    internal void Step(IReadOnlyList<Herd.Animal> all, Vector3 ear)
    {
        foreach (var voice in _mouths)
        {
            // Whoever calls moves on while calling.
            if (!voice.Player.Playing) voice.From = null;
            else if (voice.From is { } caller) voice.Player.Position = Head(caller);
        }
        foreach (var a in all)
        {
            if (!a.Stirred || a.Body.Cues.Count == 0) continue;
            bool young = a.Body.Looks.Size < .8f;
            var ways = a.Self.Cow ? young ? _calf : _cow : young ? _pup : _dog;
            foreach (var (what, loud) in a.Body.Cues)
                if (ways.TryGetValue(what, out var sound)) Play(a, sound, loud, what is "paw" or "hoof", ear);
        }
    }

    private void Play(Herd.Animal a, Sound sound, float loud, bool step, Vector3 ear)
    {
        var at = step ? a.Solid.Position : Head(a);
        float far = at.DistanceTo(ear);
        if (far > sound.Reach) return;
        float level = sound.Level + 10 * MathF.Log10(Math.Clamp(loud, .05f, 1)) - Muffled, heard = level - 20 * MathF.Log10(Math.Max(far, sound.Size) / sound.Size);
        // The quietest gives way to a louder one.
        var pool = step ? _feet : _mouths;
        var voice = Array.Find(pool, v => !v.Player.Playing) ?? pool.MinBy(v => v.Level)!;
        if (voice.Player.Playing && voice.Level > heard - 4) return;
        (voice.From, voice.Level) = (a, heard);
        var takes = _clips[sound.Clip];
        var player = voice.Player;
        player.Stream = takes[_dice.Next(takes.Length)];
        (player.UnitSize, player.MaxDistance, player.VolumeDb, player.Position) = (sound.Size, sound.Reach, level, at);
        // Each has its own voice; the small ones a higher one.
        float grown = a.Body.Looks.Size / (a.Body.Looks.Size < .8f ? .55f : 1);
        player.PitchScale = sound.Pitch * (1 + .10f * (a.Coat.Y - .5f)) / MathF.Sqrt(grown) * (.97f + .06f * _dice.NextSingle());
        player.Play();
    }

    private static Vector3 Head(Herd.Animal a) => a.Body.Rig[Joint.Head].At is var p && a.Body.World(p) is var at ? new(at.X, at.Y, at.Z) : default;
}
