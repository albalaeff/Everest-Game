using System;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Original seamless motor and tyre loops, horn and shoe transients.</summary>
internal sealed class CitySound
{
    private readonly AudioStreamPlayer _engine, _road, _horn;
    private readonly AudioStreamPlayer3D _traffic = new() { VolumeDb = -16, MaxDistance = 36, UnitSize = 6 };
    private int _lastFoot;

    public CitySound(Node root)
    {
        var rng = new Random(391);
        float Noise() => rng.NextSingle() * 2 - 1;
        static float Note(float t, float hz) => MathF.Sin(Mathf.Tau * t * hz);
        float low = 0;
        AudioStreamPlayer Make(Func<float, float> sample, bool loop)
        {
            const int rate = 22050;
            var data = new byte[rate * 2];
            for (int i = 0; i < rate; i++) BitConverter.TryWriteBytes(data.AsSpan(i * 2), (short)(Math.Clamp(sample((float)i / rate), -1, 1) * 30000));
            var audio = new AudioStreamPlayer
            {
                Stream = new AudioStreamWav
                {
                    MixRate = rate,
                    Data = data,
                    Format = AudioStreamWav.FormatEnum.Format16Bits,
                    LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
                    LoopEnd = rate
                },
                VolumeDb = -60
            };
            root.AddChild(audio);
            if (loop) audio.Play();
            return audio;
        }
        _engine = Make(t => .43f * Note(t, 40) + .26f * Note(t, 80) + .17f * Note(t, 120) + (.06f + Note(t, 40) * .05f) * Noise(), true);
        _road = Make(t => low = low * .91f + .09f * Noise(), true);
        _horn = Make(t => (Note(t, 398) + Note(t, 501)) * .38f * Mathf.SmoothStep(0, .01f, t) * (1 - Mathf.SmoothStep(.26f, .34f, t)), false);
        _horn.VolumeDb = -16;
        _traffic.Stream = _horn.Stream;
        root.AddChild(_traffic);
    }
    public void Pause(bool pause) => _engine.StreamPaused = _road.StreamPaused = pause;
    public void Horn() => _horn.Play();
    public void TrafficHorn(Vector3 source)
    {
        _traffic.Position = source + Vector3.Up;
        _traffic.PitchScale = .89f + .06f * MathF.Sin(source.X);
        _traffic.Play();
    }
    public void Update(bool driving, float rpm, float speed, bool inside, float step,
        Vector3 position, float rain, bool supported, RoadContacts contacts)
    {
        _engine.PitchScale = Math.Clamp(rpm / 1200, .65f, 4.2f);
        _engine.VolumeDb = driving ? -20 : -75;
        _road.VolumeDb = driving ? -26 + Math.Min(11, Math.Abs(speed) * .48f) : inside ? -41 : -31;
        if ((int)(step / Mathf.Pi) != _lastFoot && !driving && supported)
            contacts.Foot(position, inside, rain, player: true);
        _lastFoot = (int)(step / Mathf.Pi);
    }
}
