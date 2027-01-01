using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // The view request survives a low ceiling or wall. The face and crowd clearance follow the
    // actual lens, not the C key, including while crossing between the two views.
    private bool _showShoulder, _tightPass, _viewReady, _sampleReady;
    private float _viewTravel, _armYaw, _armPitch, _sprintFrame, _heightLag, _eyeBob, _shoulderTuck;
    private Vector3 _tickStart, _tickEnd, _footSpeed, _visualFeet;
    private float _previousStep, _currentStep, _sway;
    private readonly PhysicsShapeQueryParameters3D _lensCast = new() { CollisionMask = 1 | 2 | 4 | 8 };
    private readonly PhysicsRayQueryParameters3D _lensRay = PhysicsRayQueryParameters3D.Create(Vector3.Zero, Vector3.Zero, 1 | 2 | 4 | 8);
    private readonly SphereShape3D _closeLens = new() { Radius = .102f };

    private void ResetOnFootCamera()
    {
        _viewReady = _sampleReady = _showShoulder = _tightPass = false;
        _cameraSwing = _followDistance = _heightLag = _sprintFrame = _sway = _eyeBob = _shoulderTuck = 0;
        _footSpeed = Vector3.Zero;
    }

    // The two authoritative endpoints of the most recent tick. Never interpolate a respawn,
    // an arrival from the temple or either end of a boarding performance.
    private void SampleOnFoot(Vector3 start, float dt)
    {
        if (Driving || _boarding != null) return;
        var end = _feet.Position;
        if (!_sampleReady || start.DistanceSquaredTo(_tickEnd) > .16f || start.DistanceSquaredTo(end) > .16f)
        {
            ResetOnFootCamera();
            start = end;
            _currentStep = _step;
        }
        _sampleReady = true;
        (_tickStart, _tickEnd) = (start, end);
        (_previousStep, _currentStep) = (_currentStep, _step);
        _footSpeed = ((end - start) with { Y = 0 }) / Mathf.Max(.001f, dt);
    }

    // Use the same sample for the rig, the boom and the traveller's own eyes. A hand actually
    // gripping something stays on the physics sample of its prop. Looking around has no tick delay.
    private Vector3 RenderFeet(float dt)
    {
        bool free = Trip.Stowed && !FlightActive && _feet.IsOnFloor() && !AtDoor && !Loading && !GreetingRudi &&
            _cue.Left.Weight == 0 && _cue.Right.Weight == 0;
        float fraction = free && _sampleReady && _tickEnd == _feet.Position
            ? Mathf.Clamp((float)Engine.GetPhysicsInterpolationFraction(), 0, 1) : 1;
        var at = fraction < 1 ? _tickStart.Lerp(_tickEnd, fraction) : _feet.Position;
        float speed = _footSpeed.Length();
        float run = Mathf.SmoothStep(2.7f, 5.55f, speed);
        _sprintFrame = Mathf.Lerp(_sprintFrame, run, 1 - Mathf.Exp(-6 * dt));
        float sway = !FlightActive && _feet.IsOnFloor() && !Loading ? Mathf.SmoothStep(.1f, 1.7f, speed) : 0;
        _sway = Mathf.Lerp(_sway, sway, 1 - Mathf.Exp(-15 * dt));
        float phase = Mathf.Lerp(_previousStep, _currentStep, fraction);
        // At rest return to standing eye height, whatever the phase of the last step.
        _eyeBob = _sway * Mathf.Lerp(.008f, .012f, _sprintFrame) * Mathf.Sin(phase);
        // Dissipate a tread's rise over several draws without carrying the hips off the paving.
        float rise = _viewReady && free ? _visualFeet.Y - at.Y : 0;
        _heightLag = Mathf.Clamp((_heightLag + rise) * Mathf.Exp(-22 * dt), -.105f, .07f);
        return _visualFeet = at;
    }

    private float LensRoom(Vector3 pivot, Vector3 offset, SphereShape3D shape)
    {
        float distance = offset.Length();
        if (distance < .0001f) return 0;
        _lensCast.Shape = shape;
        _lensCast.Transform = new(Basis.Identity, pivot);
        _lensCast.Motion = offset;
        var space = GetWorld3D().DirectSpaceState;
        float fraction = space.CastMotion(_lensCast)[0];
        // A thin panel may have only a face. Keep a central ray as well as the swept near plane.
        _lensRay.From = pivot;
        _lensRay.To = pivot + offset;
        _lensRay.HitFromInside = true;
        using var hit = space.IntersectRay(_lensRay);
        float safe = fraction < 1 ? fraction * distance - .008f : distance;
        if (hit.Count > 0) safe = Mathf.Min(safe, pivot.DistanceTo(hit["position"].AsVector3()) - shape.Radius - .008f);
        return Mathf.Max(0, safe);
    }

    private (Vector3 Focus, Vector3 Offset, Vector3 Aim) FollowArm(float tuck = 0)
    {
        // Orbit just below the shoulder blades. Anchor to the feet so the
        // camera never follows the head's stride or the jacket's sway.
        var focus = _visualFeet + Vector3.Up * (1.39f + _heightLag);
        // Arc toward the loading side to see both the sill and the lifted
        // wheels. Hold this mark through the squat and the lift.
        float blend = Mathf.SmoothStep(0, 1, _cameraSwing);
        var axes = new Basis(Vector3.Up, _armYaw);
        // The tall divider at lane 03 is a visual panel above the counter.
        // Centre the follow camera through the opening, including on exit.
        float lane = (1 - Mathf.SmoothStep(2.9f, 4.9f, Mathf.Abs(_visualFeet.X - 675.5f))) *
            (1 - Mathf.SmoothStep(.55f, 1, Mathf.Abs(_visualFeet.Z - 151)));
        // Keep the route beside the shoulder as the arm extends at speed.
        // At walking pace the standing silhouette fills about 47% of the height.
        float reach = 2.82f + .42f * _sprintFrame;
        float elevation = Mathf.Clamp(.325f - .68f * _armPitch, -.26f, 1.08f);
        var walk = reach * (axes.Z * Mathf.Cos(elevation) + Vector3.Up * Mathf.Sin(elevation));
        walk.Z = Mathf.Lerp(walk.Z, 151 - focus.Z, lane * Mathf.SmoothStep(.74f, .98f, Mathf.Abs(axes.Z.X)));
        var shoulder = axes.X * ((.57f + .11f * _sprintFrame) * (1 - lane) * (1 - .8f * tuck));
        walk += shoulder;
        float rise = FollowHeight(focus + walk) - focus.Y;
        // When the player looks down under a low roof, let the aim drop
        // with the blocked part of the orbit. Keep the default framing level.
        float dip = (walk.Y - rise) * Mathf.SmoothStep(.04f, 1.35f, -_armPitch);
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
        // Shorten the aim by the same proportion as the arm to avoid pitching up at a wall.
        var aim = shoulder + Vector3.Up * (.08f - dip * .58f);
        return (focus, offset, aim * ((1 - blend) * (1 - invite)));
    }

    // In the gallery keep the boom above the near shoulder. The horizontal
    // reach eases back out beyond the doorway and over the open roof.
    private float Gallery()
    {
        var p = _valley.Boudhanath.InGuru(_visualFeet);
        if (Mathf.Abs(p.X) > 9 || p.Z < -8 || p.Z > 2.6f) return 0;
        float behind = 1 - Mathf.SmoothStep(.1f, 2.5f, p.Z);
        float stair = Mathf.SmoothStep(2.4f, 4.25f, p.X);
        float inside = 1 - Mathf.SmoothStep(9.7f, 10.39f, p.Y);
        float rear = 1 - Mathf.SmoothStep(-4.72f, -3.10f, p.Z);
        float parapet = Mathf.SmoothStep(-2.1f, -.9f, p.Z) *
            (1 - Mathf.SmoothStep(1.7f, 2.55f, Mathf.Abs(p.X)));
        // The lamp court is just four metres deep. A full outdoor orbit
        // would cross the opposite wall or catch the wheel when turning.
        return behind * Mathf.Max(.56f, Mathf.Max(Mathf.Max(inside, parapet), Mathf.Max(stair, rear)));
    }

    private void OnFootCamera(float dt)
    {
        // Cover all four near-plane corners, including a wide desktop viewport at the largest lens.
        var size = GetViewport().GetVisibleRect().Size;
        float aspect = size.X / Mathf.Max(1, size.Y);
        float radius = .006f + _camera.Near * Mathf.Sqrt(1 + .81f * .81f * (1 + aspect * aspect));
        if (!Mathf.IsEqualApprox(_closeLens.Radius, Mathf.Max(.102f, radius))) _closeLens.Radius = Mathf.Max(.102f, radius);
        if (!Mathf.IsEqualApprox(_lens.Radius, Mathf.Max(.14f, radius))) _lens.Radius = Mathf.Max(.14f, radius);
        var eye = OwnEye();
        eye.Origin += _visualFeet - _feet.Position + Vector3.Up * _heightLag;
        var pivot = _visualFeet + Vector3.Up * Mathf.Clamp(eye.Origin.Y - _visualFeet.Y, .7f, 1.56f);
        var lead = eye.Origin - pivot;
        eye.Origin = pivot + lead.LimitLength(LensRoom(pivot, lead, _closeLens));
        float eyeFov = 71 + 6 * Glance;
        if (!_viewReady)
        {
            _armYaw = _towYaw;
            _armPitch = _pitch;
            _viewTravel = _outsideView ? 1 : 0;
            _viewReady = true;
        }
        float response = 1 - Mathf.Exp(-24 * dt);
        _armYaw = Mathf.LerpAngle(_armYaw, _towYaw, response);
        _armPitch = Mathf.Lerp(_armPitch, _pitch, response);
        _cameraSwing = Mathf.MoveToward(_cameraSwing, _outsideView && Loading ? 1 : 0,
            dt * (_outsideView ? .94f : 4));
        if (!_outsideView && _viewTravel == 0)
        {
            _followDistance = _shoulderTuck = 0;
            _tightPass = false;
            SetOnFootView(eye, eyeFov, false);
            return;
        }

        var (focus, offset, aim) = FollowArm();
        float gallery = Gallery();
        if (gallery > 0)
        {
            var axes = new Basis(Vector3.Up, _armYaw);
            var near = axes * new Vector3(.46f, .86f - .35f * _armPitch, 1.34f);
            var gaze = axes * new Vector3(0, Mathf.Clamp(.92f * _armPitch - .26f, -1.42f, 1.35f), -1);
            offset = offset.Lerp(near, gallery);
            aim = aim.Lerp(near + gaze * 1.34f, gallery);
        }
        float length = offset.Length();
        float room = LensRoom(focus, offset, _lens);
        // When only the outside shoulder catches an alley wall, slide the arm
        // inward before shortening it. Test the blended arc too: trim and
        // awning heights can differ between the two clear endpoints.
        float tuck = 0;
        if (gallery == 0 && room < length - .08f && !Loading && !AtDoor && !GreetingRudi)
        {
            var inner = FollowArm(1);
            float gain = LensRoom(inner.Focus, inner.Offset, _lens) - room;
            tuck = Mathf.SmoothStep(.08f, .55f, gain);
        }
        _shoulderTuck = Mathf.Lerp(_shoulderTuck, tuck, 1 - Mathf.Exp(-(tuck > _shoulderTuck ? 18 : 6) * dt));
        if (gallery == 0 && _shoulderTuck > .001f)
        {
            (focus, offset, aim) = FollowArm(_shoulderTuck);
            length = offset.Length();
            room = LensRoom(focus, offset, _lens);
        }
        // Anticipate the corner coming across the boom. Only this early warning may ease in.
        // The current sweep is always a hard upper bound, even on a very long frame.
        float target = room;
        float turn = Mathf.Clamp(Mathf.AngleDifference(_armYaw, _towYaw) * 2, -.22f, .22f);
        if (!Loading && !AtDoor && !GreetingRudi && (_footSpeed.LengthSquared() > .25f || Mathf.Abs(turn) > .01f))
        {
            var ahead = (_footSpeed * .10f).LimitLength(.45f);
            var forecast = offset.Rotated(Vector3.Up, turn) + ahead;
            float future = LensRoom(focus, forecast, _lens);
            // A forward step also makes an unobstructed forecast shorter.
            // Only a real hit should counteract the sprint pullback.
            if (future < forecast.Length() - .001f) target = Mathf.Min(room, future + .10f);
        }
        _followDistance = _followDistance == 0 ? room :
            Mathf.Min(room, Mathf.Lerp(_followDistance, target, 1 - Mathf.Exp(-(target < _followDistance ? 14 : 10) * dt)));
        bool compact = gallery > .45f;
        _tightPass = !compact && room < (_tightPass ? 1.13f : .72f);
        _viewTravel = Mathf.MoveToward(_viewTravel, _outsideView && !_tightPass ? 1 : 0, dt * 4);
        float outside = Mathf.SmoothStep(0, 1, _viewTravel) * (compact ? 1 : Mathf.SmoothStep(.52f, 1.27f, _followDistance));
        if (outside <= 0)
        {
            // A momentary obstruction can force the lens all the way to the
            // eye before the blend finishes. Resume from the displayed view.
            _viewTravel = 0;
            _followDistance = 0;
            SetOnFootView(eye, eyeFov, false);
            return;
        }

        float extension = _followDistance / length;
        var end = focus + offset * extension;
        if (_followDistance < length - .01f)
        {
            // A short arm can finish directly under trim that the full extension would miss.
            float limit = FollowHeight(end);
            if (limit < end.Y)
            {
                var low = (end with { Y = limit }) - focus;
                end = focus + low.LimitLength(LensRoom(focus, low, _lens));
            }
        }
        if (compact && _followDistance < 1.1f)
        {
            // Use vertical room when backing into the return. Sweep the complete
            // alternative, including the headroom under the door lintel.
            var high = end - focus + Vector3.Up * (.63f * (1 - Mathf.SmoothStep(.24f, 1.1f, _followDistance)));
            var lifted = high.LimitLength(LensRoom(focus, high, _lens));
            if (lifted.LengthSquared() > (end - focus).LengthSquared()) end = focus + lifted;
        }
        if (compact && _showShoulder && outside >= 1)
        {
            // Round the end of a post or jamb instead of snapping the camera
            // through it when the straight boom catches the corner. Recheck
            // the sightline from the shoulder before accepting the shorter arc.
            var previous = _camera.GlobalPosition;
            var step = end - previous;
            float travel = dt * 11;
            if (step.LengthSquared() > travel * travel && step.LengthSquared() < 25)
            {
                var arc = previous + step.LimitLength(travel);
                var arm = arc - focus;
                var safe = arm.LimitLength(LensRoom(focus, arm, _lens));
                if (safe.LengthSquared() >= .48f * .48f &&
                    safe.Dot(offset) > 0 && previous.DistanceSquaredTo(focus + safe) < step.LengthSquared())
                    end = focus + safe;
            }
        }
        var direction = (aim - offset).Normalized();
        var facing = Basis.LookingAt(direction, Vector3.Up);
        var view = eye.InterpolateWith(new Transform3D(facing, end), outside);
        if (outside < 1)
        {
            // Travel above the collar rather than through the back of the jacket. Sweep the
            // blended position too: two clear endpoints do not imply a clear path at a corner.
            view.Origin += Vector3.Up * (.21f * Mathf.Sin(Mathf.Pi * Mathf.Sqrt(outside)));
            view.Origin.Y = FollowHeight(view.Origin);
            var shift = view.Origin - pivot;
            view.Origin = pivot + shift.LimitLength(LensRoom(pivot, shift, _lens));
        }
        bool external = outside > .19f && (compact || view.Origin.DistanceSquaredTo(_visualFeet + Vector3.Up * StandingEye) > .50f * .50f);
        float action = Mathf.Max(_cameraSwing, GreetingRudi ? _rudiInvite : 0);
        float followFov = Mathf.Lerp(64 + 2 * _sprintFrame, 71, Mathf.SmoothStep(0, 1, action));
        SetOnFootView(view, Mathf.Lerp(eyeFov, Mathf.Lerp(followFov, 71, gallery), outside), external);
    }

    private void SetOnFootView(Transform3D view, float fov, bool external)
    {
        (_camera.GlobalTransform, _camera.Fov) = (view, fov);
        _showShoulder = external;
        _traveller.External(external);
    }
}
