using System;
using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>Keeps shoes where they were put down. An animation says where each shoe is while the body stands still in its
/// own frame. This holds the one that carries weight to its place on the ground, however the body above moves, is pushed
/// or turns, and once it is left too far behind lifts it and puts it down under the body again.</summary>
internal sealed class Footing
{
    /// <summary>Where the animation has a shoe: under the body, x to its left and y ahead, which way it points from there,
    /// and whether it stands.</summary>
    internal readonly record struct Shoe(Vector2 Spot, float Toe, bool Down);

    internal sealed class Foot
    {
        /// <summary>From where the animation has it to where it really is, on the ground's plan, and how much further round to the left it points.</summary>
        internal Vector2 Shift;
        internal float Turn;
        /// <summary>How high a step of its own is, 0 on the ground and 1 at the top.</summary>
        internal float Lift;
        internal bool Down = true;
        /// <summary>How much of a step of its own is done, less than nothing when it takes none.</summary>
        internal float Air = -1;
        internal Vector2 Held, Spot;
        internal float Toe, Way;
        internal Vector2 At => Spot + Shift;
        internal float Slid;
        internal Vector2 From;
        internal float FromToe;
    }

    /// <summary>A body moves so far, or turns so far, over a shoe before that has to follow.</summary>
    internal const float Lag = .085f, Twist = .38f;
    // No leg reaches further than this back to a shoe that a stride should have lifted by now.
    private const float Longest = .32f;

    internal readonly Foot[] Feet = [new(), new()];
    /// <summary>Which leg carries the weight: 1 all on the left, -1 all on the right.</summary>
    internal float Weight { get; private set; }
    private bool _begun;
    private float _rest, _settle, _yaw, _spin;

    internal void Reset() => _begun = false;

    /// <summary>One tick. <paramref name="gait"/> says how much of the animation is a walk, which lifts and lands the shoes itself.</summary>
    internal void Step(float dt, Vector2 hips, float yaw, Vector2 velocity, float gait, in Shoe left, in Shoe right)
    {
        bool walking = gait > .5f;
        _rest = MathF.Max(0, _rest - dt);
        _spin = _begun ? _spin + (Body.Between(_yaw, yaw) / dt - _spin) * (1 - MathF.Exp(-dt * 20)) : 0;
        _yaw = yaw;
        for (int i = 0; i < 2; i++)
        {
            var foot = Feet[i];
            var shoe = i == 0 ? left : right;
            foot.Spot = hips + Body.Left(yaw) * shoe.Spot.X + Body.Ahead(yaw) * shoe.Spot.Y;
            foot.Way = yaw + shoe.Toe;
            if (!_begun) (foot.Shift, foot.Turn, foot.Lift, foot.Air, foot.Down, foot.Held, foot.Toe) = (default, 0, 0, -1, true, foot.Spot, foot.Way);
            if (walking) Stride(foot, shoe.Down, dt);
            else if (!foot.Down && foot.Air < 0) Lift(foot);
        }
        _begun = true;
        if (!walking) Shuffle(dt, yaw, velocity);
        else _settle = 0;
        float carried = !Feet[0].Down && Feet[1].Down ? -1 : Feet[0].Down && !Feet[1].Down ? 1 : 0;
        Weight += (carried - Weight) * (1 - MathF.Exp(-dt * 14));
    }

    // The walk itself says when a shoe stands. What it was off by goes while it is in the air.
    private static void Stride(Foot foot, bool down, float dt)
    {
        foot.Air = -1;
        foot.Lift *= MathF.Exp(-dt * 18);
        if (down)
        {
            if (!foot.Down) Land(foot, foot.At, foot.Way + foot.Turn);
            Hold(foot);
            return;
        }
        foot.Down = false;
        float keep = MathF.Exp(-dt * 15);
        foot.Shift *= keep;
        foot.Turn *= keep;
    }

    private static void Land(Foot foot, Vector2 at, float toe) => (foot.Down, foot.Held, foot.Toe, foot.Air, foot.Lift) = (true, at, toe, -1, 0);

    private static void Lift(Foot foot) => (foot.Down, foot.Air, foot.From, foot.FromToe) = (false, 0, foot.At, foot.Way + foot.Turn);

    private static void Hold(Foot foot)
    {
        foot.Shift = foot.Held - foot.Spot;
        foot.Turn = Body.Between(foot.Way, foot.Toe);
        float far = foot.Shift.Length();
        if (far <= Longest) return;
        foot.Slid += far - Longest;
        foot.Shift *= Longest / far;
        foot.Held = foot.Spot + foot.Shift;
    }

    // On the spot, one shoe after the other follows the body.
    private void Shuffle(float dt, float yaw, Vector2 velocity)
    {
        float speed = velocity.Length();
        foreach (var foot in Feet)
        {
            if (foot.Air < 0) { Hold(foot); continue; }
            float takes = Math.Clamp(.36f - .2f * speed - .05f * MathF.Abs(_spin), .2f, .36f);
            foot.Air = MathF.Min(1, foot.Air + dt / takes);
            // It lands where the body is going to be, turned as it will be then.
            float later = takes * MathF.Max(.35f, 1 - foot.Air), t = foot.Air * foot.Air * (3 - 2 * foot.Air);
            foot.Shift = Vector2.Lerp(foot.From, foot.Spot + velocity * later, t) - foot.Spot;
            foot.Turn = Body.Between(foot.Way, foot.FromToe + Body.Between(foot.FromToe, foot.Way + Math.Clamp(_spin * (later + .1f), -.5f, .5f)) * t);
            foot.Lift = MathF.Sin(MathF.PI * foot.Air);
            if (foot.Air < 1) continue;
            Land(foot, foot.At, foot.Way + foot.Turn);
            _rest = .04f;
        }
        if (Feet[0].Air >= 0 || Feet[1].Air >= 0 || _rest > 0) return;
        float Off(Foot f) => MathF.Max(f.Shift.Length() / Lag, MathF.Abs(f.Turn) / Twist);
        float a = Off(Feet[0]), b = Off(Feet[1]);
        // Once everything is still, a shoe left askew is set right too.
        _settle = speed < .05f ? _settle + dt : 0;
        float need = _settle > .45f ? .45f : 1;
        if (MathF.Max(a, b) < need) return;
        // The one on the side one goes to leads, or the legs would cross.
        float side = Vector2.Dot(velocity, Body.Left(yaw));
        if (MathF.Abs(side) > .08f) (a, b) = side > 0 ? (a + .5f, b) : (a, b + .5f);
        Lift(a >= b ? Feet[0] : Feet[1]);
    }
}
