using System;
using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>Keeps shoes where they were put down. An animation says where each shoe is while the body stands still in its
/// own frame. This holds the one that carries weight to its place on the ground, however the body above moves, is pushed
/// or turns, and once it is left too far behind lifts it and puts it down under the body again.</summary>
internal sealed class Footing(bool player = false)
{
    /// <summary>Where the animation has a shoe: under the body, x to its left and y ahead, which way it points from there,
    /// and whether it stands.</summary>
    internal readonly record struct Shoe(Vector2 Spot, float Toe, bool Down, bool Guided = false);

    internal sealed class Foot
    {
        // From where it ought to be to where it is, and how much further round to the left it points.
        internal Vector2 Shift;
        internal float Turn;
        /// <summary>How high a step of its own is, 0 on the ground and 1 at the top.</summary>
        internal float Lift;
        internal bool Down = true;
        /// <summary>How much of a step of its own is done, less than nothing when it takes none.</summary>
        internal float Air = -1;
        internal Vector2 Held, Spot;
        internal float Toe, Way;
        /// <summary>How far aside it goes for a shoe of somebody else's, and how much that one wants the very place where it stands.</summary>
        internal Vector2 Round;
        internal float Wanted;
        internal Vector2 At => Spot + Shift;
        /// <summary>From where the animation has it to where it really is, on the ground's plan.</summary>
        internal Vector2 Moved => Shift + Round;
        /// <summary>The shoe seen from above.</summary>
        internal Body Sole => new(At - Body.Ahead(Way + Turn) * .05f, Way + Turn + MathF.PI / 2, new(.08f, .046f));
        internal float Slid;
        internal Vector2 From;
        internal float FromToe;
        // How far off it was as a stride lifted it, how fast the animation was already leaving it behind, and since when.
        internal Vector2 Off, OffSpeed, Last;
        internal float OffToe, Since;
    }

    /// <summary>A body moves so far, or turns so far, over a shoe before that has to follow.</summary>
    internal const float Lag = .085f, Twist = .38f;
    // No leg reaches further than this back to a shoe that a stride should have lifted by now.
    private const float Longest = .32f;
    // How long a stride takes to bring a shoe back to where the animation has it.
    private const float Catch = .19f;

    internal readonly Foot[] Feet = [new(), new()];
    /// <summary>Which leg carries the weight: 1 all on the left, -1 all on the right.</summary>
    internal float Weight { get; private set; }
    private bool _begun;
    private float _rest, _settle, _yaw, _spin;
    private Foot? _receiver;
    private Vector2 _lastVelocity;

    internal void Reset() => _begun = false;

    /// <summary>One tick. <paramref name="gait"/> says how much of the animation is a walk, which lifts and lands the shoes itself,
    /// and <paramref name="others"/> where other people's shoes are, for nobody to be trodden on.</summary>
    internal void Step(float dt, Vector2 hips, float yaw, Vector2 velocity, float gait, in Shoe left, in Shoe right,
        ReadOnlySpan<Body> others = default, float hipTurn = 0)
    {
        bool walking = gait > .5f;
        bool leftPlanted = _begun && Feet[0].Down, rightPlanted = _begun && Feet[1].Down;
        if (!_begun || walking) _receiver = null;
        else if (player && Feet[0] is { Down: false, Air: < 0 } leftUp && Feet[1] is { Down: false, Air: < 0 } rightUp)
        {
            // If the run stops in flight, the shoe that left first is
            // already descending. If a long draw skipped both releases,
            // use the forward print along the last accepted velocity.
            bool leftFirst = leftUp.Since == rightUp.Since
                ? Vector2.Dot(leftUp.At - rightUp.At, _lastVelocity) >= 0
                : leftUp.Since > rightUp.Since;
            _receiver = leftFirst ? leftUp : rightUp;
        }
        _lastVelocity = velocity;
        _rest = MathF.Max(0, _rest - dt);
        _spin = _begun ? _spin + (Body.Between(_yaw, yaw) / dt - _spin) * (1 - MathF.Exp(-dt * 20)) : 0;
        _yaw = yaw;
        for (int i = 0; i < 2; i++)
        {
            var foot = Feet[i];
            var shoe = i == 0 ? left : right;
            var last = foot.At;
            float toe = foot.Way + foot.Turn;
            foot.Spot = hips + Body.Left(yaw) * shoe.Spot.X + Body.Ahead(yaw) * shoe.Spot.Y;
            foot.Way = yaw + shoe.Toe;
            Avoid(foot, foot.Spot + (walking ? default : velocity * .15f), hips, others, dt);
            if (!_begun)
            {
                // A running landing has one receiver. The other leg must
                // not be pinned for a single draw and released from rest.
                foot.Down = !player || !walking || shoe.Down;
                (foot.Shift, foot.Turn, foot.Lift, foot.Air, foot.Held, foot.Toe) = (default, 0, 0, -1, foot.Spot, foot.Way);
                foot.Off = foot.OffSpeed = default;
                foot.OffToe = 0;
                foot.Since = foot.Down ? 0 : dt;
            }
            else if (walking) Stride(foot, shoe, dt, hips);
            else if (!foot.Down && foot.Air < 0)
            {
                if (player)
                {
                    // An interrupted swing ends from the last actual pose,
                    // not from the new stationary animation's ankle.
                    foot.Shift = last - foot.Spot;
                    foot.Turn = Body.Between(foot.Way, toe);
                }
                if (foot == _receiver)
                {
                    Lift(foot);
                    foot.Air = .8f;
                }
                else Break(foot, velocity);
            }
            foot.Last = foot.Spot;
        }
        _begun = true;
        if (!walking) Shuffle(dt, yaw, velocity, hips);
        else _settle = 0;
        if (player) Separate(yaw + hipTurn, leftPlanted, rightPlanted);
        float carried = !Feet[0].Down && Feet[1].Down ? -1 : Feet[0].Down && !Feet[1].Down ? 1 : 0;
        Weight += (carried - Weight) * (1 - MathF.Exp(-dt * 14));
    }

    // The inside shoe can catch the outside one in the middle of a cut.
    // Measure between ankles in the hip frame. Only the free shoe yields.
    // If this is its landing sample, keep that corrected print as its lock.
    private void Separate(float yaw, bool leftPlanted, bool rightPlanted)
    {
        static Vector2 Ankle(Foot foot) => foot.At - Body.Ahead(foot.Way + foot.Turn) * .12f;
        var left = Feet[0];
        var right = Feet[1];
        var axis = Body.Left(yaw);
        float need = .135f - Vector2.Dot(Ankle(left) - Ankle(right), axis);
        if (need <= 0) return;
        bool fixedLeft = left.Down && leftPlanted;
        bool fixedRight = right.Down && rightPlanted;
        if (fixedLeft && fixedRight) return;
        float share = fixedLeft ? 0 : fixedRight ? 1 : .5f;
        left.Shift += axis * (share * need);
        right.Shift -= axis * ((1 - share) * need);
        if (left.Down && !leftPlanted) left.Held = left.At;
        if (right.Down && !rightPlanted) right.Held = right.At;
    }

    // Beside a foot that is there already, not on it, and on this side of it: legs would cross beyond it. The next step takes
    // it back.
    private void Avoid(Foot foot, Vector2 to, Vector2 hips, ReadOnlySpan<Body> others, float dt)
    {
        var sole = new Body(to - Body.Ahead(foot.Way) * .05f, foot.Way + MathF.PI / 2, new(.08f, .046f));
        Vector2 round = default;
        foot.Wanted = 0;
        foreach (var other in others)
        {
            foot.Wanted = MathF.Max(foot.Wanted, Math.Clamp(1 - foot.Sole.From(other).Gap / .1f, 0, 1));
            var here = sole with { At = sole.At + round };
            var (gap, away, _) = here.From(other);
            if (gap >= .012f) continue;
            float need = .012f - gap;
            var home = hips - other.At;
            if (home.Length() is > .06f and var far && Vector2.Dot(away, home /= far) < .5f)
            {
                // Back the way it came from the hips, as far as it takes to be clear of it.
                away = home;
                need = 0;
                for (int i = 0; i < 4; i++) need += MathF.Max(0, .012f - (here with { At = here.At + away * need }).From(other).Gap);
            }
            round += away * need;
        }
        if (round.Length() is var most && most > .17f) round *= .17f / most;
        foot.Round = _begun ? foot.Round + (round - foot.Round) * (1 - MathF.Exp(-dt * 13)) : default;
        foot.Spot += foot.Round;
    }

    // The walk itself says when a shoe stands. What it was off by goes while it is in the air.
    private void Stride(Foot foot, in Shoe shoe, float dt, Vector2 hips)
    {
        foot.Air = -1;
        foot.Lift *= MathF.Exp(-dt * 18);
        if (shoe.Down)
        {
            if (!foot.Down) Land(foot, foot.At, foot.Way + foot.Turn);
            Hold(foot, hips);
            return;
        }
        // The player's open stride already starts at the last held print.
        // Applying the clip's catch-up here would add its displacement twice.
        if (shoe.Guided)
        {
            foot.Since = foot.Down ? dt : foot.Since + dt;
            foot.Down = false;
            foot.Off = foot.Shift = foot.OffSpeed = default;
            foot.Turn = foot.OffToe = 0;
            return;
        }
        // From standing still on the ground, not at once with the speed of the swing it has missed the beginning of.
        if (foot.Down) (foot.Down, foot.Off, foot.OffSpeed, foot.OffToe, foot.Since) = (false, foot.Shift, (foot.Last - foot.Spot) / dt, foot.Turn, 0);
        foot.Since += dt;
        float t = MathF.Min(1, foot.Since / Catch), rest = 1 - t * t * (3 - 2 * t);
        foot.Shift = foot.Off * rest + foot.OffSpeed * (Catch * t * (1 - t) * (1 - t));
        foot.Turn = foot.OffToe * rest;
    }

    private static void Land(Foot foot, Vector2 at, float toe) => (foot.Down, foot.Held, foot.Toe, foot.Air, foot.Lift) = (true, at, toe, -1, 0);

    private static void Lift(Foot foot) => (foot.Down, foot.Air, foot.From, foot.FromToe) = (false, 0, foot.At, foot.Way + foot.Turn);

    // A stride that is broken off ends as a step of its own, which is some way through already.
    private static void Break(Foot foot, Vector2 velocity)
    {
        const float air = .3f, done = air * air * (3 - 2 * air);
        Lift(foot);
        foot.Air = air;
        foot.From = (foot.At - (foot.Spot + velocity * .2f) * done) / (1 - done);
        foot.FromToe = foot.Way + foot.Turn / (1 - done);
    }

    private void Hold(Foot foot, Vector2 hips)
    {
        foot.Shift = foot.Held - foot.Spot;
        foot.Turn = Body.Between(foot.Way, foot.Toe);
        float far = foot.Shift.Length();
        if (far <= Longest) return;
        // A changing blend can ask for a very different mark while the
        // planted ankle remains comfortably within the player's leg span.
        if (player && Vector2.DistanceSquared(hips, foot.Held - Body.Ahead(foot.Toe) * .12f) < .5f * .5f) return;
        foot.Slid += far - Longest;
        foot.Shift *= Longest / far;
        foot.Held = foot.Spot + foot.Shift;
    }

    // On the spot, one shoe after the other follows the body.
    private void Shuffle(float dt, float yaw, Vector2 velocity, Vector2 hips)
    {
        float speed = velocity.Length();
        foreach (var foot in Feet)
        {
            if (foot.Air < 0) { Hold(foot, hips); continue; }
            float takes = Math.Clamp(.36f - .2f * speed - .05f * MathF.Abs(_spin), .2f, .36f);
            if (player) takes = MathF.Min(takes, .225f);
            foot.Air = MathF.Min(1, foot.Air + dt / takes);
            // It lands where the body is going to be, turned as it will be then.
            float later = takes * MathF.Max(.35f, 1 - foot.Air), t = foot.Air * foot.Air * (3 - 2 * foot.Air);
            if (foot == _receiver)
            {
                // Finish lowering onto the interrupted mark in at most
                // 45 ms. The other shoe still has its full recovery arc.
                foot.Shift = foot.From - foot.Spot;
                foot.Turn = Body.Between(foot.Way, foot.FromToe);
            }
            else
            {
                foot.Shift = Vector2.Lerp(foot.From, foot.Spot + velocity * later, t) - foot.Spot;
                foot.Turn = Body.Between(foot.Way, foot.FromToe + Body.Between(foot.FromToe, foot.Way + Math.Clamp(_spin * (later + .1f), -.5f, .5f)) * t);
            }
            foot.Lift = MathF.Sin(MathF.PI * foot.Air);
            if (foot.Air < 1) continue;
            Land(foot, foot.At, foot.Way + foot.Turn);
            if (foot == _receiver) _receiver = null;
            _rest = .04f;
        }
        // A shoe that has to go anyway goes sooner where somebody else is about to step.
        float Off(Foot f) => MathF.Max(f.Shift.Length() / Lag, MathF.Abs(f.Turn) / Twist) is var off && off > .5f ? off + 2 * f.Wanted : off;
        // Whoever is shoved does not wait for the first shoe to land.
        if (Feet[0].Air >= 0 != Feet[1].Air >= 0)
        {
            var (up, down) = Feet[0].Air >= 0 ? (Feet[0], Feet[1]) : (Feet[1], Feet[0]);
            if (speed > 1.1f - .6f * down.Wanted && up.Air > .55f - .3f * down.Wanted && Off(down) > 2.6f) Lift(down);
        }
        if (Feet[0].Air >= 0 || Feet[1].Air >= 0 || _rest > 0) return;
        float a = Off(Feet[0]), b = Off(Feet[1]);
        // Once everything is still, a shoe left askew is set right too.
        _settle = speed < .05f ? _settle + dt : 0;
        // Accept a natural stagger at rest without a delayed cosmetic step.
        float need = player ? 1 : _settle > .45f ? .45f : 1;
        if (MathF.Max(a, b) < need) return;
        // The one on the side one goes to leads, or the legs would cross.
        float side = Vector2.Dot(velocity, Body.Left(yaw));
        if (MathF.Abs(side) > .08f) (a, b) = side > 0 ? (a + .5f, b) : (a, b + .5f);
        Lift(a >= b ? Feet[0] : Feet[1]);
    }
}
