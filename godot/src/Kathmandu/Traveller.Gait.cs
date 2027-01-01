using Godot;

namespace Everest.Kathmandu;

internal sealed partial class Traveller
{
    private float _distance, _braking, _shift, _treadDip;
    private float _posePhase, _walkRoll, _lastTravel, _lastAdvance, _drive, _breath;
    private float _trackYaw, _sidestep, _reverse, _sprint;
    private bool _wasAirborne, _sampled;
    private float _restTime, _reception = 1;
    private int _receiver, _firstSwing;
    private int _contacts;
    private Vector3 _velocity, _brakeWay;
    private readonly PhysicsRayQueryParameters3D _floorRay =
        PhysicsRayQueryParameters3D.Create(Vector3.Zero, Vector3.Zero, 1 | 2);

    internal int PlantedFeet { get; private set; }
    internal float SupportError { get; private set; }
    internal float StairGrade { get; private set; }
    internal int Footfalls { get; private set; }

    // The final articulated shoe, after the solver and the landing pose. A
    // frame may contain a toe-first reception, a heel strike or a flat plant.
    private Vector3 ToeTip(Limb limb) => Ball + _rig.GetBonePoseRotation(limb.Toes) * (Toe - Ball);
    internal Vector3 Footfall(int index)
    {
        var limb = _sides[index];
        var foot = _root.GlobalTransform * Pose(limb.Foot);
        if (limb.Loaded) return foot * limb.SupportPoint;
        var heel = foot * Heel;
        var ball = foot * Ball;
        var toe = foot * ToeTip(limb);
        return heel.Y < ball.Y && heel.Y < toe.Y ? heel : toe.Y < ball.Y ? toe : ball;
    }

    private void MarkContacts(CharacterBody3D feet, bool loose, PoseCue cue)
    {
        int down = 0;
        for (int i = 0; i < 2; i++)
        {
            var limb = _sides[i];
            // The towing take owns a separate planted pivot and uses its
            // authored shoe heights. Test the actual sole against its floor.
            bool tow = !loose && cue.Towing && feet.IsOnFloor() && Footfall(i).Y <= feet.GlobalPosition.Y + .015f;
            if ((loose && limb.Loaded) || tow) down |= 1 << i;
        }
        // A stationary hand or pet gesture can reinitialise both shoes.
        // Reacquiring the floor after the gesture is not a footstep.
        // A free arm can be turning a prayer wheel while the feet walk on.
        bool gesture = !cue.Free && !cue.Towing && (cue.Right.Weight + cue.Left.Weight + cue.Bend + cue.Squat > 0);
        Footfalls = _sampled && !InFlight && !gesture ? down & ~_contacts : 0;
        if (_wasAirborne && down != 0 && !gesture)
            Footfalls = down == 3 ? (_receiver < 0 ? 1 : 2) : down;
        _wasAirborne = InFlight || (_wasAirborne && down == 0);
        _contacts = down;
        _sampled = !gesture;
    }

    // The direction changes continuously through sideways. Reversing the animation
    // clock there would bring the trailing foot forward in the middle of a plant.
    private float Pace(CharacterBody3D feet, Vector3 travel, float yaw, float speed, float dt, bool outside)
    {
        var way = travel.Normalized();
        var velocity = travel / dt;
        if (!_walking)
        {
            _velocity = _brakeWay = default;
            _braking = _shift = StairGrade = _treadDip = _sink = 0;
            _trackYaw = _sidestep = _reverse = _sprint = _drive = 0;
            _sampled = _wasAirborne = false;
            _restTime = 1;
            _reception = 1;
            _firstSwing = 0;
        }
        float before = _velocity.Length();
        var last = _velocity.Normalized();
        float arrest = Mathf.SmoothStep(.8f, 4.8f, before)
            * Mathf.SmoothStep(6, 18, (before - last.Dot(velocity)) / dt);
        if (arrest > _braking) _brakeWay = last;
        _braking = Mathf.Lerp(_braking, arrest, 1 - Mathf.Exp(-dt * (arrest > _braking ? 18 : 9)));
        float push = Mathf.SmoothStep(3, 17, (speed - before) / dt);
        _drive = Mathf.Lerp(_drive, push, 1 - Mathf.Exp(-dt * (push > _drive ? 18 : 8)));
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
        // One phase clock for every take. Ctrl is a walk, unmodified movement
        // is a light jog and Shift brings the lower, shorter sprint contacts.
        float jog = Mathf.SmoothStep(1.55f, 2.55f, speed);
        _sprint = Mathf.MoveToward(_sprint, Mathf.SmoothStep(2.8f, 5.55f, speed), dt * 5);
        float run = Mathf.Lerp(.36f * jog + .64f * _sprint, Mathf.SmoothStep(1.65f, 2.8f, speed), stairs);
        _run = Mathf.MoveToward(_run, run, dt * 6);
        _blend = Mathf.MoveToward(_blend, Mathf.SmoothStep(.03f, 1.28f, speed), dt * 7);
        _outsideStride = Mathf.MoveToward(_outsideStride, outside && Underfoot is null ? 1 - Crowded : 0, dt * 6);
        // Move the tracks towards sustained forward diagonals. A short strafe
        // still opens sideways and gathers. Backpedalling keeps the gaze ahead.
        var local = way.Rotated(Vector3.Up, -yaw);
        bool settled = _restTime > .15f && _sides[0].Loaded && _sides[1].Loaded;
        if ((_restTime > .55f || settled) && speed > .09f && !InFlight)
        {
            // Only choose a lead foot while both shoes are down. A change
            // of mind mid-step must never restart the support clock.
            // From parallel feet the support is already under the hip.
            // Starting at heel strike instead would hold that boot for
            // a whole step behind the body and straighten the knee.
            _firstSwing = local.X < -.1f ? -1 : 1;
            _phase = _firstSwing < 0 ? 0 : Mathf.Pi;
        }
        _restTime = speed <= .09f && !InFlight ? _restTime + dt : 0;
        float open = (1 - stairs) * (1 - Crowded);
        float turn = -Mathf.Atan2(local.X, Mathf.Max(.15f, -local.Z))
            * Mathf.SmoothStep(-.25f, .46f, -local.Z) * (.6f * jog + .34f * _sprint);
        _trackYaw = Mathf.MoveToward(_trackYaw, turn * open, dt * 3.8f);
        var track = local.Rotated(Vector3.Up, -_trackYaw);
        _sidestep = Mathf.MoveToward(_sidestep, track.X * track.X * open, dt * 6);
        _reverse = Mathf.MoveToward(_reverse, Mathf.SmoothStep(.1f, .9f, track.Z) * open, dt * 6);
        float length = Mathf.Lerp(1.43f, 2.88f, _run) * (1 - .16f * _reverse);
        length = Mathf.Lerp(length, Mathf.Lerp(.83f, 1.86f, _run), _sidestep);
        // On stone, a measured step takes one tread, a jog can take two.
        float pair = Mathf.Lerp(2 / 3f, 4 / 3f, _run);
        _distance = Mathf.Lerp(length, pair, stairs) * Short;
        // The free leg opposite the bracing hand leads over the obstacle.
        // Schedule its contact on the first grounded tick, including when
        // takeoff interrupted a sprint's unsupported part of the cycle.
        if (InFlight)
        {
            _firstSwing = 0;
            if (_reception > 0)
            {
                float lateral = Air.Launch.Dot(Vector3.Right.Rotated(Vector3.Up, yaw));
                _receiver = Air.Crossing is { } vault ? -vault.Side : lateral > .2f ? 1 : -1;
            }
            _reception = 0;
            foreach (var arc in _arcs) arc.Active = false;
        }
        else if (feet.IsOnFloor())
        {
            if (_reception == 0)
                _phase = Mathf.Tau * ((_receiver < 0 ? .5f : 1) - Mathf.Min(.23f, SupportHalf - .01f));
            _reception = Mathf.Min(1, _reception + dt);
        }
        _lastTravel = travel.Length();
        float advance = _lastTravel * Mathf.Tau / Mathf.Max(.28f, _distance);
        if (!InFlight && (Underfoot is not null || feet.IsOnFloor()))
        {
            if (_sampled && _blend > .5f && Underfoot is null && stairs < .25f)
                advance = CutStep(feet.Position, velocity, advance, dt);
            _phase = Mathf.PosMod(_phase + advance, Mathf.Tau);
        }
        if (_firstSwing != 0 && (_restTime > .2f ||
            _phase >= (_firstSwing < 0 ? 0 : Mathf.Pi) + Mathf.Tau * (.5f - SupportHalf)))
            _firstSwing = 0;
        _lastAdvance = advance;
        return advance;
    }

    // A hard cut can leave the new outside foot pinned under the inside
    // hip. Budget the remainder of its stance against actual lateral room.
    // Bring the other leg through on the same clock, without exchanging legs.
    private float CutStep(Vector3 at, Vector3 velocity, float advance, float dt)
    {
        var right = Vector3.Right.Rotated(Vector3.Up, _heading + _hips + _trackYaw);
        float across = velocity.Dot(right);
        if (Mathf.Abs(across) < .45f) return advance;
        for (int i = 0; i < 2; i++)
        {
            var limb = _sides[i];
            if (!limb.Loaded) continue;
            float phase = Phase(limb.Side, _phase);
            if (Mathf.Abs(phase) >= SupportHalf) continue;
            float span = limb.Side * (Legs[3 * i + 2] - at).Dot(right);
            float room = limb.Side * across > 0 ? span - .025f : .365f - span;
            float travel = dt * Mathf.Abs(across);
            float fraction = travel / (travel + Mathf.Max(0, room));
            float needed = (SupportHalf - phase + .001f) * fraction;
            advance = Mathf.Max(advance, Mathf.Tau * Mathf.Min(3.4f * dt, needed));
        }
        return advance;
    }

    // RenderFeet interpolates between two physics positions. Back up the pose by
    // exactly that part of the last step, even across the loop boundary. Never
    // feed this sample back into Pace, the view or the next physics tick.
    private void SampleStride(CharacterBody3D feet, float weight, bool loose)
    {
        _posePhase = _phase;
        _walkRoll = 0;
        if (!loose || Underfoot is not null || EastBank(_root.Position, out _)) return;
        float open = (1 - Crowded) * Mathf.SmoothStep(.56f, .95f, Short);
        float level = 1 - Mathf.SmoothStep(.02f, .32f, Mathf.Abs(StairGrade));
        _walkRoll = weight * open * level;
        if (_walkRoll <= 0 || _lastTravel <= .00001f) return;
        float behind = (feet.Position - _root.Position).Dot(_velocity.Normalized());
        float lag = Mathf.Clamp(behind, 0, _lastTravel);
        _posePhase = Mathf.PosMod(_phase - _lastAdvance * (lag / _lastTravel), Mathf.Tau);
    }

    private float SupportHalf => Mathf.Lerp(Mathf.Lerp(.27f, .15f, _run) - .022f * _sprint,
        Mathf.Lerp(.21f, .125f, _run), _sidestep);

    // Replace the captured pelvis bounce with a loading curve. A walk
    // sinks on reception, a runner at mid-stance. Both recover through
    // extension before toe-off. Never drive the viewpoint from this pose.
    private void LoadHips()
    {
        if (_walkRoll <= 0) return;
        float beat = Mathf.PosMod(_posePhase / Mathf.Pi + 2 * SupportHalf, 1);
        float sink = Mathf.Lerp(.16f, .31f, _run);
        float load = .5f + .5f * Mathf.Cos(Mathf.Tau * (beat - sink));
        float drop = Mathf.Lerp(.042f, .087f, _run) * load + .008f;
        var offset = Vector3.Up * (_standingHipHeight
            - Pose(_pelvis).Origin.Y + _model.Position.Y - drop) * _walkRoll;
        _model.Position += offset;
        _space.Origin += offset;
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
        // Anticipate the next support. Following two filtered weight samples
        // alone puts the hips over the trailing shoe just as it leaves.
        float sway = Mathf.Lerp(_shift, Mathf.Cos(_posePhase - .18f), _walkRoll);
        float compression = .5f + .5f * Mathf.Cos(2 * _posePhase);
        // The supporting shoe also carries a stationary pivot and the end of
        // a broken stride. Ease out only after the free shoe has come home.
        float carry = Mathf.Lerp(.031f, .015f, _run) * sway * weight + .025f * _shift * (1 - weight);
        var offset = new Vector3(carry, -.054f * _braking - .022f * _drive * weight
            - weight * (.03f * up + .067f * down * compression + .024f * _sidestep), 0) * open;
        _model.Position += offset;
        _space.Origin += offset;

        float hip = _trackYaw * _walkRoll;
        float twist = weight * Mathf.Sin(_posePhase) * (.059f + .043f * _run) * way.Z * open;
        float incline = weight * (up * .15f - down * .055f + .085f * _drive) * open;
        float show = _external ? 1 : .35f;
        _breath = Mathf.PosMod(_breath + dt * 1.61f, Mathf.Tau);
        float idle = Mathf.Sin(_breath) * (1 - weight) * open * .009f;
        var tilt = new Basis(Vector3.Right, (way.Z * incline - stop.Z * .13f) * show)
            * new Basis(Vector3.Forward, (way.X * (incline + weight * .07f * _sidestep) - stop.X * .13f) * show);
        var head = Pose(_head).Basis;
        Yaw(_pelvis, hip + twist);
        Orient(_spine, tilt * new Basis(Vector3.Up, -.34f * hip - twist * 1.65f) * Pose(_spine).Basis);
        Orient(_chest, new Basis(Vector3.Right, idle) * Pose(_chest).Basis);
        Orient(_head, head);
    }

    // Keep the sampled walk's arm timing on forward strides. A sidestep
    // holds the arms out for balance and a backpedal reverses their drive,
    // without playing the clip or its foot markers backwards.
    private void DriveArm(Limb limb, float free, float weight)
    {
        float tuck = _run * weight * Mathf.Lerp(.6f, 1, _outsideStride);
        float sign = limb.Side;
        float across = _sidestep * _walkRoll * _outsideStride;
        float reverse = _reverse * _walkRoll * _outsideStride;
        if (tuck + across + reverse + _braking * weight <= 0) return;
        float swing = Mathf.Sin(_posePhase);
        float drive = free * sign * (1 - across) * (1 - 2 * reverse);
        float upper = -.25f * tuck + drive * _run * .29f * swing
            - sign * (.34f * across + .58f * reverse) * swing;
        float elbow = .92f * tuck + drive * _run * .12f * Mathf.Sin(_posePhase - .42f)
            + .12f * across + .18f * _braking * weight;
        var spread = new Basis(Vector3.Back, sign * across * (.16f + .07f * Mathf.Cos(_posePhase)));
        Orient(limb.Arm, spread * new Basis(Vector3.Right, upper) * Pose(limb.Arm).Basis);
        Orient(limb.Elbow, new Basis(Vector3.Right, elbow) * Pose(limb.Elbow).Basis);
    }

    private float Phase(int side) => Phase(side, _posePhase);
    private static float Phase(int side, float angle) =>
        Mathf.Wrap(angle / Mathf.Tau + (side > 0 ? .5f : 0), 0f, 1f) - .5f;

    // A lift starts at the mark the player actually left, even when a
    // shove, a wall or a change of mind shortened the preceding step.
    private sealed class Swing
    {
        internal bool Active;
        internal Vector3 Start;
        internal float Yaw;
    }

    private readonly Swing[] _arcs = [new(), new()];

    private float Recovery(int side)
    {
        float lift = side == _firstSwing ? .5f : SupportHalf;
        return Mathf.Clamp((Mathf.PosMod(Phase(side), 1) - lift) / (1 - lift - SupportHalf), 0, 1);
    }

    private Vector3 KneePath(Limb limb, Transform3D foot, Vector3 pole)
    {
        var forward = foot.Basis.Y with { Y = 0 };
        // Lead the lifted shin towards the next print. During a strafe
        // the outside knee opens before the inside leg gathers under it.
        float pass = Mathf.Sin(Mathf.Pi * Recovery(limb.Side));
        var hip = new Basis(Vector3.Up, _trackYaw);
        float open = limb.Side * (.06f + .16f * _sidestep + .08f * pass * _run);
        var guide = forward.Normalized().Lerp(-hip.Z, .35f * pass) + hip.X * open;
        return pole.Lerp(guide, _walkRoll);
    }

    private void Place(int index, ref Transform3D foot, ref Vector3 target, Vector3 way, float weight)
    {
        var limb = _sides[index];
        var arc = _arcs[index];
        float cycle = Phase(limb.Side), half = SupportHalf;
        bool swing = Mathf.Abs(cycle) >= half;
        float t = Recovery(limb.Side);
        var axes = new Basis(Vector3.Up, _trackYaw);
        var motion = axes.Transposed() * way;
        float lead = Mathf.Clamp(limb.Side * motion.X, -1, 1);
        float gather = _sidestep * (.5f - .5f * lead);
        float width = .078f + .067f * _sidestep + .024f * _reverse;
        var home = axes * new Vector3(limb.Side * width, 0, .026f + .061f * lead);
        // The stance trajectory is a reference for the world lock. During
        // recovery predict the next print including the remaining hip travel.
        float flight = 1 - half - (limb.Side == _firstSwing ? .5f : half);
        float step = swing ? half + flight * (1 - t) : -cycle;
        // Limit the next plant, never the release. A locked boot can be
        // behind or across the limit on the first draw of the next swing.
        var landing = axes.Transposed() * home + motion * (_distance * (swing ? half : step));
        float outside = .315f + .052f * _sprint;
        landing.X = limb.Side * Mathf.Clamp(limb.Side * landing.X, .075f, outside);
        landing.Z = Mathf.Clamp(landing.Z, -.46f + .12f * _sprint, .55f);
        var print = axes * landing + (swing ? way * (_distance * (step - half)) : default);
        var flat = limb.Idle.Basis;
        float toe = Mathf.Atan2(-flat.Y.X, -flat.Y.Z);
        float yaw = _trackYaw - limb.Side * (.085f + .14f * _sidestep)
            - motion.X * (.19f - .34f * _reverse);
        yaw = Mathf.LerpAngle(toe, yaw, _walkRoll);

        // Keep separate tread-centred and close-quarters trajectories.
        // These retain the local recovery from the crowd contact solver.
        float rise = swing ? Mathf.Sin(Mathf.Pi * t) : 0;
        var shortStep = limb.Idle.Origin;
        shortStep.X += limb.Side * .025f * way.X * way.X;
        shortStep.Z += limb.Side * way.X * .068f;
        shortStep += way * (_distance * (step - (swing ? 1 - Mathf.SmoothStep(0, 1, t) : 0)));
        shortStep.X = limb.Side * Mathf.Clamp(limb.Side * shortStep.X, .052f, .24f);
        bool recovering = _reception < .14f && limb.Side != _receiver;
        bool previous = _sampled && !_wasAirborne &&
            System.Numerics.Vector2.DistanceSquared(_plan, new(_root.Position.X, _root.Position.Z)) < .64f;
        if (swing && _walkRoll > .5f && (previous || recovering))
        {
            var contact = _shoes.Feet[index];
            if (!arc.Active || contact.Down)
            {
                // The trailing shoe of a jump has no previous print here.
                // Extrapolate its release from the landing stride instead
                // of dragging it back towards the other side of the gap.
                if (recovering)
                {
                    var basis = new Basis(Vector3.Up, yaw - toe) * flat;
                    arc.Start = _root.Transform * (print - way * _distance + basis * Ball);
                    arc.Yaw = _heading + _hips + yaw;
                }
                else
                {
                    arc.Start = new(contact.At.X, _root.Position.Y, contact.At.Y);
                    arc.Yaw = contact.Way + contact.Turn - Mathf.Pi;
                }
                arc.Active = true;
            }
            // Zero horizontal velocity at lift and touch. A fast runner
            // folds the shin behind the knee first. The trailing shoe of a
            // side step gathers earlier to clear the next outward step.
            float bell = 16 * t * t * (1 - t) * (1 - t);
            float through = Mathf.SmoothStep(0, 1, t) + bell * (.05f * gather - .055f * _run);
            float fromYaw = arc.Yaw - _heading - _hips;
            var release = new Basis(Vector3.Up, fromYaw - toe) * flat;
            var from = _root.Basis.Transposed() * (arc.Start - _root.Position) - release * Ball;
            print = from.Lerp(print, through) + axes.X * (limb.Side * bell * (.021f + .026f * _run));
            // At speed the foot sweeps back under the arriving hip before
            // contact. Do not straighten the knee out in front of the body.
            float reach = -print.Dot(axes.Z);
            if (reach > .36f)
                print += axes.Z * ((reach - .36f) * _sprint * Mathf.SmoothStep(.35f, .65f, t));
            yaw = Mathf.LerpAngle(fromYaw, yaw, Mathf.SmoothStep(0, .82f, t));
        }
        else
        {
            arc.Active = false;
            if (swing) print = shortStep;
        }
        var proposed = shortStep.Lerp(print, _walkRoll);
        target.X = Mathf.Lerp(limb.Idle.Origin.X, proposed.X, weight);
        target.Z = Mathf.Lerp(limb.Idle.Origin.Z, proposed.Z, weight);
        if (_reception < .12f && (recovering || _wasAirborne))
        {
            var ready = LandingFoot(limb, way);
            float blend = Mathf.SmoothStep(0, .12f, _reception);
            target.X = Mathf.Lerp(ready.Origin.X, target.X, blend);
            target.Z = Mathf.Lerp(ready.Origin.Z, target.Z, blend);
        }
        flat = new Basis(Vector3.Up, yaw - toe - .22f * way.X * weight * (1 - _walkRoll)) * flat;
        foot.Basis = flat.Slerp(foot.Basis, rise * (1 - _walkRoll) * (1 - .6f * Mathf.Abs(StairGrade)) * Short);

        if (Underfoot is not null || Crowded > .1f) return;
        var mid = _root.Transform * (target + foot.Basis.Y * .067f);
        if (!EastBank(mid, out float edge)) return;
        // Centre the whole sole on the tread before the contact locks.
        float adjust = (edge + 1 / 6f - mid.X) * (1 - Mathf.SmoothStep(0, .49f, rise));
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

    // Ankle and toe have separate tracks. On reception roll around the
    // heel, then press the ball and toes into the ground while the heel
    // comes up. Backpedalling receives on the forefoot instead.
    private Transform3D Articulate(Limb limb, Transform3D ankle)
    {
        float phase = Phase(limb.Side), half = SupportHalf;
        float forward = 1 - _reverse;
        float roll = _walkRoll * (1 - .78f * _sidestep);
        float strike = Mathf.Lerp(.20f, -.055f, _run) * forward - .19f * _reverse;
        float push = -(.38f + .14f * _run) * forward + .13f * _reverse;
        float angle;
        float flex;
        if (Mathf.Abs(phase) < half)
        {
            float stance = (phase + half) / (2 * half);
            float load = 1 - Mathf.SmoothStep(0, .29f, stance);
            float release = Mathf.SmoothStep(.60f - .14f * _run, 1, stance);
            angle = strike * load + push * release;
            flex = .69f * Mathf.Max(0, -angle);
        }
        else
        {
            float t = Recovery(limb.Side);
            float fold = Mathf.Lerp(-.43f, -.89f, _sprint) * forward + .17f * _reverse;
            if (limb.Side == _firstSwing) { push = 0; fold *= .33f; }
            float early = Mathf.SmoothStep(0, .20f, t);
            float recover = Mathf.SmoothStep(.20f, .64f, t);
            float prepare = Mathf.SmoothStep(.65f, .96f, t);
            angle = Mathf.Lerp(push, fold, early) * (1 - recover) + strike * prepare;
            flex = .69f * (Mathf.Max(0, -push) * (1 - early) + Mathf.Max(0, -strike) * prepare);
        }
        _rig.SetBonePoseRotation(limb.Toes, new Quaternion(Vector3.Back, roll * flex));
        var pivot = angle > 0 ? Heel : Toe;
        var tip = angle > 0 ? Heel : ToeTip(limb);
        var axis = ankle.Basis.Y.Cross(Vector3.Up).Normalized();
        var rotated = new Basis(axis, roll * angle) * ankle.Basis;
        return new(rotated, ankle * pivot - rotated * tip);
    }

    // Clearance belongs to the lowest part of the articulated shoe.
    // Walkers skim past the support leg with a second small toe lift.
    // Sprinters gather high, extend under the knee and reach down sooner.
    private float ClearanceArc(float t)
    {
        static float Hump(float start, float peak, float end, float p) =>
            Mathf.SmoothStep(start, peak, p) * (1 - Mathf.SmoothStep(peak, end, p));
        float walk = .044f * Hump(0, .31f, .76f, t) + .036f * Hump(.36f, .73f, 1, t);
        float jog = .076f * Hump(0, .34f, 1, t);
        float sprint = .19f * Hump(0, .36f, .97f, t);
        float running = Mathf.Lerp(jog, sprint, _sprint);
        float high = Mathf.Lerp(walk, running, Mathf.SmoothStep(0, .36f, _run));
        float sideways = (.061f + .054f * _run) * Hump(0, .49f, 1, t);
        float backing = (.058f + .085f * _run) * Hump(0, .59f, 1, t);
        return Mathf.Lerp(Mathf.Lerp(high, backing, _reverse), sideways, _sidestep);
    }

    private static readonly Vector3 Heel = new(.102f, -.072f, 0), Toe = new(.097f, .206f, 0);

    private Transform3D Ground(CharacterBody3D feet, int index, Transform3D ankle, float weight)
    {
        var limb = _sides[index];
        var contact = _shoes.Feet[index];
        if (_walkRoll > 0 && contact.Air < 0) ankle = Articulate(limb, ankle);
        var world = _root.Transform;
        var p = (world * ankle.Origin) with { Y = world.Origin.Y };
        var floor = Sample(feet, p);
        var normal = world.Basis.Transposed() * floor.Up;
        ankle.Basis = new Basis(new Quaternion(Vector3.Up, normal)) * ankle.Basis;
        // Three contacts span a real shoe. At a kerb a single ray under the ankle
        // could leave the toe embedded even with a perfectly planted heel.
        float minimum = float.NegativeInfinity;
        foreach (Vector3 point in (System.ReadOnlySpan<Vector3>)[Heel, Ball, ToeTip(limb)])
        {
            var offset = world.Basis * (ankle.Basis * point);
            var surface = Sample(feet, p + (offset with { Y = 0 }));
            // A high kerb may be bearing the toe while the heel hangs
            // lower over the road. Save the actual support for sound and spray.
            if (surface.Valid && surface.Height - offset.Y > minimum)
            {
                minimum = surface.Height - offset.Y;
                limb.SupportPoint = point;
            }
        }
        bool valid = float.IsFinite(minimum);
        if (!valid) minimum = floor.Height + Sole(ankle.Basis);
        bool planted = contact.Down && contact.Lift < .001f;
        if (planted) limb.LiftOff = minimum;
        limb.Loaded = planted && valid;

        float lift = .06f * contact.Lift;
        if (!planted && contact.Air < 0)
        {
            float half = SupportHalf;
            float t = Recovery(limb.Side);
            float up = Mathf.Max(0, StairGrade), down = Mathf.Max(0, -StairGrade);
            float peak = .48f - .14f * up + .09f * down - .10f * _run;
            float arc = Mathf.SmoothStep(0, peak, t) * (1 - Mathf.SmoothStep(peak, 1, t));
            float high = Mathf.Lerp(.067f, .185f, _run) * Short + .126f * up + .04f * down;
            float clearance = Mathf.Lerp(arc * high, ClearanceArc(t), _walkRoll);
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
            lift += Mathf.Max(0, baseline + weight * clearance - minimum);
        }
        ankle.Origin = ankle.Origin with { Y = minimum - world.Origin.Y + lift };
        if (!planted && _reception < .12f && limb.Side != _receiver)
        {
            float ready = LandingFoot(limb, Vector3.Zero).Origin.Y;
            float y = Mathf.Lerp(ready, ankle.Origin.Y, Mathf.SmoothStep(0, .12f, _reception));
            ankle.Origin = ankle.Origin with { Y = Mathf.Max(minimum - world.Origin.Y, y) };
        }
        return ankle;
    }
}
