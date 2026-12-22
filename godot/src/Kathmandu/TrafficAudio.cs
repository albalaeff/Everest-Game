using System;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Four mono passes shared by the moving street fleet. The airport
/// rank, player engine and horn have separate owners. No gameplay random draws.</summary>
internal sealed class TrafficAudio
{
    private const int Capacity = 4;
    private const float Range = 42;
    private readonly record struct Pass(Node3D Car, float Cost, float Speed, bool Braking, bool Van);
    private readonly Pass[] _near = new Pass[Capacity];
    private readonly Voice[] _voices = new Voice[Capacity];
    private int _count;

    internal TrafficAudio(Node3D root)
    {
        var motor = Sample(false);
        var brake = Sample(true);
        for (int i = 0; i < Capacity; i++)
            _voices[i] = new Voice(root, motor, brake, i);
    }

    internal void Begin() => _count = 0;

    internal void Offer(Node3D car, float distanceSquared, float speed, bool braking, bool isVan)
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
        _near[i] = new(car, cost, speed, braking, isVan);
        _count = Math.Min(Capacity, _count + 1);
    }

    private Voice? Find(Node3D? body)
    {
        foreach (var voice in _voices)
            if (voice.Source == body) return voice;
        return null;
    }

    internal void End(float dt)
    {
        foreach (var voice in _voices) voice.Selected = false;
        for (int i = 0; i < _count; i++)
            (Find(_near[i].Car) ?? Find(null))?.Follow(_near[i], dt);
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
        private readonly AudioStreamWav _motor, _brake;
        private readonly float _offset;
        private float _speed, _tail;
        internal Node3D? Source { get; private set; }
        internal bool Selected;

        internal Voice(Node3D root, AudioStreamWav motor, AudioStreamWav brake, int index)
        {
            _motor = motor;
            _brake = brake;
            _offset = .213f * index;
            _player = new AudioStreamPlayer3D
            {
                Name = $"TrafficPass{index}", UnitSize = 5, MaxDistance = Range,
                VolumeDb = -60, MaxDb = -16, ProcessMode = Node.ProcessModeEnum.Pausable
            };
            root.AddChild(_player);
        }

        internal void Follow(Pass pass, float dt)
        {
            Selected = true;
            _player.Position = pass.Car.Position + Vector3.Up * .5f;
            float target = -26 + Math.Min(6, pass.Speed * .5f);
            _player.VolumeDb = Mathf.MoveToward(_player.VolumeDb, target, 210 * dt);
            bool finishing = _tail > 0;
            _tail = Math.Max(0, _tail - dt);
            // At the stock 8 m/s² stop, 3.2 m/s leaves a 400 ms tail.
            // The transient takes the same slot as this car’s motor.
            if (pass.Braking && _speed >= 3.2f && pass.Speed < 3.2f && _speed - pass.Speed > 5 * dt)
            {
                _player.Stream = _brake;
                _player.PitchScale = 1;
                _player.Play();
                _tail = .4f;
            }
            else if (Source == null || (finishing && _tail == 0))
            {
                _player.Stream = _motor;
                _player.Play(_offset);
            }
            if (_tail <= 0) _player.PitchScale = (pass.Van ? .79f : 1.03f) + .035f * pass.Speed;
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
            _player.VolumeDb = -60;
            Source = null;
            _speed = _tail = 0;
        }
    }

    // One-second periodic crank harmonics and band-limited tyre noise,
    // with an optional short, falling brake squeal on the stopping sample.
    private static AudioStreamWav Sample(bool stopping)
    {
        const int rate = 22050;
        int count = stopping ? rate * 2 / 5 : rate;
        var data = new byte[count * 2];
        var random = new Random(654);
        float air = 0, low = 0;
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float fade = Math.Min(1, Math.Min(i, count - i - 1) / 220f);
            air += .45f * (random.NextSingle() * 2 - 1 - air);
            low += .12f * (air - low);
            float a = Mathf.Tau * 62 * t + .42f * MathF.Sin(Mathf.Tau * 2 * t);
            float value = .22f * MathF.Sin(a) + .11f * MathF.Sin(2 * a) + .06f * MathF.Sin(3 * a) + .46f * (air - low) * fade;
            if (stopping)
            {
                float chirp = MathF.Sin(Mathf.Tau * (1670 * t - 330 * t * t) + .18f * MathF.Sin(Mathf.Tau * 19 * t));
                float envelope = MathF.Sin(Mathf.Pi * t / .4f);
                value = fade * (value * (1 - t / .4f) + .095f * chirp * envelope * envelope);
            }
            BitConverter.TryWriteBytes(data.AsSpan(i * 2), (short)(Math.Clamp(value, -1, 1) * 30000));
        }
        return new AudioStreamWav
        {
            MixRate = rate, Data = data, Format = AudioStreamWav.FormatEnum.Format16Bits,
            LoopMode = stopping ? AudioStreamWav.LoopModeEnum.Disabled : AudioStreamWav.LoopModeEnum.Forward,
            LoopEnd = count
        };
    }
}
