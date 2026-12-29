using System;
using System.Linq;
using Godot;

namespace Everest.Kathmandu;

/// <summary>The passport passenger, sampled independently of the street crowd. Work in metres
/// relative to the feet or chassis, never relative to the pitch or shake of the eye camera.</summary>
internal sealed partial class Traveller
{
    private const int FaceSurface = 1;
    private readonly Node3D _root = new() { Name = "Traveller" };
    private readonly Node3D _model;
    private readonly AnimationPlayer _motion;
    private readonly Skeleton3D _rig;
    private readonly Transform3D _bind;
    private readonly Transform3D[] _standing;
    private readonly bool[] _arms;
    private readonly double _end;
    private readonly int _pelvis, _spine;
    private readonly Limb[] _sides;
    private Transform3D _space;
    private Vector3 _direction;
    private float _phase, _blend, _heading, _run, _outsideStride, _bank;
    private bool _walking;

    internal bool Visible => _root.Visible;
    /// <summary>Out of the picture while another scene shows the passenger.</summary>
    internal bool Away { get; set { field = value; if (_walking) _root.Visible = !value; } }
    internal float GripError { get; private set; }

    private sealed class Limb(Skeleton3D rig, string prefix, int side)
    {
        internal readonly int Side = side;
        internal readonly int Hip = rig.FindBone(prefix + "Thigh"), Knee = rig.FindBone(prefix + "Calf"),
            Foot = rig.FindBone(prefix + "Foot"), Collar = rig.FindBone(prefix + "Clavicle"),
            Arm = rig.FindBone(prefix + "UpperArm"), Elbow = rig.FindBone(prefix + "Forearm"),
            Wrist = rig.FindBone(prefix + "Hand");
        internal readonly int[] Fingers = Enumerable.Range(0, 5).SelectMany(i => new[]
        {
            rig.FindBone(prefix + "Finger" + i), rig.FindBone(prefix + "Finger" + i + "1")
        }).ToArray();
        /// <summary>How far whoever is near pushes the elbow and the hand aside.</summary>
        internal Crowds.Aside Elbowed, Handed;
        /// <summary>How much higher than the walker's own floor the stair is under this foot.</summary>
        internal float Step;
    }

    /// <summary>How high the ground is at a place, where it goes in steps: then each foot stands on its own one.</summary>
    internal Func<Vector3, float>? Underfoot;

    internal Traveller(Node3D city)
    {
        city.AddChild(_root);
        _model = GD.Load<PackedScene>("res://climbers/traveller/Approach.gltf").Instantiate<Node3D>();
        _root.AddChild(_model);
        _model.Rotation = Vector3.Up * Mathf.Pi;
        _motion = (AnimationPlayer)_model.FindChild("AnimationPlayer", true, false);
        _rig = (Skeleton3D)_model.FindChildren("*", "Skeleton3D", true, false)[0];
        _pelvis = _rig.FindBone("Bip01 Pelvis");
        _spine = _rig.FindBone("Bip01 Spine1");
        _chest = _rig.FindBone("Bip01 Spine2");
        _neck = _rig.FindBone("Bip01 Neck");
        _head = _rig.FindBone("Bip01 Head");
        _sides = [new(_rig, "Bip01 L ", -1), new(_rig, "Bip01 R ", 1)];

        // Keep the whole actor for the shadow pass. Hide the face and beard together
        // in first person. The jacket and the bare hands stay visible.
        var mesh = _skin = (MeshInstance3D)_model.FindChildren("*", "MeshInstance3D", true, false)[0];
        var shadow = new MeshInstance3D
        {
            Mesh = mesh.Mesh, Skin = mesh.Skin, Transform = mesh.Transform,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly
        };
        mesh.GetParent().AddChild(shadow);
        shadow.Skeleton = mesh.Skeleton;
        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        // Surface zero alone carries the waxed canvas and trousers. Bind its
        // imported maps on this instance, keeping the face, hands and caster.
        if (mesh.GetActiveMaterial(0) is BaseMaterial3D { AlbedoTexture: { } dye, NormalTexture: { } relief } source)
        {
            var cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/traveller_canvas.gdshader") };
            cloth.SetShaderParameter("canvas", dye);
            cloth.SetShaderParameter("relief", relief);
            cloth.SetShaderParameter("depth", source.NormalScale);
            cloth.SetShaderParameter("dry", source.Roughness);
            mesh.SetSurfaceOverrideMaterial(0, cloth);
        }
        mesh.SetSurfaceOverrideMaterial(FaceSurface, _hiddenFace = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlbedoColor = Colors.Transparent
        });
        _motion.Play("Animation");
        _motion.Pause();
        _end = _motion.GetAnimation("Animation").Length;
        _motion.Seek(_end, true);
        _standing = Enumerable.Range(0, _rig.GetBoneCount()).Select(_rig.GetBonePose).ToArray();
        _arms = Enumerable.Range(0, _rig.GetBoneCount()).Select(i => _sides.Any(l => Under(i, l.Arm))).ToArray();
        _bind = _space = _root.GlobalTransform.AffineInverse() * _rig.GlobalTransform;
    }

    private bool Under(int bone, int top) => bone == top || bone >= 0 && Under(_rig.GetBoneParent(bone), top);

    private Transform3D Pose(int id) => (_space * _rig.GetBoneGlobalPose(id)).Orthonormalized();

    private void Orient(int id, Basis basis)
    {
        var parent = Pose(_rig.GetBoneParent(id));
        _rig.SetBonePoseRotation(id, (parent.Basis.Transposed() * basis).Orthonormalized().GetRotationQuaternion());
    }

    // Both arms and legs use the X axis along the bone. The bend pole keeps a
    // continuous elbow/knee plane, even as the wrist passes the top of the wheel.
    private void Reach(int upper, int lower, int tip, Vector3 goal, Vector3 pole)
    {
        var start = Pose(upper).Origin;
        var joint = Pose(lower).Origin;
        float a = start.DistanceTo(joint), b = joint.DistanceTo(Pose(tip).Origin);
        var ray = goal - start;
        float d = Mathf.Clamp(ray.Length(), Mathf.Abs(a - b) + .001f, a + b - .0001f);
        var dir = ray.Normalized();
        var bend = (_elbowTo ?? pole).Slide(dir).Normalized();
        var normal = dir.Cross(bend);
        float along = (a * a + d * d - b * b) / (2 * d);
        var elbow = dir * along + bend * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
        Basis Frame(Vector3 x) => new(x, normal.Cross(x), normal);
        Orient(upper, Frame(elbow.Normalized()));
        Orient(lower, Frame((dir * d - elbow).Normalized()));
    }

    internal float Step(CharacterBody3D feet, Vector3 travel, float yaw, float dt, bool outside = false)
    {
        float speed = travel.Length() / dt;
        _run = Mathf.MoveToward(_run, Mathf.SmoothStep(2.6f, 5.55f, speed), dt * 6);
        float advance = travel.Length() * Mathf.Tau / (Mathf.Lerp(1.55f, 2.45f, _run) * Short);
        // Reverse the whole performance on a backstep, including opposite arm
        // swing and toe roll. Sound and head movement still count distance.
        bool reverse = travel.Dot(Vector3.Back.Rotated(Vector3.Up, yaw)) > .2f * travel.Length();
        // Change pace without restarting either foot or changing the clock used by the eye.
        // A full-speed run covers 3.1 m per pair of steps, including flight.
        // Between people the short steps of the squeeze hold, until the shoulders are square again.
        _outsideStride = Mathf.MoveToward(_outsideStride, outside && Underfoot is null ? 1 - Crowded : 0, dt * 6);
        float pace = Mathf.Lerp(1.55f, 2.45f, _run) / Mathf.Lerp(1.68f, 3.1f, _run);
        float step = advance * Mathf.Lerp(1, pace, _outsideStride);
        _phase = Mathf.PosMod(_phase + (reverse ? -step : step), Mathf.Tau);
        _blend = Mathf.MoveToward(_blend, Mathf.SmoothStep(.03f, 1.65f, speed), dt * 7);
        if (speed > .03f)
        {
            var stride = (reverse ? -travel : travel).Normalized();
            _direction = _blend < .15f ? stride : _direction.Lerp(stride, 1 - Mathf.Exp(-24 * dt));
            // The toe and swinging hand reach beyond the capsule. Shorten the
            // stride before the player stops against a wall or a counter.
            if (_blend > 0 && Underfoot is null) _blend = Mathf.Min(_blend, Clearance(feet, travel.Normalized()));
            // Chest to chest with somebody there is no stride to be had, only small steps.
            if (Among is { } press) _blend = Mathf.Min(_blend, Mathf.SmoothStep(.16f, .32f, press.Front));
        }
        return advance;
    }

    private static float Clearance(CharacterBody3D feet, Vector3 direction)
    {
        var space = feet.GetWorld3D().DirectSpaceState;
        // People are felt for with more care than this.
        using var ray = PhysicsRayQueryParameters3D.Create(Vector3.Zero, Vector3.Zero, feet.CollisionMask & ~16u);
        float room = .64f;
        for (int i = 0; i < 4; i++)
        {
            ray.From = feet.Position + Vector3.Up * (i < 2 ? .16f : .89f)
                + direction.Cross(Vector3.Up) * (i % 2 == 0 ? -.14f : .14f);
            ray.To = ray.From + direction * room;
            using var hit = space.IntersectRay(ray);
            if (hit.Count != 0) room = ray.From.DistanceTo(hit["position"].AsVector3());
            if (room <= .31f) return 0;
        }
        return Mathf.SmoothStep(.31f, .64f, room);
    }

    internal void Walk(CharacterBody3D feet, float yaw, float dt, PoseCue cue = default)
    {
        if (!_walking)
        {
            (_walking, _root.Visible) = (true, !Away);
            _skin.SetInstanceShaderParameter("in_cabin", 0f);
            _model.Basis = new Basis(Vector3.Up, Mathf.Pi);
            _model.Position = Vector3.Zero;
            _space = _bind;
            _heading = yaw;
        }
        // The gaze can lead a turn without rotating the body when looking down.
        float turn = Mathf.AngleDifference(_heading, yaw);
        _heading += turn - Mathf.Clamp(turn * Mathf.Exp(-dt * (6 + 8 * _blend)), -.5f, .5f);
        bool laden = !cue.Free && (cue.Right.Weight > 0 || cue.Left.Weight > 0 || cue.Squat > 0);
        if (laden) _heading = yaw;
        // The hips go half way round with the shoulders, and hardly at all for a mere brush.
        float round = Among?.Turn ?? 0;
        _hips += (round * Mathf.Lerp(.15f, .52f, Mathf.SmoothStep(.25f, .95f, Mathf.Abs(round))) - _hips) * (1 - Mathf.Exp(-dt * 13));
        _root.Transform = new(new Basis(Vector3.Up, _heading + _hips), feet.Position);
        GripError = 0;
        float low = Among is { } among ? .016f * Mathf.Abs(among.Turn) + .03f * among.Brace : 0;
        _crouch += (low - _crouch) * (1 - Mathf.Exp(-dt * 9));
        _model.Position = new Vector3(0, -cue.Squat - _crouch, cue.Squat * .22f);
        _space = _bind;
        _space.Origin += _model.Position;
        // The clip turns the collarbones and leaves them where they are, which is not where a turn of the shoulders had them.
        foreach (var limb in _sides) _rig.SetBonePose(limb.Collar, _standing[limb.Collar]);
        // Frames 1..33 loop. Frame 34 is the separate stop used at lane 03.
        const double frame = 1d / 30;
        _motion.Seek(frame + (_end - 2 * frame) * (_phase / Mathf.Tau), true);
        float weight = Mathf.SmoothStep(0, 1, _blend), swinging = weight * Mathf.SmoothStep(.35f, .9f, Short);
        for (int i = 0; i < _standing.Length; i++)
            _rig.SetBonePose(i, _standing[i].InterpolateWith(_rig.GetBonePose(i), _arms[i] ? swinging : weight));

        float outside = Underfoot is null ? _outsideStride : 0;
        float free = (_external ? outside : 0) * weight * (1 - Mathf.Clamp(Mathf.Max(cue.Left.Weight, cue.Right.Weight)
            + cue.Squat + cue.Bend, 0, 1));
        _bank = Mathf.Lerp(_bank, Mathf.Clamp(turn, -.4f, .4f), 1 - Mathf.Exp(-12 * dt));
        if (free > 0)
        {
            // The walk rises over the support leg. A runner compresses there
            // and rises between contacts. Keep shoe targets in floor space.
            var drop = Vector3.Down * (free * _run * (.031f + .047f * Mathf.Cos(2 * _phase)));
            _model.Position += drop;
            _space.Origin += drop;
        }
        // On this Biped rig both thighs descend from Spine. Preserve the
        // sampled feet before hinging the torso, then solve back to the floor.
        var leftFoot = Pose(_sides[0].Foot);
        var rightFoot = Pose(_sides[1].Foot);
        if (free > 0)
        {
            // Lead with the chest, keep the gaze level and bank into turns.
            var local = _root.Basis.Transposed() * _direction;
            float lean = local.Z * free * Mathf.Lerp(.035f, .20f, _run);
            float bank = free * _bank * Mathf.Lerp(.10f, .32f, _run);
            var tip = new Basis(Vector3.Back, bank) * new Basis(Vector3.Right, lean);
            var head = Pose(_head).Basis;
            Orient(_spine, tip * Pose(_spine).Basis);
            Orient(_head, head);
        }
        if (cue.Bend > 0)
        {
            int waist = _rig.GetBoneParent(_spine);
            Orient(waist, new Basis(Vector3.Right, -.68f * cue.Bend) * Pose(waist).Basis);
            Orient(_spine, new Basis(Vector3.Right, -.32f * cue.Bend) * Pose(_spine).Basis);
        }
        Pivot(dt, !cue.Free && cue.Right.Weight > .99f && cue.Squat == 0 && _blend < .08f);
        Sidle(dt);
        var travel = _root.Basis.Transposed() * _direction;
        Span<Transform3D> ankles = stackalloc Transform3D[2];
        // Whoever holds on to a case keeps to its own way of turning, and stairs have theirs of standing.
        bool loose = !laden && Underfoot is null && feet.IsOnFloor();
        if (!loose) _shoes.Reset();
        for (int i = 0; i < 2; i++)
        {
            var limb = _sides[i];
            // Tuck the elbows in a run. Blend back to the original relaxed
            // arm swing before standing or squeezing past an obstacle.
            float tuck = _run * weight;
            if (tuck > 0)
            {
                // The elbow trails each change of direction at the shoulder.
                float drive = free * _run * limb.Side;
                float upper = -.25f * tuck + drive * .23f * Mathf.Sin(_phase);
                float elbow = .92f * tuck + drive * .12f * Mathf.Sin(_phase - .42f);
                Orient(limb.Arm, new Basis(Vector3.Right, upper) * Pose(limb.Arm).Basis);
                Orient(limb.Elbow, new Basis(Vector3.Right, elbow) * Pose(limb.Elbow).Basis);
            }
            var foot = limb.Side < 0 ? leftFoot : rightFoot;
            var target = foot.Origin - _model.Position;
            // Redirect the sampled stride for reverse travel and sidesteps. Keep
            // the feet on their own side of the midline during a lateral pass.
            float stride = -target.Z;
            // The source walk plants halfway through each leg's cycle. Running
            // uses a shorter support interval and a higher, longer return swing.
            float cycle = Mathf.Wrap(_phase / Mathf.Tau + (limb.Side > 0 ? .5f : 0), 0f, 1f) - .5f;
            float swing = Mathf.SmoothStep(.135f, .32f, Mathf.Abs(cycle));
            // Match the planted shoe to ground speed. Leave more room for
            // the push behind the hip than for the landing in front.
            float running = -Mathf.Clamp(cycle * Mathf.Lerp(2.45f, 3.1f, outside),
                -.34f - .02f * outside, .34f + .06f * outside)
                * (1 - Mathf.SmoothStep(.25f, .5f, Mathf.Abs(cycle)));
            stride = Mathf.Lerp(stride, running, _run) * Short;
            // On a slant one leg goes past before the other. Only straight to the side would they meet.
            float beside = Mathf.SmoothStep(.78f, .96f, Mathf.Abs(travel.X));
            target.X += travel.X * stride * Mathf.Lerp(1, .65f, beside) * weight;
            target.X = limb.Side * Mathf.Max(Mathf.Lerp(-.2f, .065f, beside), limb.Side * target.X);
            target.Z = Mathf.Lerp(target.Z, travel.Z * stride, weight);
            float pivotLift = 0;
            if (_planted)
            {
                float angle = _pivotBlend * Mathf.AngleDifference(_heading, limb.Side < 0 ? _leftYaw : _rightYaw);
                var pivot = new Basis(Vector3.Up, angle);
                target = pivot * target;
                foot.Basis = pivot * foot.Basis;
                if (_swingSide == limb.Side)
                    pivotLift = _pivotBlend * .046f * Mathf.Pow(Mathf.Sin(Mathf.Pi * _pivotTime), 2);
            }
            if (Underfoot is not null)
            {
                float sole = Sole(foot.Basis), high = Mathf.Max(0, target.Y - sole - .008f), air = Mathf.SmoothStep(.01f, .07f, Mathf.Max(high, .115f * swing * _run * weight));
                var spot = _root.Transform * target;
                // A foot in the air is already over the next step.
                float under = Mathf.Max(Underfoot(spot), air > .3f ? Underfoot(spot + _direction * .14f) : float.MinValue) - feet.Position.Y;
                limb.Step = Mathf.Lerp(limb.Step, Mathf.Clamp(under, -.42f, .42f), 1 - Mathf.Exp(-dt * Mathf.Lerp(16, 26, air)));
                target.Y = sole + pivotLift + limb.Step + Mathf.Lerp(high, .115f * swing, _run * weight);
            }
            else if (feet.IsOnFloor())
            {
                var up = _root.Basis.Transposed() * feet.GetFloorNormal();
                // Support the lowest of the heel, ball and toe of this shoe.
                // The clip has up to 19 mm of baked-in toe penetration on release.
                float sole = Sole(foot.Basis);
                float lift = Mathf.Max(0, target.Y - sole - .008f);
                // Lift the passing toe on the walk. On the run the heel folds
                // early behind the knee, then drops as the lower leg extends.
                float passing = Mathf.SmoothStep(.27f, .5f, Mathf.Abs(cycle));
                lift = Mathf.Max(lift, outside * weight * .038f * passing);
                float air = cycle < 0 ? cycle + 1 : cycle;
                float recovery = Mathf.SmoothStep(.15f, .37f, air) * (1 - Mathf.SmoothStep(.37f, .85f, air));
                float clearance = Mathf.Lerp(.115f * swing, .195f * recovery, outside);
                target.Y = sole + pivotLift + Mathf.Lerp(lift, clearance, _run * weight);
                target.Y -= (target.X * up.X + target.Z * up.Z) / Mathf.Max(.7f, up.Y);
                foot.Basis = new Basis(new Quaternion(Vector3.Up, up)) * foot.Basis;
            }
            ankles[i] = new(foot.Basis, target);
        }
        if (loose)
        {
            Shoes(dt, feet, ankles, weight);
            for (int i = 0; i < 2; i++) ankles[i] = Stood(i, ankles[i]);
        }
        Settle(dt, ankles);
        for (int i = 0; i < 2; i++)
        {
            var limb = _sides[i];
            var foot = ankles[i];
            // Knees go where the walk goes rather than where the hips point.
            var pole = new Basis(Vector3.Up, -_hips * .75f) * (Vector3.Forward + Vector3.Right * limb.Side * (.12f + cue.Squat * 1.05f));
            Reach(limb.Hip, limb.Knee, limb.Foot, foot.Origin, Close(limb, foot.Origin, pole));
            Orient(limb.Foot, foot.Basis);
            if (cue.Free || !laden) Arms(limb);
            var hold = limb.Side < 0 ? cue.Left : cue.Right;
            Hold(limb, hold);
            if (laden) continue;
            if (hold.Weight < .01f) Narrow(limb);
            Yield(limb, dt, hold.Brush);
        }
        for (int i = 0; i < 2; i++)
            (Legs[i * 3], Legs[i * 3 + 1], Legs[i * 3 + 2]) = (_root.Transform * Pose(_sides[i].Hip).Origin, _root.Transform * Pose(_sides[i].Knee).Origin, _root.Transform * Pose(_sides[i].Foot).Origin);
    }

    internal void Drive(ExpeditionCar car)
    {
        if (_walking) _skin.SetInstanceShaderParameter("in_cabin", 1f);
        _walking = false;
        _root.Visible = true;
        _run = _blend = 0;
        _root.Transform = car.Transform;
        for (int i = 0; i < _standing.Length; i++) _rig.SetBonePose(i, _standing[i]);
        _model.Basis = new Basis(Vector3.Up, Mathf.Pi).Scaled(Vector3.One * AtWheel);
        _space = new Transform3D(Basis.Identity.Scaled(Vector3.One * AtWheel), Vector3.Zero) * _bind;
        _model.Position = Seat - Pose(_pelvis).Origin;
        _space.Origin += _model.Position;
        Orient(_spine, new Basis(Vector3.Right, -.23f) * Pose(_spine).Basis);
        GripError = 0;
        foreach (var limb in _sides)
        {
            int side = limb.Side;
            var ankle = Pedal(side);
            Reach(limb.Hip, limb.Knee, limb.Foot, ankle.Origin, new Vector3(side * .18f, 1, -.4f));
            Orient(limb.Foot, ankle.Basis);
            Orient(limb.Collar, new Basis(Vector3.Up, side * .51f) * Pose(limb.Collar).Basis);
            Grip(limb, car.WheelPose, 1);
        }
    }

    private void Grip(Limb limb, Transform3D wheel, float weight)
    {
        if (weight <= 0) return;
        int side = limb.Side;
        var radial = wheel.Basis * new Vector3(side * Mathf.Cos(.54f), Mathf.Sin(.54f), 0);
        var centre = wheel.Origin + radial * ExpeditionCar.GripRadius;
        var palm = new Basis(-wheel.Basis.Z, -radial, wheel.Basis.Z.Cross(radial));
        // Centre of the 46 mm leather section in the closed hand, measured from
        // the wrist. Solve for the wrist, then curl the two links of each digit.
        var socket = new Vector3(.066f, .042f, 0);
        var (upper, lower, hand) = (Pose(limb.Arm).Basis, Pose(limb.Elbow).Basis, Pose(limb.Wrist).Basis);
        Reach(limb.Arm, limb.Elbow, limb.Wrist, centre - palm * socket, new Vector3(side * .57f, -1, .2f));
        Orient(limb.Wrist, palm);
        if (weight < 1)
        {
            var (arm, elbow) = (Pose(limb.Arm).Basis, Pose(limb.Elbow).Basis);
            Orient(limb.Arm, upper.Slerp(arm, weight));
            Orient(limb.Elbow, lower.Slerp(elbow, weight));
            Orient(limb.Wrist, hand.Slerp(palm, weight));
        }
        for (int i = 0; i < limb.Fingers.Length; i++)
        {
            int finger = limb.Fingers[i];
            float curl = (i < 2 ? .59f : i % 2 == 0 ? .40f : 1.03f) * Mathf.SmoothStep(.4f, 1, weight);
            Orient(finger, new Basis(palm.Z, curl) * Pose(finger).Basis);
        }
        if (weight >= .999f) GripError = Mathf.Max(GripError, (Pose(limb.Wrist) * socket).DistanceTo(centre));
    }
}
