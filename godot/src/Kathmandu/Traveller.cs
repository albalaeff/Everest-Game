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
    private readonly float _standingHipHeight;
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
        internal int Toes;
        internal Vector3 SupportPoint;
        internal Vector3 TrouserThigh, TrouserShin;
        internal readonly int UpperLid = rig.FindBone(prefix.TrimEnd() + "EyeBlinkTop"),
            LowerLid = rig.FindBone(prefix.TrimEnd() + "EyeBlinkBottom");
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
        internal Transform3D Idle;
        internal float LiftOff;
        internal bool Loaded;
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
        var fit = new Physique(_rig, mesh, _sides, _pelvis, _spine, _chest, _neck);
        _canvas.SetShaderParameter("refitted", true);
        var shadow = new MeshInstance3D
        {
            Mesh = mesh.Mesh, Skin = mesh.Skin, Transform = mesh.Transform,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly
        };
        mesh.GetParent().AddChild(shadow);
        shadow.Skeleton = mesh.Skeleton;
        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        // Keep the moving hem in register with its shadow. Only the displayed
        // face ever cuts away. The caster retains the complete original head.
        mesh.SetSurfaceOverrideMaterial(0, _canvas);
        shadow.SetSurfaceOverrideMaterial(0, _canvas);
        _portrait.SetShaderParameter("pores", Asan.Complexion.Pores());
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
        _pelvisLift = fit.Delta[_pelvis];
        for (int i = 0; i < _standing.Length; i++)
        {
            if (i == _pelvis) _standing[i].Origin += _pelvisLift;
            else if (fit.Delta[i] != default) _standing[i].Origin = _rig.GetBoneRest(i).Origin;
            _rig.SetBonePose(i, _standing[i]);
        }
        _arms = Enumerable.Range(0, _rig.GetBoneCount()).Select(i => _sides.Any(l => Under(i, l.Arm))).ToArray();
        _bind = _space = _root.GlobalTransform.AffineInverse() * _rig.GlobalTransform;
        _standingHipHeight = Pose(_pelvis).Origin.Y;
        foreach (var limb in _sides) limb.Idle = Pose(limb.Foot);
    }

    private bool Under(int bone, int top) => bone == top || bone >= 0 && Under(_rig.GetBoneParent(bone), top);

    private Transform3D Pose(int id) => (_space * _rig.GetBoneGlobalPose(id)).Orthonormalized();

    private void Orient(int id, Basis basis)
    {
        int previous = _rig.GetBoneParent(id);
        var parent = previous < 0 ? _space.Orthonormalized() : Pose(previous);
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
        _travelSpeed = new(travel.X / dt, travel.Z / dt);
        float speed = travel.Length() / dt;
        float advance = Pace(feet, travel, yaw, speed, dt, outside);
        if (speed > .03f)
        {
            var stride = travel.Normalized();
            _direction = _blend < .15f ? stride : _direction.Lerp(stride, 1 - Mathf.Exp(-24 * dt));
            // The toe and swinging hand reach beyond the capsule. Shorten the
            // stride before the player stops against a wall or a counter.
            if (_blend > 0 && Underfoot is null && Mathf.Abs(StairGrade) < .1f) _blend = Mathf.Min(_blend, Clearance(feet, travel.Normalized()));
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

    internal void Walk(CharacterBody3D feet, float yaw, float dt, PoseCue cue = default, Vector3? visualOrigin = null)
    {
        if (!_walking)
        {
            (_walking, _root.Visible) = (true, !Away);
            FreeClothing();
            _model.Basis = new Basis(Vector3.Up, Mathf.Pi);
            _model.Position = Vector3.Zero;
            _space = _bind;
            _heading = yaw;
            _shoes.Reset();
            foreach (var side in _sides) side.Loaded = false;
        }
        // The gaze can lead a turn without rotating the body when looking down.
        float turn = Mathf.AngleDifference(_heading, yaw);
        float rate = _external ? 7 + 5 * _blend : 22;
        _heading += Mathf.Clamp(turn * (1 - Mathf.Exp(-dt * rate)), -rate * dt, rate * dt);
        bool laden = !cue.Free && (cue.Right.Weight > 0 || cue.Left.Weight > 0 || cue.Squat > 0);
        if (laden) _heading = yaw;
        // The hips go half way round with the shoulders, and hardly at all for a mere brush.
        float round = Among?.Turn ?? 0;
        _hips += (round * Mathf.Lerp(.15f, .52f, Mathf.SmoothStep(.25f, .95f, Mathf.Abs(round))) - _hips) * (1 - Mathf.Exp(-dt * 13));
        _root.Transform = new(new Basis(Vector3.Up, _heading + _hips), visualOrigin ?? feet.Position);
        GripError = 0;
        float low = Among is { } among ? .016f * Mathf.Abs(among.Turn) + .03f * among.Brace : 0;
        _crouch += (low - _crouch) * (1 - Mathf.Exp(-dt * 9));
        _model.Position = new Vector3(0, -cue.Squat - _crouch, cue.Squat * .22f);
        _space = _bind;
        _space.Origin += _model.Position;
        // The clip turns the collarbones and leaves them where they are, which is not where a turn of the shoulders had them.
        foreach (var limb in _sides) _rig.SetBonePose(limb.Collar, _standing[limb.Collar]);
        // Give the rolling case the same grounded stride through the last
        // recovery step. Retain its own stationary pivot and two-handed lift.
        bool towing = cue.Towing && _restTime < .55f;
        bool loose = !InFlight && (!laden || towing) && (Underfoot is not null || feet.IsOnFloor());
        var travel = _root.Basis.Transposed() * _direction;
        float weight = Mathf.SmoothStep(0, 1, _blend), swinging = weight * Mathf.SmoothStep(.35f, .9f, Short);
        SampleStride(feet, weight, loose);
        // Frames 1..33 loop. Frame 34 is the separate stop used at lane 03.
        const double frame = 1d / 30;
        _motion.Seek(frame + (_end - 2 * frame) * (_posePhase / Mathf.Tau), true);
        for (int i = 0; i < _standing.Length; i++)
        {
            // Only the pelvis travels within the imported clip. Keep that
            // translation and all rotations, with the new segment lengths
            // even on tracks the importer discards as constant.
            var sample = _rig.GetBonePose(i);
            sample.Origin = i == _pelvis ? sample.Origin + _pelvisLift : _standing[i].Origin;
            _rig.SetBonePose(i, _standing[i].InterpolateWith(sample, _arms[i] ? swinging : weight));
        }

        float outside = Underfoot is null ? _outsideStride : 0;
        float free = (_external ? outside : 0) * weight * (1 - Mathf.Clamp(Mathf.Max(cue.Left.Weight, cue.Right.Weight)
            + cue.Squat + cue.Bend, 0, 1));
        _bank = Mathf.Lerp(_bank, Mathf.Clamp(turn, -.4f, .4f), 1 - Mathf.Exp(-12 * dt));
        if (loose) LoadHips();
        // On this Biped rig both thighs descend from Spine. Preserve the
        // sampled feet before hinging the torso, then solve back to the floor.
        var leftFoot = Pose(_sides[0].Foot);
        var rightFoot = Pose(_sides[1].Foot);
        if (free > 0)
        {
            // Lead with the chest, keep the gaze level and bank into turns.
            float lean = travel.Z * free * Mathf.Lerp(.035f, .20f, _run);
            float bank = free * _bank * Mathf.Lerp(.10f, .32f, _run);
            var tip = new Basis(Vector3.Back, bank) * new Basis(Vector3.Right, lean);
            var head = Pose(_head).Basis;
            Orient(_spine, tip * Pose(_spine).Basis);
            Orient(_head, head);
        }
        if (!laden) Transfer(weight, dt);
        if (cue.Bend > 0)
        {
            int waist = _rig.GetBoneParent(_spine);
            Orient(waist, new Basis(Vector3.Right, -.68f * cue.Bend) * Pose(waist).Basis);
            Orient(_spine, new Basis(Vector3.Right, -.32f * cue.Bend) * Pose(_spine).Basis);
        }
        Pivot(dt, !towing && !cue.Free && cue.Right.Weight > .99f && cue.Squat == 0 && _blend < .08f);
        Sidle(dt);
        Span<Transform3D> ankles = stackalloc Transform3D[2];
        if (!loose) _shoes.Reset();
        for (int i = 0; i < 2; i++)
        {
            var limb = _sides[i];
            DriveArm(limb, free, weight);
            _rig.SetBonePoseRotation(limb.Toes, Quaternion.Identity);
            var foot = limb.Side < 0 ? leftFoot : rightFoot;
            var target = foot.Origin - _model.Position;
            if (loose)
            {
                Place(i, ref foot, ref target, travel, weight);
                // Leave the inside wheel track clear of the right shoe.
                if (towing && limb.Side > 0) target.X = Mathf.Min(target.X, .137f);
            }
            else
            {
                float stride = -target.Z * Short;
                target.X += travel.X * stride * weight;
                target.X = limb.Side * Mathf.Max(.055f, limb.Side * target.X);
                target.Z = Mathf.Lerp(target.Z, travel.Z * stride, weight);
            }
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
            if (!loose && (Underfoot is not null || feet.IsOnFloor()))
            {
                target.Y = Mathf.Max(Sole(foot.Basis), target.Y - .008f) + pivotLift;
                var up = Underfoot is null ? _root.Basis.Transposed() * feet.GetFloorNormal() : Vector3.Up;
                target.Y -= (target.X * up.X + target.Z * up.Z) / Mathf.Max(.7f, up.Y);
                foot.Basis = new Basis(new Quaternion(Vector3.Up, up)) * foot.Basis;
            }
            ankles[i] = new(foot.Basis, target);
        }
        PlantedFeet = 0;
        SupportError = 0;
        if (loose)
        {
            Shoes(dt, ankles, weight);
            for (int i = 0; i < 2; i++)
                ankles[i] = Ground(feet, i, Stood(i, ankles[i]), weight);
        }
        else foreach (var limb in _sides) limb.Loaded = false;
        Settle(dt, ankles, loose);
        if (loose) LowerToTread(dt, ankles);
        for (int i = 0; i < 2; i++)
        {
            var limb = _sides[i];
            var foot = ankles[i];
            // Knees go where the walk goes rather than where the hips point.
            var pole = new Basis(Vector3.Up, -_hips * .75f) * (Vector3.Forward + Vector3.Right * limb.Side * (.12f + cue.Squat * 1.05f));
            if (loose) pole = KneePath(limb, foot, pole);
            Reach(limb.Hip, limb.Knee, limb.Foot, foot.Origin, Close(limb, foot.Origin, pole));
            Orient(limb.Foot, foot.Basis);
            if (limb.Loaded)
            {
                PlantedFeet++;
                SupportError = Mathf.Max(SupportError, Mathf.Abs(Pose(limb.Foot).Origin.Y - foot.Origin.Y));
            }
        }
        foreach (var limb in _sides)
        {
            if (cue.Free || !laden) Arms(limb);
            var hold = limb.Side < 0 ? cue.Left : cue.Right;
            Hold(limb, hold);
            if (laden) continue;
            if (hold.Weight < .01f) Narrow(limb);
            Yield(limb, dt, hold.Brush);
        }
        if (laden || cue.Right.Weight > 0 || cue.Left.Weight > 0)
        {
            Fold = EyeDip = 0;
            PalmError = -1;
        }
        else ApplyFlight();
        MarkContacts(feet, loose, cue);
        Drape(dt, cue);
        for (int i = 0; i < 2; i++)
            (Legs[i * 3], Legs[i * 3 + 1], Legs[i * 3 + 2]) = (_root.Transform * Pose(_sides[i].Hip).Origin, _root.Transform * Pose(_sides[i].Knee).Origin, _root.Transform * Pose(_sides[i].Foot).Origin);
    }

    internal void Drive(ExpeditionCar car)
    {
        SeatClothing(1);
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
        Flex();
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
