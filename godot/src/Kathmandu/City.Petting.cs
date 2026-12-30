using System;
using Godot;

namespace Everest.Kathmandu;

/// <summary>A hand on a dog's head or a cow's brow. E lays it there, for as long as one stays; any step takes it away.</summary>
public partial class City
{
    // Seconds from one stroke to the next, and which part of them the hand lies on the fur.
    private const float Strokes = 1.75f, Lies = .64f;
    private Herd.Animal? _pets;
    private float _onFur, _strokes, _petFor, _low, _span, _near;
    private float? _beforePet;
    private float _petPitch;
    private Vector3 _hand, _out, _along;

    private bool HandsFree => Trip.Stowed && !Driving && !Loading && !AtDoor && !_turning && _onWheels <= 0;

    private string PetPrompt => _pets == null && HandsFree && _life.Animals.Within(Player, _yaw) is { Mind: var mind } ? $"E   {(mind.Self.Cow ? "Touch" : "Pet")} the {mind.Name}" : "";

    /// <summary>Whether E had to do with an animal.</summary>
    private bool Pet()
    {
        if (_pets != null) { LeaveBe(); return true; }
        if (!HandsFree || _life.Animals.Within(Player, _yaw) is not { } near || !near.Mind.Pet()) return false;
        // Stop behind the ears. Reaching down the neck puts the cuff through the crown.
        (_pets, _petFor, _strokes, _span, _near) = (near, 0, 0, near.Self.Cow ? .74f : .25f, .62f);
        _beforePet = near.Self.Cow ? null : _pitch;
        _petPitch = _pitch;
        return true;
    }

    private void LeaveBe()
    {
        _pets?.Mind.Leave();
        _pets = null;
    }

    // Down to it, near enough to reach, and the eyes on it to begin with. The walk of those moments is done here.
    private void Petting(float dt)
    {
        if (_pets == null && _onFur <= 0 && _low <= 0) return;
        // A mouse adjustment takes priority, even partway through getting up.
        if (_pitch != _petPitch || !HandsFree) _beforePet = null;
        if (_pets is { } it)
        {
            _petFor += dt;
            var (at, out_, on) = it.Body.Nap(.35f);
            var to = new Vector3(at.X, at.Y, at.Z) - Player;
            var flat = to with { Y = 0 };
            float far = flat.Length();
            if (!HandsFree || far > 1.9f || _petFor > 1 && !it.Mind.Steady && it.Mind.Doing != "petted") { LeaveBe(); return; }
            float down = Mathf.Clamp((1.16f - to.Y) / .86f, 0, 1);
            _low = Mathf.MoveToward(_low, down, dt * 1.1f);
            if (_petFor < 1.1f)
            {
                // The head a little to the right, where the hand comes from.
                float yaw = MathF.Atan2(-flat.X, -flat.Z) + .20f, eye = 1.62f - .5f * down - .22f * down;
                _yaw += Mathf.AngleDifference(_yaw, yaw) * (1 - MathF.Exp(-5 * dt));
                if (it.Self.Cow)
                    _pitch += (Mathf.Clamp(MathF.Atan2(to.Y - eye, Math.Max(far, .3f)), -1.1f, .2f) - _pitch) * (1 - MathF.Exp(-4 * dt));
            }
            bool ready = it.Mind.Steady && it.Body.Doing == "petted" && far < 1.0f && _petFor > .25f;
            _onFur = Mathf.MoveToward(_onFur, ready ? 1 : 0, dt * 2.2f);
            _strokes = ready ? (_strokes + dt / Strokes) % 1 : 0;
            // As far as the arm goes, and a step nearer if that is not far.
            if (_onFur > .9f && _traveller.GripError > .008f)
                (_span, _near) = (Math.Max(it.Self.Cow ? .3f : .16f, _span - .5f * dt), Math.Max(.46f, _near - .12f * dt));
            // Along the lie of the hair, then up and back.
            float back = _strokes < Lies ? 0 : (_strokes - Lies) / (1 - Lies);
            float first = it.Self.Cow ? .08f : 0;
            float u = _strokes < Lies ? Mathf.Lerp(first, _span, Mathf.SmoothStep(0, 1, _strokes / Lies)) : Mathf.Lerp(_span, first, Mathf.SmoothStep(0, 1, back));
            (at, out_, on) = it.Body.Nap(u);
            var hand = new Vector3(at.X, at.Y, at.Z) - Player;
            (_out, _along) = (new(out_.X, out_.Y, out_.Z), new(on.X, on.Y, on.Z));
            // The grip socket is already set in from the palm. Settle it on the coat
            // without dragging the previous frame's height down the curve of the neck.
            hand += _out * ((it.Self.Cow ? .016f : 0) + .055f * MathF.Sin(MathF.PI * back));
            float lag = it.Self.Cow ? 1 : 1 - Mathf.SmoothStep(.5f, 1, _onFur);
            _hand = _onFur < .05f ? hand : _hand.Lerp(hand, 1 - lag * MathF.Exp(-20 * dt));
        }
        else
        {
            _onFur = Mathf.MoveToward(_onFur, 0, dt * 2.8f);
            if (_beforePet is { } back && _low > 0)
                _petPitch = _pitch = Mathf.MoveToward(_pitch, back, Math.Abs(back - _pitch) * dt * 1.6f / _low);
            _low = Mathf.MoveToward(_low, 0, dt * 1.6f);
        }
        float weight = Mathf.SmoothStep(0, 1, _onFur), low = Mathf.SmoothStep(0, 1, _low) * .4f + _low * .6f;
        // The palm on the fur, the fingers away from the one it belongs to.
        var ahead = Vector3.Forward.Rotated(Vector3.Up, _yaw) * .9f + Vector3.Left.Rotated(Vector3.Up, _yaw) * .25f;
        var fingers = (ahead - _out * ahead.Dot(_out)).Normalized();
        if (!fingers.IsNormalized()) fingers = _along;
        var palm = new Basis(fingers, -_out, fingers.Cross(-_out));
        _cue = weight <= 0 && low <= 0 ? default : new(default, new(Player + _hand, palm, weight, .34f), .50f * low, 1.02f * low, Free: true);
        if (_pets is { } dog && _beforePet.HasValue && _petFor < 1.1f)
        {
            // The eye is well ahead of the feet once bent over. Aim from there
            // to the brow, independent of the hand's travel along the head.
            var brow = dog.Body.Nap(.08f).At;
            var delta = new Vector3(brow.X, brow.Y, brow.Z) - OwnEye().Origin;
            float forward = delta.Dot(Vector3.Forward.Rotated(Vector3.Up, _yaw));
            float pitch = Mathf.Clamp(MathF.Atan2(delta.Y, Math.Max(forward, .06f)), -1.47f, .2f);
            _petPitch = _pitch = Mathf.Lerp(_pitch, pitch, 1 - MathF.Exp(-5 * dt));
        }
    }

    // The way one who strokes an animal goes: a step nearer, or back, and else nowhere. A step of their own ends it.
    private Vector3 ByTheAnimal(Vector3 wish, ref float speed)
    {
        if (_pets is not { } it) return wish;
        if (wish != Vector3.Zero && _petFor > .4f) { LeaveBe(); return wish; }
        var at = it.Body.Nap(.35f).At;
        var to = new Vector3(at.X, 0, at.Z) - (Player with { Y = 0 });
        float far = to.Length();
        speed = Math.Min(1.1f, 4 * Math.Max(far - _near, _near - .18f - far));
        return far > _near + .04f ? to / far : far < _near - .2f && far > .05f ? -to / far : Vector3.Zero;
    }
}
