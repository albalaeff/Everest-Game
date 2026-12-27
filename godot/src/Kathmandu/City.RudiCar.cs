using Godot;

namespace Everest.Kathmandu;

public partial class City
{
    // Cabin.glb's two cushions slope up towards their front edge. All these
    // marks are on the chassis, whose origin is .67 m above a level road.
    private static readonly Vector3 RudiSeat = new(-.395f, .150f, .002f);
    // The running board ends 1.07 m from the centreline. Clear the
    // trailing hocks before extending the legs for the street landing.
    private static readonly Vector3 RudiSill = new(1.56f, -.67f, -.027f);
    private static readonly Vector3 RudiWaitOutside = new(2.19f, -.67f, .65f);
    private static readonly Vector3 RudiLeave = new(1.39f, -.67f, 1.18f);
    private bool _rudiAboard, _rudiCut;
    private float _rudiDoorWait, _rudiCrossing;
    private Vector3 _rudiStart;

    // Physics owns the dog. The driver's performance waits on the street
    // until both hops have finished, even if these two clocks run at different rates.
    private bool RideRudi(float dt)
    {
        if (Driving)
        {
            _rudiAboard = true;
            RudiPassenger();
            return true;
        }
        if (_boarding is not { } play)
        {
            if (_rudiAboard)
            {
                // Out through the other door during the driver's dark cut.
                _rudiAboard = false;
                SpawnRudi();
            }
            if (!_walksUp) return false;
            FollowRudi(dt, Vehicle.ToGlobal(RudiWaitOutside));
            return true;
        }

        bool entering = play.Act.Entering;
        if (_rudiAboard == entering)
        {
            if (entering) RudiPassenger();
            else FollowRudi(dt);
            return true;
        }
        if (_rudiCrossing == 0)
        {
            var wait = RudiFloor(Vehicle.ToGlobal(RudiWaitOutside));
            if (entering)
            {
                if (_rudiAt.DistanceTo(wait) >= .04f) FollowRudi(dt, wait);
                else if (_rudiBow == 0)
                {
                    _rudiSpeed = 0;
                    FaceRudi(Vehicle.Rotation.Y + .85f, dt);
                }
            }
            else RudiPassenger();
            if (!play.OpenForRudi) return true;

            // The driver's own doorway must fit a second set of feet. A
            // traveller can squeeze through a gap in which the dog can't turn.
            _rudiDoorWait += dt;
            var sill = Vehicle.ToGlobal(RudiSill);
            var end = entering ? wait : Vehicle.ToGlobal(RudiLeave);
            bool ready = !entering || _rudiAt.DistanceTo(wait) < .04f &&
                Mathf.Abs(Mathf.AngleDifference(_rudiYaw, Vehicle.Rotation.Y + .85f)) < .1f;
            if (play.Room < .86f || _rudiDoorWait > 2.5f) _rudiCut = true;
            if (!_rudiCut && (!ready || !RudiClear(sill, end) || !RudiClear(sill, sill) ||
                Mathf.Abs(SurfaceY(sill) - sill.Y) > .16f)) return true;
            _rudiStart = Vehicle.ToLocal(_rudiAt);
        }
        _rudiCrossing += dt;
        if (_rudiCut)
        {
            // Same short fade as the traveller's far-door transfer. Avoid a
            // jump through a closed panel or an endless wait on blocked ground.
            Fade = _rudiCrossing / .22f;
            if (Fade < 1.4f)
            {
                if (!entering) RudiPassenger();
                return true;
            }
            if (entering) RudiPassenger();
            else SpawnRudi();
            _rudiAboard = entering;
            return true;
        }
        RudiHop(entering, dt);
        return true;
    }

    private void RudiPassenger()
    {
        _rudiSpeed = _rudiJump = 0;
        _rudiSit = 1;
        RudiInCabin(RudiSeat, -.18f, 1);
    }

    // Retain the car's actual roll and pitch, including on the bridge, and
    // blend out the seat incline through the threshold to a level landing.
    private void RudiInCabin(Vector3 local, float facing, float seat)
    {
        _rudiAt = Vehicle.ToGlobal(local);
        _rudiYaw = Vehicle.Rotation.Y + facing;
        var level = new Basis(Vector3.Up, -Vehicle.Rotation.Y);
        var cushion = Vehicle.GlobalBasis.Orthonormalized() * new Basis(Vector3.Right, .078f) * level;
        _rudiSlope = Basis.Identity.Slerp(cushion, seat);
    }

    // The short run past the door edge, the spring to the driver's cushion,
    // then a lower bound over the centre console. Retrace the two jumps on exit.
    private void RudiHop(bool entering, float dt)
    {
        const float run = .52f, flight = .55f, brace = .12f, across = .36f, turn = .43f;
        const float landed = run + flight, push = landed + brace, over = push + across, end = over + turn;
        float t = Mathf.Clamp(entering ? _rudiCrossing : end - _rudiCrossing, 0, end);
        float side = entering ? 1 : -1;
        var threshold = Vehicle.ToLocal(RudiFloor(Vehicle.ToGlobal(RudiSill)));
        _rudiSit = Mathf.SmoothStep(over, end, t);
        _rudiJump = _rudiSpeed = 0;
        // Stay on the swept, clear strip between the step and the driver.
        // Point along the run while the feet are down. Most of the turn
        // towards the road happens in the air, before the forepaws land.
        var from = entering ? _rudiStart : RudiLeave;
        var direction = (threshold - from) * side;
        float roadYaw = Mathf.Atan2(-direction.X, -direction.Z);
        float spring = entering ? Mathf.SmoothStep(run - .07f, run + .16f, t)
                                : Mathf.SmoothStep(run - .04f, run + .26f, t);
        float facing = Mathf.LerpAngle(roadYaw, side * Mathf.Pi / 2, spring);
        if (t < run)
        {
            float s = Mathf.SmoothStep(0, run, t);
            var road = RudiFloor(Vehicle.ToGlobal(from.Lerp(threshold, s)));
            _rudiSpeed = _rudiAt.DistanceTo(road) / dt;
            _rudiAt = road;
            _rudiYaw = Vehicle.Rotation.Y + (entering
                ? Mathf.LerpAngle(.85f, facing, Mathf.SmoothStep(0, .13f, t))
                : facing);
            _rudiSlope = Basis.Identity;
        }
        else
        {
            var driver = RudiSeat with { X = -RudiSeat.X };
            bool first = t < landed;
            float duration = first ? flight : across;
            float u = Mathf.Clamp((t - (first ? run : push)) / duration, 0, 1);
            var local = first ? threshold.Lerp(driver, u) : driver.Lerp(RudiSeat, u);
            // Ballistic height between unequal supports. The paws tuck after
            // takeoff and extend again just before contact, not between jumps.
            local.Y += 4.905f * duration * duration * u * (1 - u);
            // At the lower end of the flight the rear paws still have to
            // clear the step. Fold quickly on takeoff and reach late on exit.
            _rudiJump = Mathf.SmoothStep(0, first ? .20f : .28f, u) * (1 - Mathf.SmoothStep(.64f, 1, u));
            // Turn during the bound, before the paws touch the cushion.
            float yaw = Mathf.LerpAngle(facing, -.18f, Mathf.SmoothStep(push, over, t));
            RudiInCabin(local, yaw, first ? u : 1);
        }
        if (_rudiCrossing >= end) _rudiAboard = entering;
    }
}
