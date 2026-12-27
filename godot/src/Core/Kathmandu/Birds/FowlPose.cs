using System;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using static System.MathF;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>Everything about a large bird's attitude at one moment. Places are measured from the middle of the body,
/// along the world's axes.</summary>
public struct FowlPose
{
    public Quaternion Body, Head;
    /// <summary>The head's pivot.</summary>
    public Vector3 HeadAt;
    /// <summary>1 as it is; more when the feathers stand up.</summary>
    public float Puff;
    /// <summary>How far the bill is open, in radians.</summary>
    public float Gape;
    public WingPose Left, Right;
    /// <summary>Radians up from the body's line, spread from side to side, and rolled.</summary>
    public float TailRaise, TailFan, TailRoll;
    public FootPose LeftFoot, RightFoot;
}

/// <summary>The bones of one kind of bird: turns its poses into matrices.</summary>
public sealed class Skeleton
{
    private readonly Fowl _k;
    private readonly Frame[] _neckRest = new Frame[Limb.Necks];
    private readonly Vector3 _pivot;
    private readonly float _neck;

    public Skeleton(Fowl kind)
    {
        _k = kind;
        _pivot = kind.HeadPivot;
        for (int i = 0; i < Limb.Necks; i++)
        {
            var ring = kind.RingFrame(Row(i));
            _neckRest[i] = ring.Inverse();
            if (i > 0) _neck += Vector3.Distance(ring.At, kind.RingFrame(Row(i - 1)).At);
        }
    }

    public Fowl Kind => _k;
    /// <summary>The neck's length at rest, from the breast to the head's pivot.</summary>
    public float Neck => _neck;
    /// <summary>Where the neck leaves the body.</summary>
    public Vector3 Throat => _k.RingFrame(Fowl.NeckFrom).At;

    private static float Row(int i) => Ease.Lerp(Fowl.NeckFrom, Fowl.NeckTo, i / (Limb.Necks - 1f));

    /// <summary>Writes every bone as three rows of a matrix, twelve numbers a bone.</summary>
    public void Write(in FowlPose pose, Span<float> to)
    {
        Span<Frame> bones = stackalloc Frame[Limb.Count];
        Bones(pose, bones);
        for (int i = 0; i < bones.Length; i++)
        {
            ref var b = ref bones[i];
            var o = to.Slice(i * 12, 12);
            (o[0], o[1], o[2], o[3]) = (b.X.X, b.Y.X, b.Z.X, b.At.X);
            (o[4], o[5], o[6], o[7]) = (b.X.Y, b.Y.Y, b.Z.Y, b.At.Y);
            (o[8], o[9], o[10], o[11]) = (b.X.Z, b.Y.Z, b.Z.Z, b.At.Z);
        }
    }

    public void Bones(in FowlPose pose, Span<Frame> bones)
    {
        var body = new Frame(pose.Body, Vector3.Zero);
        var head = new Frame(pose.Head, pose.HeadAt);
        bones[Limb.Body] = body;
        bones[Limb.Head] = head * (Frame.Identity with { At = -_pivot });
        bones[Limb.Jaw] = bones[Limb.Head] * new Frame(Quaternion.CreateFromAxisAngle(Vector3.UnitX, pose.Gape), _k.Hinge) * (Frame.Identity with { At = -_k.Hinge });
        BendNeck(pose, bones, body, head);
        SpreadTail(pose, bones, body);
        for (int side = 0; side < 2; side++)
        {
            var into = bones.Slice(Limb.Near + side * Limb.Side, Limb.Side);
            HoldWing(into, side == 0 ? pose.Left : pose.Right);
            Stand(into, body, side == 0 ? pose.LeftFoot : pose.RightFoot, side == 1);
            for (int i = 0; i < Limb.Side; i++) into[i] = body * (side == 0 ? into[i] : into[i].Mirror());
        }
    }

    // The neck runs in one smooth curve from the breast to the head, thinner as it stretches. Drawn in, it bends
    // into an S: more of it lies in the curve than between its ends.
    private void BendNeck(in FowlPose pose, Span<Frame> bones, Frame body, Frame head)
    {
        var root = body * _k.RingFrame(Fowl.NeckFrom);
        var top = _k.RingFrame(Fowl.NeckTo);
        var up = head.Turn(top.Z);
        float reach = Vector3.Distance(root.At, head.At), slack = Max(0, _neck - reach);
        float pull = Max(reach, _neck * .6f) + slack * 1.6f, far = 0;
        const int n = Limb.Necks;
        Span<Vector3> line = stackalloc Vector3[n], way = stackalloc Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (n - 1f), s = t * t, c = s * t;
            line[i] = root.At * (2 * c - 3 * s + 1) + root.Z * (pull * (c - 2 * s + t)) + head.At * (3 * s - 2 * c) + up * (pull * (c - s));
            way[i] = root.At * (6 * s - 6 * t) + root.Z * (pull * (3 * s - 4 * t + 1)) + head.At * (6 * t - 6 * s) + up * (pull * (3 * s - 2 * t));
            if (i > 0) far += Vector3.Distance(line[i], line[i - 1]);
        }
        float thick = Math.Clamp(Sqrt(_neck / far), .84f, 1.16f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (n - 1f), full = Sin(PI * Min(1, t * 1.15f + .1f));
            var z = Vector3.Normalize(way[i]);
            var x = Vector3.Lerp(root.X, head.X, t);
            x -= z * Vector3.Dot(x, z);
            x = x.LengthSquared() < 1e-6f ? root.X : Vector3.Normalize(x);
            var at = new Frame(x, Vector3.Cross(z, x), z, line[i]);
            bones[Limb.Neck + i] = at.Thick(1 + (thick * pose.Puff - 1) * full) * _neckRest[i];
        }
    }

    private void SpreadTail(in FowlPose pose, Span<Frame> bones, Frame body)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, pose.TailRaise) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, pose.TailRoll);
        var tail = body * new Frame(turn, _k.TailRoot);
        bones[Limb.Tail] = tail;
        const int n = Limb.Rectrices;
        float b = _k.TailWide / .0276f, fan = pose.TailFan;
        for (int i = 0; i < n; i++)
        {
            float side = (i - (n - 1) / 2f) / ((n - 1) / 2f), out1 = Abs(side), a = side * (fan * .5f + .012f);
            // The middle pair lies on top, and the fan is a little hollow.
            var root = new Vector3(side * (.0062f + .004f * fan), .0012f - out1 * .0042f, .012f) * b;
            bones[Limb.Rectrix + i] = tail * Frame.Along(root, new(Sin(a), -.045f * out1 * fan, -Cos(a)), new(-side * (.05f + .12f * fan), 1, 0));
        }
    }

    private void HoldWing(Span<Frame> to, WingPose wing)
    {
        to[Limb.Folded] = wing.Shut ? new Frame(
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, wing.Raise) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, wing.Reach), Vector3.Zero) : Frame.Gone;
        if (wing.Shut)
        {
            to[Limb.Arm..(Limb.Secondary + Limb.Secondaries)].Fill(Frame.Gone);
            return;
        }
        float fold = wing.Fold;
        var beat = Quaternion.CreateFromAxisAngle(new(0, Sin(_k.Plane), Cos(_k.Plane)), wing.Raise);
        // Shutting, the plane of the wing swings down against the flank.
        var flank = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -1.25f * Ease.Step(.55f, 1, fold));
        var turn = beat * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -wing.Reach) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -wing.Tilt) * flank;
        var plane = new Frame(turn, _k.Shoulder);
        var (elbow, wrist, _, arm, fore, hand) = _k.Joints(fold);
        var (elbow0, wrist0, _, arm0, fore0, hand0) = _k.Joints(0);
        // Each bone carries the skin drawn on the spread wing.
        Frame Carry(Vector3 now, float angle, Vector3 rest, float before)
        {
            var spin = new Frame(Quaternion.CreateFromAxisAngle(Vector3.UnitY, (angle - before) * PI / 180), now);
            return spin * (Frame.Identity with { At = -rest });
        }
        var twist = new Frame(Quaternion.CreateFromAxisAngle(Anatomy.Out(hand), -wing.Twist), wrist) * (Frame.Identity with { At = -wrist });
        to[Limb.Arm] = plane * Carry(Vector3.Zero, arm, Vector3.Zero, arm0);
        to[Limb.Forearm] = plane * Carry(elbow, fore, elbow0, fore0);
        to[Limb.Hand] = plane * twist * Carry(wrist, hand, wrist0, hand0);
        for (int i = 0; i < Limb.Primaries; i++)
        {
            float t = i / (Limb.Primaries - 1f);
            var root = wrist + Anatomy.Out(hand) * (_k.Hand * Ease.Lerp(.04f, 1, t));
            float angle = hand + Ease.Lerp(_k.FanAt(i), 7 - 5 * t, fold);
            root.Y = -.0035f - .0006f * i;
            to[Limb.Primary + i] = plane * twist * Frame.Along(root, Anatomy.Out(angle), Tipped(angle, -.09f));
        }
        const int outer = 12;
        for (int i = 0; i < Limb.Secondaries; i++)
        {
            // From the wrist in; the last ones grow by the elbow and cover the gap to the body.
            var root = i < outer ? Vector3.Lerp(wrist, elbow, .03f + i / (outer - 1f) * .94f) : Vector3.Lerp(elbow, Vector3.Zero, (i - outer + 1) * .22f);
            float angle = Ease.Lerp(Ease.Lerp(84, 93, i / (Limb.Secondaries - 1f)), 91, fold);
            root.Y = -.0034f + .0004f * i;
            to[Limb.Secondary + i] = plane * Frame.Along(root, Anatomy.Out(angle), Tipped(angle, -.09f));
        }
    }

    // Up from a feather, rolled about its quill so that each one's edge lies on its neighbour's.
    private static Vector3 Tipped(float angle, float roll) => Vector3.UnitY + Anatomy.Out(angle - 90) * roll;

    // The hock bends back; the foot is where it is told, or as near as the leg reaches.
    private void Stand(Span<Frame> to, Frame body, FootPose foot, bool right)
    {
        Vector3 Here(Vector3 way) => right ? way with { X = -way.X } : way;
        var up = Here(body.Into(foot.Up + body.At));
        var way = Here(body.Into(foot.Way + body.At));
        var ankle = Here(body.Into(foot.At)) + up * _k.Sole;
        float a = _k.Tibia, b = _k.Tarsus;
        var reach = ankle - _k.Knee;
        float d = Max(1e-4f, reach.Length()), far = Math.Clamp(d, Abs(a - b) + .006f, a + b - .0008f);
        reach /= d;
        if (d != far) ankle = _k.Knee + reach * far;
        float along = (a * a - b * b + far * far) / (2 * far), out1 = Sqrt(Max(0, a * a - along * along));
        var back = new Vector3(0, .25f, -1);
        back = Vector3.Normalize(back - reach * Vector3.Dot(back, reach));
        var hock = _k.Knee + reach * along + back * out1;
        to[Limb.Tibia] = Frame.Along(_k.Knee, hock - _k.Knee, Vector3.UnitZ);
        to[Limb.Tarsus] = Frame.Along(hock, ankle - hock, way);
        var flat = Frame.Along(ankle, way - up * Vector3.Dot(way, up), up);
        to[Limb.Toes] = flat * new Frame(Quaternion.CreateFromAxisAngle(Vector3.UnitX, foot.Curl * 1.25f), Vector3.Zero);
        to[Limb.Hallux] = flat * new Frame(Quaternion.CreateFromAxisAngle(Vector3.UnitX, -foot.Curl * .8f), Vector3.Zero);
    }
}
