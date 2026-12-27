using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Shrine;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

// Every prayer wheel is heard from where it hangs: the knock of the palm, and then the wheel itself, rolling on its axle until it
// has run down. The great wheel by the monastery rolls deeper, and strikes its bell once a turn.
internal sealed partial class StupaSound
{
    // How far off a wheel can still be heard.
    private const float Audible = 22;

    // One that a hand has set going: where, how fast, when, and the sound of its own axle.
    private readonly record struct Wheel(Vector3 At, float Speed, float Since, float Pitch);

    private readonly Dictionary<Vector3, int> _known = [];
    private readonly List<Wheel> _wheels = [];
    private float[] _turning = [];
    private readonly AudioStream[] _knocks = Takes("wheel", 4);
    private readonly AudioStreamPlayer3D[] _palms;
    private readonly Choir _rolls;
    private readonly AudioStreamPlayer3D _great, _bell;

    private void Turn(Vector3 at, float speed)
    {
        if (!_near) return;
        if (!_known.TryGetValue(at, out int i))
        {
            _known.Add(at, i = _wheels.Count);
            _wheels.Add(new(at, 0, 0, .84f + .34f * _random.NextSingle()));
        }
        var wheel = _wheels[i] = _wheels[i] with { Speed = speed, Since = _time };
        if (at.DistanceSquaredTo(_ear) > Audible * Audible || Array.Find(_palms, p => !p.Playing) is not { } palm) return;
        palm.Stream = _knocks[_random.Next(_knocks.Length)];
        Sound(palm, at, Mathf.Lerp(-22, -11, Mathf.Clamp(speed / WheelRow.Fastest, 0, 1)), wheel.Pitch * (.97f + .06f * _random.NextSingle()));
    }

    // How loud a wheel rolls at some speed, one at the fastest. Just before it stands it makes no sound any more.
    private static float Rumble(float speed) => Pow(Mathf.Clamp((speed - .25f) / (WheelRow.Fastest - .25f), 0, 1), 1.25f);

    private void Wheels(float dt)
    {
        if (_turning.Length < _wheels.Count) Array.Resize(ref _turning, _wheels.Count * 2);
        for (int i = 0; i < _wheels.Count; i++)
        {
            var wheel = _wheels[i];
            float away = wheel.At.DistanceTo(_ear);
            _turning[i] = away > Audible ? 0 : Rumble(WheelRow.Left(wheel.Speed, _time - wheel.Since)) / Max(1, away);
        }
        _rolls.Step(dt, _turning.AsSpan(0, _wheels.Count));
        for (int v = 0; v < _rolls.Players.Length; v++)
        {
            if (_rolls.On(v) is not (>= 0 and var i)) continue;
            var wheel = _wheels[i];
            float speed = WheelRow.Left(wheel.Speed, _time - wheel.Since);
            // Once a turn it comes over the worn side of its axle: one hears it slow down.
            float worn = .7f + .3f * Cos(WheelRow.Gone(wheel.Speed, _time - wheel.Since));
            _rolls.Place(v, wheel.At, -5 + Mathf.LinearToDb(Rumble(speed) * worn) + _muffle, wheel.Pitch * Mathf.Lerp(.8f, 1, speed / WheelRow.Fastest));
        }
        var (at, turns) = _valley.Boudhanath.Great;
        _great.Position = at + Vector3.Up * 1.2f;
        Choir.Level(_great, -4 + Mathf.LinearToDb(Mathf.Clamp(turns / .13f, 0, 1)) + _muffle);
        _great.PitchScale = .4f + turns;
    }

    private void Strike(Vector3 at)
    {
        if (_near) Sound(_bell, at, -14, .93f);
    }
}
