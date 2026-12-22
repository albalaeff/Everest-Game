using System;
using System.Linq;
using Godot;

namespace Everest.Kathmandu;

/// <summary>The passport passenger, sampled independently of the street crowd. Work in metres
/// relative to the feet or chassis, never relative to the pitch or shake of the eye camera.</summary>
internal sealed class Traveller
{
    private readonly Node3D _root = new() { Name = "Traveller" };
    private readonly Node3D _model;
    private readonly AnimationPlayer _motion;
    private readonly Skeleton3D _rig;
    private readonly Transform3D _bind;
    private readonly Transform3D[] _standing;
    private readonly double _end;
    private readonly int _pelvis, _spine;
    private readonly Limb[] _sides;
    private Transform3D _space;
    private Vector3 _direction;
    private float _phase, _blend, _heading;
    private bool _walking;

    internal bool Visible => _root.Visible;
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
    }

    internal Traveller(Node3D city)
    {
        city.AddChild(_root);
        _model = GD.Load<PackedScene>("res://climbers/city/Male_Adult_11.gltf").Instantiate<Node3D>();
        _root.AddChild(_model);
        _model.Rotation = Vector3.Up * Mathf.Pi;
        _motion = (AnimationPlayer)_model.FindChild("AnimationPlayer", true, false);
        _rig = (Skeleton3D)_model.FindChildren("*", "Skeleton3D", true, false)[0];
        _pelvis = _rig.FindBone("Bip01 Pelvis");
        _spine = _rig.FindBone("Bip01 Spine1");
        _sides = [new(_rig, "Bip01 L ", -1), new(_rig, "Bip01 R ", 1)];

        // Keep the whole actor for the shadow pass. The model has separate body and
        // face materials. Override only this instance, leaving the cutaway untouched.
        var mesh = (MeshInstance3D)_model.FindChildren("*", "MeshInstance3D", true, false)[0];
        var shadow = new MeshInstance3D
        {
            Mesh = mesh.Mesh, Skin = mesh.Skin, Transform = mesh.Transform,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly
        };
        mesh.GetParent().AddChild(shadow);
        shadow.Skeleton = mesh.Skeleton;
        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        mesh.SetSurfaceOverrideMaterial(1, new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlbedoColor = Colors.Transparent
        });
        _motion.Play("Animation");
        _motion.Pause();
        _end = _motion.GetAnimation("Animation").Length;
        _motion.Seek(_end, true);
        _standing = Enumerable.Range(0, _rig.GetBoneCount()).Select(_rig.GetBonePose).ToArray();
        _bind = _space = _root.GlobalTransform.AffineInverse() * _rig.GlobalTransform;
    }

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
        var bend = pole.Slide(dir).Normalized();
        var normal = dir.Cross(bend);
        float along = (a * a + d * d - b * b) / (2 * d);
        var elbow = dir * along + bend * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
        Basis Frame(Vector3 x) => new(x, normal.Cross(x), normal);
        Orient(upper, Frame(elbow.Normalized()));
        Orient(lower, Frame((dir * d - elbow).Normalized()));
    }

    internal float Step(Vector3 travel, float dt)
    {
        float speed = travel.Length() / dt;
        float run = Mathf.SmoothStep(2.6f, 5.55f, speed);
        float advance = travel.Length() * Mathf.Tau / Mathf.Lerp(1.55f, 2.45f, run);
        _phase = (_phase + advance) % Mathf.Tau;
        _blend = Mathf.MoveToward(_blend, Mathf.SmoothStep(.03f, 1.65f, speed), dt * 7);
        if (speed > .03f)
            _direction = _blend < .15f ? travel.Normalized() : _direction.Lerp(travel.Normalized(), 1 - Mathf.Exp(-24 * dt));
        return advance;
    }

    internal void Walk(CharacterBody3D feet, float yaw, float dt)
    {
        if (!_walking)
        {
            _walking = _root.Visible = true;
            _model.Scale = Vector3.One;
            _model.Position = Vector3.Zero;
            _space = _bind;
            _heading = yaw;
        }
        // The gaze can lead a turn without rotating the body when looking down.
        float turn = Mathf.AngleDifference(_heading, yaw);
        _heading += turn - Mathf.Clamp(turn * Mathf.Exp(-dt * (6 + 8 * _blend)), -.5f, .5f);
        _root.Transform = new(new Basis(Vector3.Up, _heading), feet.Position);
        // Frames 1..33 loop. Frame 34 is the separate stop used at lane 03.
        const double frame = 1d / 30;
        _motion.Seek(frame + (_end - 2 * frame) * (_phase / Mathf.Tau), true);
        float weight = Mathf.SmoothStep(0, 1, _blend);
        for (int i = 0; i < _standing.Length; i++)
            _rig.SetBonePose(i, _standing[i].InterpolateWith(_rig.GetBonePose(i), weight));

        var travel = _root.Basis.Transposed() * _direction;
        foreach (var limb in _sides)
        {
            var foot = Pose(limb.Foot);
            var target = foot.Origin;
            // Redirect the sampled stride for reverse travel and sidesteps. Keep
            // the feet on their own side of the midline during a lateral pass.
            float stride = -target.Z;
            target.X += travel.X * stride * .65f;
            target.X = limb.Side * Mathf.Max(.065f, limb.Side * target.X);
            target.Z = Mathf.Lerp(target.Z, travel.Z * stride, weight);
            if (feet.IsOnFloor())
            {
                var up = _root.Basis.Transposed() * feet.GetFloorNormal();
                target.Y -= (target.X * up.X + target.Z * up.Z) / Mathf.Max(.7f, up.Y);
                foot.Basis = new Basis(new Quaternion(Vector3.Up, up)) * foot.Basis;
            }
            Reach(limb.Hip, limb.Knee, limb.Foot, target, Vector3.Forward + Vector3.Right * limb.Side * .12f);
            Orient(limb.Foot, foot.Basis);
        }
    }

    internal void Hide()
    {
        _walking = _root.Visible = false;
        _blend = 0;
    }

    internal void Drive(ExpeditionCar car)
    {
        _walking = false;
        _root.Visible = true;
        _blend = 0;
        _root.Transform = car.Transform;
        for (int i = 0; i < _standing.Length; i++) _rig.SetBonePose(i, _standing[i]);
        const float scale = .9f;
        _model.Scale = Vector3.One * scale;
        _space = new Transform3D(Basis.Identity.Scaled(Vector3.One * scale), Vector3.Zero) * _bind;
        _model.Position = new Vector3(.395f, .239f, .088f) - Pose(_pelvis).Origin;
        _space.Origin += _model.Position;
        Orient(_spine, new Basis(Vector3.Right, -.23f) * Pose(_spine).Basis);
        GripError = 0;
        foreach (var limb in _sides)
        {
            int side = limb.Side;
            var ankle = new Vector3(.395f + .137f * side, -.124f, -.427f);
            Reach(limb.Hip, limb.Knee, limb.Foot, ankle, new Vector3(side * .18f, 1, -.4f));
            Orient(limb.Foot, new Basis(Vector3.Right, .23f) * new Basis(Vector3.Down, Vector3.Forward, Vector3.Right));
            Orient(limb.Collar, new Basis(Vector3.Up, side * .51f) * Pose(limb.Collar).Basis);
            Grip(limb, car.WheelPose);
        }
    }

    private void Grip(Limb limb, Transform3D wheel)
    {
        int side = limb.Side;
        var radial = wheel.Basis * new Vector3(side * Mathf.Cos(.54f), Mathf.Sin(.54f), 0);
        var centre = wheel.Origin + radial * ExpeditionCar.GripRadius;
        var palm = new Basis(-wheel.Basis.Z, -radial, wheel.Basis.Z.Cross(radial));
        // Centre of the 46 mm leather section in the closed hand, measured from
        // the wrist. Solve for the wrist, then curl the two links of each digit.
        var socket = new Vector3(.078f, .04f, 0);
        Reach(limb.Arm, limb.Elbow, limb.Wrist, centre - palm * socket, new Vector3(side * .57f, -1, .2f));
        Orient(limb.Wrist, palm);
        for (int i = 0; i < limb.Fingers.Length; i++)
        {
            int finger = limb.Fingers[i];
            float curl = i < 2 ? .26f : i % 2 == 0 ? .66f : 1.02f;
            Orient(finger, new Basis(palm.Z, curl) * Pose(finger).Basis);
        }
        GripError = Mathf.Max(GripError, (Pose(limb.Wrist) * socket).DistanceTo(centre));
    }
}
