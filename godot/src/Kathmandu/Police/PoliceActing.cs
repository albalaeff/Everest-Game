using System;
using Everest.Core.Kathmandu.Traffic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Police;

/// <summary>How the policeman moves. <see cref="Officer"/> says which arm speaks to which street and when; this
/// makes a person of it. He looks first, then his chest turns, his hips follow and his feet step after them. An arm
/// starts at the shoulder and ends at the fingers, and it never goes from one pose to the next at an even pace.</summary>
internal sealed class PoliceActing
{
    private enum Job { Hang, Behind, Belt, Folded, Stop, Come }

    // A value that goes after another one smoothly and without overshooting.
    private struct Spring
    {
        internal float X, V;

        internal float To(float goal, float quick, float dt)
        {
            float off = X - goal, e = Exp(-quick * dt), k = V + quick * off;
            X = goal + (off + k * dt) * e;
            V = (V - quick * k * dt) * e;
            return X;
        }
    }

    private sealed class Limb(int side)
    {
        internal readonly int Side = side;
        internal Job Job = Job.Hang;
        internal ArmPose Now = Poses.Hang(side), From = Poses.Hang(side);
        /// <summary>Seconds since the job began.</summary>
        internal float Since = 9;
        internal Spring Up, Round;
    }

    private struct Foot
    {
        internal Vector2 At, From, To;
        internal float Yaw, YawFrom, YawTo, Heel, Up;
        /// <summary>From 0 to 1 while it is in the air.</summary>
        internal float Step;
        internal readonly bool Planted => Step >= 1;
    }

    private const float Apart = .105f, Outward = .19f, Stride = .34f;

    private readonly PoliceBody _body;
    private readonly Crossroad _node;
    private readonly Officer _officer;
    private readonly Random _mood;
    private readonly Limb[] _arms = [new(PoliceBody.Left), new(PoliceBody.Right)];
    private readonly Foot[] _feet = new Foot[2];
    private Spring _hips, _head, _nod, _lean, _twist, _tilt, _shift, _dip, _weight;
    private float _time, _ease = 6, _look, _lookFor, _leg = 1;
    private Way? _seen;
    private Job _restLeft = Job.Hang, _restRight = Job.Hang;
    private bool _started;

    internal PoliceActing(PoliceBody body, Crossroad node)
    {
        (_body, _node, _officer) = (body, node, node.Officer!);
        _mood = new Random(node.Index * 977 + 3);
        _time = node.Index * 7.3f;
    }

    /// <summary>The way his hips point, which the model is turned to.</summary>
    internal float Heading => _hips.X;

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * t * (10 + t * (6 * t - 15));
    }

    /// <summary>Stand at ease, feet together under him: he has just come on duty, or into sight.</summary>
    internal void Start()
    {
        _hips = new() { X = _officer.Heading };
        _head = new() { X = _officer.Heading };
        for (int i = 0; i < 2; i++)
        {
            var (at, yaw) = Home(i, _hips.X);
            _feet[i] = new() { At = at, Yaw = yaw, Step = 1 };
        }
        _started = true;
    }

    internal void Step(float dt, bool show = true)
    {
        if (!_started) Start();
        _time += dt;
        float chest = _officer.Heading;
        // Hips come after the chest. The two never part by more than a waist allows.
        _hips.To(chest, 9, dt);
        _hips.X = chest + Math.Clamp(_hips.X - chest, -.6f, .6f);
        Rest(dt);
        foreach (var limb in _arms) Move(limb, dt);
        Walk(dt);
        Gaze(dt);
        Pose(chest, dt, show);
    }

    // ---- What he does with himself when nothing is to be shown. ----

    private void Rest(float dt)
    {
        bool busy = _officer.Left.Sign != Gesture.None || _officer.Right.Sign != Gesture.None;
        _ease -= busy ? 0 : dt;
        if (busy) _ease = Math.Max(_ease, 1.6f);
        if (_ease > 0) return;
        _ease = 7 + 12 * _mood.NextSingle();
        (_restLeft, _restRight) = _mood.Next(7) switch
        {
            0 or 1 => (Job.Behind, Job.Behind),
            2 => (Job.Hang, Job.Belt),
            3 => (Job.Belt, Job.Hang),
            4 => (Job.Folded, Job.Folded),
            _ => (Job.Hang, Job.Hang)
        };
        _leg = -_leg;
    }

    // ---- Arms. ----

    private Arm Sense(int side) => side == PoliceBody.Left ? _officer.Left : _officer.Right;

    private void Move(Limb limb, float dt)
    {
        var arm = Sense(limb.Side);
        bool other = Sense(1 - limb.Side).Sign != Gesture.None;
        // Up from the moment he has nearly finished turning.
        var job = arm.Sign != Gesture.None && arm.Age > -.06f ? arm.Sign == Gesture.Stop ? Job.Stop : Job.Come
            : other || arm.Sign != Gesture.None ? Job.Hang : limb.Side == PoliceBody.Left ? _restLeft : _restRight;
        if (other && !Calls(job) && (_restLeft, _restRight) is not (Job.Hang, Job.Hang)) (_restLeft, _restRight) = (Job.Hang, Job.Hang);
        if (job != limb.Job)
        {
            (limb.From, limb.Job, limb.Since) = (limb.Now, job, 0);
            if (Calls(job) && arm.To != null) limb.Round.X = Around(limb.Side, arm.To);
        }
        limb.Since += dt;
        if (Calls(job)) limb.Round.To(Around(limb.Side, arm.To!), 14, dt);
        float round = limb.Round.X;

        ArmPose goal;
        float spent = Math.Max(0, arm.Age);
        switch (job)
        {
            case Job.Stop:
                // He leans on the air now and then, harder at somebody who still rolls.
                float creep = Creeps(arm.To!), beat = _time * Mathf.Lerp(1.9f, 5.2f, creep);
                float push = 1 - (.10f + .5f * creep) * (.5f + .5f * Cos(beat)) * Smooth(spent - .6f);
                goal = Poses.Halt(limb.Side, round, push);
                break;
            case Job.Come:
                goal = spent < Officer.Rise - .08f ? Poses.Point(limb.Side, round) : Beckon(limb, spent - Officer.Rise + .08f, round);
                break;
            default:
                goal = job switch { Job.Behind => Poses.Behind(limb.Side), Job.Belt => Poses.Belt(limb.Side), Job.Folded => Poses.Folded(limb.Side), _ => Poses.Hang(limb.Side) };
                break;
        }
        // The shoulder goes first. The elbow, the wrist and the fingers come after it, each a little later.
        bool up = Calls(job);
        float t = limb.Since, slow = up ? 1 : 1.75f;
        float shoulder = Smooth(t / (.40f * slow)), elbow = Smooth((t - .04f) / (.42f * slow)), wrist = Smooth((t - .13f * slow) / (.32f * slow)), fingers = Smooth((t - .10f) / (.30f * slow));
        // On its way the elbow bends: a hand goes up close to the body and is pushed out from there.
        float bend = Sin(PI * Smooth(t / (.50f * slow))) * (job == Job.Stop ? .95f : up ? .45f : .28f);
        limb.Now = new()
        {
            Upper = limb.From.Upper.Slerp(goal.Upper, shoulder).Normalized(),
            Elbow = Math.Clamp(Mathf.Lerp(limb.From.Elbow, goal.Elbow, elbow) + bend, .02f, 2.45f),
            Turn = Mathf.Lerp(limb.From.Turn, goal.Turn, elbow),
            Back = Mathf.Lerp(limb.From.Back, goal.Back, wrist),
            Side = Mathf.Lerp(limb.From.Side, goal.Side, wrist),
            Curl = Mathf.Lerp(limb.From.Curl, goal.Curl, fingers),
            First = Mathf.Lerp(limb.From.First, goal.First, fingers),
            Spread = Mathf.Lerp(limb.From.Spread, goal.Spread, fingers),
            Thumb = Mathf.Lerp(limb.From.Thumb, goal.Thumb, fingers)
        };
        limb.Up.To(up ? 1 : 0, 8, dt);
    }

    private static bool Calls(Job job) => job is Job.Stop or Job.Come;

    // Round him from straight ahead towards the arm's own side. His chest takes over what the shoulder can't do.
    private float Around(int side, Way way) => Math.Clamp((side == PoliceBody.Left ? 1 : -1) * (_officer.Off(way, _officer.Heading) - _twist.X), -.38f, 1.62f);

    // One beckoning after another, no two the same: quick up and over, slower out again.
    private static ArmPose Beckon(Limb limb, float t, float round)
    {
        static float Over(float at)
        {
            if (at < 0) return 0;
            int nth = (int)(at / Officer.Beat);
            float k = at / Officer.Beat - nth, tall = 1 - .13f * (nth * .618034f % 1);
            return tall * (k < .40f ? Smooth(k / .40f) : k < .48f ? 1 : 1 - Smooth((k - .48f) / .50f));
        }
        return Poses.Come(limb.Side, round, Over(t), Over(t - .10f), Over(t - .13f));
    }

    // Somebody in that street has seen the palm and still rolls on: 0 to 1.
    private static float Creeps(Way way)
    {
        float most = 0;
        foreach (var v in way.Riders)
            if (!v.Crossing && v.Pass == null && way.End - v.S < 16) most = Math.Max(most, v.Speed);
        return Math.Clamp((most - .8f) / 4, 0, 1);
    }

    // ---- Legs. ----

    private static (Vector2 At, float Yaw) Home(int side, float heading)
    {
        int s = side == PoliceBody.Left ? 1 : -1;
        return (new Vector2(Cos(heading), -Sin(heading)) * (s * Apart), heading + s * Outward);
    }

    private void Walk(float dt)
    {
        float goal = _officer.Goal;
        for (int i = 0; i < 2; i++)
        {
            ref var foot = ref _feet[i];
            if (foot.Planted) continue;
            foot.Step = Math.Min(1, foot.Step + dt / Stride);
            float t = Smooth(foot.Step);
            foot.At = foot.From.Lerp(foot.To, t);
            foot.Yaw = Mathf.Lerp(foot.YawFrom, foot.YawTo, t);
            foot.Up = .052f * Sin(PI * t);
            // Heel first off the ground, and flat again as it comes down.
            foot.Heel = .42f * Sin(PI * Math.Min(1, foot.Step * 1.35f)) * (1 - foot.Step);
        }
        if (!_feet[0].Planted || !_feet[1].Planted) return;
        // The foot that is farther behind, inside first.
        int next = -1;
        float worst = .16f;
        for (int i = 0; i < 2; i++)
        {
            var (at, yaw) = Home(i, _hips.X);
            float off = Abs(yaw - _feet[i].Yaw) + _feet[i].At.DistanceTo(at) * 2.2f;
            // Near his goal he tidies up, on the way there he waits until it is worth a step.
            if (off < (Abs(goal - _hips.X) > .25f ? .42f : .16f) || off < worst) continue;
            (next, worst) = (i, off);
        }
        if (next < 0) return;
        ref var step = ref _feet[next];
        // As far as he will have turned when it lands, and a little beyond.
        float ahead = _hips.X + Math.Clamp(goal - _hips.X, -.95f, .95f);
        var (to, turned) = Home(next, ahead);
        (step.From, step.To, step.YawFrom, step.YawTo, step.Step) = (step.At, to, step.Yaw, turned, 0);
    }

    // ---- Eyes. ----

    private void Gaze(float dt)
    {
        _lookFor -= dt;
        // A sign is looked along, from just before the arm goes up.
        Arm? speaks = null;
        foreach (var arm in new[] { _officer.Left, _officer.Right })
            if (arm.Sign != Gesture.None && arm.Age is > -.5f and < 1.5f && (speaks == null || arm.Age < speaks.Age)) speaks = arm;
        if (speaks != null)
        {
            if (_seen != speaks.To) (_seen, _lookFor) = (speaks.To, .5f);
        }
        else if (_lookFor <= 0)
        {
            // Whoever he holds, his stream, and the rest of the junction in turn.
            _lookFor = 1.1f + 2.4f * _mood.NextSingle();
            var ways = _node.In;
            _seen = null;
            for (int i = 0; i < 6 && _seen == null; i++)
            {
                var way = ways[_mood.Next(ways.Count)];
                if (Abs(_officer.Off(way, _officer.Heading)) < 1.7f && way.Riders.Exists(v => !v.Crossing && way.End - v.S < 40)) _seen = way;
            }
            _look = _officer.Heading + .5f * (_mood.NextSingle() - .5f);
        }
        if (_seen != null) _look = _officer.Heading + _officer.Off(_seen, _officer.Heading);
        float chest = _officer.Heading + _twist.X, off = Math.Clamp(Mathf.AngleDifference(chest, _look), -1.25f, 1.25f);
        _head.X = chest + Math.Clamp(_head.X - chest, -1.35f, 1.35f);
        _head.To(chest + off, 8.5f, dt);
        _nod.To(_seen == null ? .12f : .05f, 5, dt);
    }

    // ---- All of it together. ----

    private void Pose(float chest, float dt, bool show)
    {
        var (left, right) = (_arms[0], _arms[1]);
        float turn = 0, tilt = 0, lean = .025f;
        foreach (var limb in _arms)
        {
            int s = limb.Side == PoliceBody.Left ? 1 : -1;
            float up = limb.Up.X, round = limb.Round.X;
            // A shoulder goes with its arm, ahead or back, and the trunk leans a little against it.
            turn -= s * up * .13f * Cos(round);
            if (Calls(limb.Job)) turn += s * up * Math.Max(0, Around(limb.Side, Sense(limb.Side).To!) - 1.35f) * .7f;
            tilt -= s * up * .05f * Sin(Math.Max(0, round));
            lean += up * (limb.Job == Job.Stop ? .035f : .01f) * Cos(round);
        }
        bool walks = !_feet[0].Planted || !_feet[1].Planted, idle = left.Up.X + right.Up.X < .1f && !walks;
        float breath = Sin(_time * 1.55f), sway = Sin(_time * .53f) + .6f * Sin(_time * .87f + 1);
        _twist.To(turn, 7, dt);
        _tilt.To(tilt, 6, dt);
        _lean.To(lean, 6, dt);
        // His weight is over the foot that stands. At ease it goes from one leg to the other.
        _weight.To(idle ? _leg * .8f : _leg * .15f, 2.2f, dt);
        _shift.To(walks ? _feet[0].Planted ? .030f : -.030f : .026f * _weight.X, walks ? 14 : 5, dt);
        _dip.To(walks ? -.010f : -.0035f, 11, dt);

        if (!show) return;
        float hips = _hips.X;
        var middle = (_feet[0].At + _feet[1].At) / 2;
        var turned = new Basis(Vector3.Up, -hips);
        var at = turned * new Vector3(middle.X, 0, middle.Y);
        _body.Begin(new(at.X + _shift.X + .003f * sway, _dip.X, at.Z + .004f * Sin(_time * .7f)), 0, -.045f * _weight.X * (idle ? 1 : .3f));
        _body.Trunk(_lean.X + .006f * breath, chest - hips + _twist.X, _tilt.X + .05f * _weight.X * (idle ? 1 : .3f));
        _body.Look(_head.X - chest - _twist.X, _nod.X - _lean.X + .004f * breath, .03f * Sin(_time * .31f) - .5f * _tilt.X);
        for (int i = 0; i < 2; i++)
        {
            var place = turned * new Vector3(_feet[i].At.X, 0, _feet[i].At.Y);
            _body.Stand(i, place with { Y = _feet[i].Up }, _feet[i].Yaw - hips, _feet[i].Heel);
        }
        // The arms are aimed in the frame of his chest.
        var frame = new Quaternion(Vector3.Up, chest - hips + _twist.X);
        foreach (var limb in _arms)
        {
            var pose = limb.Now;
            bool loose = !Calls(limb.Job);
            pose.Upper = frame * new Quaternion(Vector3.Right, loose ? .012f * breath : 0) * pose.Upper;
            _body.Reach(limb.Side, pose);
        }
        _body.Show();
    }
}
