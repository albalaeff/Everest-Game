using System;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>The walk round the Boudhanath Stupa: clockwise, a hand on the prayer wheels. E sends the hand once along the
/// wheels in front of one who stands, and lays it on them for as long as one walks on.</summary>
public partial class City
{
    // Where the walker keeps to: near enough to reach the wheels, clear of the piers at the corners.
    private const float Beside = .56f, Within = 1.35f, KoraPace = 1.55f, Stroke = .85f;
    // How far out one steps to pass somebody slower, and how far the hand still reaches.
    private const float Passing = 1.24f, Arm = .92f;
    private bool _turning, _pass;
    private float _onWheels, _stroke, _idle, _lap, _wrong;
    private Shrine.Precinct.Palm _palm;
    private float _reach;
    private int _wall = -1;
    private bool _told;

    // On foot in the square with both hands free, and next to the wall.
    private bool AtWheels(out Vector3 out_, out Vector3 onward, out float off)
    {
        (off, _, out_, onward) = _valley.Boudhanath.Beside(Player);
        return Trip.Stowed && !Driving && !Loading && !AtDoor && off is > 0 and < Within;
    }

    private Vector3 Gaze => Vector3.Forward.Rotated(Vector3.Up, _yaw);

    /// <summary>What E would do at the wheels, or nothing.</summary>
    private string WheelPrompt => !_turning && AtWheels(out var out_, out var onward, out _) && Gaze.Dot(-out_) > -.3f && Gaze.Dot(onward) > -.55f &&
        _valley.Boudhanath.Feel(Player, .2f).Wheel >= 0 ? "E   Turn the prayer wheels" : "";

    private bool TouchWheels()
    {
        if (_turning) { _turning = false; return true; }
        if (WheelPrompt == "") return false;
        (_turning, _stroke, _idle, _wall) = (true, 0, 0, -1);
        return true;
    }

    // The way a walker with a hand on the wheels goes: along the wall, no faster than the hand can follow, and round its corners.
    private Vector3 AlongTheWall(Vector3 wish, ref float speed)
    {
        if (!_turning || !AtWheels(out var out_, out var onward, out float off) || wish == Vector3.Zero) return wish;
        if (speed > 3 || wish.Dot(onward) < .35f) { _turning = false; return wish; }
        // A pilgrim in front goes at a slower pace: out round them, and back to the wheels.
        _pass = _visitors.InTheWay(Player, onward, _pass ? -1 : 0, 1.6f, _pass ? 1.1f : .6f);
        speed = _pass ? KoraPace + .3f : KoraPace;
        int side = _valley.Boudhanath.Beside(Player).Side;
        if (_wall >= 0 && side != _wall) _bend = Mathf.Clamp(_bend - Mathf.Tau / BoudhaPlan.Sides, -.4f, 0);
        _wall = side;
        return (onward + out_ * Mathf.Clamp(((_pass ? Passing : Beside) - off) * 2, -.45f, .45f)).Normalized();
    }

    // The gaze comes round with the wall at each corner.
    private float _bend;

    private void Kora(float dt)
    {
        Count(dt);
        if (_bend != 0)
        {
            float turn = Mathf.MoveToward(_bend, 0, dt * .55f);
            _yaw += _bend - turn;
            _bend = turn;
            if (!_turning) _bend = 0;
        }
        bool near = AtWheels(out var out_, out var onward, out float off);
        if (!near || Gaze.Dot(-out_) < -.45f || Gaze.Dot(onward) < -.7f) _turning = false;
        if (!_turning && _onWheels <= 0) return;
        float going = near ? new Vector3(_feet.Velocity.X, 0, _feet.Velocity.Z).Dot(onward) : 0;
        bool walking = going > .4f;
        // Side on, the hand goes a little ahead of the walker. Face to face, it starts by the right shoulder and passes in front.
        float along = Mathf.Clamp(Gaze.Dot(onward), 0, 1);
        float from = Mathf.Lerp(-.36f, .02f, along), to = Mathf.Lerp(.16f, .42f, along);
        if (walking) (_stroke, _idle) = (Mathf.MoveToward(_stroke, 1, dt * 2.2f), 0);
        else
        {
            _stroke = Mathf.Min(1, _stroke + dt / Stroke);
            _idle += dt;
            if (_idle > 1.6f) _turning = false;
        }
        // Finish raising the hand before the main sweep. Filter changes in stride
        // here so the moving fingers and the wheels use the very same path.
        float reach = Mathf.Lerp(from, to, walking ? .72f : Mathf.SmoothStep(.27f, .94f, _stroke));
        bool lies = _turning && (walking || _stroke < 1) && off < Arm;
        _reach = _onWheels == 0 ? reach : Mathf.Lerp(_reach, reach, 1 - MathF.Exp(-18 * dt));
        _onWheels = Mathf.MoveToward(_onWheels, lies ? 1 : 0, dt * (lies ? 3.4f : 2.6f));
        float weight = Mathf.SmoothStep(0, 1, _onWheels);
        if (weight <= 0) { _cue = default; return; }
        if (!near)
        {
            _cue = _cue with { Right = _cue.Right with { Weight = weight } };
            return;
        }

        var was = _palm;
        _palm = _valley.Boudhanath.Feel(Player, _reach);
        if (_onWheels == 1 && lies && _traveller.GripError < .008f)
            _valley.Boudhanath.Sweep(was, _palm, (was.Along - _palm.Along) / dt);

        // Brush across the crowns instead of following the gaps between drums.
        // Lift clear of each projecting red frame before the thumb passes it.
        float bay = Mathf.Abs(Mathf.Wrap(_palm.Along, -BoudhaPlan.Bay / 2, BoudhaPlan.Bay / 2));
        float depth = Mathf.Lerp(BoudhaPlan.WheelRadius - BoudhaPlan.Hung, .046f,
            Mathf.SmoothStep(BoudhaPlan.Niche - .17f, BoudhaPlan.Niche - .07f, bay));
        float surface = (_palm.At - _valley.Boudhanath.Centre).Dot(_palm.Out) - BoudhaPlan.Wall;
        var pad = _palm.At + _palm.Out * Mathf.Max(0, depth - surface) + Vector3.Up * .065f;
        // The elbow trails the stroke. Point the fingers further into the niche
        // on a long reach, letting the heel of the hand come away from the wall.
        float lean = Mathf.Lerp(.22f, .62f, Mathf.SmoothStep(from, to, _reach)) + .4f * along;
        var flat = Shrine.Precinct.Flat(_palm, lean);
        float pitch = Mathf.Lerp(.64f, .93f, Mathf.SmoothStep(.39f, .72f, off));
        var palm = new Basis(flat.Z, pitch) * flat;
        // Ease round the projecting pier. The closest wall changes abruptly
        // here, first at the fingertips and then again under the walker.
        if (_cue.Right.Brush && Mathf.Abs(_palm.Along) > BoudhaPlan.Half - .65f)
        {
            float turn = Mathf.SmoothStep(BoudhaPlan.Half - .65f, BoudhaPlan.Half - .44f, Mathf.Abs(_palm.Along));
            float follow = 1 - turn * MathF.Exp(-18 * dt);
            pad = _cue.Right.Centre.Lerp(pad, follow);
            palm = _cue.Right.Palm.Slerp(palm, follow);
        }
        _cue = new(default, new(pad, palm, weight, Brush: true), 0, 0, Free: true);
    }

    // Once round is counted from wherever the walker started, and lost by turning back.
    private void Count(float dt)
    {
        var p = Player - Stupa;
        float far = new Vector2(p.X, p.Z).Length();
        if (Driving || far is < BoudhaPlan.Wall - .5f or > BoudhaPlan.Fronts + 1)
        {
            if (far > BoudhaPlan.LaneEnd) _told = false;
            (_lap, _wrong) = (0, 0);
            return;
        }
        float metres = (p.Z * _feet.Velocity.X - p.X * _feet.Velocity.Z) / far * -dt;
        _lap = Mathf.Max(0, _lap + metres / far);
        _wrong = metres < 0 ? _wrong - metres : Mathf.Max(0, _wrong - 3 * metres);
        if (_lap > Mathf.Tau)
        {
            _lap -= Mathf.Tau;
            Say("Once round the stupa. Many walk it three times, or a hundred and eight.");
        }
        if (_wrong > 22 && !_told)
        {
            _told = true;
            Say("Everyone walks the other way here: clockwise, with the stupa on the right.");
        }
    }
}
