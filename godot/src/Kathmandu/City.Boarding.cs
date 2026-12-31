using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Getting into the 4×4 and out of it: round the car to the driver's door, the door itself, and what
/// happens where it can't open.</summary>
public partial class City
{
    private const uint Walls = 1 | 2, Traffic = 8, People = 16;
    private readonly Queue<Vector3> _round = new(); // The way to the driver's door, on the chassis
    private Boarding? _boarding;
    private bool _walksUp, _stepsOut, _strolling, _slips;
    private float _doorTime, _patience, _doorHeld;
    private Vector3 _landing;
    private Transform3D _shotFrom;
    private float _shotLeft;

    /// <summary>The traveller is busy with the car's door, and the keys that move them wait.</summary>
    internal bool AtDoor => _walksUp || _stepsOut || _slips || _boarding != null;
    internal bool WalksUp => _walksUp;
    /// <summary>How dark the picture is while someone slides across from the far door.</summary>
    internal float Fade { get; private set; }

    /// <summary>The street is heard through the glass, or through the open door.</summary>
    private bool ShutIn => _driverView && (_boarding is not { } b ? Driving :
        b.Act.Entering ? b.Time >= b.Act.Slam : b.Time < b.Act.Latch);

    private static bool Strolls() => Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.A) ||
        Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.D);

    private void GetIn()
    {
        Collected = true;
        Toast = 0;
        _driverView = !_outsideView;
        _doorTime = _patience = 0;
        // Nobody walks round a car to a door that a wall keeps shut.
        if (DoorRoom(Walls) < DriverDoor.Narrow || Spot(Boarding.Beside, Boarding.Facing, Walls) == null
            || Spot(Boarding.Within, Boarding.Inwards, Walls) == null)
        {
            _slips = true;
            return;
        }
        _walksUp = true;
        _strolling = Strolls();
        _round.Clear();
        const float beside = 1.45f, beyond = 2.75f;
        var here = Vehicle.ToLocal(Player);
        if (here.X < 1.2f)
        {
            float end = here.Z + Boarding.Beside.Z > 0 ? beyond : -beyond;
            if (here.X < -1.2f) _round.Enqueue(new(-beside, 0, end));
            else end = here.Z > 0 ? beyond : -beyond;
            _round.Enqueue(new(beside, 0, end));
        }
        _round.Enqueue(Boarding.Beside);
    }

    private void GetOut()
    {
        _stepsOut = true;
        _doorTime = _patience = 0;
        Vehicle.Held = true;
    }

    /// <summary>Leave the car as it stands, with its door shut and nobody in it or at it.</summary>
    private void ForgetDoor()
    {
        _walksUp = _stepsOut = _slips = false;
        _boarding = null;
        _rudiAboard = Driving;
        Fade = _shotLeft = 0;
        Vehicle.Held = false;
        Vehicle.Running = Driving;
        Vehicle.ShowCabin(Driving && _driverView);
        Vehicle.Door.Set(0);
    }

    /// <summary>One tick of the walk to the door, or of waiting for the wheels to stop.</summary>
    private void NearDoor(float dt)
    {
        _doorTime += dt;
        if (_stepsOut)
        {
            if (Vehicle.LinearVelocity.Length() > .06f && _doorTime < 1.5f) return;
            float room = DoorRoom(Walls | Traffic);
            if (room >= DriverDoor.Narrow && Spot(Boarding.Away(room), Boarding.Leaving, Walls | Traffic | People) is { } outside
                && Spot(Boarding.Within, Boarding.Inwards, Walls | Traffic | People) is { } within)
            {
                _stepsOut = false;
                Vehicle.Held = false;
                Vehicle.Driving = false;
                var eye = Vehicle.GlobalTransform * Traveller.Seated(_driverView ? _pitch : 0, _driverView ? _orbit : 0).Origin;
                Begin(DoorAct.Out, outside, within, room, eye, _driverView ? _orbit : 0, _driverView ? _pitch : 0);
                _feet.CollisionMask = Walls | 4 | Traffic | People;
                _feet.CollisionLayer = 32;
                _outsideView = !_driverView;
                return;
            }
            // Whoever is passing gets a moment to pass.
            if (Waits(dt)) return;
            _stepsOut = false;
            Vehicle.Held = false;
            if (FindFooting(Vehicle.Position, Vehicle.Basis.X) is { } point) (_landing, _slips) = (point, true);
            else Say("Both doors are blocked");
            return;
        }
        if (!_walksUp) return;

        bool strolls = Strolls();
        if (strolls && !_strolling) { _walksUp = false; return; } // They'd rather walk on.
        _strolling = strolls;
        float heading = Vehicle.Rotation.Y;
        var gap = (Vehicle.GlobalTransform * _round.Peek() - Player) with { Y = 0 };
        bool last = _round.Count == 1;
        if (!last && gap.Length() < .3f) { _round.Dequeue(); return; }
        // On a cross-slope, sliding an extra gravity tick back towards a
        // millimetre-sized gap can keep the stride alive indefinitely.
        // Hold the grounded mark while the shoes settle and the body turns.
        bool atHandle = last && gap.Length() < .012f && _feet.IsOnFloor();
        var from = Player;
        if (atHandle) _feet.Velocity = Vector3.Zero;
        else
        {
            float speed = last ? Mathf.Min(2.35f, .12f + 4.2f * gap.Length()) : 2.35f;
            var velocity = _feet.Velocity.MoveToward(gap.LimitLength(speed * dt) / dt, dt * 16);
            _feet.Velocity = velocity with { Y = -2 };
            _feet.MoveAndSlide();
        }
        float to = last && gap.Length() < .75f ? heading + Boarding.Facing : Mathf.Atan2(-gap.X, -gap.Z);
        float turn = Mathf.AngleDifference(_yaw, to);
        _yaw += Mathf.Sign(turn) * Mathf.Min(Mathf.Abs(turn), Mathf.Min(_outsideView ? 3.2f : 4.6f, .25f + 5.5f * Mathf.Abs(turn)) * dt);
        _pitch = Mathf.MoveToward(_pitch, -.12f, dt * .9f);
        _step += _traveller.Step(_feet, (Player - from) with { Y = 0 }, _yaw, dt);
        if (atHandle && Mathf.Abs(turn) < .02f && _traveller.Still)
        {
            float room = DoorRoom(Walls | Traffic);
            if (room >= DriverDoor.Narrow && Spot(Boarding.Within, Boarding.Inwards, Walls | Traffic | People) is { } within)
            {
                _walksUp = false;
                var here = new Transform3D(new Basis(Vector3.Up, _yaw), Player);
                if (Ground(Player) is { } ground)
                    here = new(new Basis(new Quaternion(Vector3.Up, ground.Up)) * here.Basis, Player with { Y = ground.Height });
                Begin(DoorAct.In, here, within, room, OwnEye().Origin, _yaw - heading, _pitch);
                return;
            }
            // Someone in the way, or a crate: in by whichever door there is.
            if (!Waits(dt)) (_walksUp, _slips) = (false, true);
            return;
        }
        if (_doorTime > 7)
        {
            if (OS.IsDebugBuild()) GD.Print($"KTM BOARD approach blocked at={Player} gap={gap} turn={turn:F3} still={_traveller.Still}");
            (_walksUp, _slips) = (false, true);
        }
    }

    /// <summary>For how long to stand by the shut door: a wall stays where it is, but people and traffic go by.</summary>
    private bool Waits(float dt)
    {
        const float civil = 1.2f, patient = 5;
        float before = _patience;
        _patience += dt;
        if (_patience < civil) return true;
        if (_patience >= patient || !Free(Walls) || Free(Walls | Traffic | People)) return false;
        if (before < civil) Say("Waiting until the way is clear");
        return true;

        bool Free(uint mask) => DoorRoom(mask) is var room && room >= DriverDoor.Narrow
            && Spot(Boarding.Away(room), Boarding.Leaving, mask) != null && Spot(Boarding.Within, Boarding.Inwards, mask) != null;
    }

    private void Begin(DoorAct act, Transform3D outside, Transform3D within, float room, Vector3 eye, float yaw, float pitch)
    {
        _rudiAboard = !act.Entering;
        _rudiCut = false;
        _rudiDoorWait = _rudiCrossing = 0;
        _boarding = new Boarding(Vehicle, _traveller, act, outside, within, room, eye, Mathf.Wrap(yaw, -Mathf.Pi, Mathf.Pi), pitch);
        _doorHeld = 0;
        Attend();
        if (!_driverView) MoveShot();
    }

    // The feet are where the performance has them, and the live cabin is there for eyes that enter it.
    private void Attend()
    {
        _feet.Position = _boarding!.Feet;
        _feet.Velocity = Vector3.Zero;
        Vehicle.ShowCabin(_driverView);
        _traveller.External(!_driverView);
    }

    /// <summary>One frame at the door: the body, the car and what is heard of them.</summary>
    private void PlayDoor(float dt)
    {
        var play = _boarding!;
        var act = play.Act;
        float before = play.Time;
        // Whoever is in the way of the door gets by first, for as long as that seems civil.
        if (_doorHeld < 3 && InDoorsWay(play)) _doorHeld += dt;
        else play.Step(Mathf.Min(dt, .067f), _rudiAboard != act.Entering);
        bool Now(float at) => before < at && play.Time >= at;
        Attend();
        if (Now(act.Latch - VehicleSound.LatchAt)) _sound.Latch(_driverView && !act.Entering);
        if (Now(act.Slam - VehicleSound.SlamAt)) _sound.Slam(_driverView && act.Entering);
        if (Now(act.Slam))
        {
            // It rocks on its springs, away from the slammed side.
            Vehicle.ApplyTorqueImpulse(Vehicle.Basis.Z * 58);
        }
        if (act.Entering && Now(act.Engine)) Vehicle.Running = true;
        foreach (var pace in act.LeftSteps) Tread(pace.Lands);
        foreach (var pace in act.RightSteps) Tread(pace.Lands);
        void Tread(float at)
        {
            if (Now(at) && act.Sit.At(at) < .5f) _life.Contacts.Foot(play.Feet, false, _valley.Day.Rain, player: true, speed: 1.2f);
        }
        // The seat takes the driver's weight, or gives it up.
        if (Now(act.Entering ? 1.98f : 1.1f))
            Vehicle.ApplyImpulse(Vehicle.Basis.Y * (act.Entering ? -95 : 70), Vehicle.Basis * new Vector3(.4f, 0, .1f));
        if (_driverView) (_camera.GlobalTransform, _camera.Fov) = (play.Eye, play.Fov);
        else WatchDoor();
        if (!play.Done) return;
        _boarding = null;
        if (act.Entering) Sit();
        else Stand();
        if (!_driverView) MoveShot();
    }

    private void Sit()
    {
        _feet.CollisionMask = _feet.CollisionLayer = 0;
        _outsideView = false;
        Vehicle.Driving = true;
        Vehicle.ShowCabin(_driverView);
        _yaw = Vehicle.Rotation.Y;
        _orbit = _pitch = _nav = 0;
    }

    private void Stand()
    {
        _feet.CollisionMask = Walls | 4 | Traffic | People;
        _feet.CollisionLayer = 32;
        _feet.Velocity = Vector3.Zero;
        _feet.ResetPhysicsInterpolation();
        _traveller.ResetStance();
        Vehicle.Driving = false;
        Vehicle.ShowCabin(false);
        _outsideView = !_driverView;
        _yaw = Vehicle.Rotation.Y + Boarding.Leaving;
        _pitch = -.065f;
        _orbit = _nav = _step = 0;
    }

    // Across the seats from the far door, behind a short dark cut: the way in and out where the near one can't open.
    private void Slip(float dt)
    {
        if (_slips)
        {
            if ((Fade += dt / .22f) < 1.6f) return;
            _slips = false;
            Fade = 1.4f;
            _sound.Slam(_driverView && !Driving);
            if (!Driving) { Sit(); return; }
            Stand();
            _feet.Position = _landing;
            _feet.ResetPhysicsInterpolation();
            _yaw = Vehicle.Rotation.Y;
        }
        else if (Fade > 0) Fade = Mathf.Max(0, Fade - dt / .3f);
    }

    // The camera of someone watching from behind the door, clear of walls.
    private void WatchDoor()
    {
        _camera.Fov = 60;
        var axes = new Basis(Vector3.Up, Vehicle.Rotation.Y);
        var focus = Vehicle.Position + axes * new Vector3(.75f, .3f, 0);
        _camera.Position = ChasePosition(focus, axes * new Vector3(2.7f, .95f, 2.7f), Walls | Traffic);
        _camera.LookAt(focus);
    }

    /// <summary>The outside camera moves over to its next mark instead of cutting.</summary>
    private void MoveShot() => (_shotFrom, _shotLeft) = (_camera.GlobalTransform, 1);

    private void EaseShot(float dt)
    {
        if (_shotLeft <= 0) return;
        _shotLeft -= dt / .8f;
        _camera.GlobalTransform = _camera.GlobalTransform.InterpolateWith(_shotFrom, Mathf.SmoothStep(0, 1, _shotLeft));
    }

    private (float Height, Vector3 Up)? Ground(Vector3 at)
    {
        using var down = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 1.1f, at + Vector3.Down * 1.4f, 2);
        var hit = RoadGrade.Contact(GetWorld3D().DirectSpaceState, down);
        if (hit.Count == 0) return null;
        return (hit["position"].AsVector3().Y, hit["normal"].AsVector3());
    }

    /// <summary>A place by the car, on the chassis, if someone can stand there and get to it.</summary>
    private Transform3D? Spot(Vector3 at, float turn, uint mask)
    {
        var place = Boarding.Spot(Vehicle, at, turn, p => Ground(p) ?? (p.Y - 9, Vector3.Up));
        float drop = place.Origin.Y - Vehicle.ToGlobal(at).Y;
        if (Mathf.Abs(drop) > .24f || place.Basis.Y.Y < Mathf.Cos(_feet.FloorMaxAngle)) return null;
        var space = GetWorld3D().DirectSpaceState;
        // The player turns edge-on inside the open door. At the outside
        // mark the standing capsule must be able to resume immediately.
        using var shape = new CapsuleShape3D { Radius = at == Boarding.Within ? .25f : StandingRadius, Height = StandingHeight - .1f };
        using var query = new PhysicsShapeQueryParameters3D
        {
            Shape = shape, CollisionMask = mask & ~2u, Transform = new(Basis.Identity, place.Origin + Vector3.Up * (CentreHeight + .05f))
        };
        if (space.IntersectShape(query, 1).Count != 0) return null;
        using var across = PhysicsRayQueryParameters3D.Create(Vehicle.Position, place.Origin + Vector3.Up, mask & ~People);
        return space.IntersectRay(across).Count == 0 ? place : null;
    }

    /// <summary>How far the driver's door can swing before it meets something.</summary>
    private float DoorRoom(uint mask)
    {
        float room = 0;
        for (float angle = .1f; angle < DriverDoor.Wide + .08f; angle += .08f)
        {
            if (Leaf(angle, mask)) return room - .03f;
            room = angle;
        }
        return DriverDoor.Wide;
    }

    private bool Leaf(float angle, uint mask)
    {
        using var shape = new BoxShape3D { Size = DriverDoor.LeafSize };
        using var query = new PhysicsShapeQueryParameters3D
        {
            Shape = shape, CollisionMask = mask, Transform = Vehicle.GlobalTransform * DriverDoor.Leaf(angle)
        };
        return GetWorld3D().DirectSpaceState.IntersectShape(query, 1).Count != 0;
    }

    private bool InDoorsWay(Boarding play)
    {
        float now = Vehicle.Door.Angle, next = play.DoorIn(.05f);
        if (Mathf.Abs(next - now) < .002f) return false;
        // Opening, look well ahead of it: what drives past comes faster than a door stops.
        return Leaf(next > now ? Mathf.Min(play.Room, next + .3f) : next, Traffic | People);
    }
}
