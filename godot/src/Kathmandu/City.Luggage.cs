using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

public partial class City
{
    private Suitcase _case = null!;
    private float _towYaw, _trail, _grasp = 1;
    private bool _outsideView;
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
        _cameraSwing = _followDistance = 0;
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
        float y = _valley.Grade.Height(p);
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
            Mathf.SmoothStep(0, 1, _grasp)), 0, 0);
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

    private void FollowCamera(float dt)
    {
        // Sweep from shoulder height inside the walking capsule. Anchor to
        // the feet so the camera never follows the head's stride or sway.
        var focus = _feet.Position + Vector3.Up * 1.55f;
        // Arc toward the loading side to see both the sill and the lifted
        // wheels. Hold this mark through the squat and the lift.
        _cameraSwing = Mathf.MoveToward(_cameraSwing, Loading ? 1 : 0, dt * .94f);
        float blend = Mathf.SmoothStep(0, 1, _cameraSwing);
        var axes = new Basis(Vector3.Up, _towYaw);
        // The tall divider at lane 03 is a visual panel above the counter.
        // Centre the follow camera through the opening, including on exit.
        float lane = (1 - Mathf.SmoothStep(2.9f, 4.9f, Mathf.Abs(Player.X - 675.5f))) *
            (1 - Mathf.SmoothStep(.55f, 1, Mathf.Abs(Player.Z - 151)));
        // A little over 3 m above the street at the default pitch.
        const float reach = 3.9f;
        float elevation = Mathf.Clamp(.37f - .68f * _pitch, -.26f, 1.08f);
        var walk = reach * (axes.Z * Mathf.Cos(elevation) + Vector3.Up * Mathf.Sin(elevation));
        walk.Z = Mathf.Lerp(walk.Z, 151 - focus.Z, lane * Mathf.SmoothStep(.74f, .98f, Mathf.Abs(axes.Z.X)));
        var shoulder = axes.X * (.74f * (1 - lane));
        walk += shoulder;
        float rise = FollowHeight(focus + walk) - focus.Y;
        // When the player looks down under a low roof, let the aim drop
        // with the blocked part of the orbit. Keep the default framing level.
        float dip = (walk.Y - rise) * Mathf.SmoothStep(.04f, 1.35f, -_pitch);
        walk.Y = rise;
        focus = focus.Lerp(Vehicle.ToGlobal(new(.08f, .35f, 2.63f)), blend);
        var offset = walk.Lerp(axes * new Vector3(2.35f, .39f, 1.17f), blend);
        // Look past the free shoulder and bring the floor up above the controls.
        float invite = GreetingRudi ? Mathf.SmoothStep(0, 1, _rudiInvite) : 0;
        if (invite > 0)
        {
            focus = focus.Lerp(Player + axes * new Vector3(-.17f, .65f, -.20f), invite);
            offset = offset.Lerp(axes * new Vector3(-1.52f, .28f, -.21f), invite);
        }
        // Clear the near plane at corners as well as the centre ray. Come
        // straight in at an obstruction and ease back out when it clears.
        const uint scenery = 1 | 2 | 4 | 8;
        var position = ChasePosition(focus, offset, scenery);
        using var sweep = new PhysicsShapeQueryParameters3D
        {
            Shape = _lens, CollisionMask = scenery, Transform = new(Basis.Identity, focus), Motion = offset
        };
        float safe = GetWorld3D().DirectSpaceState.CastMotion(sweep)[0] * offset.Length();
        float room = Mathf.Min(safe, (position - focus).Dot(offset.Normalized()));
        if (room < .85f)
        {
            _followDistance = 0;
            _traveller.External(false);
            return;
        }
        _followDistance = _followDistance <= 0 || room < _followDistance
            ? room : Mathf.Lerp(_followDistance, room, 1 - Mathf.Exp(-9 * dt));
        _traveller.External(true);
        // Keep the normal walking and loading lens throughout the swing.
        _camera.Fov = 71;
        _camera.Position = focus + offset.Normalized() * _followDistance;
        // Translate the aim with the lens so walking straight still looks
        // straight. Keep the swept origin inside the capsule, even at a wall.
        float extension = _followDistance / offset.Length();
        var aim = shoulder * extension + Vector3.Up * (.32f - dip * .58f);
        _camera.LookAt(focus + aim * ((1 - blend) * (1 - invite)));
    }
}
