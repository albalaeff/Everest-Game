using Godot;

namespace Everest.Kathmandu;

internal sealed partial class Traveller
{
    internal readonly record struct Flight(bool Moving, City.VaultPlan? Crossing, float Progress,
        float Seconds, Vector3 Launch, float Dip);
    internal Flight Air;
    private bool InFlight => Air.Moving;
    internal float PalmError { get; private set; } = -1;
    internal float Fold { get; private set; }
    internal float EyeDip { get; private set; }
    // The spine hinges forward and rolls over the supporting arm. Sample the
    // posed head after reach correction to stay above and ahead of the collar.
    internal Vector3 VaultEye => _root.GlobalTransform * (Pose(_head).Origin + new Vector3(0, .105f, -.125f));

    // Reach down with the receiving leg. Leave the other shin gathered
    // during a running landing. At a standstill both shoes return together.
    private Transform3D LandingFoot(Limb limb, Vector3 way)
    {
        bool lead = limb.Side == _receiver;
        // Open into a lateral landing with the travelling shoulder. The
        // head can turn in flight, so keep each shoe on its own hip side.
        var line = new Vector3(limb.Side * .105f, 0, .025f)
            + way * (lead ? .325f : -.305f);
        line.X = limb.Side * Mathf.Clamp(limb.Side * line.X, .075f, .235f);
        var target = limb.Idle.Origin.Lerp(line, _blend);
        float pitch = lead ? Mathf.Lerp(.11f, -.05f, _run) : -.32f - .39f * _run;
        var flat = new Basis(Vector3.Right, pitch * _blend) * limb.Idle.Basis;
        target.Y = Sole(flat) + (lead ? 0 : .145f * _run);
        return new(flat, target);
    }

    // Keep the shoe marks from the ground solver when crouching or absorbing a landing.
    // Once airborne, gather the trailing knee and pass both shoes outside the supporting hand.
    private void ApplyFlight()
    {
        PalmError = -1;
        Fold = EyeDip = 0;
        if (!Air.Moving && Air.Dip <= 0) return;
        var crossing = Air.Crossing;
        float t = Air.Progress;
        float run = Mathf.SmoothStep(1.5f, 5.5f, Air.Launch.Length());
        float gather = Air.Moving ? Mathf.SmoothStep(0, .13f, Air.Seconds) * (1 - Mathf.SmoothStep(.72f, 1, t)) : 0;
        if (crossing.HasValue) gather *= Mathf.SmoothStep(0, .11f, t);
        float tuck = crossing.HasValue ? Mathf.SmoothStep(0, .23f, t) * (1 - Mathf.SmoothStep(.74f, 1, t)) : gather;
        bool brace = crossing is { Height: >= .55f };
        int side = crossing?.Side ?? (_receiver == 0 ? 1 : -_receiver);
        float weight = 0;
        if (brace && crossing is { } v && Air.Moving)
        {
            float distance = Mathf.Abs(t - v.Plant);
            weight = 1 - Mathf.SmoothStep(.048f, .21f, distance);
            Fold = Mathf.SmoothStep(0, .16f, t) * (1 - Mathf.SmoothStep(.07f, .34f, t - v.Plant))
                * (1 - Mathf.SmoothStep(.74f, 1, t));
        }

        var left = Pose(_sides[0].Foot);
        var right = Pose(_sides[1].Foot);
        var head = Pose(_head).Basis;
        var bank = new Basis(Vector3.Forward, side * Fold * .36f);
        Orient(_spine, bank * new Basis(Vector3.Right, -.94f * Fold - .17f * gather - Air.Dip) * Pose(_spine).Basis);
        Orient(_head, new Basis(Vector3.Right, -.26f * Fold) * head);
        float swing = brace ? tuck : 0;
        var drop = new Vector3(-side * .10f * swing, -Air.Dip - .32f * Fold - .095f * swing, .095f * Fold);

        // Calculate the last part of the compression from the measured arm span. This avoids
        // both stretching the forearm and dragging the palm along a sloping bonnet.
        Contact support = default;
        var arm = _sides[side < 0 ? 0 : 1];
        if (weight > 0 && crossing is { } contact)
        {
            var fingers = (contact.End - contact.Start).Slide(contact.Normal).Normalized();
            var palm = new Basis(fingers, -contact.Normal, fingers.Cross(-contact.Normal));
            support = new(contact.Hand, palm, weight, 0);
            var wrist = _root.ToLocal(contact.Hand - palm * Socket);
            var shoulder = Pose(arm.Arm).Origin;
            var elbow = Pose(arm.Elbow).Origin;
            float radius = shoulder.DistanceTo(elbow) + elbow.DistanceTo(Pose(arm.Wrist).Origin) - .025f;
            var need = wrist - (shoulder + drop);
            drop += (need - need.LimitLength(radius)) * Mathf.SmoothStep(0, .88f, weight);
        }
        _model.Position += drop;
        _space.Origin += drop;
        EyeDip = Air.Dip * .54f + Fold * .52f + .06f * gather;

        foreach (var limb in _sides)
        {
            int sign = limb.Side;
            var ankle = sign < 0 ? left : right;
            bool leading = sign != side;
            var direction = _root.Basis.Transposed() * Air.Launch.Normalized();
            float forward = leading ? .14f + .19f * run : -.10f - .16f * run;
            var target = new Vector3(sign * .115f - side * swing * (leading ? .16f : .095f),
                .24f + (leading ? .14f : .05f) * run + swing * (leading ? .11f : .18f), .02f);
            target += direction * Mathf.Lerp(forward, leading ? .35f : -.18f, swing);
            if (!crossing.HasValue)
                target.X = sign * Mathf.Clamp(sign * target.X, .085f, .245f);
            var aim = ankle.Origin.Lerp(target, tuck);
            var orientation = ankle.Basis.Slerp(new Basis(Vector3.Right, leading ? .11f : -.36f) * limb.Idle.Basis, tuck);
            if (Air.Moving)
            {
                float lower = Mathf.SmoothStep(.69f, .98f, t);
                var ready = LandingFoot(limb, _root.Basis.Transposed() * _direction);
                aim = aim.Lerp(ready.Origin, lower);
                orientation = orientation.Slerp(ready.Basis, lower);
                aim.Y = Mathf.Max(aim.Y, Sole(orientation) + .025f * tuck);
            }
            var pole = Vector3.Forward + Vector3.Right * (sign * .19f - side * swing * .69f);
            Reach(limb.Hip, limb.Knee, limb.Foot, aim, pole);
            Orient(limb.Foot, orientation);

            if (gather <= 0) continue;
            // Raise the hands into the lower peripheral field. The free arm counterbalances
            // the sweep while the other one transitions into a load-bearing open palm.
            var raised = new Vector3(sign * (.305f + .15f * swing), 1.40f + (leading ? .067f : -.043f) - .36f * Fold,
                -.566f + (leading ? .12f : -.03f) * run);
            var hand = Pose(limb.Wrist);
            Reach(limb.Arm, limb.Elbow, limb.Wrist, hand.Origin.Lerp(raised, gather), new(sign * .78f, -.72f, .38f));
            var outwards = new Basis(Vector3.Forward, Vector3.Left * sign, Vector3.Up * sign);
            Orient(limb.Wrist, hand.Basis.Slerp(outwards, gather));
        }
        if (weight <= 0) return;
        Hold(arm, support);
        if (weight >= .999f)
            PalmError = (_root.GlobalTransform * (Pose(arm.Wrist) * Socket)).DistanceTo(support.Centre);
    }
}
