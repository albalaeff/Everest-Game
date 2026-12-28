using System.Collections.Generic;
using Everest.Core.Kathmandu.Animals;
using Godot;
using Point = System.Numerics.Vector2;

namespace Everest.Kathmandu;

public partial class City
{
    private readonly List<Vector3> _rudiTracks = [];
    private Vector3 _rudiWalker, _rudiTurn;
    private float _rudiReplan, _rudiTurnRate;
    private PhysicsShapeQueryParameters3D? _rudiRoom;

    private static Point RudiPlan(Vector3 p) => new(p.X, p.Z);
    private Vector3 RudiFloor(Vector3 p) => p with { Y = SurfaceY(p) };

    // Allow a closer approach to the shins only when summoned. The traveller's capsule
    // includes a walking margin, so test the legs separately but keep the rolling case.
    private bool RudiClear(Vector3 from, Vector3 to, float room = .355f)
    {
        var a = RudiPlan(from);
        var b = RudiPlan(to);
        if (!CompanionPath.Passes(a, b, RudiPlan(Player), room) ||
            !CompanionPath.PastFeet(a, b, _passage.People)) return false;
        var space = GetWorld3D().DirectSpaceState;
        var probe = _rudiRoom ??= new PhysicsShapeQueryParameters3D
        {
            Shape = new CylinderShape3D { Radius = .28f, Height = .47f },
            CollisionMask = 1 | 4 | Traffic | People | 32,
            Exclude = [_feet.GetRid()]
        };
        var start = RudiFloor(from) + Vector3.Up * .265f;
        var end = RudiFloor(to) + Vector3.Up * .265f;
        // Cast the whole body along the shortcut, not just a ray from the muzzle.
        if (start != end)
        {
            probe.Transform = new(Basis.Identity, start);
            probe.Motion = end - start;
            if (space.CastMotion(probe)[0] < 1) return false;
        }
        probe.Transform = new(Basis.Identity, end);
        probe.Motion = Vector3.Zero;
        return space.IntersectShape(probe, 1).Count == 0;
    }

    // New arrival or a deliberate change of location, e.g. the walking tour.
    private void SpawnRudi()
    {
        _rudiTracks.Clear();
        _rudiTracks.Add(_rudiWalker = Player);
        _rudiSpeed = _rudiReplan = _rudiTurnRate = _rudiBow = _rudiSpin = 0;
        for (int i = 0; i < 48; i++)
        {
            var offset = Vector3.Left.Rotated(Vector3.Up, _yaw - .62f + i * Mathf.Tau / 12);
            var p = Player + offset * (i < 12 ? 1.03f : i < 24 ? .66f : i < 36 ? 1.5f : 2.1f);
            if (i < 24)
            {
                if (!RudiClear(Player, p)) continue;
            }
            else
            {
                // In a crowd the nearest free spot can be beyond another pair of legs.
                if (!RudiClear(p, p)) continue;
                using var line = PhysicsRayQueryParameters3D.Create(Player + Vector3.Up * .35f, p + Vector3.Up * .35f, 1 | 4);
                using var hit = GetWorld3D().DirectSpaceState.IntersectRay(line);
                if (hit.Count != 0) continue;
            }
            _rudiAt = RudiFloor(p);
            _rudiYaw = Mathf.Atan2(offset.X, offset.Z);
            return;
        }
        // A completely surrounded arrival can retry when somebody moves.
        _rudiTracks.Clear();
    }

    // Keep to the left of the traveller and the case. At a narrow gate or a sharp
    // corner take the traveller's own line until there is space to trot abreast.
    private Vector3 RudiHeel()
    {
        var offset = (_rudiAt - Player) with { Y = 0 };
        var travel = _feet.Velocity with { Y = 0 };
        var side = Vector3.Left.Rotated(Vector3.Up, Trip.Stowed ? _yaw : _towYaw);
        var heel = Player + side * .86f;
        if (!travel.IsZeroApprox())
        {
            // Step aside before a running traveller reaches him.
            var near = travel * Mathf.Clamp(offset.Dot(travel) / travel.LengthSquared(), 0, .24f);
            if (offset.DistanceSquaredTo(near) < .56f * .56f)
            {
                var away = (offset - near).Normalized();
                var dodge = Player + near + (away.IsZeroApprox() ? side : away) * .9f;
                if (RudiClear(_rudiAt, dodge, .55f)) return dodge;
            }
        }
        else if (offset.Length() is >= .64f and <= 1.4f && _rudiSpeed < .2f && RudiClear(_rudiAt, _rudiAt))
            return _rudiAt;

        if (RudiClear(Player, heel) && RudiClear(heel, heel + travel.LimitLength(.85f)) &&
            RudiClear(_rudiAt, heel, .55f)) return heel;
        for (int i = _rudiTracks.Count - 1; i >= 0; i--)
        {
            var p = _rudiTracks[i];
            if (p.DistanceSquaredTo(Player) < .9f || p.DistanceSquaredTo(_rudiAt) > 36) continue;
            if (!RudiClear(_rudiAt, p, .55f)) continue;
            // Two who stand together let the traveller through sideways, but he needs more room.
            // At the end of what is clear he looks for a way round them instead of waiting.
            if (p.DistanceSquaredTo(_rudiAt) < .01f)
            {
                _rudiTracks.RemoveRange(0, i + 1);
                break;
            }
            _rudiTracks.RemoveRange(0, i);
            var behind = Player + (p - Player).LimitLength(1);
            return RudiClear(_rudiAt, behind, .55f) ? behind : p;
        }
        return heel;
    }

    // Step around to a new heading, slowing the last step. Once he is on
    // the move he can steer faster than he can turn around from a stand.
    private void FaceRudi(float heading, float dt)
    {
        float gap = Mathf.AngleDifference(_rudiYaw, heading);
        float limit = 5.6f + Mathf.Min(_rudiSpeed, 2);
        float pace = Mathf.Min(limit, Mathf.Sqrt(68 * Mathf.Abs(gap)));
        float previous = _rudiTurnRate * Mathf.Sign(gap);
        float step = Mathf.Min(pace, Mathf.Max(0, previous) + 40 * dt);
        _rudiTurnRate = step * Mathf.Sign(gap);
        _rudiYaw = Mathf.RotateToward(_rudiYaw, heading, step * dt);
    }

    private void FollowRudi(float dt, Vector3? exactGoal = null)
    {
        if (_rudiTracks.Count == 0 || (Player.DistanceSquaredTo(_rudiWalker) > 9 && Player.DistanceSquaredTo(_rudiAt) > 9))
            SpawnRudi();
        if (_rudiTracks.Count == 0) return;
        if (Player.DistanceSquaredTo(_rudiWalker) > 9) _rudiTracks.Clear();
        _rudiWalker = Player;
        if (_rudiTracks.Count == 0 || _rudiTracks[^1].DistanceSquaredTo(Player) >= .09f)
        {
            if (_rudiTracks.Count >= 64) _rudiTracks.RemoveAt(0);
            _rudiTracks.Add(Player);
        }
        // A call or a change of direction may interrupt the play bow.
        // Finish drawing the forepaws back before moving their support.
        if (_rudiBow > 0) { _rudiSpeed = _rudiTurnRate = 0; return; }
        var goal = exactGoal ?? RudiHeel();
        if (goal == _rudiAt)
        {
            _rudiSpeed = _rudiReplan = 0;
            if (!exactGoal.HasValue) _rudiTurnRate = 0;
            return;
        }
        float room = exactGoal.HasValue ? .355f : .55f;
        _rudiReplan -= dt;
        if (RudiClear(_rudiAt, goal, room)) _rudiReplan = 0;
        else
        {
            // Reuse a detour for several ticks, rechecking moving traffic before each step.
            if (_rudiReplan <= 0)
            {
                var p = CompanionPath.Next(RudiPlan(_rudiAt), RudiPlan(goal),
                    (a, b) => RudiClear(Streets.P(a.X, a.Y), Streets.P(b.X, b.Y), room));
                _rudiTurn = Streets.P(p.X, p.Y);
                _rudiReplan = .22f;
            }
            if (!RudiClear(_rudiAt, _rudiTurn, room)) { _rudiSpeed = 0; return; }
            goal = _rudiTurn;
        }
        var gap = (goal - _rudiAt) with { Y = 0 };
        float distance = gap.Length();
        if (distance < .005f || dt <= 0) { _rudiSpeed = 0; return; }
        float heading = Mathf.Atan2(-gap.X, -gap.Z);
        FaceRudi(heading, dt);
        float turn = Mathf.Abs(Mathf.AngleDifference(_rudiYaw, heading));
        float pace = exactGoal.HasValue ? Mathf.Sqrt(24 * distance) : 4.2f * distance;
        float speed = Mathf.MoveToward(_rudiSpeed, Mathf.Min(7.6f, pace), 12 * dt);
        speed = Mathf.Min(speed, Mathf.Min(7.6f, pace) * (1 - Mathf.SmoothStep(.22f, 1.10f, turn)));
        var next = RudiFloor(_rudiAt + gap.LimitLength(speed * dt));
        _rudiSpeed = ((_rudiAt - next) with { Y = 0 }).Length() / dt;
        _rudiAt = next;
    }
}
