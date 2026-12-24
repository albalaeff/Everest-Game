using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Traffic;
using Godot;

namespace Everest.Kathmandu;

/// <summary>The policeman on his step in the middle of a chowk, who shows with his arms what <see cref="Officer"/>
/// has decided: a raised palm holds a street, a sweep of the forearm calls the next one on.</summary>
internal sealed class TrafficPolice
{
    private const float Step = .24f, Shown = 190, Animated = 85;

    private readonly Crossroad _node;
    private readonly Officer _officer;
    private readonly StaticBody3D _place;
    private readonly Node3D _figure, _model;
    private readonly Skeleton3D _rig;
    private readonly AnimationPlayer _motion;
    private readonly Face _face;
    private readonly double _cycle;
    private readonly Transform3D _space;
    private readonly Dictionary<int, Quaternion> _saved = [];
    private readonly Limb _left, _right;
    private readonly int _back, _neck, _head;
    private readonly float _offset;
    private float _yaw, _turning, _stride, _glance, _nod;
    private bool _standing;

    private sealed class Limb(Skeleton3D rig, string prefix, int side)
    {
        internal readonly int Side = side;
        internal readonly int Upper = rig.FindBone(prefix + "UpperArm"), Lower = rig.FindBone(prefix + "Forearm"), Wrist = rig.FindBone(prefix + "Hand");
        internal readonly int[] Fingers = [.. new[] { "1", "11", "2", "21", "3", "31", "4", "41" }.Select(f => rig.FindBone(prefix + "Finger" + f)).Where(f => f >= 0)];
        /// <summary>How far the arm is up, and where it, its forearm and its palm are going.</summary>
        internal float Raised;
        internal Vector3 Arm = Vector3.Down, Fore = Vector3.Down, Palm = Vector3.Back;
    }

    internal Node3D Figure => _figure;

    internal TrafficPolice(Node3D root, Crossroad node, PackedScene scene, CityFleet fleet, RoadGrade grade)
    {
        (_node, _officer) = (node, node.Officer!);
        _offset = node.Index * 1.7f;
        var at = new Vector3(node.Middle.X, 0, node.Middle.Y);
        _place = new StaticBody3D { Name = "Police" + node.Index, CollisionLayer = 8, CollisionMask = 0, Position = at with { Y = grade.Height(at) } };
        root.AddChild(_place);
        var step = Model.Part(_place, CityFleet.Load("Podium")["Body"].Mesh, Vector3.Zero);
        step.MaterialOverride = fleet.Paint;
        CityFleet.Dress(step, Colors.White, .7f, 0);
        _place.AddChild(new CollisionShape3D { Position = Vector3.Up * (Step / 2), Shape = new CylinderShape3D { Radius = .7f, Height = Step } });
        _figure = new StaticBody3D { Name = "Officer", CollisionLayer = 16, CollisionMask = 0, Position = Vector3.Up * Step };
        _figure.AddChild(new CollisionShape3D { Position = Vector3.Up * .91f, Shape = new CapsuleShape3D { Radius = .24f, Height = 1.77f } });
        _place.AddChild(_figure);
        _model = scene.Instantiate<Node3D>();
        _figure.AddChild(_model);
        _model.RotationDegrees = Vector3.Up * 180;
        Dress(_model);
        _motion = (AnimationPlayer)_model.FindChild("AnimationPlayer", true, false);
        string clip = _motion.GetAnimationList().First(n => n != "RESET");
        _motion.Play(clip);
        _motion.Pause();
        _cycle = _motion.GetAnimation(clip).Length - 1d / 30;
        Rest();
        _rig = (Skeleton3D)_model.FindChildren("*", "Skeleton3D", true, false)[0];
        _face = new Face(_model, at);
        _space = _figure.GlobalTransform.AffineInverse() * _rig.GlobalTransform;
        (_left, _right) = (new(_rig, "Bip01 L ", -1), new(_rig, "Bip01 R ", 1));
        (_back, _neck, _head) = (_rig.FindBone("Bip01 Spine1"), _rig.FindBone("Bip01 Neck"), _rig.FindBone("Bip01 Head"));
        _yaw = Toward(_officer.Watched);
    }

    /// <summary>The city's guard in the traffic police's sky-blue shirt and white gloves (tools/paint-traffic-police.py).</summary>
    private static void Dress(Node3D model)
    {
        foreach (var node in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)node;
            mesh.VisibilityRangeEnd = Shown;
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                if (mesh.Mesh.SurfaceGetMaterial(i) is not StandardMaterial3D cloth || cloth.AlbedoTexture is not { } picture) continue;
                string part = picture.ResourcePath.Contains("body") ? "body" : picture.ResourcePath.Contains("head") ? "head" : "";
                if (part == "") continue;
                var own = (StandardMaterial3D)cloth.Duplicate();
                own.AlbedoTexture = GD.Load<Texture2D>($"res://climbers/city/traffic_police_{part}.jpg");
                mesh.SetSurfaceOverrideMaterial(i, own);
            }
        }
    }

    // The way to look at whoever comes down a street.
    private static float Toward(Way way) => MathF.Atan2(way.Along.X, way.Along.Y);

    private void Rest()
    {
        _motion.Seek(_cycle + 1d / 30, true);
        _standing = true;
    }

    internal void Update(float dt, float time, Vector3 viewer)
    {
        float far = viewer.DistanceSquaredTo(_place.Position);
        bool here = _officer.OnDuty && far < Shown * Shown;
        if (_figure.Visible != here)
        {
            _figure.Visible = here;
            ((StaticBody3D)_figure).CollisionLayer = here ? 16u : 0;
            if (here) _yaw = Toward(_officer.Watched);
        }
        if (!here || far > Animated * Animated && (int)(time * 12) == (int)((time - dt) * 12)) return;
        foreach (var (bone, pose) in _saved) _rig.SetBonePoseRotation(bone, pose);
        _saved.Clear();
        Turn(dt);
        Signal(time + _offset, dt);
        if (far < 14 * 14) _face.Update(time, true);
    }

    // He turns on the spot, in small steps.
    private void Turn(float dt)
    {
        float off = Mathf.AngleDifference(_yaw, Toward(_officer.Watched)), want = MathF.Abs(off) < .02f ? 0 : Mathf.Clamp(off * 3.2f, -3, 3);
        _turning = Mathf.MoveToward(_turning, want, 11 * dt);
        _yaw += _turning * dt;
        _figure.Rotation = Vector3.Up * _yaw;
        if (MathF.Abs(_turning) < .12f)
        {
            if (!_standing) { _face.Release(); Rest(); }
            _face.Breathe(_offset + (float)_glance);
            return;
        }
        if (_standing) _face.Release();
        _standing = false;
        _stride += MathF.Abs(_turning) * dt * .33f;
        _motion.Seek(_cycle * (_stride % 1), true);
    }

    private void Signal(float time, float dt)
    {
        _glance += dt;
        bool stop = _officer.Holding, turned = MathF.Abs(Mathf.AngleDifference(_yaw, Toward(_officer.Watched))) < .7f;
        float since = _officer.Since;
        bool call = !stop && turned && (since < 5 || time % 7 < 2.6f);
        // Whoever has to wait on either side sees a flat hand. The street in front is waved past the right shoulder.
        var ahead = Vector3.Forward;
        if (stop) Aim(_right, new Vector3(.12f, .34f, -1), new(.05f, 1, -.42f), ahead, turned ? 1 : .55f, dt);
        else if (call)
        {
            float sweep = .5f - .5f * MathF.Cos(time * 5.2f);
            Aim(_right, new Vector3(.95f, .02f, -.42f), new Vector3(.62f, .22f, -.85f).Lerp(new(-.55f, 1.05f, -.42f), sweep), Vector3.Left, 1, dt);
        }
        else Aim(_right, new(.12f, -1, .02f), new(.05f, -1, -.18f), Vector3.Left, 0, dt);
        bool hold = !stop && since < 9;
        if (hold) Aim(_left, new Vector3(-1, .06f, -.12f), new(-1, .10f, -.10f), new(-.2f, .1f, -1), 1, dt);
        else Aim(_left, new(-.12f, -1, .02f), new(-.05f, -1, -.18f), Vector3.Right, 0, dt);
        // He looks where the arm points, then over his shoulders at the streets he is keeping.
        float gaze = hold && !stop && time % 6.3f > 4.1f ? .8f : !call && time % 9 > 6.4f ? -.75f : 0;
        _nod = Mathf.MoveToward(_nod, gaze, 2.8f * dt);
        Orient(_neck, new Basis(Vector3.Up, _nod * .45f) * Pose(_neck).Basis);
        Orient(_head, new Basis(Vector3.Up, _nod * .55f) * Pose(_head).Basis);
        Orient(_back, new Basis(Vector3.Up, .10f * (_right.Raised - _left.Raised)) * Pose(_back).Basis);
        Place(_right);
        Place(_left);
    }

    private static void Aim(Limb limb, Vector3 arm, Vector3 fore, Vector3 palm, float raised, float dt)
    {
        float quick = 1 - MathF.Exp(-9 * dt);
        limb.Raised = Mathf.Lerp(limb.Raised, raised, 1 - MathF.Exp(-6.5f * dt));
        limb.Arm = limb.Arm.Slerp(arm.Normalized(), quick).Normalized();
        limb.Fore = limb.Fore.Slerp(fore.Normalized(), quick).Normalized();
        limb.Palm = limb.Palm.Lerp(palm.Normalized(), quick).Normalized();
    }

    private Transform3D Pose(int bone) => (_space * _rig.GetBoneGlobalPose(bone)).Orthonormalized();

    private void Orient(int bone, Basis target, float weight = 1)
    {
        var current = _rig.GetBonePoseRotation(bone);
        _saved.TryAdd(bone, current);
        var parent = Pose(_rig.GetBoneParent(bone));
        var rotation = (parent.Basis.Transposed() * target).Orthonormalized().GetRotationQuaternion();
        _rig.SetBonePoseRotation(bone, weight >= 1 ? rotation : current.Slerp(rotation, weight).Normalized());
    }

    // These rigs' limbs run along x with the elbow's hinge on z, and a hand looks along y.
    private void Place(Limb limb)
    {
        if (limb.Raised < .01f) return;
        var hinge = limb.Arm.Cross(limb.Fore);
        if (hinge.LengthSquared() < .002f) hinge = limb.Arm.Cross(new(limb.Side * .4f, -.7f, .6f)) * -1;
        hinge = hinge.Normalized();
        Basis Frame(Vector3 x)
        {
            var z = hinge.Slide(x).Normalized();
            return new(x, z.Cross(x), z);
        }
        Orient(limb.Upper, Frame(limb.Arm), limb.Raised);
        Orient(limb.Lower, Frame(limb.Fore), limb.Raised);
        var flat = limb.Palm.Slide(limb.Fore).Normalized();
        Orient(limb.Wrist, new(limb.Fore, flat, limb.Fore.Cross(flat)), limb.Raised);
        // An open hand.
        foreach (int finger in limb.Fingers) Orient(finger, Pose(limb.Wrist).Basis, .8f * limb.Raised);
    }
}
