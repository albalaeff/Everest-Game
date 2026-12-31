using Everest.Core.Kathmandu.Animals;
using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    private bool _callingRudi, _rudiInFront;
    private float _rudiInvite, _rudiLift, _rudiWait, _rudiReturnPitch;
    private int _rudiTake;
    private PhysicsShapeQueryParameters3D? _rudiArms;
    internal bool GreetingRudi => _callingRudi || _rudiInvite > 0;

    private void InviteRudi()
    {
        if (EndRudiGreeting() || Driving || AtDoor || Loading) return;
        if (Shechen.Site.Inside(Player) > 0)
        {
            Say("Rudi is waiting on the veranda.");
            return;
        }
        if (_pets != null || _low > 0 || _onFur > 0 || _turning || _onWheels > 0)
        {
            Say("Free your hands first.");
            return;
        }
        if (Strolls() || !_feet.IsOnFloor())
        {
            Say("Stand still and press G to reach out to Rudi.");
            return;
        }
        _rudiReturnPitch = _pitch;
        _rudiTake = (_rudiTake + 1) % 3;
        _rudiWait = 0;
        _rudiInFront = false;
        _callingRudi = true;
    }

    // Keep the feet still until all four paws are back on the ground.
    private bool EndRudiGreeting()
    {
        if (!GreetingRudi) return false;
        _callingRudi = false;
        return true;
    }

    private Vector3 WaitForRudi(Vector3 wish) =>
        wish != Vector3.Zero && EndRudiGreeting() ? Vector3.Zero : wish;

    private void ResetRudiGreeting()
    {
        if (GreetingRudi && Trip.Stowed) _cue = default;
        _callingRudi = _rudiInFront = false;
        _rudiInvite = _rudiLift = _rudiRear = _rudiWait = 0;
    }

    // The dog can fit under a counter that would stop the traveller's arms.
    private bool RoomToReach(Basis axes)
    {
        var reach = _rudiArms ??= new PhysicsShapeQueryParameters3D
        {
            Shape = new BoxShape3D { Size = new(.60f, 1.01f, .60f) },
            CollisionMask = Walls | 4 | Traffic | People
        };
        reach.Transform = new(axes, Player + axes * new Vector3(0, 1.01f, -.32f));
        return CompanionPath.FreeHands(RudiPlan(reach.Transform.Origin), _passage.People) &&
            GetWorld3D().DirectSpaceState.IntersectShape(reach, 1).Count == 0;
    }

    // First let the suitcase stand on its wheels, then offer both hands. Rudi
    // comes round to the front before taking the last step towards the shoes.
    private bool GreetRudi(float dt)
    {
        if (!GreetingRudi) return false;
        float yaw = Trip.Stowed ? _yaw : _towYaw;
        var axes = new Basis(Vector3.Up, yaw);
        var mark = Player - axes.Z * .39f;
        bool ready = _traveller.Still && (Trip.Stowed || _trail < .04f);
        if (_callingRudi)
        {
            if (_rudiLift == 0) _rudiWait += dt;
            if (_rudiWait > 5 || !RoomToReach(axes) || !RudiClear(mark, mark - axes.Z * .44f) ||
                Mathf.Abs(SurfaceY(mark) - Player.Y) > .075f)
            {
                _callingRudi = false;
                Say("Give Rudi a little more room on level ground.");
            }
        }

        // The rise is interruptible. Let the paws come down before returning
        // the right hand to the handle, even if the player cancels mid-jump.
        if (_callingRudi && ready) _rudiInvite = Mathf.MoveToward(_rudiInvite, 1, dt / .64f);
        if (!_callingRudi && _rudiLift == 0)
        {
            _rudiInvite = Mathf.MoveToward(_rudiInvite, 0, dt / .48f);
            if (_rudiInvite == 0)
            {
                _pitch = _rudiReturnPitch;
                if (Trip.Stowed) _cue = default;
                else { _grasp = 1; TowGrip(); }
                ResetRudiGreeting();
                return false;
            }
        }
        bool AtMark() => ((mark - _rudiAt) with { Y = 0 }).LengthSquared() < .014f * .014f;
        if (_rudiLift == 0)
        {
            if (!_callingRudi) FollowRudi(dt);
            else
            {
                var approach = mark - axes.Z * .21f;
                if (((approach - _rudiAt) with { Y = 0 }).LengthSquared() < .025f * .025f)
                    _rudiInFront = true;
                if (_rudiInFront && AtMark()) _rudiSpeed = 0;
                else FollowRudi(dt, _rudiInFront ? mark : approach);
            }
        }
        float facing = yaw + Mathf.Pi;
        bool close = _rudiInFront && AtMark();
        if (close && _callingRudi && _rudiBow == 0)
            FaceRudi(facing, dt);
        bool planted = close && Mathf.Abs(Mathf.AngleDifference(_rudiYaw, facing)) < .02f && _rudiSpeed < .05f;
        if (_rudiLift > 0 || (_callingRudi && planted && _rudiInvite == 1))
        {
            _rudiSpeed = 0;
            float seconds = _callingRudi ? .41f + .03f * _rudiTake : .42f;
            _rudiLift = Mathf.MoveToward(_rudiLift, _callingRudi ? 1 : 0, dt / seconds);
        }
        _rudiRear = Mathf.SmoothStep(0, 1, _rudiLift);
        // Facing each other, his left forepaw meets the traveller's right knee.
        _rudiPawL = _traveller.TrouserFront(1) - axes.Z * .022f;
        _rudiPawR = _traveller.TrouserFront(-1) - axes.Z * .022f;
        ReachForRudi(axes);
        return true;
    }

    private void ReachForRudi(Basis axes)
    {
        float offer = Mathf.SmoothStep(0, 1, _rudiInvite);
        _pitch = Mathf.Lerp(_rudiReturnPitch, -1.47f, offer);
        // Palms face one another. The open fingers settle either side of the
        // ears once the paws come up, leaving space for the muzzle in between.
        Traveller.Contact Hand(int side)
        {
            var fingers = (Vector3.Down - Vector3.Back * (.64f - .41f * _rudiRear)).Normalized();
            var inward = Vector3.Left * side;
            var palm = axes * new Basis(fingers, inward, fingers.Cross(inward));
            float lead = (_rudiTake - 1) * .022f * side;
            var goal = Player + axes * new Vector3(side * (.18f - .06f * _rudiRear),
                .82f - .071f * _rudiRear + lead, -.414f + .127f * _rudiRear);
            if (side < 0 || Trip.Stowed) return new(goal, palm, offer, .16f);

            // Clear the bar on the way out and back. Keep the same grip socket
            // throughout so the right hand never snaps between the two tasks.
            var grip = Traveller.Contact.Handle(_case.World, Suitcase.Grip(1), 1);
            _grasp = 1 - Mathf.SmoothStep(0, .25f, _rudiInvite);
            float u = Mathf.SmoothStep(.12f, 1, _rudiInvite);
            var arc = Vector3.Up * (.13f * 4 * u * (1 - u));
            return new(grip.Centre.Lerp(goal, u) + arc, grip.Palm.Slerp(palm, u), 1, .16f + .84f * _grasp);
        }
        _cue = new(Hand(-1), Hand(1), .012f * offer, .63f * offer, Free: true);
    }
}

internal sealed partial class Traveller
{
    // Front of each trouser leg just above the knee. Male_Adult_11 body
    // vertices 594 (right) and 681 (left), in the two bind frames in metres.
    // Follow the skin's 3:1 thigh/calf weights even when standing on a grade.
    internal Vector3 TrouserFront(int side)
    {
        var limb = _sides[side < 0 ? 0 : 1];
        var thigh = Pose(limb.Hip) * new Vector3(.3694f, side < 0 ? .0848f : .0841f, -.023f * side);
        var shin = Pose(limb.Knee) * new Vector3(-.0398f, side < 0 ? .0805f : .0798f, -.023f * side);
        return _root.GlobalTransform * thigh.Lerp(shin, .25f);
    }
}
