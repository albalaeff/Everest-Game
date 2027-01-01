using System;
using System.Linq;
using Everest.Core.Kathmandu.Crowds;
using Godot;

namespace Everest.Kathmandu.Asan;

/// <summary>What can be heard of single people in Asan, over the market's murmur: sellers calling
/// their goods, the shrine bells, bicycle bells, a pan of hot oil and pigeons taking off.</summary>
internal sealed partial class Crowd
{
    // One call is a seller's own: the goods, and the voice of a man or a woman.
    private static readonly (string Clip, char Trade, bool Woman)[] Calls =
    [
        ("cryPotato", 'v', false), ("cryGreens", 'v', true), ("cryMomo", 'm', false), ("cryFlowers", 'F', true),
        ("cryCloth", 't', false), ("cryCloth", 'w', false)
    ];

    private readonly AudioStream[] _calls = [.. Calls.Select(c => CityRecordings.Load(c.Clip))];
    private readonly CallVoice[] _voices = [new("AsanCall0"), new("AsanCall1")];
    private readonly AudioStreamPlayer3D _shrine = Source("AsanBell", "templeBell", -9, 6, 46);
    private readonly AudioStreamPlayer3D _ring = Source("AsanBicycle", "cycleBell", -14, 5, 32);
    private readonly AudioStreamPlayer3D _take = Source("AsanWings", "wings", -10, 4, 24);
    private readonly AudioStreamPlayer3D _pan = Source("AsanPan", "frying", -80, 1.8f, 13);
    private readonly AudioStreamPlayer3D _crate = Source("AsanCrate", "indoor2", -5, 2.6f, 20), _axle = Source("AsanAxle", null, -14, 2.2f, 16);
    private readonly float[] _quiet = new float[Calls.Length];
    private float _nextCall = 3, _nextBell, _nextTake = 4, _muffle, _oil;
    private Soul? _caller;

    // Calls can overlap. Each speaker follows only their own source, even if the next seller has started.
    private sealed class CallVoice(string name)
    {
        internal readonly AudioStreamPlayer3D Player = Source(name, null, -10, 5, 36);
        private readonly bool _silent = AudioServer.GetDriverName() == "Dummy";
        private Soul? _seller;
        private string _clip = "";
        private float _elapsed, _heard;
        private double _latency, _duration;

        internal bool Free => _seller is null && !Player.Playing;

        internal void Begin(Soul seller, string clip)
        {
            _seller = seller;
            _clip = clip;
            _elapsed = _heard = 0;
            _latency = _silent ? 0 : AudioServer.GetOutputLatency();
            _duration = Player.Stream!.GetLength();
            seller.Calling = true;
            seller.CallLips = default;
        }

        internal void Release()
        {
            if (_seller is null) return;
            (_seller.Calling, _seller.CallLips) = (false, default);
            _seller = null;
            Player.Stop();
        }

        internal void Step(float dt)
        {
            if (_seller is not { } seller || Player.StreamPaused) return;
            _elapsed += dt * Player.PitchScale;
            // Give the player's greeting priority. A call never owns the passer's speech channel.
            if (seller.Away || seller.Hears > 0 || seller.Passer is { Voicing: not Meant.None }
                || (_silent ? _elapsed >= _duration : !Player.Playing))
            {
                Release();
                return;
            }
            double cursor = _silent ? _elapsed : Player.GetPlaybackPosition()
                + (AudioServer.GetTimeSinceLastMix() - _latency) * Player.PitchScale;
            _heard = MathF.Max(_heard, (float)cursor);
            seller.CallLips = Viseme.MarketCall(_clip, _heard);
        }
    }

    private void ReleaseCalls()
    {
        foreach (var voice in _voices) voice.Release();
    }

    private static AudioStreamPlayer3D Source(string name, string? clip, float level, float size, float reach) => new()
    {
        Name = name, Stream = clip is null ? null : CityRecordings.Load(clip), VolumeDb = level, MaxDb = level + 2, UnitSize = size, MaxDistance = reach
    };

    private AudioStreamPlayer3D[]? _sources;
    private AudioStreamPlayer3D[] Sources() => _sources ??= [.. _voices.Select(v => v.Player), _shrine, _ring, _take, _pan, _crate, _axle];

    // A call or bell may still be sounding as the player rounds the corner.
    // Change its gain in place, keeping the take, pitch and lip timing.
    internal void Hear(bool inside, bool cabin)
    {
        float level = inside ? -13 : cabin ? -8 : Mathf.LinearToDb(StreetDetail.MarketGain(_player));
        if (level == _muffle) return;
        foreach (var source in Sources()) source.VolumeDb += level - _muffle;
        _muffle = level;
    }

    internal void Pause(bool pause)
    {
        foreach (var source in Sources()) source.StreamPaused = pause;
    }

    private void Sound(AudioStreamPlayer3D source, Vector3 at, float level, float pitch)
    {
        source.Position = at;
        source.VolumeDb = level + _muffle;
        source.PitchScale = pitch;
        source.Play();
    }

    // A worshipper rings the shrine's bell once on coming up to it.
    private void Worship(Soul s)
    {
        if (_nextBell > 0 || s.At.DistanceSquaredTo(_player) > 40 * 40) return;
        _nextBell = 7 + _random.NextSingle() * 9;
        Sound(_shrine, s.At + Vector3.Up * 2.2f, -9, .97f + _random.NextSingle() * .06f);
    }

    private void Ring(Ride r)
    {
        if (!_ring.Playing && r.At.DistanceSquaredTo(_player) < 26 * 26) Sound(_ring, r.At + Vector3.Up, -14, .96f + _random.NextSingle() * .1f);
    }

    // A crate set down, the props on the flags, or planks jolting over a joint in them.
    private void Knock(Haul h, float pitch, bool rolling = false)
    {
        if (h.Man.At.DistanceSquaredTo(_player) > 22 * 22) return;
        _axle.Stream ??= Handcart.Rattle();
        if (rolling) Sound(_axle, h.Cart.At + Vector3.Up * .5f, -17 - _random.NextSingle() * 5, pitch);
        else Sound(_crate, h.Man.At + Vector3.Up * .4f, -5, pitch * (.66f + _random.NextSingle() * .08f));
    }

    private void Listen(float dt)
    {
        (_nextCall, _nextBell, _nextTake) = (_nextCall - dt, _nextBell - dt, _nextTake - dt);
        for (int i = 0; i < _quiet.Length; i++) _quiet[i] -= dt;
        if (_tole.Loft.Startled > 2 && _nextTake < 0)
        {
            _nextTake = 5;
            Sound(_take, _tole.Loft.Fright + Vector3.Up * .5f, -10, .95f + _random.NextSingle() * .1f);
        }
        _tole.Loft.Startled = 0;
        foreach (var voice in _voices) voice.Step(dt);
        if (_nextCall < 0) Call();
        Fry(dt);
    }

    // The next call comes from a seller near by who has it to give, and not the one just heard.
    private void Call()
    {
        _nextCall = 1;
        var voice = Array.Find(_voices, v => v.Free);
        if (voice is null || _busy < .15f) return;
        (Soul? Who, int Call, float Want) best = (null, 0, 1e9f);
        foreach (var s in _souls)
        {
            if (!s.Keeper || s.Away || s == _caller || s.Minds is not null || s.Spot is not { } spot || spot.Trade == ' ') continue;
            if (s.Calling || s.Hears > 0 || s.Passer is { Voicing: not Meant.None }) continue;
            float d = s.At.DistanceTo(_player);
            if (d > 26) continue;
            for (int i = 0; i < Calls.Length; i++)
            {
                if (Calls[i].Trade != spot.Trade || Calls[i].Woman != s.Look.Rig.Woman || _quiet[i] > 0) continue;
                float want = d + _random.NextSingle() * 16;
                if (want < best.Want) best = (s, i, want);
            }
        }
        if (best.Who is not { } who) return;
        _caller = who;
        // The same words soon again would give the recording away.
        for (int i = 0; i < _quiet.Length; i++) if (Calls[i].Clip == Calls[best.Call].Clip) _quiet[i] = 24 + _random.NextSingle() * 14;
        _nextCall = (4 + _random.NextSingle() * 7) / Mathf.Clamp(_busy, .3f, 1);
        bool sits = who.Own is Clip.TendLow or Clip.Watch or Clip.Thread or Clip.Polish;
        // Hands with work in them stay at it: then only the voice carries.
        if (who.Clip == Clip.Wait) Play(who, Clip.Call);
        voice.Player.Stream = _calls[best.Call];
        voice.Begin(who, Calls[best.Call].Clip);
        Sound(voice.Player, who.At + Vector3.Up * (sits ? .95f : 1.5f) * who.Size, -10, .97f + who.Seed % 1 * .06f);
    }

    // One pan is enough: the nearest. It fades before it is moved to another.
    private void Fry(float dt)
    {
        Vector3? near = null;
        float least = 13 * 13;
        foreach (var s in _souls)
            if (s.Spot is { Does: Clip.Fry, Keeper: true } && !s.Away && s.At.DistanceSquaredTo(_player) is var d && d < least) (near, least) = (s.At + Vector3.Up, d);
        bool here = near is { } at && at.DistanceSquaredTo(_pan.Position) < .01f;
        _oil = Mathf.MoveToward(_oil, here ? 1 : 0, dt * 2.5f);
        if (_oil == 0)
        {
            if (_pan.Playing) _pan.Stop();
            if (near is { } next) _pan.Position = next;
            return;
        }
        _pan.VolumeDb = -8 + _muffle + Mathf.LinearToDb(_oil);
        if (!_pan.Playing) _pan.Play();
    }
}
