using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Swayambhu;
using Everest.Core.Swayambhu.Monkeys;
using Everest.Kathmandu;
using Godot;
using static System.MathF;
using Range = System.Range;

namespace Everest.Swayambhu;

/// <summary>What can be heard on the hill: the monkeys' voices, wind in the trees and the flags, prayers from the
/// monastery at their hours, the bell, the wheels under a hand, pigeons, and the visitor's own steps.</summary>
internal sealed class TempleSound
{
    private static readonly Dictionary<Call, (string Name, int Takes, float Level, float Reach)> Voices = new()
    {
        [Call.Scream] = ("monkeyScream", 5, -7, 70), [Call.Girn] = ("monkeyScream", 5, -17, 26), [Call.Coo] = ("monkeyCoo", 4, -13, 45), [Call.Bark] = ("monkeyBark", 3, -7, 70),
        [Call.Grunt] = ("monkeyGrunt", 4, -13, 30), [Call.Chatter] = ("monkeyChatter", 4, -13, 34), [Call.Smack] = ("monkeyGrunt", 4, -22, 12)
    };
    private readonly Dictionary<string, AudioStream[]> _takes = [];
    private readonly Random _dice = new(7);
    private readonly StreetStride _stride = new();
    private readonly AudioStreamPlayer3D[] _calls, _knocks;
    private readonly AudioStreamPlayer3D _flags, _puja, _bell, _coo, _roll;
    private readonly AudioStreamPlayer _wind, _step, _own;
    private readonly Vector3 _hall = new(-33, 3, 14);
    private Vector3 _ear;
    private float _time, _nextBell = 22, _nextCoo = 4, _spin;
    private int _strokes;

    internal TempleSound(Node root, Grounds place)
    {
        AudioStream City(string name) => CityRecordings.Load(name);
        foreach (var (name, takes, _, _) in Voices.Values) _takes[name] = [.. Enumerable.Range(1, takes).Select(i => Clip($"{name}{i}"))];
        foreach (var name in new[] { "clap", "shutter", "snatch" }) _takes[name] = [.. Enumerable.Range(1, 3).Select(i => Clip($"{name}{i}"))];
        foreach (var (name, takes) in new[] { ("wheel", 4), ("coo", 4), ("stone", 6), ("brick", 6) }) _takes[name] = [.. Enumerable.Range(1, takes).Select(i => City($"{name}{i}"))];
        AudioStreamPlayer3D Source(string name, AudioStream? stream, float size, float reach)
        {
            var source = new AudioStreamPlayer3D { Name = "Temple" + name, Stream = stream, VolumeDb = -80, MaxDb = 0, UnitSize = size, MaxDistance = reach };
            root.AddChild(source);
            return source;
        }
        AudioStreamPlayer Plain(string name, AudioStream? stream)
        {
            var source = new AudioStreamPlayer { Name = "Temple" + name, Stream = stream, VolumeDb = -80 };
            root.AddChild(source);
            return source;
        }
        _calls = [.. Enumerable.Range(0, 7).Select(i => Source($"Call{i}", null, 4, 60))];
        _knocks = [.. Enumerable.Range(0, 4).Select(i => Source($"Wheel{i}", null, 1.2f, 26))];
        _roll = Source("Wheels", City("wheelsRoll"), 2.4f, 26);
        _flags = Source("Flags", City("prayerFlags"), 14, 120);
        _puja = Source("Puja", City("puja"), 8, 100);
        _bell = Source("Bell", City("templeBell"), 9, 120);
        _coo = Source("Coo", null, 3.5f, 34);
        _wind = Plain("Wind", Clip("wind"));
        _step = Plain("Step", null);
        _own = Plain("Hands", null);
        foreach (var row in place.Wheels) row.Turned = Turn;
        _roll.Play();
        foreach (var loop in new[] { _flags, _puja }) loop.Play(_dice.NextSingle() * 10);
        _wind.Play();
    }

    private static AudioStream Clip(string name) => GD.Load<AudioStreamOggVorbis>($"res://sounds/temple/{name}.ogg") ?? throw new InvalidOperationException("Missing recording: " + name);
    private AudioStream Any(string name) => _takes[name][_dice.Next(_takes[name].Length)];

    internal void Pause(bool pause)
    {
        foreach (var s in new[] { _flags, _puja, _bell, _coo, _roll }.Concat(_calls).Concat(_knocks)) s.StreamPaused = pause;
        foreach (var s in new[] { _wind, _step, _own }) s.StreamPaused = pause;
    }

    internal void Step(float dt, Vector3 ear, CityDay day, Troop? troop)
    {
        (_ear, _time) = (ear, _time + dt);
        // Up on the platform the wind is steadier and the flags are close; down on the stair the trees hold it off.
        float high = Mathf.SmoothStep(HillPlan.Foot + 8, 0, ear.Y), gust = .5f + .28f * Sin(_time * .31f) + .22f * Sin(_time * .83f + 1.7f);
        _wind.VolumeDb = Mathf.Lerp(-34, -26, high * .6f + gust * .4f);
        var middle = new Vector3(HillPlan.Stupa.X, 10, HillPlan.Stupa.Y);
        var from = (ear - middle) with { Y = 0 };
        float away = from.Length();
        _flags.Position = middle + (away > .1f ? from / away : Vector3.Back) * Mathf.Clamp(away, 6, 24);
        _flags.VolumeDb = Mathf.Lerp(-26, -16, gust) - 9 * day.Rain;
        _spin = Mathf.MoveToward(_spin, 0, dt * (.05f + .12f * _spin));
        _roll.VolumeDb = -26 + Mathf.LinearToDb(_spin);
        // The monks pray at dawn and before dusk; Harati's bell is rung by whoever comes.
        _puja.Position = _hall;
        _puja.VolumeDb = Mathf.LinearToDb(Max(Hours(day, 300, 470), Hours(day, 930, 1110))) - 5;
        if ((_nextBell -= dt) < 0)
        {
            if (Hours(day, 300, 1230) > .5f)
            {
                Sound(_bell, new(-25.5f, 2.2f, -27), -11, .96f + .05f * _dice.NextSingle());
                if (_strokes == 0) _strokes = _dice.Next(1, 4);
                _strokes--;
            }
            _nextBell = _strokes > 0 ? 1.8f + _dice.NextSingle() : 25 + 50 * _dice.NextSingle();
        }
        if ((_nextCoo -= dt) < 0)
        {
            _nextCoo = 3 + 9 * _dice.NextSingle();
            if (day.Daylight > .4f && !_coo.Playing)
            {
                _coo.Stream = Any("coo");
                float a = _dice.NextSingle() * Tau;
                Sound(_coo, middle + new Vector3(Cos(a) * 9, 1.5f, Sin(a) * 9), -15, .94f + .13f * _dice.NextSingle());
            }
        }
        // Who calls moves on while calling.
        for (int i = 0; i < _calls.Length; i++) if (_callers[i] is { } m && _calls[i].Playing) _calls[i].Position = Head(m);
    }

    private readonly Monkey?[] _callers = new Monkey?[7];

    private static Vector3 Head(Monkey m) => m.Body.Rig.At[(int)Joint.Head] is var p ? new(p.X, p.Y, p.Z) : default;

    internal void Cry(Monkey m, Call call)
    {
        var (name, _, level, reach) = Voices[call];
        var at = Head(m);
        if (at.DistanceTo(_ear) > reach) return;
        int free = Array.FindIndex(_calls, c => !c.Playing);
        if (free < 0) return;
        _callers[free] = m;
        _calls[free].Stream = Any(name);
        // The small have small voices.
        float pitch = Mathf.Lerp(1.32f, .92f, Mathf.Clamp((m.Body.Size - .4f) / .6f, 0, 1)) * (.95f + .1f * _dice.NextSingle());
        Sound(_calls[free], at, level, pitch);
    }

    // Each wheel gives a knock and a creak as a palm pushes it on.
    private void Turn(Vector3 at, float speed)
    {
        float force = Mathf.Clamp(speed / Everest.Kathmandu.Shrine.WheelRow.Fastest, .2f, 1);
        _roll.Position = at;
        _spin = Min(1, _spin + .22f * force);
        if (Array.Find(_knocks, h => !h.Playing) is not { } hand) return;
        hand.Stream = Any("wheel");
        Sound(hand, at, Mathf.Lerp(-27, -17, force), .9f + .22f * _dice.NextSingle());
    }

    internal void Walk(float dt, Vector3 travel, bool stands, bool? contact)
    {
        float metres = new Vector2(travel.X, travel.Z).Length();
        // Only the bent offering and crouch poses lack a free foot track.
        bool shuffle = _stride.Advance(metres, dt, stands && contact is null);
        if (!stands || dt <= 0 || !(contact ?? shuffle)) return;
        _step.Stream = Any("stone");
        _step.VolumeDb = -21 + 3.2f * Mathf.Clamp(metres / dt / 2.5f, .4f, 2);
        _step.PitchScale = .94f + .12f * _dice.NextSingle();
        _step.Play();
    }

    private void Own(string name, float level)
    {
        _own.Stream = Any(name);
        (_own.VolumeDb, _own.PitchScale) = (level, .96f + .08f * _dice.NextSingle());
        _own.Play();
    }

    internal void Clap(Vector3 at) => Own("clap", -7);
    internal void Shutter() => Own("shutter", -12);
    internal void Rustle() => Own("snatch", -20);
    internal void Toss(Vector3 at) => Own("snatch", -26);
    internal void Snatch(Vector3 at) => Own("snatch", -8);
    internal void Bell(Vector3 at) => Sound(_bell, at + Vector3.Up, -12, 1.06f);

    private static void Sound(AudioStreamPlayer3D source, Vector3 at, float level, float pitch)
    {
        (source.Position, source.VolumeDb, source.PitchScale) = (at, level, pitch);
        source.Play();
    }

    /// <summary>One between two minutes of the day, with a quarter of an hour's slope at both ends.</summary>
    private static float Hours(CityDay day, int from, int to) => Mathf.Clamp(Min(day.Minute - from, to - day.Minute) / 15f, 0, 1);
}
