using System;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Short mono samples, synthesized once. A busy pavement cannot steal
/// the listener's own step or allocate another voice for every passer-by.</summary>
internal sealed class GroundAudio
{
    private const int Takes = 3;
    private readonly AudioStreamPlayer _player = new() { VolumeDb = -21 };
    private readonly AudioStreamPlayer3D[] _voices = new AudioStreamPlayer3D[6];
    private readonly AudioStreamWav[,,] _steps = new AudioStreamWav[Enum.GetValues<GroundKind>().Length, 2, Takes];
    private readonly AudioStreamWav _spray = Make(GroundKind.Asphalt, true, 0, tyre: true);
    private readonly Random _random = new(204);

    internal GroundAudio(Node3D root)
    {
        root.AddChild(_player);
        for (int i = 0; i < _voices.Length; i++)
        {
            _voices[i] = new AudioStreamPlayer3D { Name = $"Pavement{i}", UnitSize = 2, MaxDistance = 11 };
            root.AddChild(_voices[i]);
        }
        foreach (var kind in Enum.GetValues<GroundKind>())
            for (int wet = 0; wet < 2; wet++)
                for (int take = 0; take < Takes; take++)
                    _steps[(int)kind, wet, take] = Make(kind, wet == 1, take);
    }

    internal void Stop()
    {
        _player.Stop();
        foreach (var voice in _voices) voice.Stop();
    }

    private void Local(Vector3 at, AudioStreamWav stream, float gain, float pitch)
    {
        foreach (var voice in _voices)
        {
            if (voice.Playing) continue;
            voice.Position = at;
            voice.Stream = stream;
            voice.VolumeDb = gain;
            voice.PitchScale = pitch;
            voice.Play();
            return;
        }
    }

    internal void Splash(Vector3 at) => Local(at, _spray, -15, .87f + _random.NextSingle() * .24f);

    internal void Foot(Vector3 at, GroundKind kind, bool player, bool splash)
    {
        var sample = _steps[(int)kind, splash ? 1 : 0, _random.Next(Takes)];
        float pitch = .94f + _random.NextSingle() * .12f;
        if (player)
        {
            _player.Stream = sample;
            _player.PitchScale = pitch;
            _player.Play();
        }
        else Local(at, sample, -24, pitch);
    }

    private static AudioStreamWav Make(GroundKind kind, bool splash, int take, bool tyre = false)
    {
        // Heel resonance (Hz), upper-mid grit and grain decay. Authored timbres.
        var (hz, grit, decay) = kind switch
        {
            GroundKind.Stone => (186f, .29f, 27f),
            GroundKind.Brick => (143f, .43f, 32f),
            GroundKind.Gravel => (108f, .84f, 15f),
            GroundKind.Dirt => (83f, .28f, 21f),
            GroundKind.Soil => (76f, .21f, 17f),
            GroundKind.Concrete or GroundKind.Kerb => (157f, .35f, 39f),
            _ => (113f, .47f, 26f)
        };
        const int rate = 22050;
        int count = rate / 4;
        var data = new byte[count * 2];
        var rng = new Random(396 + 17 * (int)kind + take);
        float low = 0, mid = 0, grain = 1;
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float noise = rng.NextSingle() * 2 - 1;
            low += .13f * (noise - low);
            mid += .58f * (noise - mid);
            if (i % 109 == 0) grain = .18f + rng.NextSingle();
            float body = MathF.Sin(Mathf.Tau * hz * (1.13f - .8f * t) * t);
            float heel = (.4f * body + .68f * low) * MathF.Exp(-34 * t);
            float toe = MathF.Max(0, t - .055f - take * .006f);
            float scuff = MathF.Exp(-decay * t) + 10 * toe * MathF.Exp(-21 * toe);
            float value = tyre ? 0 : heel + grit * (mid - low) * scuff * grain;
            if (splash)
                value += (tyre ? 1.6f : .91f) * mid * (grain + .24f) * MathF.Exp(-13 * t);
            float fade = Math.Min(1, Math.Min(i, count - i - 1) / 55f);
            BitConverter.TryWriteBytes(data.AsSpan(i * 2), (short)(Math.Clamp(value * fade, -1, 1) * 29500));
        }
        return new AudioStreamWav { MixRate = rate, Data = data, Format = AudioStreamWav.FormatEnum.Format16Bits };
    }
}
