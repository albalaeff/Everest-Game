using Everest.Core.Kathmandu.Animals;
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
    private CompanionLeap _leap;

    // Physics owns the dog. The driver's performance waits on the street
    // until both hops have finished, even if these two clocks run at different rates.
    private bool RideRudi(float dt)
    {
        _leap = default;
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
        RudiInCabin(RudiSeat, RidingYaw, 1);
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

    private const float RidingYaw = -.18f;

    private void RudiHop(bool entering, float dt)
    {
        _leap = CompanionLeap.At(entering, _rudiCrossing);
        var threshold = Vehicle.ToLocal(RudiFloor(Vehicle.ToGlobal(RudiSill)));
        var driver = RudiSeat with { X = -RudiSeat.X };
        float u = _leap.Progress;
        _rudiSit = _leap.Seated;
        _rudiJump = _leap.Air;
        _rudiSpeed = 0;
        float facing;
        Vector3 at;
        switch (_leap.Kind)
        {
            case Bound.Up:
                // Finish turning towards the open door on the last stride.
                // The haunches drop before the forefeet leave the pavement.
                float run = Mathf.SmoothStep(0, CompanionLeap.Approach, _rudiCrossing);
                facing = Mathf.LerpAngle(.85f, Mathf.Pi / 2, Mathf.SmoothStep(.23f, .61f, _rudiCrossing));
                if (_leap.Time < 0)
                {
                    RudiOnRoad(_rudiStart.Lerp(threshold, run), facing, dt);
                    return;
                }
                at = threshold.Lerp(driver, u);
                RudiInCabin(at + Vector3.Up * _leap.Arch, facing, u);
                break;
            case Bound.Across:
                // Come down across the cushion, then take two small steps
                // to face the windscreen as the back legs fold underneath.
                facing = Mathf.LerpAngle(Mathf.Pi / 2, RidingYaw + CompanionLeap.Sweep,
                    Mathf.SmoothStep(.37f, 1, u)) - CompanionLeap.Sweep * _leap.Turn;
                at = driver.Lerp(RudiSeat, u);
                RudiInCabin(at + Vector3.Up * _leap.Arch, facing, 1);
                break;
            case Bound.Back:
                // Get up, turn to the open side and clear the gear lever.
                facing = Mathf.LerpAngle(RidingYaw - CompanionLeap.Sweep * _leap.Turn, -Mathf.Pi / 2,
                    Mathf.SmoothStep(0, .58f, u));
                at = RudiSeat.Lerp(driver, u);
                RudiInCabin(at + Vector3.Up * _leap.Arch, facing, 1);
                break;
            default:
                // Look down from the driver's cushion, drop chest first,
                // then step away along the clear strip beside the car.
                var direction = RudiLeave - threshold;
                float road = Mathf.Atan2(-direction.X, -direction.Z);
                facing = Mathf.LerpAngle(-Mathf.Pi / 2, road, Mathf.SmoothStep(.36f, .97f, u));
                if (_leap.SinceTouch < CompanionLeap.Absorb)
                {
                    at = driver.Lerp(threshold, u);
                    RudiInCabin(at + Vector3.Up * _leap.Arch, facing, 1 - u);
                }
                else
                {
                    float away = Mathf.SmoothStep(CompanionLeap.Absorb, CompanionLeap.Absorb + CompanionLeap.Run,
                        _leap.SinceTouch);
                    RudiOnRoad(threshold.Lerp(RudiLeave, away), road, dt);
                }
                break;
        }
        if (_leap.Done) _rudiAboard = entering;
    }

    private void RudiOnRoad(Vector3 local, float facing, float dt)
    {
        var road = RudiFloor(Vehicle.ToGlobal(local));
        _rudiSpeed = _rudiAt.DistanceTo(road) / dt;
        _rudiAt = road;
        _rudiYaw = Vehicle.Rotation.Y + facing;
        _rudiSlope = Basis.Identity;
    }
}
