using Everest.Core.Kathmandu.Animals;
using Everest.Core.Kathmandu.Pigeons;
using Point = System.Numerics.Vector3;
using Posture = Everest.Core.Kathmandu.Animals.Pose;
using static System.MathF;

namespace Everest.Kathmandu.Animals;

internal sealed partial class RudiModel
{
    // A jump starts at the hips and ends through the elbows. The cabin
    // crossing has the same order of contacts but much less vertical effort.
    private void BoundPose(ref Posture p)
    {
        var step = _leap;
        float t = step.Time;
        float effort = step.Cabin ? .67f : 1;
        float push = step.Push * effort, load = step.Load * effort;
        float catchWeight = step.Catch * effort, settle = step.Settle * effort;
        bool up = step.Kind == Bound.Up, down = step.Kind == Bound.Down;
        float rise = up ? Turns.Hump(-.09f, .072f, .16f, .41f, t) : 0;
        float dip = down ? Turns.Hump(-.22f, -.08f, .38f, .62f, t) : 0;
        float reach = step.Reach;
        float turn = step.Turn, pivot = 4 * turn * (1 - turn);

        // Crouch, push off, round the back, then load the front and
        // rear legs separately. Positive breast and rump mean down.
        p.Rump += .105f * load + .044f * rise - .039f * dip + .075f * settle;
        p.Breast += .075f * load - .061f * push - .079f * rise + .054f * dip
            + .038f * reach + .107f * catchWeight;
        p.Aft += .047f * load - .046f * push - .032f * catchWeight;
        p.Arch += .13f * _jump + .09f * load - .046f * push;
        p.Tuck += .083f * load + .095f * _jump;
        p.Roll += .042f * pivot + (down ? -.023f : .023f) * reach;
        p.Bend += .17f * pivot;

        // Look first at the support, then along the escape route. Balance
        // the skull against the pitch of the spine while the ears follow.
        float aim = step.Kind switch
        {
            Bound.Up => -.31f * Turns.Hump(-.16f, -.09f, -.062f, .09f, t),
            Bound.Across => .38f * Turns.Hump(.09f, .28f, .44f, .80f, t),
            Bound.Back => .44f * Turns.Hump(-.60f, -.45f, -.25f, .05f, t),
            _ => .48f * Turns.Hump(.08f, .24f, .32f, .51f, t)
        };
        p.NeckTurn += .49f * aim;
        p.HeadTurn += .51f * aim;
        p.Neck += .22f * rise - .29f * dip - .15f * catchWeight - .092f * reach;
        p.Head += .22f * rise + (up ? .27f : -.09f) * load - .21f * dip
            + .12f * catchWeight - .092f * reach;
        p.Wag *= 1 - .86f * _jump;
        p.Tail += .23f * load - .45f * rise + .24f * dip + .13f * catchWeight;
        p.TailSide += .41f * pivot;

        for (int leg = 0; leg < 4; leg++)
        {
            bool front = leg < 2;
            float side = leg % 2 == 0 ? 1 : -1;
            var pad = front ? _body.Breed.ForeHome : _body.Breed.HindHome;
            pad.X *= side;
            float lift = step.Lift(leg);
            // Fold the wrists before the hind feet leave. At the crest
            // the hind feet sweep forward while the leading wrist opens.
            float fold = Ease.Step(.034f, .195f, t);
            pad.Y += lift * (front ? up ? .214f : .152f : .192f);
            pad.Z += front ? Ease.Lerp(.068f * lift, -.069f, step.PawReach) - .039f * push
                : lift * Ease.Lerp(.118f, -.104f, fold);
            pad.X += side * .015f * lift;
            float toes = front ? -.90f * lift + .14f * step.PawReach : -.81f * lift;
            if (pivot > 0)
            {
                // Two diagonal pairs take little steps around the seat.
                // Counter-rotate each planted pad about the root until it lifts.
                float start = leg is 0 or 3 ? 0 : .36f;
                float move = Ease.Step(start, start + .64f, turn);
                var centre = new Point(0, 0, Centre);
                pad = Turns.Yaw(CompanionLeap.Sweep * (move - turn)).On(pad + centre) - centre;
                pad.Y += .048f * Sin(PI * move);
            }
            float hold = up ? Ease.Step(-CompanionLeap.Gather, -.075f, t) : 1;
            p.Paws[leg] = new()
            {
                Held = hold, At = pad, Lean = -.28f - .74f * lift - .20f * load,
                Toes = toes, Out = .065f * lift
            };
        }
    }
}
