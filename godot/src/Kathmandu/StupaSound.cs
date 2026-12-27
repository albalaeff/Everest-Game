using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>What can be heard at the Boudhanath Stupa: every prayer wheel from where it hangs, flags and awnings in the wind, steps
/// and talk across the square, the mantra murmured by those who walk round and chanted in the monasteries at the hours of
/// prayer, and the pigeons.</summary>
internal sealed partial class StupaSound
{
    // Beyond this nothing of it is heard, and nothing is played.
    private const float Reach = 130;
    private readonly Valley _valley;
    private readonly StreetLife _life;
    private readonly Random _random = new(108);
    private readonly AudioStream[] _coos = Takes("coo", 4);
    private readonly AudioStreamPlayer3D _puja, _coo, _wings;
    private readonly (AudioStreamPlayer3D Voice, float Level)[] _murmurs;
    private readonly Node3D?[] _lips = new Node3D?[2];
    private readonly Vector3[] _doors;
    private Vector3 _ear;
    private float _muffle, _time, _nextCoo = 3, _nextWings, _nextLips;
    private bool _near;

    internal StupaSound(Node root, Valley valley, StreetLife life)
    {
        (_valley, _life) = (valley, life);
        AudioStreamPlayer3D Source(string name, string? clip, float size, float reach)
        {
            var source = new AudioStreamPlayer3D
            {
                Name = "Boudha" + name, Stream = clip is null ? null : CityRecordings.Load(clip), VolumeDb = -80, UnitSize = size, MaxDistance = reach
            };
            root.AddChild(source);
            return source;
        }
        AudioStreamPlayer3D[] Many(string name, int count, string? clip, float size, float reach) =>
            [.. Enumerable.Range(0, count).Select(i => Source(name + i, clip, size, reach))];
        _palms = Many("Palm", 4, null, 1, Audible);
        _rolls = new(Many("Wheel", 10, "wheelsRoll", 1, Audible), _random);
        _great = Source("Great", "wheelsRoll", 2.5f, 36);
        _bell = Source("Bell", "templeBell", 4, 70);
        _flags = new(Many("Flags", 2, "prayerFlags", 6, 75), _random);
        _cloth = new(Many("Cloth", 2, "clothWind", 1.6f, 20), _random);
        _talk = new(Many("Talk", 3, "squareTalk", 10, 90), _random);
        _steps = Many("Steps", 2, "squareSteps", 7, 60);
        _awnings = [.. valley.FrontsNear(Stupa, BoudhaPlan.Backs).Where(f => f.Awning || f.Outside >= 0).Select(f => f.At + new Vector3(Sin(f.Yaw), 2.3f, Cos(f.Yaw)))];
        (_swaying, _rustling) = (new float[valley.Boudhanath.Lines.Count], new float[_awnings.Length]);
        // What is said and walked further off loses its edge before it fades.
        foreach (var voice in _talk.Players) (voice.AttenuationFilterCutoffHz, voice.PanningStrength) = (1100, .7f);
        foreach (var steps in _steps) (steps.AttenuationFilterCutoffHz, steps.PanningStrength) = (2200, .8f);
        _puja = Source("Puja", "puja", 7, 85);
        _coo = Source("Coo", null, 3.5f, 32);
        _wings = Source("Wings", "wings", 4, 30);
        _murmurs = [(Source("Murmur0", "mantra1", 1.5f, 13), 0), (Source("Murmur1", "mantra2", 1.5f, 13), 0)];
        _doors = [.. BoudhaPlan.Gompas.Select(slot => Stupa + Shrine.Kit.Way(slot * Tau / BoudhaPlan.Houses) * (BoudhaPlan.Fronts + 1) + Vector3.Up * 1.9f)];
        valley.Boudhanath.Turned += Turn;
        valley.Boudhanath.Struck += Strike;
    }

    private static AudioStream[] Takes(string name, int count) => [.. Enumerable.Range(1, count).Select(i => CityRecordings.Load($"{name}{i}"))];

    // Those that go on all the time, and those that go from one thing to the next.
    private IEnumerable<AudioStreamPlayer3D> Loops() => [_great, .. _steps, _puja, .. _murmurs.Select(m => m.Voice)];
    private Choir[] Choirs() => [_rolls, _flags, _cloth, _talk];
    private IEnumerable<AudioStreamPlayer3D> Sources() => [.. Loops(), .. Choirs().SelectMany(c => c.Players), .. _palms, _bell, _coo, _wings];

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
            if (!near) foreach (var choir in Choirs()) choir.Hush();
            _near = near;
        }
        if (!near) return;
        Wheels(dt);
        Wind(dt);
        People(dt, day);
        Pray(dt, day);
        Birds(dt, day);
    }

    private void Pray(float dt, CityDay day)
    {
        // The monasteries' prayers, at dawn and before dusk, through the nearer one's open door.
        var door = _doors.MinBy(d => d.DistanceSquaredTo(_ear));
        float prayers = Max(Hours(day, 300, 450), Hours(day, 930, 1110));
        _puja.Position = door;
        Choir.Level(_puja, Mathf.LinearToDb(prayers) - 5 + _muffle);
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
            Choir.Level(murmur.Voice, -12 + Mathf.LinearToDb(murmur.Level) + _muffle);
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
        (source.Position, source.PitchScale) = (at, pitch);
        Choir.Level(source, level + _muffle);
        source.Play();
    }

    /// <summary>One between two minutes of the day, with a quarter of an hour's slope at both ends.</summary>
    private static float Hours(CityDay day, int from, int to) => Mathf.Clamp(Min(day.Minute - from, to - day.Minute) / 15f, 0, 1);
}
