using System;
using System.Linq;
using Everest.Core.Kathmandu.Crowds;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What a figure does with itself on top of a gesture, in its own space: x to its left, z ahead.</summary>
internal struct Poise
{
    /// <summary>How far the hips are from where the gesture has them, and how far the back leans: ahead, and to the left.</summary>
    internal Vector3 Hips;
    internal Vector2 Lean;
    /// <summary>The shoulders against the feet, to the left.</summary>
    internal float Twist;
    /// <summary>Where the face looks from the way the feet point, to the left and up, and how much of it is this rather than the gesture's own.</summary>
    internal float Look, Up, Heed;
    /// <summary>The elbows drawn in, and a forearm put up before the chest: on the left, on the right.</summary>
    internal Vector2 Tuck, Guard;
    /// <summary>Arms thrown a little out to keep the balance.</summary>
    internal float Flail;
}

// A gesture taken from the stage and carried on by hand: people close by turn a shoulder, look round, lean over and put
// their feet where the ground is, all in the same frame.
internal sealed partial class Acting
{
    private Quaternion[] _turns = [];
    private Vector3[] _links = [];
    private Vector3 _root;

    /// <summary>The pose between two rows of the stage.</summary>
    internal void Recall(Moves moves, int a, int b, float t)
    {
        int n = _r.Count;
        Joint();
        for (int i = 0; i < n; i++) _turns[i] = Between(moves.Turns[a * n + i], moves.Turns[b * n + i], t);
        _root = moves.Roots[a].Lerp(moves.Roots[b], t);
    }

    private void Joint()
    {
        int n = _r.Count;
        if (_links.Length > 0) return;
        (_turns, _links) = (new Quaternion[n], new Vector3[n]);
        for (int i = 0; i < n; i++) if (_r.Parent[i] is >= 0 and var up) _links[i] = _r.Stand[up].Basis.Transposed() * (_r.Stand[i].Origin - _r.Stand[up].Origin);
    }

    /// <summary>How somebody stands still who walks like this: the legs as in standing, everything above them as on the way.</summary>
    internal Transform3D[] Still(System.Collections.Generic.List<Transform3D[]> rows, (int From, int Count) gait, (int From, int Count) stand)
    {
        Joint();
        for (int i = 0; i < _turns.Length; i++)
        {
            var first = rows[gait.From][i].Basis.GetRotationQuaternion();
            var sum = first;
            for (int f = 1; f < gait.Count; f++)
            {
                var turn = rows[gait.From + f][i].Basis.GetRotationQuaternion();
                sum += turn.Dot(first) < 0 ? -turn : turn;
            }
            _turns[i] = sum.Normalized();
        }
        foreach (var leg in _r.Legs) foreach (int b in _r.Below[leg.Upper]) _turns[b] = rows[stand.From][b].Basis.GetRotationQuaternion();
        _root = rows[stand.From][0].Origin;
        Raise();
        return [.. _g];
    }

    /// <summary>Some way over to another pose, bone by bone, so that no limb gets shorter on the way.</summary>
    internal void Toward(Moves moves, int row, float weight)
    {
        int n = _r.Count;
        for (int i = 0; i < n; i++) _turns[i] = Between(_turns[i], moves.Turns[row * n + i], weight);
        _root = _root.Lerp(moves.Roots[row], weight);
    }

    internal void Toward(Quaternion[] turns, Vector3 root, float weight)
    {
        for (int i = 0; i < turns.Length; i++) _turns[i] = Between(_turns[i], turns[i], weight);
        _root = _root.Lerp(root, weight);
    }

    internal void Keep(ref Quaternion[] turns, out Vector3 root)
    {
        if (turns.Length != _turns.Length) turns = new Quaternion[_turns.Length];
        _turns.CopyTo(turns, 0);
        root = _root;
    }

    private static Quaternion Between(Quaternion a, Quaternion b, float t)
    {
        if (a.Dot(b) < 0) b = -b;
        return new Quaternion(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t, a.W + (b.W - a.W) * t).Normalized();
    }

    /// <summary>From how the bones are turned to where they are.</summary>
    internal void Raise()
    {
        for (int i = 0; i < _turns.Length; i++)
        {
            var turn = new Basis(_turns[i]);
            _g[i] = _r.Parent[i] is >= 0 and var up ? new(turn, _g[up].Origin + _g[up].Basis * _links[i]) : new(turn, _root);
        }
    }

    /// <summary>Where the gesture has a shoe: the ball of the foot on the ground's plan, which way it points, and how high its lowest edge is.</summary>
    internal (Vector2 Spot, float Toe, float High) Shoe(int side)
    {
        var foot = _g[_r.Legs[side].End];
        var ball = foot * Ball(side);
        var toe = foot.Basis.Y;
        return (new(ball.X, ball.Z), Atan2(toe.X, toe.Z), Min(ball.Y, (foot * Heel(side)).Y));
    }

    /// <summary>Which shoes carry weight in each row. In a walk that is while they go back under the body as fast as the ground does.</summary>
    internal bool[] Stands(System.Collections.Generic.List<Transform3D[]> rows, Moves moves)
    {
        var stands = new bool[rows.Count * 2];
        Array.Fill(stands, true);
        foreach (var (clip, (from, count)) in moves.Rows)
        {
            if (!Gait(clip)) continue;
            for (int s = 0; s < 2; s++)
            {
                (float Z, float Low) At(int f)
                {
                    var foot = rows[from + Mathf.PosMod(f, count)][_r.Legs[s].End];
                    Vector3 ball = foot * Ball(s), heel = foot * Heel(s);
                    return (ball.Z, Min(ball.Y, heel.Y));
                }
                float back = 0;
                for (int f = 0; f < count; f++) back = Min(back, At(f + 1).Z - At(f - 1).Z);
                for (int f = 0; f < count; f++) stands[(from + f) * 2 + s] = At(f + 1).Z - At(f - 1).Z < back * .35f && At(f).Low < .045f;
                stands[(from + count) * 2 + s] = stands[from * 2 + s];
            }
        }
        return stands;
    }

    // Under the ankle the sole is as far down as the standing figure's own.
    private Vector3 Ball(int side) => V(_r.Stand[_r.Legs[side].End].Origin.Y, .12f, 0);
    private Vector3 Heel(int side) => V(_r.Stand[_r.Legs[side].End].Origin.Y, -.06f, 0);

    /// <summary>Everything above the feet.</summary>
    internal void Bear(in Poise p)
    {
        float before = Facing();
        if (p.Hips != default) Shift(p.Hips);
        // The hips follow the shoulders a third of the way over planted feet.
        if (p.Twist != 0) Turn(_r.Pelvis, 0, p.Twist * .32f, 0);
        if (p.Twist != 0 || p.Lean != default)
        {
            Turn(_r.Spine1, p.Lean.X * .5f, p.Twist * .3f, -p.Lean.Y * .5f);
            Turn(_r.Spine2, p.Lean.X * .5f, p.Twist * .38f, -p.Lean.Y * .5f);
        }
        // The face stays with what it looks at, however the shoulders turn under it.
        float want = Mathf.LerpAngle(before, p.Look, p.Heed), now = Facing();
        float turn = Math.Clamp(Mathf.AngleDifference(now, want), -1.25f, 1.25f), nod = -p.Up * p.Heed - p.Lean.X * .6f;
        if (Abs(turn) > .002f || Abs(nod) > .002f)
        {
            // The collarbones hang from the neck in these figures. Looking round leaves them where they are.
            var by = new Basis(Basis.FromEuler(new(nod * .4f, turn * .42f, 0)).GetRotationQuaternion());
            var pivot = _g[_r.Neck].Origin;
            foreach (int b in Throat) _g[b] = new(by * _g[b].Basis, pivot + by * (_g[b].Origin - pivot));
            Turn(_r.Crown, nod * .6f, turn * .58f, 0);
        }
        for (int s = 0; s < 2; s++)
        {
            float tuck = s == 0 ? p.Tuck.X : p.Tuck.Y, guard = s == 0 ? p.Guard.X : p.Guard.Y;
            if (p.Flail > .01f) Turn(_r.Arms[s].Upper, 0, 0, (s == 0 ? 1 : -1) * .32f * p.Flail);
            // A little of it only holds the arm close: the hand comes in where it gets tight.
            if (tuck > .4f) Draw(s, Mathf.SmoothStep(.4f, 1, tuck));
            if (guard > .01f) Ward(s, guard);
        }
    }

    private int[]? _throat;
    private int[] Throat => _throat ??= [.. _r.Below[_r.Neck].Except(_r.Below[_r.Collar[0]]).Except(_r.Below[_r.Collar[1]])];

    // Which way the face points on the plan.
    private float Facing()
    {
        var by = _g[_r.Crown].Basis * _r.Stand[_r.Crown].Basis.Transposed();
        return Atan2(by.Z.X, by.Z.Z);
    }

    // Where things are on the chest: x to its left, y up from the hips' joints, z out of the breastbone.
    private Vector3 Chest(float x, float y, float z)
    {
        var turn = _g[_r.Spine2].Basis * _r.Stand[_r.Spine2].Basis.Transposed();
        var yaw = new Basis(Vector3.Up, Atan2(turn.Z.X, turn.Z.Z));
        return _g[_r.Spine2].Origin + yaw * V(x, y * _size, z) - Up * (_r.Stand[_r.Spine2].Origin.Y - _r.Stand[_r.Legs[0].Upper].Origin.Y);
    }

    // Which way the shoulders face, on the plan.
    private Basis Square()
    {
        var turn = _g[_r.Spine2].Basis * _r.Stand[_r.Spine2].Basis.Transposed();
        return new(Vector3.Up, Atan2(turn.Z.X, turn.Z.Z));
    }

    // An arm drawn in: the elbow at the ribs, the hand close to the thigh or before the hip bone.
    private void Draw(int side, float weight)
    {
        int s = side == 0 ? 1 : -1;
        var hand = _g[_r.Arms[side].End] * Within;
        // A hand that is up and busy only comes a little nearer.
        float free = 1 - Mathf.SmoothStep(.12f, .4f, hand.Y - Chest(0, .1f, 0).Y);
        var at = Chest(s * .1f, .075f, .145f);
        Bring(side, at, Script.Grip(Square() * V(-s * .55f, -.35f, .4f), Square() * V(-s * .5f, 0, -.8f)), .4f, weight * (.35f + .6f * free), Square() * V(0, -.26f, -.07f));
    }

    /// <summary>An arm kept within the width of the body: the hand comes in, and the elbow swings down and back to the ribs. A
    /// hand that is <paramref name="held"/> stays at what it holds.</summary>
    internal void Narrow(int side, float limit, float weight, bool held)
    {
        if (weight < .01f) return;
        var (upper, lower, end) = _r.Arms[side];
        var hand = _g[end];
        var outward = Square() * V(side == 0 ? 1 : -1, 0, 0);
        Vector3 start = _g[upper].Origin, elbow = _g[lower].Origin, wrist = hand.Origin;
        float a = start.DistanceTo(elbow), b = elbow.DistanceTo(wrist);
        if (!held) wrist -= outward * (Max(0, wrist.Dot(outward) - limit) * weight);
        limit = Mathf.Lerp(Max(limit, elbow.Dot(outward)), limit, weight);
        Crook(side, wrist, Crowds.Elbow.Within(start, wrist, a, b, elbow - start, outward, limit));
        Set(end, new(hand.Basis, _g[end].Origin));
    }

    // A forearm between oneself and whoever comes too near.
    private void Ward(int side, float weight)
    {
        int s = side == 0 ? 1 : -1;
        Bring(side, Chest(s * .05f, .38f, .22f), Script.Grip(Square() * V(-s * .8f, .35f, .2f), Square() * V(0, 0, 1)), .35f, weight * .92f, Square() * V(s * .07f, -.26f, .05f));
    }

    // One arm brought to where its palm is at a place, the elbow about there from the shoulder. With less weight every joint
    // goes only so much of the way.
    private void Bring(int side, Vector3 palm, Basis grip, float curl, float weight, Vector3 elbow)
    {
        var (upper, lower, end) = _r.Arms[side];
        int collar = _r.Collar[side];
        Span<Quaternion> was = [Turned(collar), Turned(upper), Turned(lower), Turned(end)];
        Crook(side, palm - grip * Within, elbow);
        Set(end, new(grip, _g[end].Origin));
        Span<int> joints = [collar, upper, lower, end];
        Span<Quaternion> now = [Turned(collar), Turned(upper), Turned(lower), Turned(end)];
        for (int i = 0; i < 4; i++) Set(joints[i], new(new Basis(was[i].Slerp(now[i], weight)), _g[joints[i]].Origin));
        for (int i = 0; i < 10; i++)
        {
            int finger = _r.Fingers[side][i];
            if (finger > 0) Turn(finger, new Quaternion(_g[end].Basis.Z.Normalized(), curl * weight * (i < 2 ? .3f : .6f)));
        }

        Quaternion Turned(int bone) => _g[bone].Basis.GetRotationQuaternion();
    }

    // The wrist at a place, the elbow out that way from the shoulder.
    private void Crook(int side, Vector3 wrist, Vector3 elbow)
    {
        var (upper, lower, end) = _r.Arms[side];
        var start = _g[upper].Origin;
        float a = start.DistanceTo(_g[lower].Origin), b = _g[lower].Origin.DistanceTo(_g[end].Origin);
        var way = start.DirectionTo(wrist);
        float d = Math.Clamp(start.DistanceTo(wrist), Abs(a - b) + .01f, a + b - .002f), along = (a * a + d * d - b * b) / (2 * d);
        var pole = elbow.Slide(way);
        pole = pole.LengthSquared() > 1e-6f ? pole.Normalized() : Down.Slide(way).Normalized();
        var bend = way * along + pole * Sqrt(Max(0, a * a - along * along));
        var normal = way.Cross(pole).Normalized();
        Basis Frame(Vector3 v) => new(v, normal.Cross(v), normal);
        Set(upper, new(Frame(bend.Normalized()), start));
        Set(lower, new(Frame((way * d - bend).Normalized()), _g[lower].Origin));
    }

    /// <summary>An arm lies on what its owner wears and not in it: gestures are made for a build of figure, not for a down jacket.
    /// As far as it is drawn in (<paramref name="close"/>) it goes no further out for that than <paramref name="limit"/>.</summary>
    internal void Lay(int side, Bulk bulk, float weight, float limit, float close)
    {
        var (upper, lower, end) = _r.Arms[side];
        int hips = _r.Pelvis, chest = _r.Spine2;
        Transform3D low = _r.Bind[hips] * _g[hips].AffineInverse(), high = _r.Bind[chest] * _g[chest].AffineInverse();
        float from = _r.Bind[hips].Origin.Y, over = _r.Bind[chest].Origin.Y - from;
        Transform3D hand = _g[end];
        Vector3 start = _g[upper].Origin, elbow = _g[lower].Origin, wrist = hand.Origin, palm = hand.Basis * V(.09f, .01f, 0);
        Vector3 bend = elbow, reach = wrist;
        for (int pass = 0; pass < 4; pass++)
        {
            for (int i = 0; i <= 4; i++)
            {
                float t = i / 4f;
                var by = Out(bend.Lerp(reach, t), bulk.Sleeve[i] * .85f) / (t * t + (1 - t) * (1 - t));
                bend += by * (1 - t);
                reach += by * t;
            }
            reach += Out(reach + palm, .022f);
            // The elbow stays an upper arm's length away.
            bend = start + (bend - start).Normalized() * start.DistanceTo(elbow);
        }
        reach = wrist.Lerp(reach, weight);
        bend = elbow.Lerp(bend, weight) - start;
        // Pressed against somebody, it is rather the cloth that gives.
        if (close > .01f)
        {
            var outward = Square() * V(side == 0 ? 1 : -1, 0, 0);
            reach -= outward * (Max(0, reach.Dot(outward) - Max(limit, wrist.Dot(outward))) * close);
            float most = Max(limit, elbow.Dot(outward));
            bend = Crowds.Elbow.Within(start, reach, start.DistanceTo(elbow), elbow.DistanceTo(wrist), bend, outward, Mathf.Lerp(Max(most, (start + bend).Dot(outward)), most, close));
        }
        if (reach.DistanceSquaredTo(wrist) + (start + bend).DistanceSquaredTo(elbow) < 1e-6f) return;
        Crook(side, reach, bend);
        Set(end, new(hand.Basis, _g[end].Origin));

        // The clothes are known in the pose they were cut in. The back takes them along between the hips and the chest.
        Vector3 Out(Vector3 at, float thick)
        {
            Vector3 a = low * at, b = high * at;
            float t = Mathf.SmoothStep(0, 1, ((a.Y + b.Y) / 2 - from) / over);
            var way = bulk.Out(a.Lerp(b, t), thick);
            return way == default ? way : (low.Basis.Transposed() * way).Lerp(high.Basis.Transposed() * way, t);
        }
    }

    /// <summary>No elbow and no hand goes into somebody who comes past: they push it aside. A hand that is
    /// <paramref name="held"/> stays at what it holds. The other body is in the figure's own space.</summary>
    internal void Yield(int side, in Body other, bool held, ref Crowds.Aside elbowed, ref Crowds.Aside handed, float dt)
    {
        var (upper, lower, end) = _r.Arms[side];
        Transform3D hand = _g[end];
        Vector3 start = _g[upper].Origin, elbow = elbowed.Go(Out(_g[lower].Origin, .05f, other), dt), wrist = handed.Go(held ? default : Out(hand * V(.05f, 0, 0), .04f, other), dt);
        if (elbow == default && wrist == default) return;
        // A straight arm that is pushed gives at the elbow, backwards and out.
        float push = Min(1, (elbow.Length() + wrist.Length()) / .06f);
        Crook(side, hand.Origin + wrist, _g[lower].Origin + elbow - start + Square() * V(side == 0 ? .05f : -.05f, 0, -.09f) * push);
        Set(end, new(hand.Basis, _g[end].Origin));

        static Vector3 Out(Vector3 at, float thick, in Body other)
        {
            var (gap, away, _) = new Body(new(at.X, at.Z), 0, new(0, thick)).From(other);
            return gap < 0 ? V(away.X, 0, away.Y) * -gap : default;
        }
    }

    /// <summary>Put the shoes where they stand: moved on the plan and turned from where the gesture has them, on ground of
    /// their own height. The hips come down as far as the legs need, and the knees bend as they did.</summary>
    internal float Plant(ReadOnlySpan<Vector2> shift, ReadOnlySpan<float> turn, ReadOnlySpan<float> up, float sink)
    {
        Span<Transform3D> feet = stackalloc Transform3D[2];
        float drop = 0;
        for (int s = 0; s < 2; s++)
        {
            var foot = _g[_r.Legs[s].End];
            if (Abs(turn[s]) > .001f)
            {
                var ball = foot * Ball(s);
                var by = new Basis(Vector3.Up, turn[s]);
                foot = new(by * foot.Basis, ball + by * (foot.Origin - ball));
            }
            foot.Origin += V(shift[s].X, up[s], shift[s].Y);
            feet[s] = foot;
            var hip = _g[_r.Legs[s].Upper].Origin;
            float leg = Length(s) - .006f, flat = V(foot.Origin.X - hip.X, 0, foot.Origin.Z - hip.Z).Length();
            float high = hip.Y - foot.Origin.Y, most = Sqrt(Max(.01f, leg * leg - Min(flat, leg) * Min(flat, leg)));
            drop = Max(drop, high - most);
        }
        sink = Max(sink, drop);
        if (sink > 0) Shift(Down * sink);
        for (int s = 0; s < 2; s++) Step(s, feet[s]);
        return drop;
    }

    private float Length(int side)
    {
        var (upper, lower, end) = _r.Legs[side];
        return _r.Stand[upper].Origin.DistanceTo(_r.Stand[lower].Origin) + _r.Stand[lower].Origin.DistanceTo(_r.Stand[end].Origin);
    }

    // One leg to a new place for its foot, the knee bending in the plane it bends in now.
    private void Step(int side, Transform3D foot)
    {
        var (upper, lower, end) = _r.Legs[side];
        var (hip, knee, ankle) = (_g[upper].Origin, _g[lower].Origin, _g[end].Origin);
        float a = hip.DistanceTo(knee), b = knee.DistanceTo(ankle), d = Math.Clamp(hip.DistanceTo(foot.Origin), Abs(a - b) + .02f, a + b - .002f);
        var way = hip.DirectionTo(foot.Origin);
        // Knees go the way the toes and the hips point.
        var pole = (foot.Basis.Y with { Y = 0 }).Normalized() * .6f + (knee - (hip + ankle) / 2) * 4;
        pole = pole.Slide(way);
        pole = pole.LengthSquared() > 1e-5f ? pole.Normalized() : Fore.Slide(way).Normalized();
        float along = (a * a + d * d - b * b) / (2 * d);
        var bend = hip + way * along + pole * Sqrt(Max(0, a * a - along * along));
        Turn(upper, Arc(hip.DirectionTo(knee), hip.DirectionTo(bend)));
        Turn(lower, Arc(_g[lower].Origin.DirectionTo(_g[end].Origin), _g[lower].Origin.DirectionTo(hip + way * d)));
        Set(end, new(foot.Basis, _g[end].Origin));
    }

    /// <summary>A knee gives where somebody else's legs come past it: as far as the leg is bent it swings out of their way. The
    /// legs are in the figure's own space.</summary>
    internal void Knee(int side, ReadOnlySpan<Vector3> legs, ref Crowds.Aside kneed, float dt)
    {
        var (upper, lower, end) = _r.Legs[side];
        Vector3 hip = _g[upper].Origin, knee = _g[lower].Origin;
        var foot = _g[end];
        var by = kneed.Go(Crowds.Elbow.Out(hip, knee, foot.Origin, legs), dt);
        if (by == default) return;
        Vector3 way = hip.DirectionTo(foot.Origin), out_ = (knee - hip).Slide(way), to = (knee + by - hip).Slide(way);
        if (out_.LengthSquared() < 1e-5f || to.LengthSquared() < 1e-5f) return;
        var bend = hip + (knee - hip).Project(way) + to.Normalized() * out_.Length();
        Turn(upper, Arc(hip.DirectionTo(knee), hip.DirectionTo(bend)));
        Turn(lower, Arc(_g[lower].Origin.DirectionTo(_g[end].Origin), _g[lower].Origin.DirectionTo(foot.Origin)));
        Set(end, new(foot.Basis, _g[end].Origin));
    }

    private static Quaternion Arc(Vector3 a, Vector3 b) => a.Dot(b) > .999999f ? Quaternion.Identity : new Quaternion(a, b);

    /// <summary>Leave a hand where the gesture had it, although the shoulder has moved.</summary>
    internal void Rest(int side, Transform3D palm) => Reach(side, palm.Origin, palm.Basis.Orthonormalized(), 0);

    internal Transform3D Palm(int side) => Palm(_g, side);

    internal Vector3 ChestAnchor => _g[_r.Spine2].Origin;
    internal Vector3 HipAnchor => _g[_r.Pelvis].Origin;
    internal Transform3D Skull => _g[_r.Crown];

    /// <summary>Both hands go on holding what is on the head, which has moved since it was at <paramref name="skull"/> and they at <paramref name="palms"/>.</summary>
    internal void Clutch(Transform3D skull, ReadOnlySpan<Transform3D> palms)
    {
        var by = Skull * skull.AffineInverse();
        for (int s = 0; s < 2; s++)
        {
            var (upper, lower, end) = _r.Arms[s];
            var palm = by * palms[s];
            var grip = palm.Basis.Orthonormalized();
            Crook(s, palm.Origin - grip * Within, _g[lower].Origin - _g[upper].Origin);
            Set(end, new(grip, _g[end].Origin));
        }
    }

    /// <summary>The joints of the pose as it is now, in the figure's own space, for looking closely: hips, chest, neck and head, then
    /// for the left side and the right one shoulder, elbow, wrist, hip, knee, ankle and the ball of the foot.</summary>
    internal Vector3[] Joints()
    {
        var all = new Vector3[18];
        (all[0], all[1], all[2], all[3]) = (_g[_r.Pelvis].Origin, _g[_r.Spine2].Origin, _g[_r.Neck].Origin, _g[_r.Crown].Origin);
        for (int s = 0; s < 2; s++)
        {
            var (arm, leg) = (_r.Arms[s], _r.Legs[s]);
            int o = 4 + s * 7;
            (all[o], all[o + 1], all[o + 2]) = (_g[arm.Upper].Origin, _g[arm.Lower].Origin, _g[arm.End].Origin);
            (all[o + 3], all[o + 4], all[o + 5], all[o + 6]) = (_g[leg.Upper].Origin, _g[leg.Lower].Origin, _g[leg.End].Origin, _g[leg.End] * Ball(s));
        }
        return all;
    }

    /// <summary>The pose as the shader reads it: three texels a bone.</summary>
    internal void Write(Span<float> into)
    {
        if (_back.Length == 0)
        {
            _back = new Transform3D[_r.Count];
            for (int b = 0; b < _r.Count; b++) _back[b] = _r.Bind[b].AffineInverse();
        }
        for (int b = 0; b < _r.Count; b++)
        {
            var m = _g[b] * _back[b];
            int o = b * 12;
            for (int k = 0; k < 3; k++)
            {
                into[o++] = m.Basis.X[k];
                into[o++] = m.Basis.Y[k];
                into[o++] = m.Basis.Z[k];
                into[o++] = m.Origin[k];
            }
        }
    }

    private Transform3D[] _back = [];
}
