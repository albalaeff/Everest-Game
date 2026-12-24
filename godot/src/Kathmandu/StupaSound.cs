using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>What can be heard at the Boudhanath Stupa: the prayer wheels under every hand, flags in the wind, the mantra
/// murmured by those who walk round and chanted in the monasteries at the hours of prayer, a bell, and the pigeons.</summary>
internal sealed class StupaSound
{
    // Beyond this nothing of it is heard, and nothing is played.
    private const float Reach = 130, FlagsHigh = 9;
    private readonly Valley _valley;
    private readonly StreetLife _life;
    private readonly Random _random = new(108);
    private readonly AudioStream[] _turns = Takes("wheel", 4), _coos = Takes("coo", 4);
    private readonly AudioStreamPlayer3D[] _hands;
    private readonly AudioStreamPlayer3D _roll, _flags, _puja, _bell, _coo, _wings;
    private readonly (AudioStreamPlayer3D Voice, float Level)[] _murmurs;
    private readonly Node3D?[] _lips = new Node3D?[2];
    private readonly Vector3[] _doors;
    private Vector3 _ear;
    private float _muffle, _spin, _time, _nextBell = 8, _nextCoo = 3, _nextWings, _nextLips;
    private int _strokes;
    private bool _near;

    internal StupaSound(Node root, Valley valley, StreetLife life)
    {
        (_valley, _life) = (valley, life);
        AudioStreamPlayer3D Source(string name, string? clip, float size, float reach)
        {
            var source = new AudioStreamPlayer3D
            {
                Name = "Boudha" + name, Stream = clip is null ? null : CityRecordings.Load(clip), VolumeDb = -80, MaxDb = 0, UnitSize = size, MaxDistance = reach
            };
            root.AddChild(source);
            return source;
        }
        _hands = [.. Enumerable.Range(0, 4).Select(i => Source($"Wheel{i}", null, 1.2f, 26))];
        _roll = Source("Wheels", "wheelsRoll", 2.4f, 26);
        _flags = Source("Flags", "prayerFlags", 14, Reach);
        _puja = Source("Puja", "puja", 7, 85);
        _bell = Source("Bell", "templeBell", 7, 85);
        _coo = Source("Coo", null, 3.5f, 32);
        _wings = Source("Wings", "wings", 4, 30);
        _murmurs = [(Source("Murmur0", "mantra1", 1.5f, 13), 0), (Source("Murmur1", "mantra2", 1.5f, 13), 0)];
        _doors = [.. BoudhaPlan.Gompas.Select(slot => Stupa + Shrine.Kit.Way(slot * Tau / BoudhaPlan.Houses) * (BoudhaPlan.Fronts + 1) + Vector3.Up * 1.9f)];
        valley.Boudhanath.Turned += Turn;
    }

    private static AudioStream[] Takes(string name, int count) => [.. Enumerable.Range(1, count).Select(i => CityRecordings.Load($"{name}{i}"))];

    private IEnumerable<AudioStreamPlayer3D> Loops() => [_roll, _flags, _puja, .. _murmurs.Select(m => m.Voice)];
    private IEnumerable<AudioStreamPlayer3D> Sources() => [.. Loops(), .. _hands, _bell, _coo, _wings];

    /// <summary>Decibels lost to the walls of a shop or the windows of the car.</summary>
    internal void Hear(bool inside, bool cabin) => _muffle = inside ? -13 : cabin ? -8 : 0;

    internal void Pause(bool pause)
    {
        foreach (var source in Sources()) source.StreamPaused = pause;
    }

    /// <summary>What is playing now and how loud, for the checks.</summary>
    internal string Playing() => string.Join(" ", Sources().Where(s => s.Playing && s.VolumeDb > -60).Select(s => $"{s.Name.ToString()[6..]}@{s.Position.DistanceTo(_ear):F1}m/{s.VolumeDb:F0}dB"));

    internal void Step(float dt, Vector3 ear, CityDay day)
    {
        (_ear, _time) = (ear, _time + dt);
        var from = (ear - Stupa) with { Y = 0 };
        float away = from.Length();
        bool near = away < Reach;
        if (near != _near)
        {
            // Loops keep their place in the crowd of sounds only while someone can hear them.
            foreach (var source in Loops())
                if (near) source.Play(_random.NextSingle() * (float)source.Stream.GetLength());
                else source.Stop();
            _near = near;
        }
        if (!near) { _spin = 0; return; }
        // The flags overhead, between the wall and the houses: gusts come and go, and rain weighs them down.
        float gust = .5f + .28f * Sin(_time * .31f) + .22f * Sin(_time * .83f + 1.7f);
        _flags.Position = Stupa + (away > .1f ? from / away : Vector3.Back) * Mathf.Clamp(away, 12, BoudhaPlan.Wall) + Vector3.Up * FlagsHigh;
        _flags.VolumeDb = Mathf.Lerp(-27, -18, gust) - 9 * day.Rain + _muffle;
        // A wheel goes on turning for a while after the hand has left it.
        _spin = Mathf.MoveToward(_spin, 0, dt * (.05f + .12f * _spin));
        _roll.VolumeDb = -26 + Mathf.LinearToDb(_spin) + _muffle;
        Pray(dt, day);
        Birds(dt, day);
    }

    // Each wheel gives a knock and a creak as a palm pushes it on.
    private void Turn(Vector3 at, float speed)
    {
        if (!_near || at.DistanceSquaredTo(_ear) > 24 * 24) return;
        float force = Mathf.Clamp(speed / Shrine.WheelRow.Fastest, .2f, 1);
        // The rumble is of the nearest wheels that turn.
        if (_spin < .15f || at.DistanceTo(_ear) < _roll.Position.DistanceTo(_ear) + 1)
            _roll.Position = _roll.Position.DistanceSquaredTo(at) > 9 ? at : _roll.Position.Lerp(at, .35f);
        _spin = Min(1, _spin + .22f * force);
        if (Array.Find(_hands, h => !h.Playing) is not { } hand) return;
        hand.Stream = _turns[_random.Next(_turns.Length)];
        Sound(hand, at, Mathf.Lerp(-29, -19, force), .9f + .22f * _random.NextSingle());
    }

    private void Pray(float dt, CityDay day)
    {
        // The monasteries' prayers, at dawn and before dusk, through the nearer one's open door.
        var door = _doors.MinBy(d => d.DistanceSquaredTo(_ear));
        float prayers = Max(Hours(day, 300, 450), Hours(day, 930, 1110));
        _puja.Position = door;
        _puja.VolumeDb = Mathf.LinearToDb(prayers) - 5 + _muffle;
        // Inside that door stands a wheel as high as a room, with a bell that it strikes once a turn.
        if ((_nextBell -= dt) < 0)
        {
            if (Hours(day, 270, 1290) > .5f)
            {
                Sound(_bell, door, -11, .93f + .01f * _random.NextSingle());
                if (_strokes == 0) _strokes = _random.Next(3, 8);
                _strokes--;
            }
            _nextBell = _strokes > 0 ? 5.2f + .7f * _random.NextSingle() : 40 + 50 * _random.NextSingle();
        }
        // Two of the men nearest to the ear say it under their breath as they walk.
        if ((_nextLips -= dt) < 0)
        {
            _nextLips = .5f;
            var men = _life.Praying(_ear, 12).ToList();
            for (int i = 0; i < _lips.Length; i++)
                if (_lips[i] is null || !men.Contains(_lips[i]!))
                    _lips[i] = _murmurs[i].Level > .02f ? null : men.Find(m => !_lips.Contains(m));
        }
        for (int i = 0; i < _murmurs.Length; i++)
        {
            ref var murmur = ref _murmurs[i];
            murmur.Level = Mathf.MoveToward(murmur.Level, _lips[i] is null ? 0 : 1, dt * 1.4f);
            if (_lips[i] is { } man && GodotObject.IsInstanceValid(man)) murmur.Voice.Position = man.Position + Vector3.Up * 1.55f;
            murmur.Voice.VolumeDb = -12 + Mathf.LinearToDb(murmur.Level) + _muffle;
        }
    }

    private void Birds(float dt, CityDay day)
    {
        (_nextCoo, _nextWings) = (_nextCoo - dt, _nextWings - dt);
        if (_valley.BoudhaBirds.Loft is not { } loft) return;
        if (loft.Startled > 2 && _nextWings < 0)
        {
            _nextWings = 5;
            Sound(_wings, loft.Fright + Vector3.Up * .5f, -8, .95f + _random.NextSingle() * .1f);
        }
        loft.Startled = 0;
        if (_nextCoo > 0 || _coo.Playing || day.Daylight < .4f) return;
        _nextCoo = 1.5f + 6 * _random.NextSingle();
        if (loft.Anybody(_random) is not { } bird) return;
        _coo.Stream = _coos[_random.Next(_coos.Length)];
        Sound(_coo, bird, -13, .94f + .13f * _random.NextSingle());
    }

    private void Sound(AudioStreamPlayer3D source, Vector3 at, float level, float pitch)
    {
        (source.Position, source.VolumeDb, source.PitchScale) = (at, level + _muffle, pitch);
        source.Play();
    }

    /// <summary>One between two minutes of the day, with a quarter of an hour's slope at both ends.</summary>
    private static float Hours(CityDay day, int from, int to) => Mathf.Clamp(Min(day.Minute - from, to - day.Minute) / 15f, 0, 1);
}
