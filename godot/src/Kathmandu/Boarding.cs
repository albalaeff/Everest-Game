using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>The traveller getting into the 4×4 or out of it: the door, the body, the eyes, each frame from the
/// one clock of a <see cref="DoorAct"/>. Works on the chassis, which rests on its springs; the ground is the street's.</summary>
internal sealed class Boarding
{
    /// <summary>Where one stands to take the handle, and in the angle of the open door, from the car's middle.
    /// Out of the door's sweep, and clear of the step along the sill.</summary>
    // Keep the wider upright capsule clear of the sill on a camber.
    // The longer arm still reaches the handle from this outside mark.
    internal static readonly Vector3 Beside = new(1.40f, -.67f, .54f), Within = new(1.27f, -.67f, .13f);
    /// <summary>Where one ends up after getting out: an arm from the edge of the door, however far that
    /// swings, so that it goes by in front of the face.
    /// Where a wall stops it short, nearer the back door and clear of the wall too.</summary>
    internal static Vector3 Away(float room)
    {
        // Keep the same reach to the hinge. When the leaf is stopped by a
        // wall, land farther aft and leave the standing shoulder room to turn.
        // At minimum swing keep the upright capsule outside the running board.
        var (sin, cos) = Mathf.SinCos(Mathf.Max(.26f, .635f - 2.7f * (DriverDoor.Wide - room)));
        return new(DriverDoor.Pin.X + 1.66f * sin, -.67f, DriverDoor.Pin.Z + 1.66f * cos);
    }
    /// <summary>Which way one faces there, from the car's own heading.</summary>
    internal const float Facing = .86f, Inwards = .20f, Leaving = .80f;

    internal readonly record struct Pose(Transform3D Stand, float Sit, float Roll, float Pitch, Transform3D Left, Transform3D Right,
        float LeftIn, float RightIn, Traveller.Contact Hand, Traveller.Contact Next, float LeftWheel, float RightWheel);

    private readonly ExpeditionCar _car;
    private readonly Traveller _body;
    private readonly Transform3D _outside, _within;
    private readonly Keyed _yaw, _pitch;
    private readonly float _room;
    private readonly Transform3D[] _leftStands, _rightStands;
    private Vector3 _eyeFrom, _eyeTo;
    private float _swing;

    internal DoorAct Act { get; }
    internal float Time { get; private set; }
    internal bool Done => Time >= Act.Length;
    /// <summary>How far the door has room to swing, and how far it will stand open in so many seconds.</summary>
    internal float Room => _room;
    internal float DoorIn(float seconds) => Act.Open(Mathf.Max(Time, _swing) + seconds, _room);

    // Both shoes are still planted outside before the first step towards the sill and
    // again after the last step away. The door can finish swinging as the hand lets go.
    private float WaitAt => Act.Entering ? Act.LeftSteps[0].Lifts : Act.LeftSteps[^1].Lands;
    internal bool OpenForRudi => Time >= WaitAt && _car.Door.Angle >= .985f * _room;

    /// <summary>Where the eyes are and which way they look: on the chassis, with a level horizon outside.</summary>
    internal Transform3D Eye { get; private set; }
    internal float Fov { get; private set; }
    /// <summary>Where the feet's middle is on the street, for whoever steps aside for the player.</summary>
    internal Vector3 Feet { get; private set; }

    /// <param name="outside">The feet's place and heading on the street: now, or at the end of getting out.</param>
    /// <param name="within">The same in the angle of the open door.</param>
    /// <param name="room">How far the door may swing.</param>
    /// <param name="eye">The camera now, as yaw and pitch from the car's heading, and its place.</param>
    internal Boarding(ExpeditionCar car, Traveller body, DoorAct act, Transform3D outside, Transform3D within, float room,
        Vector3 eye, float yaw, float pitch)
    {
        (_car, _body, Act, _outside, _within, _room) = (car, body, act, outside, within, room);
        (_yaw, _pitch) = act.Gaze(yaw, pitch);
        _leftStands = [Chassis(body.Standing(outside, -1)), Chassis(body.Standing(within, -1))];
        _rightStands = [Chassis(body.Standing(outside, 1)), Chassis(body.Standing(within, 1))];
        // The camera is carried by the head. What lies between the two is as it was when this
        // began, and passes into what it will be once the feet or the wheel have the camera again.
        Place(act.Length);
        var end = act.Entering ? car.GlobalTransform * Traveller.Seated(0, 0).Origin : outside * new Vector3(0, City.StandingEye, -City.EyeForward);
        _eyeTo = Turned(act.Length).Inverse() * (end - body.Head);
        Place(0);
        _eyeFrom = Turned(0).Inverse() * (eye - body.Head);
        Look();
    }

    /// <summary>A place beside the car where feet may stand, facing so far round from its heading.</summary>
    internal static Transform3D Spot(ExpeditionCar car, Vector3 at, float turn, Func<Vector3, (float Height, Vector3 Up)> ground)
    {
        float yaw = car.GlobalRotation.Y;
        var place = car.GlobalPosition + new Basis(Vector3.Up, yaw) * at;
        var (height, up) = ground(place);
        return new(new Basis(new Quaternion(Vector3.Up, up)) * new Basis(Vector3.Up, yaw + turn), place with { Y = height });
    }

    // Beside a wall one stands farther from the door, and leans in to push it.
    private float Bend(float t) => Act.Entering ? 0
        : .16f * Mathf.Clamp((DriverDoor.Wide - _room) * 10, 0, 1) * DoorAct.Ease(1.96f, 2.40f, t) * (1 - DoorAct.Ease(2.64f, 3.1f, t));

    // With the feet set farther aft the open door is to the right of
    // the shoulder. Load the outside leg for the push, then release with
    // the palm. A fully open or barely open leaf is already within reach.
    private float PushLean(float t)
    {
        if (Act.Entering) return 0;
        float reach = Mathf.SmoothStep(DriverDoor.Wide, .75f, _room) * Mathf.SmoothStep(DriverDoor.Narrow, .71f, _room);
        return -.30f * reach * DoorAct.Ease(2.02f, 2.40f, t) * (1 - DoorAct.Ease(2.55f, 2.94f, t));
    }

    private Transform3D Chassis(Transform3D street) => _car.GlobalTransform.AffineInverse() * street;

    // Level on the street, and square with the car once seated.
    private Basis Frame(float sit) => new Basis(Vector3.Up, _car.GlobalRotation.Y).Slerp(_car.GlobalBasis.Orthonormalized(), sit);
    private Basis Turned(float t) => Frame(Act.Sit.At(t)) * new Basis(Vector3.Up, _yaw.At(t));

    internal void Step(float dt, bool waitForRudi = false)
    {
        if (Act.Entering && waitForRudi) _swing = Mathf.Min(1.14f, _swing + dt);
        Time = Mathf.Min(waitForRudi ? WaitAt : Act.Length, Time + dt);
        Place(Time);
        Look();
    }

    private void Look()
    {
        float along = DoorAct.Ease(0, 1, Time / Act.Length), sit = Act.Sit.At(Time);
        var turned = Turned(Time);
        float seated = Act.Entering ? DoorAct.Ease(1.3f, Act.Length, Time) : 1 - DoorAct.Ease(0, 1.7f, Time);
        // The head goes over with the back, most of it taken up by the neck.
        Eye = new(turned * new Basis(Vector3.Right, _pitch.At(Time) - Traveller.SeatedTilt * seated) * new Basis(Vector3.Back, .16f * Act.Roll.At(Time)),
            _body.Head + turned * _eyeFrom.Lerp(_eyeTo, along));
        Fov = Mathf.Lerp(71, 85, sit);
    }

    private void Place(float t)
    {
        var car = _car.GlobalTransform;
        float walk = Act.Walk.At(t), sit = Act.Sit.At(t);
        float swing = Mathf.Max(t, _swing);
        _car.Door.Set(Act.Open(swing, _room));
        var turn = _outside.Basis.GetRotationQuaternion().Slerp(_within.Basis.GetRotationQuaternion(), Act.Turn.At(t));
        var stand = new Transform3D(new Basis(turn), _outside.Origin.Lerp(_within.Origin, walk));
        Feet = stand.Origin;
        var (left, leftIn) = Foot(Act.LeftSteps, _leftStands, -1, t);
        var (right, rightIn) = Foot(Act.RightSteps, _rightStands, 1, t);
        var door = _car.Door;
        // One hand passes from one hold to the next: both are weighed, the later over the earlier.
        var (hand, next) = Act.Entering
            ? (door.Outer(car, Act.Outer.At(swing)), door.Pull(car, Act.Pull.At(t)))
            : t < 1.5f ? (door.Release(car, Act.Lever.At(t)), door.Pull(car, Act.Pull.At(t)))
            : (default, door.Push(car, Act.Push.At(t)));
        _body.Board(_car, new(Chassis(stand), sit, Act.Roll.At(t) + PushLean(t), Act.Pitch.At(t) + Bend(t), left, right, leftIn, rightIn,
            hand, next, Act.Left.At(t), Act.Right.At(t)));
    }

    // The first step is on the street, the other over the sill; getting out has them the other way round.
    private (Transform3D Ankle, float In) Foot(DoorAct.Pace[] steps, Transform3D[] stands, int side, float t)
    {
        var (street, sill) = Act.Entering ? (steps[0], steps[1]) : (steps[1], steps[0]);
        float inside = Act.Entering ? sill.At(t) : 1 - sill.At(t);
        float near = Act.Entering ? street.At(t) : 1 - street.At(t);
        var pedal = Traveller.Pedal(side);
        var ground = Between(stands[0], stands[1], near);
        ground.Origin += Vector3.Up * (.085f * 4 * near * (1 - near));
        if (inside <= 0) return (ground, 0);
        var ankle = Between(ground, pedal, inside);
        // Over the step and the sill, under the wheel, the toe hanging a little on the way.
        var over = new Vector3(.86f, -.045f, -.27f + .04f * side);
        var pull = 2 * over - (ground.Origin + pedal.Origin) / 2;
        float r = 1 - inside;
        ankle.Origin = r * r * ground.Origin + 2 * r * inside * pull + inside * inside * pedal.Origin;
        ankle.Basis = new Basis(Vector3.Right, -.30f * 4 * inside * r) * ankle.Basis;
        return (ankle, inside);
    }

    private static Transform3D Between(Transform3D a, Transform3D b, float s) =>
        new(new Basis(a.Basis.GetRotationQuaternion().Slerp(b.Basis.GetRotationQuaternion(), s)), a.Origin.Lerp(b.Origin, s));
}
