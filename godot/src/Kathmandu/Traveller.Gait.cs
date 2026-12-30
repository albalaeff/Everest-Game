using Godot;

namespace Everest.Kathmandu;

internal sealed partial class Traveller
{
    private float _distance, _braking, _shift, _treadDip;
    private Vector3 _velocity, _brakeWay;
    private readonly PhysicsRayQueryParameters3D _floorRay =
        PhysicsRayQueryParameters3D.Create(Vector3.Zero, Vector3.Zero, 1 | 2);

    internal int PlantedFeet { get; private set; }
    internal float SupportError { get; private set; }
    internal float StairGrade { get; private set; }

    // The direction changes continuously through sideways. Reversing the animation
    // clock there would bring the trailing foot forward in the middle of a plant.
    private float Pace(CharacterBody3D feet, Vector3 travel, float yaw, float speed, float dt, bool outside)
    {
        var way = travel.Normalized();
        var velocity = travel / dt;
        if (!_walking)
        {
            _velocity = _brakeWay = default;
            _braking = _shift = StairGrade = _treadDip = 0;
        }
        float before = _velocity.Length();
        var last = _velocity.Normalized();
        float arrest = Mathf.SmoothStep(2.7f, 4.8f, before)
            * Mathf.SmoothStep(6, 18, (before - last.Dot(velocity)) / dt);
        if (arrest > _braking) _brakeWay = last;
        _braking = Mathf.Lerp(_braking, arrest, 1 - Mathf.Exp(-dt * (arrest > _braking ? 18 : 9)));
        _velocity = velocity;

        float rise = 0;
        if (speed > .12f && (Underfoot is not null || feet.IsOnFloor()))
        {
            var p = feet.Position;
            var near = Sample(feet, p - way * .15f);
            var far = Sample(feet, p + way * .30f);
            // Do not turn every smooth road grade into a staircase.
            if (near.Valid && far.Valid && near.Up.Y > .985f && far.Up.Y > .985f)
            {
                float change = far.Height - near.Height;
                if (Mathf.Abs(change) > .065f)
                    rise = Mathf.Clamp(change / .16f, -1, 1);
            }
        }
        StairGrade = Mathf.Lerp(StairGrade, rise, 1 - Mathf.Exp(-dt * 14));
        float stairs = Mathf.Abs(StairGrade);
        float side = Mathf.Abs(way.Dot(Vector3.Right.Rotated(Vector3.Up, yaw)));
        float run = Mathf.Lerp(Mathf.SmoothStep(2.6f, 5.55f, speed), Mathf.SmoothStep(1.65f, 2.8f, speed), stairs);
        _run = Mathf.MoveToward(_run, run, dt * 6);
        _blend = Mathf.MoveToward(_blend, Mathf.SmoothStep(.03f, 1.28f, speed), dt * 7);
        _outsideStride = Mathf.MoveToward(_outsideStride, outside && Underfoot is null ? 1 - Crowded : 0, dt * 6);
        float walk = Mathf.Lerp(1.24f, 1.61f, Mathf.SmoothStep(.6f, 2.5f, speed));
        float length = Mathf.Lerp(walk, 2.88f, _run) * Mathf.Lerp(1, .73f, side * side);
        // On stone, a measured step takes one tread, a jog can take two.
        float pair = Mathf.Lerp(2 / 3f, 4 / 3f, _run);
        _distance = Mathf.Lerp(length, pair, stairs) * Short;
        float advance = travel.Length() * Mathf.Tau / Mathf.Max(.28f, _distance);
        if (!InFlight && (Underfoot is not null || feet.IsOnFloor())) _phase = Mathf.PosMod(_phase + advance, Mathf.Tau);
        return advance;
    }

    private void Transfer(float weight, float dt)
    {
        float open = 1 - Crowded;
        float up = Mathf.Max(0, StairGrade), down = Mathf.Max(0, -StairGrade);
        var way = _root.Basis.Transposed() * _direction;
        var stop = _root.Basis.Transposed() * _brakeWay * _braking;
        // Shift over the loaded leg. Lower the centre on braking and on reception
        // of each downhill step. Keep these displacements out of the lens.
        _shift = Mathf.Lerp(_shift, -_shoes.Weight, 1 - Mathf.Exp(-dt * 14));
        float compression = .5f + .5f * Mathf.Cos(2 * _phase);
        var offset = new Vector3(.022f * _shift * weight, -.052f * _braking
            - weight * (.03f * up + .067f * down * compression), 0) * open;
        _model.Position += offset;
        _space.Origin += offset;

        float counter = weight * (.048f * Mathf.Sin(_phase) - .24f * way.X) * open;
        float incline = weight * (up * .15f - down * .055f) * open;
        float show = _external ? 1 : .35f;
        var tilt = new Basis(Vector3.Right, (way.Z * incline - stop.Z * .13f) * show)
            * new Basis(Vector3.Forward, (way.X * incline - stop.X * .13f) * show);
        var head = Pose(_head).Basis;
        Yaw(_pelvis, counter);
        Orient(_spine, tilt * new Basis(Vector3.Up, -counter * 1.17f) * Pose(_spine).Basis);
        Orient(_head, head);
    }

    private float Phase(int side) =>
        Mathf.Wrap(_phase / Mathf.Tau + (side > 0 ? .5f : 0), 0f, 1f) - .5f;

    // Follow the support interval used by Footing. The shoe moves backwards at
    // ground speed, then through a smooth return arc during the unloaded interval.
    private void Place(Limb limb, ref Transform3D foot, ref Vector3 target, Vector3 way, float weight)
    {
        float cycle = Phase(limb.Side), half = Mathf.Lerp(.27f, .15f, _run);
        float t = Mathf.Clamp((Mathf.Abs(cycle) - half) / (.5f - half), 0, 1);
        float stride = -Mathf.Clamp(cycle, -half, half) * _distance * (1 - Mathf.SmoothStep(0, 1, t));
        float side = Mathf.Abs(way.X);
        var stance = limb.Idle.Origin;
        // The stride already opens the leading leg. Leave a small lateral
        // allowance and stagger the shoes fore and aft when changing direction.
        // Limit the requested reach here, before Footing locks the loaded shoe.
        stance.X += limb.Side * .025f * side * side;
        stance.Z += limb.Side * way.X * .068f;
        stance += way * stride;
        // On a reversal the trailing foot still carries weight at its old
        // world mark. Reserve room for that lag instead of extending both
        // legs to the limit while the hips move between the two supports.
        stance.X = limb.Side * Mathf.Clamp(limb.Side * stance.X, .052f, .24f);
        target.X = Mathf.Lerp(limb.Idle.Origin.X, stance.X, weight);
        target.Z = Mathf.Lerp(limb.Idle.Origin.Z, stance.Z, weight);
        var flat = new Basis(Vector3.Up, -.22f * way.X * weight) * limb.Idle.Basis;
        foot.Basis = flat.Slerp(foot.Basis, Mathf.SmoothStep(.01f, .6f, t) * (1 - .6f * Mathf.Abs(StairGrade)));

        if (Underfoot is not null || Crowded > .1f) return;
        var mid = _root.Transform * (target + foot.Basis.Y * .067f);
        if (!EastBank(mid, out float edge)) return;
        // Aim the centre of the full sole at the tread centre while approaching
        // it. Once loaded, the crowd contact solver holds the world-space mark.
        float adjust = (edge + 1 / 6f - mid.X) * (1 - Mathf.SmoothStep(0, .32f, t));
        target += _root.Basis.Transposed() * (Vector3.Right * adjust);
    }

    // SacredHill.Swayambhu draws two 54-tread flights over one collision ramp.
    // Leave the worn centre strip continuous. Use the ray's actual ramp slope
    // to recover the Y of the inner nosing, exactly where the stone box starts.
    private static bool EastBank(Vector3 p, out float edge)
    {
        var local = p - Streets.P(-703, -154);
        edge = p.X - local.X + Mathf.Floor(local.X * 3) / 3f;
        return local.X is >= 15 and < 33 && Mathf.Abs(local.Z) is >= .9f and < 2.7f;
    }

    private readonly record struct Surface(float Height, Vector3 Up, bool Valid);

    private Surface Sample(CharacterBody3D feet, Vector3 p)
    {
        if (Underfoot is { } floor) return new(floor(p), Vector3.Up, true);
        _floorRay.From = p + Vector3.Up * .42f;
        _floorRay.To = p + Vector3.Down * .56f;
        using var hit = feet.GetWorld3D().DirectSpaceState.IntersectRay(_floorRay);
        if (hit.Count == 0) return new(p.Y, Vector3.Up, false);
        var up = hit["normal"].AsVector3();
        if (up.Y < .68f) return new(p.Y, Vector3.Up, false);
        float height = hit["position"].AsVector3().Y;
        if (EastBank(p, out float edge) && up.X > .15f)
            return new(height + (p.X - edge) * up.X / up.Y, Vector3.Up, true);
        return new(height, up, true);
    }

    // Settle limits the drop on flat ground. A rear leg left on the previous
    // tread may need a little more than that until its toes have pushed off.
    private void LowerToTread(float dt, System.ReadOnlySpan<Transform3D> ankles)
    {
        float need = 0;
        for (int i = 0; i < 2; i++)
        {
            var limb = _sides[i];
            if (!limb.Loaded || ankles[i].Origin.Y >= .085f) continue;
            Vector3 hip = Pose(limb.Hip).Origin, knee = Pose(limb.Knee).Origin;
            float length = hip.DistanceTo(knee) + knee.DistanceTo(Pose(limb.Foot).Origin) - .004f;
            var to = hip - ankles[i].Origin;
            float vertical = Mathf.Sqrt(Mathf.Max(0, length * length - to.X * to.X - to.Z * to.Z));
            need = Mathf.Max(need, to.Y - vertical);
        }
        _treadDip = Mathf.Clamp(Mathf.Max(need, _treadDip - dt * .62f), 0, .17f);
        _model.Position += Vector3.Down * _treadDip;
        _space.Origin += Vector3.Down * _treadDip;
    }

    private Transform3D Ground(CharacterBody3D feet, int index, Transform3D ankle, float weight)
    {
        var limb = _sides[index];
        var contact = _shoes.Feet[index];
        var world = _root.Transform;
        var p = (world * ankle.Origin) with { Y = world.Origin.Y };
        var floor = Sample(feet, p);
        var normal = world.Basis.Transposed() * floor.Up;
        ankle.Basis = new Basis(new Quaternion(Vector3.Up, normal)) * ankle.Basis;
        // Three contacts span a real shoe. At a kerb a single ray under the ankle
        // could leave the toe embedded even with a perfectly planted heel.
        float minimum = float.NegativeInfinity;
        foreach (Vector3 point in (System.ReadOnlySpan<Vector3>)[new(.102f, -.072f, 0), Ball, new(.097f, .206f, 0)])
        {
            var offset = world.Basis * (ankle.Basis * point);
            var surface = Sample(feet, p + (offset with { Y = 0 }));
            if (surface.Valid) minimum = Mathf.Max(minimum, surface.Height - offset.Y);
        }
        bool valid = float.IsFinite(minimum);
        if (!valid) minimum = floor.Height + Sole(ankle.Basis);
        bool planted = contact.Down && contact.Lift < .001f;
        if (planted) limb.LiftOff = minimum;
        limb.Loaded = planted && valid;

        float lift = .06f * contact.Lift;
        if (!planted && contact.Air < 0)
        {
            float half = Mathf.Lerp(.27f, .15f, _run);
            float t = Mathf.PosMod(Phase(limb.Side) - half, 1);
            t = Mathf.Clamp(t / (1 - 2 * half), 0, 1);
            float up = Mathf.Max(0, StairGrade), down = Mathf.Max(0, -StairGrade);
            float peak = .48f - .14f * up + .09f * down - .10f * _run;
            float arc = Mathf.SmoothStep(0, peak, t) * (1 - Mathf.SmoothStep(peak, 1, t));
            float high = Mathf.Lerp(.067f, .185f, _run) + .126f * up + .04f * down;
            // Swing in world space between supports. Adding a sinusoid to the
            // height below the foot would jump by one riser at each nosing.
            float baseline = minimum;
            float stairs = Mathf.Abs(StairGrade);
            if (stairs > .05f)
            {
                float ahead = _distance * (half + (1 - 2 * half) * (1 - t));
                var next = world * (limb.Idle.Origin with { Y = 0 }) + _direction * ahead;
                var landing = Sample(feet, next);
                if (landing.Valid)
                {
                    float end = Mathf.Lerp(landing.Height + Sole(limb.Idle.Basis), minimum, Mathf.SmoothStep(.68f, 1, t));
                    float start = Mathf.Clamp(limb.LiftOff, end - .7f, end + .7f);
                    float transfer = Mathf.SmoothStep(.29f * down, 1 - .29f * up, t);
                    baseline = Mathf.Lerp(minimum, Mathf.Lerp(start, end, transfer), stairs);
                }
            }
            lift += Mathf.Max(0, baseline + weight * arc * high - minimum);
        }
        ankle.Origin = ankle.Origin with { Y = minimum - world.Origin.Y + lift };
        return ankle;
    }
}
