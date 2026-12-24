using System;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Kathmandu.Pigeons;

/// <summary>How one wing is held, in radians. Shut wings lie on the body as one shield.</summary>
public struct WingPose
{
    /// <summary>From level up, forward from straight out, and the front edge up.</summary>
    public float Raise, Reach, Tilt;
    /// <summary>0 spread, 1 shut; and how far the hand twists beyond the arm.</summary>
    public float Fold, Twist;
    public bool Shut;
}

/// <summary>Where one foot is: its sole, which way is up from it, where the toes point, and 0 (flat)
/// to 1 (bunched).</summary>
public struct FootPose
{
    public Vector3 At, Up, Way;
    public float Curl;
}

/// <summary>Everything about a pigeon's attitude at one moment. Places are measured from the middle
/// of the body, along the world's axes.</summary>
public struct PigeonPose
{
    public Quaternion Body, Head;
    /// <summary>The head's pivot.</summary>
    public Vector3 HeadAt;
    /// <summary>1 as it is; more when the feathers stand up.</summary>
    public float Puff;
    public WingPose Left, Right;
    /// <summary>Radians up from the body's line, spread from side to side, and rolled.</summary>
    public float TailRaise, TailFan, TailRoll;
    public FootPose LeftFoot, RightFoot;

    /// <summary>The tilt of the plane in which the wings beat, back at the top and forward at the bottom.</summary>
    private const float Plane = .7f;
    private static readonly Frame[] NeckRest = Rest();

    private static Frame[] Rest()
    {
        var rest = new Frame[Bone.Necks];
        for (int i = 0; i < rest.Length; i++) rest[i] = Anatomy.RingFrame(Ease.Lerp(Anatomy.NeckFrom, Anatomy.NeckTo, i / (Bone.Necks - 1f))).Inverse();
        return rest;
    }

    /// <summary>Writes every bone as three rows of a matrix, twelve numbers a bone.</summary>
    public readonly void Write(Span<float> to)
    {
        Span<Frame> bones = stackalloc Frame[Bone.Count];
        Bones(bones);
        for (int i = 0; i < bones.Length; i++)
        {
            ref var b = ref bones[i];
            var o = to.Slice(i * 12, 12);
            (o[0], o[1], o[2], o[3]) = (b.X.X, b.Y.X, b.Z.X, b.At.X);
            (o[4], o[5], o[6], o[7]) = (b.X.Y, b.Y.Y, b.Z.Y, b.At.Y);
            (o[8], o[9], o[10], o[11]) = (b.X.Z, b.Y.Z, b.Z.Z, b.At.Z);
        }
    }

    public readonly void Bones(Span<Frame> bones)
    {
        var body = new Frame(Body, Vector3.Zero);
        var head = new Frame(Head, HeadAt);
        bones[Bone.Body] = body;
        bones[Bone.Head] = head * (Frame.Identity with { At = -Anatomy.HeadPivot });
        BendNeck(bones, body, head);
        SpreadTail(bones, body);
        for (int side = 0; side < 2; side++)
        {
            var into = bones.Slice(Bone.Near + side * Bone.Side, Bone.Side);
            var wing = side == 0 ? Left : Right;
            HoldWing(into, wing);
            Stand(into, body, side == 0 ? LeftFoot : RightFoot, side == 1);
            for (int i = 0; i < Bone.Side; i++) into[i] = body * (side == 0 ? into[i] : into[i].Mirror());
        }
    }

    // The neck runs in one smooth curve from the breast to the head, thinner as it stretches.
    private readonly void BendNeck(Span<Frame> bones, Frame body, Frame head)
    {
        var root = body * Anatomy.RingFrame(Anatomy.NeckFrom);
        var top = Anatomy.RingFrame(Anatomy.NeckTo);
        var up = head.Turn(top.Z);
        float reach = Vector3.Distance(root.At, head.At), pull = reach * 1.05f, far = 0;
        const int n = Bone.Necks;
        Span<Vector3> line = stackalloc Vector3[n], way = stackalloc Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (n - 1f), s = t * t, c = s * t;
            line[i] = root.At * (2 * c - 3 * s + 1) + root.Z * (pull * (c - 2 * s + t)) + head.At * (3 * s - 2 * c) + up * (pull * (c - s));
            way[i] = root.At * (6 * s - 6 * t) + root.Z * (pull * (3 * s - 4 * t + 1)) + head.At * (6 * t - 6 * s) + up * (pull * (3 * s - 2 * t));
            if (i > 0) far += Vector3.Distance(line[i], line[i - 1]);
        }
        float thick = Math.Clamp(Sqrt(.114f / far), .84f, 1.22f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (n - 1f), full = Sin(PI * Min(1, t * 1.15f + .1f));
            var z = Vector3.Normalize(way[i]);
            var x = Vector3.Lerp(root.X, head.X, t);
            x = Vector3.Normalize(x - z * Vector3.Dot(x, z));
            var at = new Frame(x, Vector3.Cross(z, x), z, line[i]);
            bones[Bone.Neck + i] = at.Thick(1 + (thick * Puff - 1) * full) * NeckRest[i];
        }
    }

    private readonly void SpreadTail(Span<Frame> bones, Frame body)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, TailRaise) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, TailRoll);
        var tail = body * new Frame(turn, Anatomy.TailRoot);
        bones[Bone.Tail] = tail;
        const int n = Bone.Rectrices;
        for (int i = 0; i < n; i++)
        {
            float side = (i - (n - 1) / 2f) / ((n - 1) / 2f), out1 = Abs(side);
            float a = side * (TailFan * .5f + .012f);
            // The middle pair lies on top, and the fan is a little hollow.
            var root = new Vector3(side * (.0062f + .004f * TailFan), .0012f - out1 * .0042f, .012f);
            var way = new Vector3(Sin(a), -.045f * out1 * TailFan, -Cos(a));
            bones[Bone.Rectrix + i] = tail * Frame.Along(root, way, new(-side * (.05f + .12f * TailFan), 1, 0));
        }
    }

    private static void HoldWing(Span<Frame> to, WingPose wing)
    {
        to[Bone.Folded] = wing.Shut ? new Frame(
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, wing.Raise) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, wing.Reach), Vector3.Zero) : Frame.Gone;
        if (wing.Shut)
        {
            to[Bone.Arm..(Bone.Secondary + Bone.Secondaries)].Fill(Frame.Gone);
            return;
        }
        var beat = Quaternion.CreateFromAxisAngle(new(0, Sin(Plane), Cos(Plane)), wing.Raise);
        // Shutting, the plane of the wing swings down against the flank.
        var flank = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -1.25f * Ease.Step(.55f, 1, wing.Fold));
        var turn = beat * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -wing.Reach) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -wing.Tilt) * flank;
        var plane = new Frame(turn, Anatomy.Shoulder);
        var (elbow, wrist, _, arm, fore, hand) = Anatomy.Joints(wing.Fold);
        var (elbow0, wrist0, _, arm0, fore0, hand0) = Anatomy.Joints(0);
        // Each bone carries the skin drawn on the spread wing.
        Frame Carry(Vector3 now, float angle, Vector3 rest, float before)
        {
            var spin = new Frame(Quaternion.CreateFromAxisAngle(Vector3.UnitY, (angle - before) * PI / 180), now);
            return spin * (Frame.Identity with { At = -rest });
        }
        var twist = new Frame(Quaternion.CreateFromAxisAngle(Anatomy.Out(hand), -wing.Twist), wrist) * (Frame.Identity with { At = -wrist });
        to[Bone.Arm] = plane * Carry(Vector3.Zero, arm, Vector3.Zero, arm0);
        to[Bone.Forearm] = plane * Carry(elbow, fore, elbow0, fore0);
        to[Bone.Hand] = plane * twist * Carry(wrist, hand, wrist0, hand0);
        for (int i = 0; i < Bone.Primaries; i++)
        {
            float t = i / (Bone.Primaries - 1f);
            var root = wrist + Anatomy.Out(hand) * (Anatomy.HandLength * Ease.Lerp(.04f, 1, t));
            // Spread, they fan from straight back to nearly on along the hand.
            float angle = hand + Ease.Lerp(Ease.Lerp(74, 9, Pow(t, .86f)), 7 - 5 * t, wing.Fold);
            root.Y = -.0035f - .0006f * i;
            to[Bone.Primary + i] = plane * twist * Frame.Along(root, Anatomy.Out(angle), Tipped(angle, -.09f));
        }
        for (int i = 0; i < Bone.Secondaries; i++)
        {
            // From the wrist in; the last three grow by the elbow and cover the gap to the body.
            float t = i / (Bone.Secondaries - 1f);
            var root = i < 8 ? Vector3.Lerp(wrist, elbow, .04f + i / 7f * .92f) : Vector3.Lerp(elbow, Vector3.Zero, (i - 7) * .23f);
            float angle = Ease.Lerp(Ease.Lerp(84, 93, t), 91, wing.Fold);
            root.Y = -.0034f + .0005f * i;
            to[Bone.Secondary + i] = plane * Frame.Along(root, Anatomy.Out(angle), Tipped(angle, -.09f));
        }
    }

    // Up from a feather, rolled about its quill so that each one's edge lies on its neighbour's.
    private static Vector3 Tipped(float angle, float roll) => Vector3.UnitY + Anatomy.Out(angle - 90) * roll;

    // The hock bends back; the foot is where it is told, or as near as the leg reaches.
    private static void Stand(Span<Frame> to, Frame body, FootPose foot, bool right)
    {
        Vector3 Here(Vector3 way) => right ? way with { X = -way.X } : way;
        var up = Here(body.Into(foot.Up + body.At));
        var way = Here(body.Into(foot.Way + body.At));
        var ankle = Here(body.Into(foot.At)) + up * Anatomy.Sole;
        const float a = Anatomy.TibiaLength, b = Anatomy.TarsusLength;
        var reach = ankle - Anatomy.Knee;
        float d = reach.Length(), far = Math.Clamp(d, a - b + .004f, a + b - .0008f);
        reach /= d;
        if (d > far) ankle = Anatomy.Knee + reach * far;
        float along = (a * a - b * b + far * far) / (2 * far), out1 = Sqrt(Max(0, a * a - along * along));
        var back = new Vector3(0, .25f, -1);
        back = Vector3.Normalize(back - reach * Vector3.Dot(back, reach));
        var hock = Anatomy.Knee + reach * along + back * out1;
        to[Bone.Tibia] = Frame.Along(Anatomy.Knee, hock - Anatomy.Knee, Vector3.UnitZ);
        to[Bone.Tarsus] = Frame.Along(hock, ankle - hock, way);
        var flat = Frame.Along(ankle, way - up * Vector3.Dot(way, up), up);
        to[Bone.Toes] = flat * new Frame(Quaternion.CreateFromAxisAngle(Vector3.UnitX, foot.Curl * 1.25f), Vector3.Zero);
        to[Bone.Hallux] = flat * new Frame(Quaternion.CreateFromAxisAngle(Vector3.UnitX, -foot.Curl * .8f), Vector3.Zero);
    }

    /// <summary>Standing quietly, as the mesh is drawn: for pictures and tests.</summary>
    public static PigeonPose Standing()
    {
        var body = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -.42f);
        var pose = new PigeonPose
        {
            Body = body, Head = Quaternion.CreateFromAxisAngle(Vector3.UnitX, .05f), HeadAt = new(0, .118f, .066f), Puff = 1,
            Left = new() { Shut = true }, Right = new() { Shut = true }, TailRaise = .0f, TailFan = 0
        };
        foreach (int s in new[] { 1, -1 })
        {
            var foot = new FootPose { At = new(s * .02f, -Anatomy.Stand, .006f), Up = Vector3.UnitY, Way = Vector3.Normalize(new(s * .14f, 0, 1)) };
            if (s > 0) pose.LeftFoot = foot;
            else pose.RightFoot = foot;
        }
        return pose;
    }
}
