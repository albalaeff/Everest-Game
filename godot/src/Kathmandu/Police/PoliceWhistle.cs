using System;
using Everest.Core.Kathmandu.Traffic;
using Godot;

namespace Everest.Kathmandu.Police;

/// <summary>His whistle: one long blast as the palm goes up, two short ones as he calls a street on
/// (tools/people/whistle.py).</summary>
internal sealed class PoliceWhistle
{
    private const float Range = 120;
    private static AudioStream[]? _stop, _go;

    private readonly AudioStreamPlayer3D _player;
    private readonly float _own;
    private int _heard = -1;

    internal PoliceWhistle(Node3D figure, int index)
    {
        _stop ??= [CityRecordings.Load("whistleStop1"), CityRecordings.Load("whistleStop2")];
        _go ??= [CityRecordings.Load("whistleGo1"), CityRecordings.Load("whistleGo2")];
        // Every whistle has its own pitch.
        _own = 1 + .035f * MathF.Sin(index * 2.4f);
        _player = new AudioStreamPlayer3D
        {
            Name = "Whistle", Position = Vector3.Up * 1.62f, UnitSize = 9, MaxDistance = Range, MaxDb = -10, ProcessMode = Node.ProcessModeEnum.Pausable, AttenuationFilterCutoffHz = 5200
        };
        figure.AddChild(_player);
    }

    /// <summary>What the car's doors and windows keep out, in decibels.</summary>
    internal static float Muffled { get; set; }

    internal void Update(Officer officer, float farSquared)
    {
        if (officer.Blasts == _heard) return;
        bool first = _heard < 0;
        _heard = officer.Blasts;
        if (first || farSquared > Range * Range) return;
        _player.Stream = (officer.Long ? _stop! : _go!)[_heard & 1];
        _player.PitchScale = _own * (1 + .012f * MathF.Sin(_heard * 1.7f));
        _player.VolumeDb = -9 - Muffled;
        _player.Play();
    }
}
