using System;
using System.Numerics;
using static System.MathF;
using static Everest.Core.Swayambhu.Monkeys.Turns;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>Turns a pose and four places for the hands and feet into the bones of one animal, in the world.</summary>
public sealed class Rig(Macaque kind, float size, float head = 1)
{
    private const int N = Macaque.Joints;
    public readonly Quaternion[] Turn = new Quaternion[N];
    public readonly Vector3[] At = new Vector3[N];
    /// <summary>Against an adult male: females .88, the young .4 to .7, with larger heads.</summary>
    public readonly float Size = size, HeadSize = head;

    // The palm and the sole in the modelled hand and foot.
    private static readonly Vector3 Palm = new(.066f, .0045f, -.186f), Sole = new(.0595f, .0065f, .098f);
    private static readonly Quaternion Level = Quaternion.Identity;
    private Vector3 _down = -Vector3.UnitY;

    private Vector3 Hang(Joint child, Joint parent) => At[(int)parent] + Turn[(int)parent].Of((kind[child] - kind[parent]) * Size);

    private void Follow(Joint child, Joint parent, Quaternion own)
    {
        At[(int)child] = Hang(child, parent);
        Turn[(int)child] = Turn[(int)parent] * own;
    }

    /// <summary>The wrist or the ankle, for a palm or a sole lying at a place with a turn.</summary>
    private Vector3 Root(Paw paw, Vector3 at, Quaternion turn)
    {
        bool hand = paw is Paw.HandL or Paw.HandR, left = paw is Paw.HandL or Paw.FootL;
        var d = hand ? kind[Joint.HandR] - Palm : kind[Joint.FootR] - Sole;
        if (left) d.X = -d.X;
        return at + turn.Of(d * Size);
    }

    /// <summary>Solves the whole body. Root is the animal's own space in the world. Paws are the palms' and soles' places and turns there.</summary>
    public void Solve(Pose pose, Vector3 root, Quaternion heading, ReadOnlySpan<Vector3> paws, ReadOnlySpan<Quaternion> pawTurns, Vector3 look, float looking)
    {
        var p = pose.PelvisTurn;
        _down = heading.Of(-Vector3.UnitY);
        Turn[0] = heading * Euler(p.X, p.Y, p.Z);
        At[0] = root + heading.Of(pose.Pelvis * Size);
        var s = pose.Spine;
        float breath = pose.Breath * .012f;
        Follow(Joint.Spine1, Joint.Pelvis, Euler(s.X * .30f, s.Y * .28f, s.Z * .3f));
        Follow(Joint.Spine2, Joint.Spine1, Euler(s.X * .36f - breath, s.Y * .36f, s.Z * .35f));
        Follow(Joint.Chest, Joint.Spine2, Euler(s.X * .34f + breath, s.Y * .36f, s.Z * .35f));
        // The belly fills with each breath, and hangs a little as it goes.
        Follow(Joint.Belly, Joint.Spine2, Level);
        At[(int)Joint.Belly] += Turn[(int)Joint.Spine2].Of(new Vector3(0, -.0042f, .0008f) * pose.Breath * Size) + _down * .003f * Size;
        Vector3 n = pose.Neck, h = pose.Head;
        Follow(Joint.Neck, Joint.Chest, Euler(n.X, n.Y, n.Z));
        Follow(Joint.Head, Joint.Neck, Euler(h.X, h.Y, h.Z));
        if (looking > .001f) Look(look, looking);
        Face(pose, look, looking);
        Arm(Paw.HandL, pose, paws, pawTurns);
        Arm(Paw.HandR, pose, paws, pawTurns);
        Leg(Paw.FootL, pose, paws, pawTurns);
        Leg(Paw.FootR, pose, paws, pawTurns);
    }

    /// <summary>The tail's bones: each lifts and swings a little from the one before, and lies on the floor rather than
    /// going through it. Floor is a height above the root along up.</summary>
    public void Tail(ReadOnlySpan<Vector2> tail, Vector3 root, Vector3 up, float floor)
    {
        var before = Joint.Pelvis;
        for (int i = 0; i < 6; i++)
        {
            var j = Joint.Tail1 + i;
            Follow(j, before, Quaternion.CreateFromAxisAngle(Vector3.UnitY, tail[i].Y) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -tail[i].X));
            var along = i < 5 ? kind[j + 1] - kind[j] : new Vector3(0, -.032f, .005f);
            float length = along.Length() * Size, end = Vector3.Dot(At[(int)j] + Turn[(int)j].Of(along * Size) - root, up) - floor;
            if (end < .014f * Size)
            {
                float low = Vector3.Dot(At[(int)j] - root, up) - floor;
                float now = Asin(Clamp((end - low) / length, -1)), should = Asin(Clamp((.014f * Size - low) / length, -1));
                var across = Unit(Vector3.Cross(up, Turn[(int)j].Of(along)), Vector3.UnitX);
                Turn[(int)j] = Quaternion.CreateFromAxisAngle(across, -(should - now)) * Turn[(int)j];
                // What the bend wanted is given back to the next bone, so that the tail lies along the floor.
                }
            before = j;
        }
    }

    // The head turns towards what it looks at, the neck taking a third of it. Neither goes further than a neck can.
    private void Look(Vector3 target, float share)
    {
        var chest = Turn[(int)Joint.Chest];
        var to = target - Hang(Joint.Head, Joint.Neck);
        if (to.LengthSquared() < 1e-5f) return;
        var now = Turn[(int)Joint.Head].Of(-Vector3.UnitZ);
        to = Vector3.Normalize(to);
        // Kept within a cone about the way the pose holds the head.
        float turn = Acos(Clamp(Vector3.Dot(now, to), -1)), most = 1.45f;
        if (turn < .002f) return;
        // Turning about the body's own upright keeps the head from rolling over.
        var upright = Unit(chest.Of(new(0, .75f, -.66f)) * .35f + Vector3.UnitY, Vector3.UnitY);
        float reach = Min(1, most / turn) * share;
        float yaw = Angle(now, to, upright) * reach;
        var turned = Quaternion.CreateFromAxisAngle(upright, yaw);
        var mid = turned.Of(now);
        var across = Unit(Vector3.Cross(mid, upright), Vector3.UnitX);
        float pitch = Clamp(Asin(Clamp(Vector3.Dot(to, upright), -1)) - Asin(Clamp(Vector3.Dot(mid, upright), -1)), -1.0f, 1.0f) * share;
        var all = Quaternion.CreateFromAxisAngle(across, pitch) * turned;
        Turn[(int)Joint.Neck] = Quaternion.Slerp(Level, all, .38f) * Turn[(int)Joint.Neck];
        At[(int)Joint.Head] = Hang(Joint.Head, Joint.Neck);
        Turn[(int)Joint.Head] = all * Turn[(int)Joint.Head];
    }

    private static float Angle(Vector3 a, Vector3 b, Vector3 about)
    {
        a = a.Flat(about);
        b = b.Flat(about);
        return a.LengthSquared() < 1e-6f || b.LengthSquared() < 1e-6f ? 0 : Atan2(Vector3.Dot(Vector3.Cross(a, b), about), Vector3.Dot(a, b));
    }

    private void Face(Pose pose, Vector3 look, float looking)
    {
        // Joints on the head keep the head's own size.
        void On(Joint j, Quaternion own)
        {
            At[(int)j] = At[(int)Joint.Head] + Turn[(int)Joint.Head].Of((kind[j] - kind[Joint.Head]) * Size * HeadSize);
            Turn[(int)j] = Turn[(int)Joint.Head] * own;
        }
        // A point of the head that slides over the skull: so far out to its side, up and ahead.
        void Slide(Joint j, Joint on, float side, float up, float ahead)
        {
            At[(int)j] += Turn[(int)on].Of(new Vector3(side, up, -ahead) * Size * HeadSize);
        }
        On(Joint.Jaw, Euler(-pose.Jaw * .66f, 0, 0));
        float gape = Ease(.1f, .8f, pose.Jaw), grin = pose.Grin, pout = pose.Pout;
        On(Joint.UpperLip, Euler(.10f * grin, 0, 0));
        Slide(Joint.UpperLip, Joint.Head, 0, .0058f * grin + .0015f * gape * (1 - pout) - .0030f * pout * gape, .0052f * pout - .0010f * grin);
        // The lower lip hangs on the jaw.
        At[(int)Joint.LowerLip] = At[(int)Joint.Jaw] + Turn[(int)Joint.Jaw].Of((kind[Joint.LowerLip] - kind[Joint.Jaw]) * Size * HeadSize);
        Turn[(int)Joint.LowerLip] = Turn[(int)Joint.Jaw] * Euler(-.16f * grin, 0, 0);
        Slide(Joint.LowerLip, Joint.Jaw, 0, .0036f * pout * gape - .0046f * grin, .0050f * pout);
        foreach (var corner in new[] { Joint.CornerL, Joint.CornerR })
        {
            float s = corner == Joint.CornerL ? -1 : 1;
            On(corner, Euler(-pose.Jaw * .33f, 0, 0));
            Slide(corner, Joint.Head, s * (.0022f * grin - .0020f * pout), .0016f * grin - .0030f * pose.Jaw, .0055f * pout - .0075f * grin - .0015f * pose.Jaw);
        }
        // Open, the upper lid still lies over the rim of the iris; shut, it comes four fifths of the way.
        On(Joint.UpperLids, Euler(-.15f - pose.Lids * .84f, 0, 0));
        On(Joint.LowerLids, Euler(.09f + pose.Lids * .12f, 0, 0));
        On(Joint.Brow, Level);
        Slide(Joint.Brow, Joint.Head, 0, .0050f * pose.Brow, .0010f * pose.Brow);
        foreach (var ear in new[] { Joint.EarL, Joint.EarR })
        {
            float s = ear == Joint.EarL ? -1 : 1;
            On(ear, Euler(.12f * pose.Ears, -s * (.20f + .50f * pose.Ears), 0));
            Slide(ear, Joint.Head, 0, .0022f * pose.Brow, -.0030f * pose.Ears);
        }
        foreach (var eye in new[] { Joint.EyeL, Joint.EyeR })
        {
            On(eye, Level);
            if (looking < .01f) continue;
            var to = Turn[(int)Joint.Head].Back(look - At[(int)eye]);
            to = Unit(to, -Vector3.UnitZ);
            float yaw = Clamp(Atan2(-to.X, -to.Z), -.42f, .42f), pitch = Clamp(Asin(Clamp(to.Y, -1)), -.35f, .35f);
            if (to.Z > .2f) (yaw, pitch) = (0, 0);
            Turn[(int)eye] = Turn[(int)Joint.Head] * Euler(pitch * looking, yaw * looking, 0);
        }
    }

    // Two bones from a joint to a place, bent towards a way. The turn is found from the bone and the plane it bends in.
    private void Limb(Joint upper, Joint lower, Joint end, Vector3 goal, Vector3 bend)
    {
        var from = At[(int)upper];
        float a = kind.Between(upper, lower) * Size, b = kind.Between(lower, end) * Size;
        var way = goal - from;
        float far = Clamp(way.Length(), Abs(a - b) + .004f * Size, (a + b) * .9985f);
        way = Unit(way, -Vector3.UnitY);
        bend = Unit(bend.Flat(way), Unit(Vector3.Cross(way, Vector3.UnitX), Vector3.UnitZ));
        float along = (a * a - b * b + far * far) / (2 * far), off = Sqrt(Max(0, a * a - along * along));
        var mid = from + way * along + bend * off;
        goal = from + way * far;
        At[(int)lower] = mid;
        At[(int)end] = goal;
        Vector3 a0 = kind[lower] - kind[upper], b0 = kind[end] - kind[lower], side0 = Vector3.Normalize(Vector3.Cross(a0, b0)), side = Vector3.Cross(mid - from, goal - mid);
        side = side.LengthSquared() > 1e-12f ? Vector3.Normalize(side) : Vector3.Normalize(Vector3.Cross(way, bend) * -1);
        Turn[(int)upper] = Frame(mid - from, side) * Quaternion.Conjugate(Frame(a0, side0));
        Turn[(int)lower] = Frame(goal - mid, side) * Quaternion.Conjugate(Frame(b0, side0));
    }

    private static Quaternion Frame(Vector3 along, Vector3 side)
    {
        var z = Vector3.Normalize(along);
        var x = Vector3.Normalize(side.Flat(z));
        return Basis(x, Vector3.Cross(z, x), z);
    }

    private void Arm(Paw paw, Pose pose, ReadOnlySpan<Vector3> paws, ReadOnlySpan<Quaternion> turns)
    {
        bool left = paw == Paw.HandL;
        int o = left ? 0 : Joint.CollarR - Joint.CollarL;
        float s = left ? -1 : 1;
        Joint collar = Joint.CollarL + o, arm = Joint.ArmL + o, fore = Joint.ForeL + o, hand = Joint.HandL + o;
        var chest = Turn[(int)Joint.Chest];
        var wrist = Root(paw, paws[(int)paw], turns[(int)paw]);
        Follow(collar, Joint.Chest, Level);
        // The shoulder blade slides on the ribs and goes some of the way with the hand.
        var rest = Hang(arm, collar);
        float full = (kind.Between(arm, fore) + kind.Between(fore, hand)) * Size;
        var to = wrist - rest;
        var way = chest.Back(to) / full;
        float lift = Clamp((way.Y + .92f) * .26f, 0, .42f), swing = Clamp(-way.Z * .24f, -.22f, .30f), over = Max(0, to.Length() / full - .96f);
        Turn[(int)collar] = chest * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, s * lift) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, swing);
        At[(int)collar] += Unit(to, Vector3.Zero) * Min(.030f, over * .5f) * Size;
        At[(int)arm] = Hang(arm, collar);
        // Elbows point back along the ribs; the higher the hand, the more they hang.
        float raised = Clamp(way.Y + .7f);
        var bend = chest.Of(new(s * (.16f + pose.Swivel(paw) + raised * .25f), 0, 1 - .6f * raised)) + _down * raised * 1.1f;
        Limb(arm, fore, hand, wrist, bend);
        Turn[(int)hand] = turns[(int)paw];
        // The forearm's two bones roll over each other: the skin takes half of the hand's turn along the whole of it.
        Turn[(int)fore] = Twist(Turn[(int)hand] * Quaternion.Conjugate(Turn[(int)fore]), Vector3.Normalize(wrist - At[(int)fore]), .5f) * Turn[(int)fore];
        Hand(paw, hand, pose.Curl(paw), Vector3.Distance(At[(int)hand], wrist));
    }

    /// <summary>The share of a turn that goes about one line.</summary>
    private static Quaternion Twist(Quaternion turn, Vector3 about, float share)
    {
        if (turn.W < 0) turn = -turn;
        float angle = 2 * Atan2(turn.X * about.X + turn.Y * about.Y + turn.Z * about.Z, turn.W);
        return Quaternion.CreateFromAxisAngle(about, Clamp(angle, -2.4f, 2.4f) * share);
    }

    private void Hand(Paw paw, Joint hand, float curl, float missed)
    {
        // A hand that can't reach hangs from its wrist.
        if (missed > .01f * Size)
        {
            float t = Clamp((missed / Size - .01f) * 18);
            Turn[(int)hand] = Quaternion.Slerp(Turn[(int)hand], Turn[(int)hand - 1], t * .8f);
        }
        Follow(hand + 1, hand, Euler(.02f - curl * 1.25f, 0, 0));
        Follow(hand + 2, hand + 1, Euler(-curl * 1.35f, 0, 0));
        float s = paw == Paw.HandL ? -1 : 1;
        Follow(hand + 3, hand, Euler(-curl * .55f, -s * curl * .75f, -s * curl * .5f));
    }

    private void Leg(Paw paw, Pose pose, ReadOnlySpan<Vector3> paws, ReadOnlySpan<Quaternion> turns)
    {
        bool left = paw == Paw.FootL;
        int o = left ? 0 : Joint.ThighR - Joint.ThighL;
        float s = left ? -1 : 1;
        Joint thigh = Joint.ThighL + o, shin = Joint.ShinL + o, foot = Joint.FootL + o;
        var pelvis = Turn[0];
        At[(int)thigh] = Hang(thigh, Joint.Pelvis);
        var turn = turns[(int)paw];
        var ankle = Root(paw, paws[(int)paw], turn);
        float full = (kind.Between(thigh, shin) + kind.Between(shin, foot)) * Size;
        // Pushing off, the heel comes up before the leg is quite straight.
        float over = Vector3.Distance(ankle, At[(int)thigh]) - full * .965f, heel = 0;
        if (over > 0 && pose.Contacts[(int)paw] == Contact.Ground)
        {
            heel = Clamp(over / (.075f * Size), 0, 1.15f);
            turn *= Quaternion.CreateFromAxisAngle(Vector3.UnitX, -heel);
            ankle = Root(paw, paws[(int)paw], turn);
        }
        Limb(thigh, shin, foot, ankle, pelvis.Of(new(s * (.42f + pose.Swivel(paw)), .25f, -1)));
        Turn[(int)foot] = turn;
        Toes(paw, foot, pose.Curl(paw), heel);
    }

    private void Toes(Paw paw, Joint foot, float curl, float heel)
    {
        Follow(foot + 1, foot, Euler(heel * .9f - curl * 1.2f, 0, 0));
        float s = paw == Paw.FootL ? -1 : 1;
        Follow(foot + 2, foot, Euler(-curl * .6f, -s * curl * .6f, 0));
    }

    /// <summary>What the drawing needs of a bone: three rows that take a modelled point to the world.</summary>
    public void Write(Span<float> rows)
    {
        for (int i = 0; i < N; i++)
        {
            float k = Size * (i is >= (int)Joint.Head and <= (int)Joint.EarR ? HeadSize : 1);
            var q = Turn[i];
            Vector3 x = q.Of(Vector3.UnitX) * k, y = q.Of(Vector3.UnitY) * k, z = q.Of(Vector3.UnitZ) * k, b = kind.Bind[i];
            var t = At[i] - x * b.X - y * b.Y - z * b.Z;
            var r = rows.Slice(i * 12, 12);
            (r[0], r[1], r[2], r[3]) = (x.X, y.X, z.X, t.X);
            (r[4], r[5], r[6], r[7]) = (x.Y, y.Y, z.Y, t.Y);
            (r[8], r[9], r[10], r[11]) = (x.Z, y.Z, z.Z, t.Z);
        }
    }

    /// <summary>A point of the modelled animal, carried by a bone.</summary>
    public Vector3 Carry(Joint j, Vector3 modelled) => At[(int)j] + Turn[(int)j].Of((modelled - kind[j]) * Size * (j is >= Joint.Head and <= Joint.EarR ? HeadSize : 1));
    public Vector3 Mouth => Carry(Joint.Head, new(0, .4155f, -.322f));
    public Vector3 PalmOf(Paw p) => Carry(p == Paw.HandL ? Joint.HandL : Joint.HandR, p == Paw.HandL ? Palm with { X = -Palm.X } : Palm);
}
