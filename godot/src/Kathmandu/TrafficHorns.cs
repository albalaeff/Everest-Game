using System;
using Everest.Core.Kathmandu.Traffic;
using Godot;

namespace Everest.Kathmandu;

/// <summary>The street's horns, each heard where it sounds: a tap or two to pass, one before a blind corner, a
/// bus's low note, a rickshaw's bell. When they sound is the drivers' business (<see cref="HornReason"/>).</summary>
internal sealed class TrafficHorns
{
    private const float Range = 95;

    private sealed class Voice
    {
        internal AudioStreamPlayer3D Player = null!;
        internal Vehicle? From;
        internal int Left;
        internal float Next;
    }

    private readonly Voice[] _voices = new Voice[5];
    private readonly AudioStream _tap = CityRecordings.Load("beep"), _press = CityRecordings.Load("horn"), _bell = CityRecordings.Load("cycleBell");
    private float _attenuation;

    internal TrafficHorns(Node3D root)
    {
        for (int i = 0; i < _voices.Length; i++)
        {
            var player = new AudioStreamPlayer3D
            {
                Name = "TrafficHorn" + i, UnitSize = 7, MaxDistance = Range, MaxDb = -11, ProcessMode = Node.ProcessModeEnum.Pausable,
                AttenuationFilterCutoffHz = 3800
            };
            root.AddChild(player);
            _voices[i] = new() { Player = player };
        }
    }

    internal void Listen(float attenuationDb) => _attenuation = attenuationDb;

    internal void Sound(Honk honk, Vector3 at, Vector3 ear)
    {
        if (at.DistanceSquaredTo(ear) > Range * Range) return;
        var v = honk.From;
        bool bell = v.Machine.Rank == Rank.Bicycle;
        if (bell && honk.Reason == HornReason.Impatience) return;
        var voice = Array.Find(_voices, o => o.From == null && !o.Player.Playing);
        if (voice == null) return;
        // Every vehicle keeps its own note.
        float own = 1 + .09f * MathF.Sin(v.Index * 2.4f);
        var player = voice.Player;
        player.Stream = bell ? _bell : v.Machine.Rank == Rank.Heavy || honk.Reason is HornReason.Impatience or HornReason.Bend ? _press : _tap;
        player.PitchScale = own * (bell ? 1 : v.Machine.Rank switch { Rank.Bike => 1.32f, Rank.Car => 1.03f, Rank.Van => .92f, _ => .66f });
        player.VolumeDb = (bell ? -13 : v.Machine.Rank switch { Rank.Bike => -14, Rank.Heavy => -8, _ => -11 }) - _attenuation;
        player.Position = at;
        voice.From = v;
        voice.Left = !bell && honk.Reason is HornReason.Passing or HornReason.Warning && v.Index % 3 > 0 ? 1 : 0;
        voice.Next = .3f + .06f * (v.Index % 4);
        player.Play();
    }

    internal void Step(float dt)
    {
        foreach (var voice in _voices)
        {
            if (voice.From is not { } v) continue;
            voice.Player.Position = new Vector3(v.Front.X, voice.Player.Position.Y, v.Front.Y);
            if ((voice.Next -= dt) > 0) continue;
            if (voice.Left-- > 0)
            {
                voice.Next = .5f;
                voice.Player.Play();
            }
            else if (!voice.Player.Playing) voice.From = null;
        }
    }

    internal void Stop()
    {
        foreach (var voice in _voices)
        {
            voice.Player.Stop();
            voice.From = null;
        }
    }
}
