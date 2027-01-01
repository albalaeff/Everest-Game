using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Everest.Core.Kathmandu.Crowds;
using Godot;
using N2 = System.Numerics.Vector2;

namespace Everest.Kathmandu;

// Through people: the shoulders turn to the gap and the hips follow half way, the steps get short, the elbows come in. The
// head goes on looking where the player looks, and either foot stays where it is put down.
internal sealed partial class Traveller
{
    /// <summary>The people about, and what they leave of the way.</summary>
    internal Press? Among;
    /// <summary>Those near enough to touch.</summary>
    internal IReadOnlyList<Passer> Beside = [];
    private readonly Footing _shoes = new(player: true);
    private readonly List<Body> _toes = [];
    private readonly int _chest, _neck;
    private float _hips, _crouch, _sink;
    // Where the elbow of the arm that is being laid has to point, when it isn't left to the grip.
    private Vector3? _elbowTo;
    // Which shoulder leads, on the way from one to the other: 1 the right one.
    private Spring _leading;
    private N2 _plan;

    private float Short => Among?.Stride ?? 1;
    // How much of the walk belongs to those who stand in the way.
    private float Crowded => Among is { } press ? Mathf.Max(press.Brace, Mathf.SmoothStep(.15f, .6f, Mathf.Abs(press.Turn))) : 0;

    /// <summary>The player's shoes, for others to step round.</summary>
    internal Footing Shod => _shoes;
    /// <summary>The player's legs in the world, hip, knee and ankle of the left one and then of the right one.</summary>
    internal readonly Vector3[] Legs = new Vector3[6];

    /// <summary>Where the joints are in the world, for looking closely: hips, chest, neck and head, then for the left side and the
    /// right one shoulder, elbow, wrist, hip, knee, ankle and the ball of the foot.</summary>
    internal Vector3[] Joints()
    {
        var world = _root.GlobalTransform;
        Vector3 At(int bone) => world * Pose(bone).Origin;
        return [At(_pelvis), At(_chest), At(_neck), At(_head), .. _sides.SelectMany(l => new[] { At(l.Arm), At(l.Elbow), At(l.Wrist), At(l.Hip), At(l.Knee), At(l.Foot), world * (Pose(l.Foot) * Ball) })];
    }

    private void Yaw(int bone, float by) => Orient(bone, new Basis(Vector3.Up, by) * Pose(bone).Basis);

    // Above the hips. The root is already turned as far as the hips are.
    private void Sidle(float dt)
    {
        if (Among is not { } press) return;
        _leading.Go(press.Turn > .12f ? 1 : press.Turn < -.12f ? -1 : 0, 14, dt);
        float rest = press.Turn - _hips;
        // In the root's space the player looks along -z.
        var lean = _root.Basis.Transposed() * new Vector3(press.Lean.X, 0, press.Lean.Y);
        // Whoever pushes gets their weight behind the shoulder, and dips it.
        float dip = .07f * Mathf.SmoothStep(.5f, 1.2f, Mathf.Abs(press.Turn)) * Mathf.Sign(press.Turn);
        if (Mathf.Abs(rest) + lean.LengthSquared() + Mathf.Abs(dip) < 1e-5f) return;
        foreach (int bone in (ReadOnlySpan<int>)[_spine, _chest])
        {
            var tip = new Basis(Vector3.Right, lean.Z * .95f) * new Basis(Vector3.Forward, lean.X * .95f + dip * .5f);
            Orient(bone, tip * new Basis(Vector3.Up, rest * .5f) * Pose(bone).Basis);
        }
        // All but a little of the turn is taken back by the neck. The collarbones hang from it in this figure, and stay.
        float back = Mathf.Clamp(-press.Turn * .9f, -1.2f, 1.2f);
        var (left, right) = (_rig.GetBoneGlobalPose(_sides[0].Collar), _rig.GetBoneGlobalPose(_sides[1].Collar));
        Yaw(_neck, back * .45f);
        var neck = _rig.GetBoneGlobalPose(_neck).AffineInverse();
        _rig.SetBonePose(_sides[0].Collar, neck * left);
        _rig.SetBonePose(_sides[1].Collar, neck * right);
        Yaw(_head, back * .55f);
    }

    // Elbows to the ribs. The leading hand goes ahead through the gap, low, and the other lies flat before the belly.
    private void Arms(Limb limb)
    {
        if (Among is not { } press) return;
        int side = limb.Side;
        float sideways = Mathf.SmoothStep(.35f, .95f, Mathf.Abs(press.Turn)), leads = .5f + .5f * side * _leading.At;
        // The chest's own frame: x to the right, z out of the back.
        var chest = new Basis(Vector3.Up, press.Turn - _hips);
        var trunk = Pose(_chest).Origin with { Y = _model.Position.Y };
        Vector3 At(float x, float y, float z) => trunk + chest * new Vector3(x, y, z);
        void To(Vector3 wrist, Vector3 fingers, Vector3 faces, Vector3 elbow, float weight, float curl)
        {
            if (weight < .01f) return;
            var world = _root.GlobalTransform;
            var palm = chest * Asan.Script.Grip(fingers, faces);
            _elbowTo = chest * elbow;
            Hold(limb, new Contact(world * (wrist + palm * Socket), world.Basis * palm, Mathf.Min(.985f, weight), curl));
            _elbowTo = null;
        }
        float bob = .008f * Mathf.Sin(2 * _posePhase), tuck = Mathf.SmoothStep(.4f, 1, press.Tuck(side)) * (1 - .8f * press.Brace * (side == press.Arm ? 1 : 0)) * .94f;
        // Where the walk goes, seen from the chest.
        var way = new Vector3(side * Mathf.Sin(Mathf.Abs(press.Turn)), 0, -Mathf.Cos(press.Turn));
        Vector3 ahead = At(side * .243f, 1.035f + bob, .02f) + chest * way * .19f, belly = At(side * Mathf.Lerp(.15f, .035f, sideways), 1.10f + bob, -.177f);
        To(belly.Lerp(ahead, leads), new Vector3(-side * .9f, .1f, -.12f).Lerp(way * .75f + Vector3.Down * .45f, leads),
            new Vector3(0, -.1f, 1).Lerp(new Vector3(0, -.55f, 0) + Vector3.Up.Cross(way) * side * .8f, leads), new(side * .035f, -.27f, .03f), tuck, Mathf.Lerp(.35f, .5f, leads));
        if (press.Brace < .01f || side != press.Arm) return;
        // A forearm goes between, or the arm folds behind the shoulder that pushes.
        Vector3 before = At(side * .05f, 1.31f, -.275f), behind = At(side * .04f, 1.26f, -.18f);
        To(before.Lerp(behind, sideways), new Vector3(-side * .75f, .4f, -.3f).Lerp(new(-side * .8f, .45f, -.1f), sideways),
            new Vector3(0, -.25f, -1).Lerp(new(0, 0, 1), sideways), new Vector3(side * .07f, -.26f, -.04f), press.Brace * .94f, .4f + .3f * sideways);
    }

    // The arm on the side where somebody comes past stays within the width of the body. Sideways, the one that leads goes ahead.
    private void Narrow(Limb limb)
    {
        if (Among is not { } press) return;
        float leads = Mathf.SmoothStep(.35f, .95f, Mathf.Abs(press.Turn)) * (.5f + .5f * limb.Side * _leading.At);
        float weight = Mathf.SmoothStep(0, .4f, press.Tuck(limb.Side)) * (1 - leads), limit = press.Build.Half + press.Build.Deep - .045f;
        if (weight < .01f) return;
        var outward = new Basis(Vector3.Up, press.Turn - _hips) * new Vector3(limb.Side, 0, 0);
        Transform3D hand = Pose(limb.Wrist);
        Vector3 start = Pose(limb.Arm).Origin, elbow = Pose(limb.Elbow).Origin, wrist = hand.Origin;
        float upper = start.DistanceTo(elbow), lower = elbow.DistanceTo(wrist);
        wrist -= outward * (Mathf.Max(0, wrist.Dot(outward) - limit) * weight);
        limit = Mathf.Lerp(Mathf.Max(limit, elbow.Dot(outward)), limit, weight);
        Reach(limb.Arm, limb.Elbow, limb.Wrist, wrist, Crowds.Elbow.Within(start, wrist, upper, lower, elbow - start, outward, limit));
        Orient(limb.Wrist, hand.Basis);
    }

    // Going sideways a knee bends along the way and not out of it, where somebody stands.
    private Vector3 Close(Limb limb, Vector3 foot, Vector3 pole)
    {
        float much = Mathf.SmoothStep(.2f, .7f, Mathf.Abs(Among?.Turn ?? 0));
        if (much <= 0) return pole;
        Vector3 hip = Pose(limb.Hip).Origin, knee = Pose(limb.Knee).Origin;
        var way = new Basis(Vector3.Up, -_hips);
        var beside = way * new Vector3(limb.Side, 0, 0);
        float most = Mathf.Max(hip.Dot(beside), foot.Dot(beside)) + Mathf.Lerp(.12f, .005f, much);
        return Crowds.Elbow.Within(hip, foot, hip.DistanceTo(knee), knee.DistanceTo(Pose(limb.Foot).Origin), pole, beside, most, way * Vector3.Forward);
    }

    // From the wrist to the middle of the palm.
    private static readonly Vector3 Socket = new(.066f, .039f, 0);

    // No elbow and no hand goes into somebody else: what comes past pushes the arm aside.
    private void Yield(Limb limb, float dt, bool brush)
    {
        var world = _root.GlobalTransform;
        Vector3 Out(Vector3 at, float thick)
        {
            var from = world * at;
            var by = Vector3.Zero;
            foreach (var q in Beside)
            {
                var (gap, away, _) = new Body(new(from.X, from.Z), 0, new(0, thick)).From(q.Body);
                if (gap < 0 && -gap > by.Length()) by = new Vector3(away.X, 0, away.Y) * -gap;
            }
            return world.Basis.Transposed() * by;
        }
        Transform3D upper = Pose(limb.Arm), lower = Pose(limb.Elbow), hand = Pose(limb.Wrist);
        Vector3 elbow = limb.Elbowed.Go(Out(lower.Origin, .055f), dt), wrist = limb.Handed.Go(Out(hand * new Vector3(.05f, 0, 0), .04f), dt);
        if (elbow == default && wrist == default) return;
        // A straight arm that is pushed gives at the elbow, backwards and out.
        float push = Mathf.Min(1, (elbow.Length() + wrist.Length()) / .06f);
        var give = new Basis(Vector3.Up, (Among?.Turn ?? 0) - _hips) * new Vector3(limb.Side * .05f, 0, .09f) * push;
        Reach(limb.Arm, limb.Elbow, limb.Wrist, hand.Origin + wrist, lower.Origin + elbow - upper.Origin + give);
        if (brush)
        {
            // Keep the displacement around the passer-by, but carry the brush
            // roll onto both new axes before restoring the hand. Near full
            // extension the bend plane can turn sharply for a tiny nudge.
            var armAxis = Pose(limb.Arm).Basis.X;
            var foreAxis = Pose(limb.Elbow).Basis.X;
            Orient(limb.Arm, new Basis(new Quaternion(upper.Basis.X, armAxis)) * upper.Basis);
            Orient(limb.Elbow, new Basis(new Quaternion(lower.Basis.X, foreAxis)) * lower.Basis);
        }
        Orient(limb.Wrist, hand.Basis);
    }

    // From the root's space to the plan and back.
    private N2 Mark(Vector3 v) => new(-v.X, -v.Z);

    /// <summary>Where the shoes really are, given where the walk has them.</summary>
    private void Shoes(float dt, ReadOnlySpan<Transform3D> ankles, float weight)
    {
        float yaw = _heading + _hips + Mathf.Pi;
        // Place marks in the rendered rig's frame. Use the last accepted physics
        // velocity even when several draws share a tick, so a sprint cannot be
        // mistaken for a teleport on alternate draws.
        var here = new N2(_root.Position.X, _root.Position.Z);
        var velocity = new N2(_velocity.X, _velocity.Z);
        if ((here - _plan).Length() > Mathf.Max(.4f, 9 * dt))
        {
            _shoes.Reset();
            velocity = default;
            _sampled = false;
        }
        _plan = here;
        Footing.Shoe Shoe(int i, Transform3D ankle)
        {
            var toe = ankle.Basis.Y;
            float cycle = Mathf.Abs(Phase(_sides[i].Side));
            return new(Mark(ankle * Ball), Mathf.Atan2(-toe.X, -toe.Z), weight < .5f || cycle < SupportHalf, _arcs[i].Active);
        }
        _toes.Clear();
        foreach (var q in Beside) if (q.Feet is { } theirs) foreach (var foot in theirs.Feet) _toes.Add(foot.Sole);
        // Hold both soles until the selected lead foot can take off.
        // Letting the idle shuffle choose here can lift the support instead.
        bool start = _firstSwing != 0 && _restTime == 0;
        _shoes.Step(dt, here, yaw, velocity, start ? 1 : weight, Shoe(0, ankles[0]), Shoe(1, ankles[1]),
            CollectionsMarshal.AsSpan(_toes), _trackYaw * _walkRoll);
    }

    // The ball of the foot from the ankle, along the bones.
    private static readonly Vector3 Ball = new(.103f, .12f, 0);

    private Transform3D Stood(int i, Transform3D ankle)
    {
        var foot = _shoes.Feet[i];
        var ball = ankle * Ball;
        var turn = new Basis(Vector3.Up, foot.Turn);
        var shift = _root.Basis.Transposed() * new Vector3(foot.Moved.X, 0, foot.Moved.Y);
        return new(turn * ankle.Basis, ball + turn * (ankle.Origin - ball) + shift + Vector3.Up * (foot.Lift * .06f));
    }

    // The hips come down as far as the longer leg needs, before a knee would snap straight.
    private void Settle(float dt, Span<Transform3D> ankles, bool loose)
    {
        float need = 0;
        for (int i = 0; i < 2; i++)
        {
            var limb = _sides[i];
            Vector3 hip = Pose(limb.Hip).Origin, knee = Pose(limb.Knee).Origin, to = ankles[i].Origin - hip;
            float leg = hip.DistanceTo(knee) + knee.DistanceTo(Pose(limb.Foot).Origin) - .006f, flat = Mathf.Min(leg - .05f, new Vector2(to.X, to.Z).Length());
            float sink = -to.Y - Mathf.Sqrt(leg * leg - flat * flat);
            // A swinging foot cannot pull the entire body down in flight.
            // Fold the shin to stay within reach until the plant takes load.
            if (loose && !limb.Loaded && _walkRoll > .5f)
            {
                sink = Mathf.Min(sink, .035f);
                float drop = Mathf.Max(0, Mathf.Max(_sink - dt * .3f, sink));
                var from = hip + Vector3.Down * drop;
                ankles[i].Origin = from + (ankles[i].Origin - from).LimitLength(leg - .006f);
            }
            need = Mathf.Max(need, sink);
        }
        _sink = Mathf.Min(.14f, Mathf.Max(need, _sink - dt * .3f));
        _model.Position += Vector3.Down * _sink;
        _space.Origin += Vector3.Down * _sink;
    }
}
