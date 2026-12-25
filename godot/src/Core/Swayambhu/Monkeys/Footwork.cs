using System;
using System.Numerics;
using static System.MathF;
using static Everest.Core.Swayambhu.Monkeys.Turns;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>What a monkey can stand on.</summary>
public interface IFooting
{
    /// <summary>Looks along the body's own down from so far above a place to so far below it. Returns the surface met there.</summary>
    bool Find(Vector3 near, Vector3 up, float above, float below, out Vector3 at, out Vector3 normal);
}

/// <summary>Where the two hands and the two feet are. One that carries weight stays where it is in the world until it is
/// lifted; one that is lifted goes in an arc to where it will be needed next.</summary>
public sealed class Footwork(float size)
{
    private struct Limb
    {
        internal Vector3 At, From, Goal, Normal, Asked, Drag;
        internal Quaternion Turn, FromTurn, GoalTurn, DragTurn;
        internal float Way, Long, Rise;
        internal bool Air, Known, Loose, Shifting;
    }

    private readonly Limb[] _limbs = new Limb[4];
    private float _phase;
    private readonly float[] _offsets = [.12f, .62f, .5f, 0];
    public readonly Vector3[] At = new Vector3[4];
    public readonly Quaternion[] Turn = new Quaternion[4];
    /// <summary>Set for a paw that holds something in the world.</summary>
    public readonly (Vector3 At, Quaternion Turn)?[] Held = new (Vector3, Quaternion)?[4];

    /// <summary>A stride's number, for the body to move with.</summary>
    public float Phase => _phase;
    public bool InAir(Paw p) => _limbs[(int)p].Air;
    /// <summary>A hand or foot has just come down: which, and where.</summary>
    public Action<Paw, Vector3>? Landed;

    /// <summary>Strides a second and the share of one a foot stands, at a speed for a grown male.</summary>
    public static (float Rate, float Duty) Gait(float v) => (Table(v, 0), Table(v, 1));

    private static readonly float[,] Rates = { { 0, .55f, .74f }, { .3f, .85f, .69f }, { .7f, 1.22f, .62f }, { 1.2f, 1.62f, .54f }, { 2, 2.05f, .43f }, { 3.5f, 2.55f, .33f }, { 5.5f, 3.0f, .26f }, { 9, 3.4f, .22f } };

    private static float Table(float v, int what)
    {
        for (int i = 1; i < Rates.GetLength(0); i++)
            if (v < Rates[i, 0]) return Mix(Rates[i - 1, what + 1], Rates[i, what + 1], (v - Rates[i - 1, 0]) / (Rates[i, 0] - Rates[i - 1, 0]));
        return Rates[Rates.GetLength(0) - 1, what + 1];
    }

    // Left hind, left fore, right hind, right fore at a walk; at a gallop both hinds, then both fores.
    private static readonly float[] Walk = [.62f, .12f, 0, .5f], Run = [.50f, .64f, 0, .12f];

    /// <summary>Puts all four down at once, for a monkey that has just appeared.</summary>
    public void Place(Pose pose, Vector3 root, Quaternion heading, IFooting ground)
    {
        for (int i = 0; i < 4; i++)
        {
            ref var l = ref _limbs[i];
            Aim(ref l, i, pose, root, heading, ground);
            (l.At, l.Turn, l.Air, l.Known, l.Loose) = (l.Goal, l.GoalTurn, false, true, pose.Contacts[i] != Contact.Ground);
            (l.Drag, l.DragTurn) = (Vector3.Zero, Quaternion.Identity);
            (At[i], Turn[i]) = (l.At, l.Turn);
        }
    }

    // Where the pose wants a paw, on the ground if it stands there.
    private void Aim(ref Limb l, int i, Pose pose, Vector3 root, Quaternion heading, IFooting ground)
    {
        var up = heading.Of(Vector3.UnitY);
        var own = pose.At((Paw)i);
        var turn = pose.Turn((Paw)i);
        var asked = root + heading.Of(own * size);
        if (Held[i] is { } held) (l.Goal, l.GoalTurn) = held;
        else if (pose.Contacts[i] == Contact.Ground)
        {
            var flat = root + heading.Of((own with { Y = 0 }) * size);
            if (!l.Known || Vector3.DistanceSquared(flat, l.Asked) > .0002f)
            {
                l.Asked = flat;
                l.Known = true;
                // Beyond an edge there is nothing to stand on: it takes hold of the edge instead.
                bool found = false;
                for (float k = 1; !found && k > .2f; k -= .22f)
                    found = ground.Find(root + heading.Of((own with { X = own.X * (.5f + .5f * k), Y = 0, Z = own.Z * k }) * size), up, .24f, .34f, out l.Goal, out l.Normal);
                if (!found) (l.Goal, l.Normal) = (flat, up);
            }
            l.GoalTurn = Lie(heading, l.Normal, up) * Euler(turn.X, turn.Y, turn.Z);
        }
        else (l.Goal, l.GoalTurn) = (asked, heading * Euler(turn.X, turn.Y, turn.Z));
    }

    // A palm or a sole lies on what it stands on, but is never bent further than a wrist goes.
    private static Quaternion Lie(Quaternion heading, Vector3 normal, Vector3 up)
    {
        float steep = Vector3.Dot(normal, up);
        if (steep < .55f) normal = Unit(normal + up * (.9f - steep), up);
        return Look(heading.Of(-Vector3.UnitZ).Flat(normal), normal);
    }

    /// <summary>One step in time. Velocity is the body's over the ground, turning in radians a second to the left.</summary>
    public void Step(float dt, Pose pose, Vector3 root, Quaternion heading, Vector3 velocity, float turning, IFooting ground)
    {
        float v = velocity.Length() / Sqrt(size);
        bool striding = v > .06f || Abs(turning) > .5f && v > .02f;
        var (rate, duty) = Gait(v);
        rate /= Sqrt(size);
        float run = Ease(1.35f, 2.1f, v);
        for (int i = 0; i < 4; i++)
        {
            // The legs change over from one gait to the other within a stride or so.
            float want = Mix(Walk[i], Run[i], run);
            _offsets[i] += Clamp(want - _offsets[i], -dt * 1.2f, dt * 1.2f);
        }
        if (striding) _phase = (_phase + rate * dt) % 1024;
        int up = 0;
        for (int i = 0; i < 4; i++) if (_limbs[i].Air) up++;
        for (int i = 0; i < 4; i++)
        {
            ref var l = ref _limbs[i];
            bool stands = pose.Contacts[i] == Contact.Ground && Held[i] is null;
            if (stands && striding) Stride(ref l, i, dt, pose, root, heading, velocity, turning, ground, rate, duty, v);
            else if (stands) Settle(ref l, i, dt, pose, root, heading, ground, ref up);
            else Reach(ref l, i, dt, pose, root, heading, ground);
            (At[i], Turn[i]) = (l.At, l.Turn);
        }
    }

    private void Stride(ref Limb l, int i, float dt, Pose pose, Vector3 root, Quaternion heading, Vector3 velocity, float turning, IFooting ground, float rate, float duty, float v)
    {
        // A hand that was busy goes down first.
        if (l.Loose || l.Shifting)
        {
            int one = 0;
            Settle(ref l, i, dt, pose, root + velocity * .1f, heading, ground, ref one);
            return;
        }
        float phase = _phase + _offsets[i];
        phase -= Floor(phase);
        if (phase < duty)
        {
            if (l.Air) Down(ref l, i);
            // Left behind by a sudden turn or a shove, it lets go early.
            if (Vector3.DistanceSquared(l.At, root + heading.Of(pose.At((Paw)i) * size)) < .09f * size * size + velocity.LengthSquared() * .05f) return;
        }
        float t = Clamp((phase - duty) / (1 - duty)), left = Max(0, 1 - phase) / rate;
        if (!l.Air)
        {
            (l.Air, l.Loose, l.From, l.FromTurn, l.Known) = (true, false, l.At, l.Turn, false);
            l.Way = t;
        }
        // It comes down half a stance ahead of where its hip or shoulder will be by then.
        var up = heading.Of(Vector3.UnitY);
        var later = Quaternion.CreateFromAxisAngle(up, turning * left) * heading;
        var home = pose.At((Paw)i) with { Y = 0 };
        home.X *= 1 - .22f * Ease(.8f, 3, v);
        var asked = root + velocity * left + later.Of(home * size) + velocity * (duty / rate * .5f);
        if (!l.Known || Vector3.DistanceSquared(asked, l.Asked) > .0016f * size && t < .8f)
        {
            l.Asked = asked;
            l.Known = true;
            if (!ground.Find(asked, up, .32f, .42f, out l.Goal, out l.Normal))
                if (!ground.Find(asked - velocity * (duty / rate * .3f), up, .32f, .5f, out l.Goal, out l.Normal)) (l.Goal, l.Normal) = (asked, up);
        }
        l.GoalTurn = Lie(later, l.Normal, up);
        l.Way = t;
        float k = Ease(0, 1, t), rise = (.030f + .020f * Min(v, 3)) * size;
        // Onto a higher step it goes up first and forward after; off one, forward first.
        float higher = Vector3.Dot(l.Goal - l.From, up), early = higher > 0 ? Ease(0, .62f, t) : Ease(.3f, 1, t);
        var over = (l.Goal - l.From).Flat(up);
        l.At = l.From + over * k + up * (higher * early + (rise + Max(0, higher) * .22f) * Sin(PI * Clamp(t)) * (1 + .3f * Cos(PI * t)));
        bool hand = i < 2;
        // Lifted, a hand drops from the wrist and a foot trails its toes; both open before they land.
        float drop = Sin(PI * Clamp(t * 1.25f)) * (hand ? -1.0f : -.75f) * Ease(0, .5f, Min(v, .5f));
        l.Turn = Quaternion.Slerp(l.FromTurn, l.GoalTurn, k) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, drop);
        if (t >= 1) Down(ref l, i);
    }

    private void Down(ref Limb l, int i)
    {
        if (l.Air) (l.At, l.Turn) = (l.Goal, l.GoalTurn);
        (l.Air, l.Loose, l.Shifting, l.Way) = (false, false, false, 1);
        Landed?.Invoke((Paw)i, l.At);
    }

    // Standing or sitting: a paw that lies too far from where the pose wants it is lifted across, no more than two at a time.
    private void Settle(ref Limb l, int i, float dt, Pose pose, Vector3 root, Quaternion heading, IFooting ground, ref int up)
    {
        Aim(ref l, i, pose, root, heading, ground);
        float off = Vector3.Distance(l.At, l.Goal), twist = Abs(Quaternion.Dot(l.Turn, l.GoalTurn));
        if (!l.Shifting)
        {
            if (!l.Loose && !l.Air && off < .038f * size && twist > .985f || up >= 2) return;
            (l.Air, l.Loose, l.Shifting, l.Way, l.From, l.FromTurn) = (true, false, true, 0, l.At, l.Turn);
            l.Long = .15f + Min(.32f, off / size * .75f);
            l.Rise = Min(.075f, .014f + off * .22f);
            up++;
        }
        l.Way += dt / l.Long;
        float t = Clamp(l.Way), k = Ease(0, 1, t);
        l.At = Vector3.Lerp(l.From, l.Goal, k) + heading.Of(Vector3.UnitY) * l.Rise * Sin(PI * t);
        l.Turn = Quaternion.Slerp(l.FromTurn, l.GoalTurn, k) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -.35f * Sin(PI * t));
        if (t >= 1) Down(ref l, i);
    }

    // A free paw goes with the body. What it was off by when it was freed fades away.
    private void Reach(ref Limb l, int i, float dt, Pose pose, Vector3 root, Quaternion heading, IFooting ground)
    {
        Aim(ref l, i, pose, root, heading, ground);
        if (!l.Loose)
        {
            (l.Loose, l.Air, l.Shifting) = (true, false, false);
            l.Drag = l.At - l.Goal;
            l.DragTurn = l.Turn * Quaternion.Conjugate(l.GoalTurn);
            l.Way = 0;
            l.Long = .16f + Min(.25f, l.Drag.Length() / size * .5f);
        }
        l.Way = Min(1, l.Way + dt / l.Long);
        float k = 1 - Ease(0, 1, l.Way);
        l.At = l.Goal + l.Drag * k + heading.Of(Vector3.UnitY) * Sin(PI * l.Way) * Min(.05f * size, l.Drag.Length() * .2f);
        l.Turn = Quaternion.Slerp(Quaternion.Identity, l.DragTurn, k) * l.GoalTurn;
        l.Known = false;
    }

    /// <summary>All four leave the ground.</summary>
    public void Release()
    {
        for (int i = 0; i < 4; i++) (_limbs[i].Air, _limbs[i].Shifting) = (false, false);
    }

    /// <summary>A free paw's goal has jumped: let it go there smoothly.</summary>
    public void Loosen(Paw p) => _limbs[(int)p].Loose = false;
}
