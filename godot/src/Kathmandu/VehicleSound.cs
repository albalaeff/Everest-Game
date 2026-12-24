using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Two perspectives of the same four-cylinder diesel. The tyres
/// follow loaded contact patches independently of the engine and gearbox.</summary>
internal sealed class VehicleSound
{
    private readonly AudioStreamPlayer[] _cabin = new AudioStreamPlayer[EngineBands.Count];
    private readonly AudioStreamPlayer[] _outside = new AudioStreamPlayer[EngineBands.Count];
    private readonly AudioStreamPlayer _road, _rough, _water, _window;
    private readonly AudioStreamPlayer _horn, _brake, _doorIn, _doorOut, _latchIn, _latchOut, _starter, _stop;
    private readonly AudioStreamPlayer[] _impacts;
    private int _nextImpact;
    private float _cooldown;
    private bool _driving, _brakeArmed;
    private float _elapsed, _load, _view, _rpm = 820;
    private const float Floor = .0001f;

    internal VehicleSound(Node root)
    {
        AudioStreamPlayer Add(string clip, float gain = -80)
        {
            var player = new AudioStreamPlayer
            {
                Name = "Car_" + clip, Stream = CityRecordings.Load(clip), VolumeDb = gain
            };
            root.AddChild(player);
            return player;
        }
        for (int i = 0; i < _cabin.Length; i++)
        {
            _cabin[i] = Add($"cab{i}");
            _outside[i] = Add($"motor{i}");
        }
        _road = Add("rolling");
        _rough = Add("rough");
        _water = Add("wetRoad");
        _window = Add("window");
        _starter = Add("starter", -10);
        _stop = Add("stop", -13);
        _doorIn = Add("doorIn", -6);
        _doorOut = Add("doorOut", -5);
        _latchIn = Add("latchIn", -11);
        _latchOut = Add("latchOut", -10);
        _horn = Add("horn", -10);
        _brake = Add("brake", -17);
        _impacts = [Add("impact0"), Add("impact1"), Add("impact2")];
    }

    internal void Pause(bool pause)
    {
        foreach (var voice in _cabin) voice.StreamPaused = pause;
        foreach (var voice in _outside) voice.StreamPaused = pause;
        foreach (var voice in _impacts) voice.StreamPaused = pause;
        _road.StreamPaused = _rough.StreamPaused = _water.StreamPaused = _window.StreamPaused = pause;
        _horn.StreamPaused = _brake.StreamPaused = _doorIn.StreamPaused =
            _doorOut.StreamPaused = _latchIn.StreamPaused = _latchOut.StreamPaused = _starter.StreamPaused = _stop.StreamPaused = pause;
    }

    /// <summary>How far into their recordings the latch lets go and the door meets its frame.</summary>
    internal const float LatchAt = .16f, SlamAt = .08f;
    /// <summary>The driver's door: the click that lets it go and the slam that shuts it, heard from its two sides.</summary>
    internal void Latch(bool inside) => (inside ? _latchIn : _latchOut).Play();
    internal void Slam(bool inside) => (inside ? _doorIn : _doorOut).Play();

    internal void Horn()
    {
        if (!_horn.Playing) _horn.Play();
    }

    internal void Impact(float change)
    {
        if (_cooldown > 0) return;
        _cooldown = .38f;
        var voice = _impacts[_nextImpact];
        _nextImpact = (_nextImpact + 1) % _impacts.Length;
        float weight = Mathf.SmoothStep(1, 10, change);
        voice.VolumeDb = -21 + 15 * weight;
        voice.PitchScale = 1.08f - .19f * weight;
        voice.Play();
    }

    private static void Fade(AudioStreamPlayer voice, float target, float pitch, float response)
    {
        if (target <= Floor && !voice.Playing) return;
        float gain = float.Lerp(voice.VolumeLinear, target, response);
        if (gain <= Floor)
        {
            voice.Stop();
            voice.VolumeLinear = Floor;
            return;
        }
        voice.PitchScale = pitch;
        voice.VolumeLinear = gain;
        if (!voice.Playing) voice.Play();
    }

    internal void Update(float dt, ExpeditionCar car, bool cabin, float rain)
    {
        if (_driving != car.Running)
        {
            _driving = car.Running;
            _brakeArmed = false;
            _elapsed = 0;
            if (_driving)
            {
                _view = cabin ? 1 : 0;
                _stop.Stop();
                _starter.Play();
            }
            else
            {
                _starter.Stop();
                _stop.Play();
            }
        }
        _elapsed += dt;
        _cooldown = Math.Max(0, _cooldown - dt);
        if (!_driving && _elapsed > 1.5f && dt < .5f) return;
        float response = 1 - MathF.Exp(-20 * dt);
        _view = float.Lerp(_view, cabin ? 1 : 0, 1 - MathF.Exp(-10 * dt));
        _load = float.Lerp(_load, car.Pulling ? 1 : 0, 1 - MathF.Exp(-9 * dt));
        _rpm = float.Lerp(_rpm, Math.Max(820, car.SoundRpm), response);
        float speed = Math.Abs(car.Speed);
        // Keep the crank transient at rest. Immediate drive input takes over sooner.
        float ignition = _driving ? Math.Max(Mathf.SmoothStep(.53f, 1.12f, _elapsed),
            Mathf.SmoothStep(.1f, 1.8f, speed)) : 0;
        float level = ignition * (.18f + .14f * _load + .06f * Mathf.SmoothStep(900, 3800, _rpm));
        for (int i = 0; i < _cabin.Length; i++)
        {
            var (pitch, gain) = EngineBands.At(i, _rpm);
            Fade(_cabin[i], .83f * level * gain * MathF.Sqrt(_view), pitch, response);
            Fade(_outside[i], level * gain * MathF.Sqrt(1 - _view), pitch, response);
        }

        float roll = _driving ? car.GroundedShare * Math.Min(1, speed / 17) : 0;
        float roadPitch = .81f + Math.Min(.5f, speed * .021f);
        float wet = RoadContacts.Canopy(car.Position) ? 0 : rain;
        Fade(_road, roll * (.21f - .08f * car.LooseShare) * (1 - .25f * _view), roadPitch, response);
        Fade(_rough, .24f * roll * car.LooseShare, roadPitch, response);
        Fade(_water, roll * .23f * wet * (1 - .5f * _view), roadPitch, response);
        Fade(_window, _driving ? .20f * wet * _view : 0, 1, response);
        if (_driving && speed > 6) _brakeArmed = true;
        if (_brakeArmed && speed < 2.4f)
        {
            _brakeArmed = false;
            if (car.Braking && car.GroundedShare > 0 && car.LooseShare < .5f)
            {
                _brake.VolumeDb = -23 - 8 * _view;
                _brake.PitchScale = .85f + .07f * rain;
                _brake.Play();
            }
        }
    }
}
