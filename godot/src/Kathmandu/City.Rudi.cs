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
    private Vector3 _rudiStartTurn, _rudiCircle;
    private float _rudiFaceStart;
    private const float BowTime = .71f;

    // Run a tight loop tangent to the current heading. Sample the whole path
    // before the bow and recheck the next step if somebody walks into it.
    private Vector3 RoundPoint(float angle) =>
        _rudiCircle + (_rudiStartTurn - _rudiCircle).Rotated(Vector3.Up, angle);

    private void StartRudiTurn()
    {
        _rudiNextPlay = _rudiTakes.Next(12, 25);
        _rudiDirection = _rudiTakes.Next(2) == 0 ? 1 : -1;
        _rudiSpinLength = 1.90f + .10f * _rudiTakes.Next(4);
        _rudiStartTurn = _rudiAt;
        _rudiFaceStart = _rudiYaw;
        for (int attempt = 0; attempt < 4; attempt++, _rudiDirection *= -1)
        {
            float radius = attempt < 2 ? .35f : .265f;
            _rudiCircle = _rudiAt + Vector3.Left.Rotated(Vector3.Up, _rudiYaw) * (radius * _rudiDirection);
            Vector3 p = _rudiAt;
            for (int i = 1; i <= 16; i++)
            {
                var q = RoundPoint(_rudiDirection * Mathf.Tau * i / 16);
                if (!RudiClear(p, q, .57f) || Mathf.Abs(SurfaceY(q) - _rudiAt.Y) > .07f) break;
                if (i == 16) { _rudiSpin = -BowTime; return; }
                p = q;
            }
        }
    }

    private float RudiCircleStep(float dt)
    {
        _rudiSpin += dt;
        if (_rudiSpin == 0) _rudiSpin = .00001f;
        if (_rudiSpin < 0)
        {
            _rudiSpeed = 0;
            float t = _rudiSpin + BowTime;
            return Mathf.SmoothStep(0, .28f, t) * (1 - Mathf.SmoothStep(.40f, BowTime, t));
        }
        // Ease into the trot and brake on the last two steps. Through the
        // middle of the loop there is room to lean into a steady turn.
        float u = Mathf.Clamp(_rudiSpin / _rudiSpinLength, 0, 1);
        const float ramp = .20f;
        float eased = u < ramp ? .5f * u * u / ramp :
            u > 1 - ramp ? 1 - ramp - .5f * (1 - u) * (1 - u) / ramp : u - ramp / 2;
        float angle = _rudiDirection * Mathf.Tau * eased / (1 - ramp);
        var next = RudiFloor(RoundPoint(angle));
        if (!RudiClear(_rudiAt, next, .57f))
        {
            _rudiSpin = _rudiSpeed = 0;
            return 0;
        }
        _rudiSpeed = ((_rudiAt - next) with { Y = 0 }).Length() / dt;
        _rudiAt = next;
        _rudiYaw = _rudiFaceStart + angle;
        if (u >= 1) _rudiSpin = _rudiSpeed = 0;
        return 0;
    }

    private void RudiStep(float dt)
    {
        _rudiClock += dt;
        float last = _rudiYaw;
        _rudiSit = _rudiJump = 0;
        _rudiSlope = Basis.Identity;
        bool car = RideRudi(dt);
        bool greeting = !car && GreetRudi(dt);
        // Stay under the veranda, out of the central doorway. The same
        // companion pathfinder brings him back to heel on the way out.
        bool visiting = Shechen.Site.Inside(Player) > 0;
        bool free = !car && !greeting && !Loading && _pets == null && !AtDoor && !visiting;
        bool waiting = free && _feet.Velocity.LengthSquared() < .08f;
        if (!waiting || _rudiTracks.Count == 0 || Player.DistanceSquaredTo(_rudiAt) > 4) _rudiSpin = 0;
        if (!car && !greeting && _rudiSpin == 0)
            FollowRudi(dt, visiting ? Shechen.Site.Point(-2.46f,2.62f) : null);
        _rudi.Root.Visible = _rudiAboard || _rudiTracks.Count != 0;
        if (!_rudi.Root.Visible) return;

        _ride.Step(dt, Driving && !AtDoor);
        bool rest = waiting && _rudiSpeed < .1f && _rudiSpin == 0;
        _rudiIdle = rest ? _rudiIdle + dt : 0;
        if (rest && (_rudiNextPlay -= dt) <= 0 && _rudiIdle > .6f) StartRudiTurn();
        float bow = _rudiSpin != 0 ? RudiCircleStep(dt) : 0;
        _rudiBow = Mathf.MoveToward(_rudiBow, bow, dt * 6);
        if (free && (_rudiNextCall -= dt) <= 0 && _rudiSpin == 0 && _rudiSpeed < 2.8f)
        {
            _rudiVoice = .34f;
            _rudiNextCall = _rudiTakes.Next(19, 43);
            _rudi.Bark(_rudiTakes.Next(5), 1.12f + .055f * _rudiTakes.Next(4));
        }
        _rudiVoice = Mathf.Max(0, _rudiVoice - dt);
        float sound = .34f - _rudiVoice;
        float bark = Mathf.SmoothStep(0, .086f, sound) * (1 - Mathf.SmoothStep(.122f, .322f, sound));
        float turn = Mathf.AngleDifference(last, _rudiYaw) / dt;
        var to = Player - _rudiAt;
        float face = Mathf.AngleDifference(_rudiYaw, Mathf.Atan2(-to.X, -to.Z));
        float look = _rudiAboard ? _ride.Watch : rest && _rudiSpin == 0 ? Mathf.Clamp(face, -.76f, .76f) : 0;
        // A short listening tilt, then hold still. The eyes and nose
        // turn towards the path just before the feet follow out of a bow.
        float listen = Mathf.PosMod(_rudiIdle, 6.6f);
        float tilt = _rudiAboard ? .12f * _ride.Shift : rest ? .21f *
            (Mathf.SmoothStep(.12f, .64f, listen) - Mathf.SmoothStep(1.44f, 2.10f, listen)) : 0;
        if (_rudiSpin < 0) look = _rudiDirection * .41f * Mathf.SmoothStep(-.36f, 0, _rudiSpin);
        else if (_rudiSpin > 0) look = Mathf.Clamp(turn * .078f, -.34f, .34f);
        _rudiLook = Mathf.Lerp(_rudiLook, look, 1 - Mathf.Exp(-7 * dt));
        _rudiTilt = Mathf.Lerp(_rudiTilt, tilt, 1 - Mathf.Exp(-5 * dt));
        float pitch = _rudiAboard ? -.13f * _ride.Lie :
            rest && _rudiSpin == 0 ? .214f + .30f * Mathf.Abs(tilt) : 0;
        _rudi.Root.Transform = new(_rudiSlope * new Basis(Vector3.Up, _rudiYaw), _rudiAt);
        _rudi.Pose(dt, _rudiClock, _rudiSpeed, _rudiSit > 0 || _rudiJump > 0 ? 0 : turn, _leap, _rudiSit, _rudiRear,
            _rudiPawL, _rudiPawR, _rudiRear > 0 ? OwnEye().Origin : default, _rudiBow, bark, _rudiTilt, _rudiLook, pitch,
            _ride.Lie, _ride.Asleep, _rudiAboard ? _ride.Shift : 0, SurfaceY,
            // On exit he is already running on the road while the driver
            // is still waiting for him to clear the sill.
            _leap.Active ? _leap.OnRoad : _rudiSit == 0 && _rudiAt.Y - SurfaceY(_rudiAt) < .06f, _valley.Day.Rain);
    }
}
