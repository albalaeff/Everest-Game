using System;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

/// <summary>The same shower heard across an open road, under eaves and through glass.
/// Only this scene's rain goes through the filter. Drips ring out from their own surfaces.</summary>
internal sealed class RainSound
{
    private readonly AudioEffectLowPassFilter _filter = new() { CutoffHz = 17500 };
    private readonly AudioStreamPlayer3D _tin, _hood, _pool, _roll;
    private readonly Thunder _echo = new();
    private readonly Random _drops = new(253);
    private float _under, _roofIn, _carIn, _poolIn, _cutoff = 17500;

    internal RainSound(Node root, AudioStreamPlayer bed)
    {
        string bus = $"KathmanduRain{root.GetInstanceId()}";
        AudioServer.AddBus();
        int index = AudioServer.BusCount - 1;
        AudioServer.SetBusName(index, bus);
        AudioServer.AddBusEffect(index, _filter);
        bed.Bus = bus;
        root.TreeExiting += () =>
        {
            int current = AudioServer.GetBusIndex(bus);
            if (current > 0) AudioServer.RemoveBus(current);
        };

        AudioStreamPlayer3D Source(string name, AudioStream clip, float size, float reach)
        {
            var voice = new AudioStreamPlayer3D
            {
                Name = name, Stream = clip, UnitSize = size, MaxDistance = reach,
                MaxDb = -11, AttenuationFilterDb = -8
            };
            root.AddChild(voice);
            return voice;
        }
        _tin = Source("AwningDrops", Drop(1640, false), 2.5f, 10);
        _hood = Source("BonnetDrops", Drop(520, false), 1.8f, 9);
        _pool = Source("PoolDrops", Drop(750, true), 1.3f, 7);
        _roll = Source("DistantThunder", Rumble(), 3500, 6000);
        _roll.PanningStrength = .5f;
        _roll.Bus = bus;
    }

    internal void Pause(bool paused) =>
        _tin.StreamPaused = _hood.StreamPaused = _pool.StreamPaused = _roll.StreamPaused = paused;

    internal float Step(float dt, bool inside, bool cabin, CityDay day, Vector3 player, ExpeditionCar car)
    {
        float cover = inside ? 1 : cabin ? .84f : StreetWeather.CoverAt(player + Vector3.Up);
        _under = float.Lerp(_under, cover, 1 - Exp(-6 * dt));
        float hall = Shechen.Site.Inside(player);
        float cutoff = 17500 * Exp(-2.75f * _under - .72f * hall);
        if (Abs(cutoff - _cutoff) > 4) _filter.CutoffHz = _cutoff = cutoff;

        if (_echo.Advance(dt, day.Flash, day.ThunderDistance))
        {
            float angle = _drops.NextSingle() * Tau;
            _roll.Position = player + new Vector3(Sin(angle), .26f, Cos(angle)) * _echo.Distance;
            _roll.VolumeDb = -12 - 4 * _under - 6 * Mathf.SmoothStep(1100, 3600, _echo.Distance);
            _roll.PitchScale = .9f + _drops.NextSingle() * .18f;
            _roll.Play();
        }

        float rain = day.Rain;
        float runoff = Max(rain, .32f * day.Wetness);
        if (runoff > .05f && (_roofIn -= dt) <= 0)
        {
            _roofIn = (.10f + _drops.NextSingle() * .38f) / runoff;
            if (StreetWeather.NearEave(player) is { } edge && edge.DistanceSquaredTo(player) < 100)
                Drip(_tin, edge, runoff, -19 - 6 * _under);
        }
        if (rain > .05f && (_carIn -= dt) <= 0)
        {
            _carIn = (.065f + _drops.NextSingle() * .16f) / rain;
            if (car.Position.DistanceSquaredTo(player) < 100)
            {
                var point = car.ToGlobal(new Vector3((_drops.NextSingle() - .5f) * 1.6f, .5f, -1 - _drops.NextSingle()));
                Drip(_hood, point, rain * (1 - StreetWeather.CoverAt(point)), cabin ? -22 : -18);
            }
        }
        if (day.Puddles > .06f && rain > .05f && !inside && !cabin && (_poolIn -= dt) <= 0)
        {
            _poolIn = (.12f + .24f * _drops.NextSingle()) / rain;
            for (int i = 0; i < 4; i++)
            {
                float angle = Tau * _drops.NextSingle();
                var at = player + new Vector3(Sin(angle), 0, Cos(angle)) * (.5f + 2.8f * _drops.NextSingle());
                float fill = StreetWeather.WaterAt(at);
                if (fill <= .1f || StreetWeather.CoverAt(at) > .5f) continue;
                Drip(_pool, at, rain * fill, -17);
                break;
            }
        }
        return rain * (1 - .65f * hall) * (1 - .75f * _under) * (inside ? .56f : cabin ? 1.1f : 1);
    }

    private void Drip(AudioStreamPlayer3D voice, Vector3 at, float strength, float gain)
    {
        if (strength < .03f || voice.Playing) return;
        voice.Position = at;
        voice.PitchScale = .78f + .49f * _drops.NextSingle();
        voice.VolumeDb = gain + Mathf.LinearToDb(Sqrt(strength)) - 3 * _drops.NextSingle();
        voice.Play();
    }

    // Render once at scene load. A small burst of spray excites sheet metal's
    // inharmonic modes or the rising pitch of a collapsing air bubble.
    private static AudioStreamWav Drop(int hz, bool water)
    {
        var noise = new Random(hz);
        return Samples(.14f, t =>
        {
            float phase = Tau * hz * t;
            float hit = (noise.NextSingle() - .5f) * Exp(-700 * t);
            float ring = water ? Sin(phase * (1 + 4 * t)) :
                Sin(phase) + .47f * Sin(phase * 1.63f) + .32f * Sin(phase * 2.71f);
            return hit + .46f * ring * Exp(-(water ? 64 : 44) * t);
        });
    }

    // Several arrivals through the valley. Two filtered noise bands give the
    // first clap more edge than the following reflections.
    private static AudioStreamWav Rumble()
    {
        var random = new Random(541);
        float low = 0, mid = 0, high = 0;
        return Samples(5, t =>
        {
            float noise = random.NextSingle() * 2 - 1;
            low += .018f * (noise - low);
            mid += .072f * (noise - mid);
            high += .28f * (noise - high);
            float Roll(float lag) => t <= lag ? 0 : (1 - Exp(-35 * (t - lag))) * Exp(-1.35f * (t - lag));
            float envelope = Roll(0) + .64f * Roll(.31f) + .52f * Roll(.92f) + .31f * Roll(1.83f);
            return Tanh(3.8f * (mid - low) * envelope + (high - mid) * Roll(0) * Exp(-3 * t));
        });
    }

    private static AudioStreamWav Samples(float seconds, Func<float, float> sample)
    {
        const int rate = 16000;
        byte[] data = new byte[2 * (int)(rate * seconds)];
        for (int i = 0; i < data.Length / 2; i++)
        {
            short pcm = (short)(Math.Clamp(sample((float)i / rate), -1, 1) * 30000);
            data[2 * i] = (byte)pcm;
            data[2 * i + 1] = (byte)(pcm >> 8);
        }
        return new AudioStreamWav { MixRate = rate, Format = AudioStreamWav.FormatEnum.Format16Bits, Data = data };
    }
}
