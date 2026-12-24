using Godot;

namespace Everest.Kathmandu;

internal sealed partial class Traveller
{
    // A little smaller at the wheel, to sit under the roof with the wheel at arm's length.
    private const float AtWheel = .9f;
    private static readonly Vector3 Seat = new(.395f, .239f, .088f);
    private int _head;

    /// <summary>Where the head's joint is in the city, for the camera it carries.</summary>
    internal Vector3 Head => _root.GlobalTransform * Pose(_head).Origin;

    /// <summary>The last step has settled and both feet are on the ground.</summary>
    internal bool Still => _blend < .02f;

    /// <summary>The driver's eyes on the chassis. The lens stays ahead of the collar even at level pitch, and a wider
    /// field includes the mirrors and both wrists from this eye point.</summary>
    internal static Transform3D Seated(float pitch, float yaw)
    {
        float lean = Mathf.SmoothStep(0, 1, -pitch);
        return new(Basis.FromEuler(new(pitch - SeatedTilt + .085f * lean, yaw, 0)), new(.395f, .816f, -.115f - .071f * lean));
    }

    internal const float SeatedTilt = .255f;

    /// <summary>A foot's ankle over the pedals, on the chassis.</summary>
    internal static Transform3D Pedal(int side) => new(
        new Basis(Vector3.Right, .23f) * new Basis(Vector3.Down, Vector3.Forward, Vector3.Right),
        new(.395f + .137f * side, -.124f, -.427f));

    // How far the ankle must be over the ground for the lowest of heel, ball and toe to rest on it.
    private static float Sole(Basis foot) => Mathf.Max(-.102f * foot.X.Y + .072f * foot.Y.Y,
        Mathf.Max(-.103f * foot.X.Y - .12f * foot.Y.Y, -.097f * foot.X.Y - .206f * foot.Y.Y));

    /// <summary>The ankle of someone standing still at a place on the street, whose Y is square to the ground there.</summary>
    internal Transform3D Standing(Transform3D place, int side)
    {
        for (int i = 0; i < _standing.Length; i++) _rig.SetBonePose(i, _standing[i]);
        _space = _bind;
        var foot = Pose(_sides[side < 0 ? 0 : 1].Foot);
        var up = place.Basis.Y;
        var level = new Basis(Vector3.Up, place.Basis.GetEuler().Y);
        up = level.Transposed() * up;
        var at = foot.Origin;
        at.X = side * Mathf.Max(.065f, side * at.X);
        float sole = Sole(foot.Basis);
        at.Y = sole + Mathf.Max(0, at.Y - sole - .008f) - (at.X * up.X + at.Z * up.Z) / Mathf.Max(.7f, up.Y);
        return new(level * new Basis(new Quaternion(Vector3.Up, up)) * foot.Basis, place.Origin + level * at);
    }

    /// <summary>One frame of getting in or out. At either end it is what <see cref="Walk"/> and <see cref="Drive"/> show.</summary>
    internal void Board(ExpeditionCar car, Boarding.Pose pose)
    {
        _walking = false;
        _root.Visible = true;
        _run = _blend = 0;
        _root.Transform = car.Transform;
        for (int i = 0; i < _standing.Length; i++) _rig.SetBonePose(i, _standing[i]);
        float sit = pose.Sit, scale = Mathf.Lerp(1, AtWheel, sit);
        var turn = new Basis(new Quaternion(Level(pose.Stand.Basis)).Slerp(Quaternion.Identity, sit));
        var body = turn.Scaled(Vector3.One * scale);
        _space = new Transform3D(body, Vector3.Zero) * _bind;
        // The hips go from over the feet to the seat, a little up over the edge of the cushion.
        var hips = pose.Stand.Origin + Level(pose.Stand.Basis) * (_bind * _rig.GetBoneGlobalPose(_pelvis)).Origin;
        float dip = .035f * Mathf.Clamp(Mathf.Abs(pose.Pitch) * 4, 0, 1) * (1 - sit);
        var at = hips.Lerp(Seat, sit) + Vector3.Up * (.10f * sit * (1 - sit) - dip);
        _model.Basis = body * new Basis(Vector3.Up, Mathf.Pi);
        _model.Position = at - Pose(_pelvis).Origin;
        _space.Origin += _model.Position;

        // The back bends in two places, over towards the car's middle and forwards.
        int waist = _rig.GetBoneParent(_spine);
        var lean = new Basis(turn.Z.Normalized(), pose.Roll * .5f) * new Basis(turn.X.Normalized(), -Mathf.Max(0, pose.Pitch - .23f * sit) * .6f);
        Orient(waist, lean * Pose(waist).Basis);
        float upper = pose.Pitch - Mathf.Max(0, pose.Pitch - .23f * sit) * .6f;
        Orient(_spine, new Basis(turn.Z.Normalized(), pose.Roll * .5f) * new Basis(turn.X.Normalized(), -upper) * Pose(_spine).Basis);

        GripError = 0;
        foreach (var limb in _sides)
        {
            int side = limb.Side;
            var (ankle, inside) = side < 0 ? (pose.Left, pose.LeftIn) : (pose.Right, pose.RightIn);
            var stands = turn * (Vector3.Forward + Vector3.Right * side * .12f);
            Reach(limb.Hip, limb.Knee, limb.Foot, ankle.Origin, stands.Lerp(new Vector3(side * .18f, 1, -.4f), inside));
            Orient(limb.Foot, ankle.Basis);
            Orient(limb.Collar, new Basis(Vector3.Up, side * .51f * (side < 0 ? pose.LeftWheel : pose.RightWheel)) * Pose(limb.Collar).Basis);
            if (side > 0)
            {
                Hold(limb, pose.Hand);
                Hold(limb, pose.Next);
            }
            Grip(limb, car.WheelPose, side < 0 ? pose.LeftWheel : pose.RightWheel);
        }
    }

    /// <summary>Where the wrists, the ankles and the hips are on the chassis, for the lab.</summary>
    internal string Report()
    {
        string Of(Limb l) => $"{Pose(l.Arm).Origin:F2} {Pose(l.Wrist).Origin:F2} foot {Pose(l.Foot).Origin:F2} thigh {Pose(l.Hip).Origin.DistanceTo(Pose(l.Foot).Origin):F2}";
        return $"hips={Pose(_pelvis).Origin:F2} L {Of(_sides[0])} R {Of(_sides[1])}";
    }

    private static Basis Level(Basis basis) => new(Vector3.Up, basis.GetEuler().Y);
}
