using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>One recording per contact. Separate voice pools let a heel's tail
/// die away under the next step, even in a crowd or beside a passing car.</summary>
internal sealed class GroundAudio
{
    private sealed class Bank
    {
        private readonly AudioStream[] _clips;
        private readonly ContactTakes _own, _street;

        internal Bank(string name, int count = 6)
        {
            _clips = new AudioStream[count];
            for (int i = 0; i < count; i++) _clips[i] = CityRecordings.Load($"{name}{i + 1}");
            _own = new ContactTakes(count);
            _street = new ContactTakes(count);
        }

        internal AudioStream Next(bool player, Random random) =>
            _clips[(player ? _own : _street).Next(random)];
    }

    private readonly Bank _asphalt = new("asphalt"), _stone = new("stone"), _concrete = new("concrete"),
        _gravel = new("gravel"), _dirt = new("dirt"), _soil = new("soil"),
        _brick = new("brick"), _indoor = new("indoor"),
        _wet = new("wet"), _spray = new("spray");
    private readonly AudioStreamPlayer[] _boots = new AudioStreamPlayer[3];
    private readonly AudioStreamPlayer3D[] _pedestrians, _tyres;
    private readonly Random _own = new(204), _street = new(205);
    private int _next;
    private bool _inside, _cabin;

    internal GroundAudio(Node3D root)
    {
        for (int i = 0; i < _boots.Length; i++)
        {
            _boots[i] = new AudioStreamPlayer { Name = $"Footstep{i}" };
            root.AddChild(_boots[i]);
        }

        AudioStreamPlayer3D[] Pool(string name, int count, float maxDb)
        {
            var voices = new AudioStreamPlayer3D[count];
            for (int i = 0; i < count; i++)
            {
                voices[i] = new AudioStreamPlayer3D
                {
                    Name = $"{name}{i}", UnitSize = 2, MaxDistance = 11, MaxDb = maxDb
                };
                root.AddChild(voices[i]);
            }
            return voices;
        }
        _pedestrians = Pool("Pavement", 6, -17);
        _tyres = Pool("Spray", 2, -11);
    }

    internal void Stop()
    {
        foreach (var voice in _boots) voice.Stop();
        foreach (var voice in _pedestrians) voice.Stop();
        foreach (var voice in _tyres) voice.Stop();
    }

    internal void Listener(bool inside, bool cabin) => (_inside, _cabin) = (inside, cabin);

    private void Local(AudioStreamPlayer3D[] pool, Vector3 at, Bank bank, float gain, float pitch, bool indoors)
    {
        foreach (var voice in pool)
        {
            if (voice.Playing) continue;
            voice.Position = at;
            voice.Stream = bank.Next(false, _street);
            bool wall = _inside != indoors;
            voice.VolumeDb = gain - (wall ? 12 : 0) - (_cabin ? 6 : 0);
            voice.AttenuationFilterCutoffHz = wall ? 1700 : _cabin ? 2800 : 6500;
            voice.PitchScale = pitch;
            voice.Play();
            return;
        }
    }

    internal void Splash(Vector3 at, float power) =>
        Local(_tyres, at, _spray, -19 + 8 * power, .96f + .08f * _street.NextSingle(), indoors: false);

    internal void Foot(Vector3 at, GroundKind kind, bool inside, bool player, float speed, float water)
    {
        // Wet takes already contain the shoe impact. Only a filled depression
        // replaces the dry step, so the first rain leaves the paving audible.
        var bank = water > 0 ? _wet : inside ? _indoor : kind switch
        {
            GroundKind.Stone => _stone,
            GroundKind.Brick => _brick,
            GroundKind.Kerb or GroundKind.Concrete => _concrete,
            GroundKind.Gravel => _gravel,
            GroundKind.Dirt => _dirt,
            GroundKind.Soil => _soil,
            _ => _asphalt
        };
        var random = player ? _own : _street;
        float weight = Mathf.SmoothStep(0, 2.55f, speed);
        float run = Mathf.SmoothStep(2.55f, 5.55f, speed);
        float pitch = .975f + .05f * random.NextSingle() + .04f * run;
        float gain = 4 * weight + 3 * run + 2 * water + 1.6f * (random.NextSingle() - .5f);
        if (!player)
        {
            Local(_pedestrians, at, bank, -22 + gain, pitch, inside);
            return;
        }

        var voice = _boots[_next];
        _next = (_next + 1) % _boots.Length;
        voice.Stream = bank.Next(true, random);
        voice.VolumeDb = -17 + gain;
        voice.PitchScale = pitch;
        voice.Play();
    }
}
