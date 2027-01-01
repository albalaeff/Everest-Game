using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

public partial class City
{
    private Suitcase _case = null!;
    private float _towYaw, _trail, _grasp = 1;
    private bool _outsideView = true;
    private float _cameraSwing, _followDistance;
    private readonly SphereShape3D _lens = new() { Radius = .14f };
    private Traveller.PoseCue _cue;
    private readonly AnimatableBody3D _caseBody = new()
    {
        Name = "RollingBag", CollisionLayer = 32, CollisionMask = 0, SyncToPhysics = false
    };
    private readonly BoxShape3D _caseShell = new() { Size = new(.41f, .58f, .255f) };
    private readonly BoxShape3D _caseHandle = new() { Size = new(.22f, .38f, .056f) };

    private void BuildLuggage()
    {
        _case = new Suitcase(this);
        AddChild(_caseBody);
        _caseBody.AddChild(new CollisionShape3D { Shape = _caseShell, Position = Vector3.Up * .33f });
        ResetLuggage();
    }

    private void ResetLuggage()
    {
        ResetOnFootCamera();
        _towYaw = _yaw;
        _grasp = 1;
        _trail = 0;
        _approach = _back = false;
        _blocked = _take = _until = 0;
        Vehicle.Hatch.Set(0);
        if (Trip.Stowed) RideAlong();
        else Tow(Player, 0);
    }

    // The visual tile, zebra stripes and tarmac sit just above the airport datum.
    private float SurfaceY(Vector3 p)
    {
        float y = _valley.Grade.WalkHeight(p);
        if (p.X is > 665.5f and < 688.5f && Mathf.Abs(p.Z - 150) < 12)
            return y + .02f;
        if (p.X is > 603.5f and < 666.5f && Mathf.Abs(p.Z - 150) < 31)
        {
            float line = Mathf.Clamp(Mathf.Round((p.Z - 145) / .92f), 0, 11);
            float edge = Mathf.Max(Mathf.Abs(p.X - 655) - 1.95f, Mathf.Abs(p.Z - (145 + line * .92f)) - .235f);
            return y + .004f + .0215f * (1 - Mathf.SmoothStep(-.02f, .08f, edge));
        }
        return y;
    }

    private Transform3D TowPose(Vector3 feet, float yaw, float trail)
    {
        var axes = new Basis(Vector3.Up, yaw);
        // Lead the axle with the grip. At rest the two front casters come down
        // and the bag rolls into its standing position, alongside the shoe.
        float pitch = -.31f * trail;
        var centre = feet + axes * new Vector3(.422f, 0, .076f + .437f * trail);
        float y = SurfaceY(centre);
        float Rise(Vector3 axis, float span) =>
            (SurfaceY(centre + axis * span) - SurfaceY(centre - axis * span)) / (2 * span);
        var normal = (Vector3.Up - axes.X * Rise(axes.X, .135f) - axes.Z * Rise(axes.Z, .083f)).Normalized();
        var level = new Basis(new Quaternion(Vector3.Up, normal)) * axes;
        centre.Y = y;
        return new(level * new Basis(Vector3.Right, pitch), centre + normal * Suitcase.FloorLift(pitch));
    }

    private bool Fits(Transform3D pose, uint mask = 1 | 4 | 8 | 16)
    {
        var space = GetWorld3D().DirectSpaceState;
        using var query = new PhysicsShapeQueryParameters3D { CollisionMask = mask };
        bool Clear(BoxShape3D shape, Vector3 offset)
        {
            query.Shape = shape;
            query.Transform = new(pose.Basis, pose * offset);
            return space.IntersectShape(query, 1).Count == 0;
        }
        return Clear(_caseShell, Vector3.Up * .33f) && Clear(_caseHandle, new(0, .785f, -.078f));
    }

    private void Tow(Vector3 last, float dt)
    {
        var delta = (Player - last) with { Y = 0 };
        bool reset = dt == 0 || Player.DistanceTo(_case.World.Origin) > 2;
        float heading = reset ? _yaw : Mathf.RotateToward(_towYaw, _yaw, dt * 4.7f);
        float forward = reset ? 0 : delta.Dot(Vector3.Forward.Rotated(Vector3.Up, heading)) / dt;
        float trail = reset ? 0 : Mathf.Lerp(_trail, Mathf.SmoothStep(.05f, 2.3f, forward),
            1 - Mathf.Exp(-dt * (forward > 0 ? 9 : 7)));
        var pose = TowPose(Player, heading, trail);
        if (!reset && !Fits(pose))
        {
            // A blocked turn may still allow translation. If neither fits, stay
            // on the last supported pair of footprints and allow backing out.
            heading = _towYaw;
            trail = _trail;
            pose = TowPose(Player, heading, trail);
            if (!Fits(pose))
            {
                _feet.Position = new(last.X, Player.Y, last.Z);
                _feet.Velocity = Vector3.Zero;
                pose = _case.World;
            }
        }
        _trail = trail;
        _towYaw = heading;
        _case.Pose(pose, 1, reset ? 0 : dt, true, -.31f * trail);
        _caseBody.CollisionLayer = 32;
        _caseBody.Transform = pose;
        _grasp = Mathf.MoveToward(_grasp, 1, 3 * dt);
        TowGrip();
    }

    private void TowGrip()
    {
        _cue = new(default, Traveller.Contact.Handle(_case.World, Suitcase.Grip(1),
            Mathf.SmoothStep(0, 1, _grasp)), 0, 0, Towing: true);
    }

    // The game pauses for the document panel. The HUD still ticks, giving the
    // traveller time to stand the case up and release before the cutaway.
    internal void ParkForPassport(float dt)
    {
        _feet.Velocity = Vector3.Zero;
        _traveller.Step(_feet, Vector3.Zero, _towYaw, Mathf.Max(dt, .0001f));
        float trail = Mathf.MoveToward(_trail, 0, dt * 2.8f);
        var pose = TowPose(Player, _towYaw, trail);
        if (Fits(pose)) _trail = trail;
        else pose = _case.World;
        _case.Pose(pose, 1, dt, true, -.31f * _trail);
        _caseBody.Transform = pose;
        _grasp = Mathf.MoveToward(_grasp, 0, dt * 3);
        TowGrip();
        _traveller.Walk(_feet, _towYaw, dt, _cue);
    }

    private static readonly Vector3 Stored = new(0, Tailgate.Floor, 1.85f);

    private void RideAlong()
    {
        _caseBody.CollisionLayer = 0;
        _case.Secure(Vehicle, Stored);
        // Kora eases round a pier and releases from the previous brush pose.
        if (!_cue.Right.Brush) _cue = default;
    }

    // The signs and shop trim are visual meshes, invisible to the lens sweep.
    // Ease down before the lens reaches a low opening, without changing the
    // player's pitch or feeding the previous (possibly retracted) eye back in.
    private float FollowHeight(Vector3 eye)
    {
        float height = eye.Y;
        float across = Mathf.Abs(eye.Z - 150);
        // ArrivalBay.Roof has exposed beams and downlights as low as 3.76 m.
        // A vault lifts the whole boom above them even at the default pitch.
        float hall = Mathf.Max(Mathf.Abs(eye.X - 677) - 11.5f, across - 12);
        height = Mathf.Lerp(Mathf.Min(height, 3.48f), height, Mathf.SmoothStep(0, 1.5f, hall));
        float exit = Mathf.Max(Mathf.Abs(eye.X - 666) - 1, across - 2.3f);
        float passport = Mathf.Max(Mathf.Abs(eye.X - 676) - 1, across - 12);
        float clear = Mathf.SmoothStep(0, 2.8f, Mathf.Min(exit, passport));
        height = Mathf.Lerp(Mathf.Min(height, 2.70f), height, clear);
        foreach (var room in _valley.Stores)
        {
            if (room.Position.DistanceSquaredTo(eye) > 16 * 16) continue;
            var local = room.ToLocal(eye);
            // Stay below the awning, bell and fan. Fade out past the side walls.
            float edge = Mathf.Max(local.Z - 1.7f, -8 - local.Z);
            edge = Mathf.Max(edge, Mathf.Abs(local.X) - room.Call("half_width").AsSingle());
            float limit = room.Position.Y + Mathf.Lerp(2.01f, 2.30f, Mathf.SmoothStep(.45f, 1.8f, Mathf.Abs(local.Z)));
            height = Mathf.Min(height, Mathf.Lerp(limit, eye.Y, Mathf.SmoothStep(0, 2.4f, edge)));
        }
        return height;
    }
}
