using System;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Four mono passes shared by the moving street fleet. The airport
/// rank, player engine and horn have separate owners. No gameplay random draws.</summary>
internal sealed class TrafficAudio
{
    private const int Capacity = 4;
    private const float Range = 42;
    private readonly record struct Pass(Node3D Car, FleetKind Kind, float Cost, float Speed, bool Braking);
    private readonly Pass[] _near = new Pass[Capacity];
    private readonly Voice[] _voices = new Voice[Capacity];
    private int _count;

    internal TrafficAudio(Node3D root)
    {
        var motor = CityRecordings.Load("traffic");
        var van = CityRecordings.Load("motor1");
        var brake = CityRecordings.Load("brake");
        for (int i = 0; i < Capacity; i++)
            _voices[i] = new Voice(root, motor, van, brake, i);
    }

    internal void Begin() => _count = 0;

    internal void Offer(Node3D car, FleetKind kind, float distanceSquared, float speed, bool braking)
    {
        if (distanceSquared >= Range * Range || speed < .4f) return;
        // A small preference for a playing pass avoids swapping two sources
        // back and forth when they draw alongside each other.
        float cost = Find(car) == null ? distanceSquared : .8f * distanceSquared;
        int i = _count;
        while (i > 0 && cost < _near[i - 1].Cost)
        {
            if (i < Capacity) _near[i] = _near[i - 1];
            i--;
        }
        if (i == Capacity) return;
        _near[i] = new(car, kind, cost, speed, braking);
        _count = Math.Min(Capacity, _count + 1);
    }

    private Voice? Find(Node3D? body)
    {
        foreach (var voice in _voices)
            if (voice.Source == body) return voice;
        return null;
    }

    internal void End(float dt, float attenuationDb)
    {
        foreach (var voice in _voices) voice.Selected = false;
        for (int i = 0; i < _count; i++)
            (Find(_near[i].Car) ?? Find(null))?.Follow(_near[i], dt, attenuationDb);
        foreach (var voice in _voices)
            if (voice.Source != null && !voice.Selected) voice.Release(dt);
    }

    internal void Stop()
    {
        foreach (var voice in _voices) voice.Stop();
    }

    private sealed class Voice
    {
        private readonly AudioStreamPlayer3D _player;
        private readonly AudioStream _motor, _van;
        private readonly AudioStreamPlayer3D _brake;
        private readonly float _offset;
        private float _speed;
        internal Node3D? Source { get; private set; }
        internal bool Selected;

        internal Voice(Node3D root, AudioStream motor, AudioStream van, AudioStream brake, int index)
        {
            _motor = motor;
            _van = van;
            _brake = new AudioStreamPlayer3D
            {
                Name = $"TrafficBrake{index}", Stream = brake, UnitSize = 4,
                MaxDistance = 22, MaxDb = -18, PitchScale = .91f + .047f * index
            };
            root.AddChild(_brake);
            _offset = .213f * index;
            _player = new AudioStreamPlayer3D
            {
                Name = $"TrafficPass{index}", UnitSize = 5, MaxDistance = Range,
                VolumeDb = -60, MaxDb = -16, ProcessMode = Node.ProcessModeEnum.Pausable
            };
            root.AddChild(_player);
        }

        internal void Follow(Pass pass, float dt, float attenuationDb)
        {
            Selected = true;
            _brake.Position = _player.Position = pass.Car.Position + Vector3.Up * .5f;
            // An electric one is no more than tyres and a whine.
            float target = (pass.Kind.Silent ? -33 : pass.Kind.Bike ? -25 : -23) + Math.Min(6, pass.Speed * .5f) - attenuationDb;
            _player.VolumeDb = Mathf.MoveToward(_player.VolumeDb, target, 210 * dt);
            // Only play a pad chirp on a firm stop. Keep the motor's phase underneath.
            if (pass.Braking && _speed >= 3.2f && pass.Speed < 3.2f && _speed - pass.Speed > 5 * dt)
            {
                _brake.VolumeDb = -27 - attenuationDb;
                _brake.Play();
            }
            if (Source == null)
            {
                _player.Stream = pass.Kind.Heavy ? _van : _motor;
                _player.Play(_offset);
            }
            _player.PitchScale = (pass.Kind.Long ? .62f : pass.Kind.Heavy ? .76f : pass.Kind.Bike ? 1.34f : 1.03f) + .042f * pass.Speed;
            Source = pass.Car;
            _speed = pass.Speed;
        }

        internal void Release(float dt)
        {
            _speed = 0;
            _player.VolumeDb = Mathf.MoveToward(_player.VolumeDb, -60, 210 * dt);
            if (_player.VolumeDb <= -60) Stop();
        }

        internal void Stop()
        {
            _player.Stop();
            _brake.Stop();
            _player.VolumeDb = -60;
            Source = null;
            _speed = 0;
        }
    }
}
