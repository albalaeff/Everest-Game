using System;
using Everest.Core.Kathmandu.Animals;
using Everest.Kathmandu.Animals;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    private RudiModel _rudi = null!;
    private readonly Passenger _ride = new();
    private readonly Random _rudiTakes = new(2741);
    private Vector3 _rudiAt, _rudiPawL, _rudiPawR;
    private Basis _rudiSlope = Basis.Identity;
    private float _rudiYaw, _rudiSpeed, _rudiJump, _rudiSit, _rudiRear;
    private float _rudiClock, _rudiIdle, _rudiLook, _rudiTilt, _rudiBow, _rudiSpin, _rudiSpinLength;
    private float _rudiNextPlay = 2.7f, _rudiNextCall = 7.8f, _rudiVoice;
    private int _rudiDirection;

    private void RudiStep(float dt)
    {
        _rudiClock += dt;
        float last = _rudiYaw;
        _rudiSit = _rudiJump = 0;
        _rudiSlope = Basis.Identity;
        bool car = RideRudi(dt);
        bool greeting = !car && GreetRudi(dt);
        if (!car && !greeting) FollowRudi(dt);
        _rudi.Root.Visible = _rudiAboard || _rudiTracks.Count != 0;
        if (!_rudi.Root.Visible) return;

        _ride.Step(dt, Driving && !AtDoor);
        bool free = !car && !greeting && !Loading && _pets == null && !AtDoor;
        bool rest = free && _rudiSpeed < .1f && _feet.Velocity.LengthSquared() < .08f;
        _rudiIdle = rest ? _rudiIdle + dt : 0;
        float bow = 0;
        if (rest)
        {
            _rudiNextPlay -= dt;
            if (_rudiNextPlay <= 0 && _rudiIdle > .6f)
            {
                _rudiNextPlay = _rudiTakes.Next(7, 17);
                _rudiDirection = _rudiTakes.Next(2) == 0 ? 1 : -1;
                _rudiSpinLength = 1.05f + .11f * _rudiTakes.Next(4);
                _rudiSpin = -.57f;
                // Leave room for the long tail in every direction.
                for (int i = 0; i < 8; i++)
                    if (!RudiClear(_rudiAt, _rudiAt + Vector3.Left.Rotated(Vector3.Up, i * Mathf.Tau / 8) * .25f, .51f))
                        _rudiSpin = 0;
            }
            if (_rudiSpin != 0)
            {
                static float Progress(float t, float duration) => Mathf.SmoothStep(0, duration, t);
                float old = _rudiSpin;
                _rudiSpin += dt;
                bow = Mathf.Sin(Mathf.Pi * Mathf.Clamp((_rudiSpin + .57f) / .57f, 0, 1));
                _rudiYaw += _rudiDirection * Mathf.Tau *
                    (Progress(_rudiSpin, _rudiSpinLength) - Progress(old, _rudiSpinLength));
                if (_rudiSpin >= _rudiSpinLength) _rudiSpin = 0;
            }
        }
        else _rudiSpin = 0;
        _rudiBow = Mathf.MoveToward(_rudiBow, bow, dt * 6);
        if (free && (_rudiNextCall -= dt) <= 0 && _rudiSpin == 0 && _rudiSpeed < 2.8f)
        {
            _rudiVoice = .34f;
            _rudiNextCall = _rudiTakes.Next(19, 43);
            _rudi.Bark(_rudiTakes.Next(5), 1.12f + .055f * _rudiTakes.Next(4));
        }
        _rudiVoice = Mathf.Max(0, _rudiVoice - dt);
        float bark = Mathf.Sin(_rudiVoice * (Mathf.Pi / .34f));
        float turn = Mathf.AngleDifference(last, _rudiYaw) / dt;
        var to = Player - _rudiAt;
        float face = Mathf.AngleDifference(_rudiYaw, Mathf.Atan2(-to.X, -to.Z));
        float look = _rudiAboard ? _ride.Watch : rest && _rudiSpin == 0 ? Mathf.Clamp(face, -.76f, .76f) : 0;
        float tilt = _rudiAboard ? .12f * _ride.Shift : rest ? .22f * Mathf.Sin(1.35f * _rudiIdle) : 0;
        _rudiLook = Mathf.Lerp(_rudiLook, look, 1 - Mathf.Exp(-7 * dt));
        _rudiTilt = Mathf.Lerp(_rudiTilt, tilt, 1 - Mathf.Exp(-5 * dt));
        float pitch = _rudiAboard ? -.13f * _ride.Lie : rest && _rudiSpin == 0 ? .35f : 0;
        _rudi.Root.Transform = new(_rudiSlope * new Basis(Vector3.Up, _rudiYaw), _rudiAt);
        _rudi.Pose(dt, _rudiClock, _rudiSpeed, car ? 0 : turn, _rudiJump, _rudiSit, _rudiRear,
            _rudiPawL, _rudiPawR, _rudiBow, bark, _rudiTilt, _rudiLook, pitch,
            _ride.Lie, _ride.Asleep, _rudiAboard ? _ride.Shift : 0, SurfaceY,
            // On exit he is already running on the road while the driver
            // is still waiting for him to clear the sill.
            _rudiSit == 0 && _rudiJump == 0 && _rudiAt.Y - SurfaceY(_rudiAt) < .06f, _valley.Day.Rain);
    }
}
