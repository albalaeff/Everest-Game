using Godot;

namespace Everest.Kathmandu;

internal sealed partial class Traveller
{
    private readonly MeshInstance3D _skin;
    private readonly StandardMaterial3D _hiddenFace;
    private bool _external;

    internal void External(bool visible)
    {
        if (visible == _external) return;
        _external = visible;
        _skin.SetSurfaceOverrideMaterial(FaceSurface, visible ? _portrait : _hiddenFace);
    }

    /// <summary>What the hands and the back do. A free walker goes on looking and turning by themselves; a load holds the body to the gaze.</summary>
    internal readonly record struct PoseCue(Contact Left, Contact Right, float Squat, float Bend, bool Free = false, bool Towing = false);

    // Hand X runs out of the wrist. The fingers close toward local Y around
    // the bar on local Z. Keep the socket in prop space, independent of gaze.
    internal readonly record struct Contact(Vector3 Centre, Basis Palm, float Weight, float Curl = 1, bool Brush = false)
    {
        internal static Contact Handle(Transform3D bag, Vector3 point, float weight) =>
            new(bag * point, bag.Basis * new Basis(Vector3.Down, Vector3.Forward, Vector3.Right), weight);

        internal static Contact Side(Transform3D bag, int side, float weight) =>
            new(bag * Suitcase.SideGrip(side), bag.Basis *
                new Basis(Vector3.Down, Vector3.Left * side, Vector3.Forward * side), weight);

        internal static Contact Latch(Transform3D bar, float weight, bool pull) =>
            new(bar.Origin, bar.Basis * (pull
                ? new Basis(Vector3.Back, Vector3.Up, Vector3.Left)
                : new Basis(Vector3.Forward, Vector3.Down, Vector3.Left)), weight);
    }

    // A heading change with no translation is a step around the supporting
    // shoe. Leave the support in world space until the other foot has landed.
    private float _pivotBlend, _leftYaw, _rightYaw, _pivotTime, _plantYaw, _landYaw;
    private int _swingSide;
    private bool _planted;

    internal void ResetStance()
    {
        _outsideStride = _bank = 0;
        _planted = _walking = false;
        _pivotBlend = _phase = _run = _blend = _hips = _crouch = 0;
        _travelSpeed = default;
        _shoes.Reset();
    }

    private void Pivot(float dt, bool active)
    {
        _pivotBlend = Mathf.MoveToward(_pivotBlend, active ? 1 : 0, dt * 7);
        if (!active && _pivotBlend > 0) return;
        if (!_planted || !active)
        {
            _leftYaw = _rightYaw = _heading;
            _swingSide = 0;
            _planted = active;
            return;
        }
        if (_swingSide == 0)
        {
            float left = Mathf.AngleDifference(_leftYaw, _heading);
            float right = Mathf.AngleDifference(_rightYaw, _heading);
            if (Mathf.Max(Mathf.Abs(left), Mathf.Abs(right)) < .19f) return;
            _swingSide = Mathf.Abs(left) > Mathf.Abs(right) ? -1 : 1;
            _plantYaw = _swingSide < 0 ? _leftYaw : _rightYaw;
            _landYaw = _heading;
            _pivotTime = 0;
        }
        _landYaw = Mathf.LerpAngle(_landYaw, _heading, 1 - Mathf.Exp(-26 * dt));
        _pivotTime = Mathf.Min(1, _pivotTime + dt * 6.3f);
        float mark = Mathf.LerpAngle(_plantYaw, _landYaw, Mathf.SmoothStep(0, 1, _pivotTime));
        if (_swingSide < 0) _leftYaw = mark;
        else _rightYaw = mark;
        if (_pivotTime == 1) _swingSide = 0;
    }

    internal System.Action<Vector3>? PlantedPalm { get; init; }

    private void Hold(Limb limb, Contact grip)
    {
        if (grip.Weight <= 0) return;
        var local = _root.GlobalTransform.AffineInverse();
        var palm = local.Basis * grip.Palm;
        // A brush seats the open middle fingertip, measured in the hand's
        // rest space. A grip seats the bar inside the closed fingers.
        var socket = grip.Brush ? new Vector3(.176f, .035f, 0) : new Vector3(.066f, .039f, 0);
        var centre = local * grip.Centre;
        var wrist = centre - palm * socket;
        var shoulder = Pose(limb.Collar);
        var upper = Pose(limb.Arm);
        var forearm = Pose(limb.Elbow);
        var hand = Pose(limb.Wrist);
        float weight = grip.Weight;
        // Let the collarbone follow the reach. Use the existing bone lengths,
        // even at the bottom of the squat and on the far edge of the sill.
        float reach = upper.Origin.DistanceTo(forearm.Origin) + forearm.Origin.DistanceTo(hand.Origin);
        float need = upper.Origin.DistanceTo(wrist) - reach;
        if (need > -.045f)
        {
            var toward = new Quaternion(shoulder.Origin.DirectionTo(upper.Origin), shoulder.Origin.DirectionTo(wrist));
            float follow = Mathf.SmoothStep(-.045f, .095f, need);
            Orient(limb.Collar, new Basis(Quaternion.Identity.Slerp(toward, follow)) * shoulder.Basis);
        }
        var pole = grip.Brush ? new Vector3(.36f, -1, .32f) : new Vector3(limb.Side * .8f, -.6f, .84f);
        Reach(limb.Arm, limb.Elbow, limb.Wrist, wrist, pole);
        if (grip.Brush)
        {
            // The hand is already turned a quarter turn relative to the forearm
            // in the bind pose. Carry that roll on the forearm, retaining its
            // solved axis, so the wrist only has to bend towards the drum.
            var rest = _rig.GetBoneRest(limb.Wrist).Basis.Orthonormalized();
            var neutral = palm * rest.Transposed();
            var swing = new Quaternion(neutral.X, Pose(limb.Elbow).Basis.X);
            Orient(limb.Elbow, new Basis(swing) * neutral);
            // Interpolate in the forearm's frame even during an interrupted
            // reach. Two independent world-space turns can wring the wrist.
            var localHand = Pose(limb.Elbow).Basis.Transposed() * palm;
            var relaxed = forearm.Basis.Transposed() * hand.Basis;
            _rig.SetBonePoseRotation(limb.Wrist, relaxed.Slerp(localHand, weight).GetRotationQuaternion());
        }
        else Orient(limb.Wrist, palm);
        if (weight < 1)
        {
            var arm = Pose(limb.Arm).Basis;
            var elbow = Pose(limb.Elbow).Basis;
            var reached = Pose(limb.Wrist).Origin;
            Orient(limb.Collar, shoulder.Basis.Slerp(Pose(limb.Collar).Basis, weight));
            arm = upper.Basis.Slerp(arm, weight);
            elbow = forearm.Basis.Slerp(elbow, weight);
            if (grip.Brush)
            {
                // Turning the two bones independently sweeps the fingertips
                // through the drum on the way down. Guide the wrist itself,
                // lifting off the surface first, and keep the blended roll.
                var path = hand.Origin.Lerp(reached, weight) - palm.Y * (.16f * weight * (1 - weight));
                Reach(limb.Arm, limb.Elbow, limb.Wrist, path, arm.X);
                arm = new Basis(new Quaternion(arm.X, Pose(limb.Arm).Basis.X)) * arm;
                elbow = new Basis(new Quaternion(elbow.X, Pose(limb.Elbow).Basis.X)) * elbow;
            }
            Orient(limb.Arm, arm);
            Orient(limb.Elbow, elbow);
            if (!grip.Brush) Orient(limb.Wrist, hand.Basis.Slerp(palm, weight));
        }
        if (grip.Brush)
        {
            // Reach sets the bend plane, but its upper-arm roll no longer
            // matches the forearm turned to the wheel. Carry that turn up
            // through the elbow, keeping both solved bone axes and the pad.
            var axis = Pose(limb.Arm).Basis.X;
            var lower = Pose(limb.Elbow).Basis;
            // The reference elbow is already bent. Remove the bend before
            // blending roll so a deep sideways reach adds no extra twist.
            static Basis Unbend(Basis fore, Vector3 along) =>
                new Basis(new Quaternion(fore.X, along)) * fore;
            var sampled = Unbend(forearm.Basis, upper.Basis.X).Transposed() * upper.Basis;
            Orient(limb.Arm, Unbend(lower, axis) * sampled.Slerp(Basis.Identity, weight));
            Orient(limb.Elbow, lower);
        }
        for (int i = 0; i < limb.Fingers.Length; i++)
        {
            int finger = limb.Fingers[i];
            if (grip.Brush)
            {
                // Uncurl before contact and keep the loose spread of the scan.
                float open = Mathf.SmoothStep(.02f * i, .86f, weight);
                _rig.SetBonePoseRotation(finger, _rig.GetBonePoseRotation(finger).Slerp(
                    _rig.GetBoneRest(finger).Basis.GetRotationQuaternion(), open));
                continue;
            }
            float curl = i < 2 ? .54f : i % 2 == 0 ? .51f : 1.12f;
            float close = grip.Curl * Mathf.SmoothStep(.35f + .024f * i, 1, weight);
            Orient(finger, new Basis(palm.Z, close * curl) * Pose(finger).Basis);
        }
        if (weight >= .999f)
        {
            float error = (Pose(limb.Wrist) * socket).DistanceTo(centre);
            GripError = Mathf.Max(GripError, error);
            // Only an open, fully supported palm. Turning a wheel, squeezing
            // past a neighbour or grasping the case cannot displace water.
            if (!grip.Brush && grip.Curl == 0 && grip.Palm.Y.Y < -.8f && error < .065f)
                PlantedPalm?.Invoke(grip.Centre);
        }
    }
}
