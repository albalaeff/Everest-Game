using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>A cow goes down on its knees first and gets up hind end first. It rests on its chest, over on one hip, and sleeps
/// with its head laid back along its flank.</summary>
internal sealed class CowStances : Stances
{
    protected override IReadOnlyDictionary<Stance, Stance[]> Steps { get; } = new Dictionary<Stance, Stance[]>
    {
        [Stance.Stand] = [Stance.Lie], [Stance.Lie] = [Stance.Stand, Stance.Curl], [Stance.Curl] = [Stance.Lie]
    };

    private static readonly Pose Stand = new() { Neck = -.16f, Head = -.03f, Breath = 1 };

    // Forelegs folded under its chest, the hind ones out to the left.
    private static readonly Pose Lie = new()
    {
        Rump = .486f, Breast = .478f, Roll = .74f, Twist = -.58f, Aside = .03f, Breath = 1.1f, Neck = -.06f, Head = -.02f, TailSide = -.9f, Sag = 1, Lids = .12f,
        ForeR = Laid(.190f, .110f, -.275f, 1.52f, -2.30f, .15f), ForeL = Laid(-.170f, .110f, -.255f, 1.52f, -2.30f, .15f),
        HindR = Laid(.060f, .050f, .055f, -1.50f, 1.15f, 1.30f, -.25f), HindL = Laid(-.380f, .050f, .130f, -1.50f, 1.15f, .9f, .25f)
    };

    private static readonly Pose Asleep = Lie with
    {
        Lids = 1, Neck = -.50f, Crest = -.25f, Head = -.40f, NeckTurn = 1.25f, HeadTurn = 1.05f, HeadRoll = .25f, Bend = .22f, EarsOut = .35f, Breath = 1.4f
    };

    private static Pose Kneeling(float rump) => Lie with
    {
        Rump = rump, Breast = .345f, Aft = -.115f, Aside = 0, Roll = 0, Twist = 0, Neck = -.34f, Head = -.10f, Lids = 0, TailSide = 0, Sag = .3f, HindR = default, HindL = default
    };

    internal override Pose Rest(Stance stance, ReadOnlySpan<float> dice)
    {
        if (stance is not (Stance.Lie or Stance.Curl)) return Stand;
        var p = stance == Stance.Curl ? Asleep : Lie;
        // Now and then a foreleg is left out in front.
        if (dice[1] > .7f) p.ForeL = Laid(-.175f, .002f, -.795f, -1.42f, .25f, .10f);
        return dice[0] < .5f ? Mirror(p) : p;
    }

    protected override Motion Between(Stance from, Stance to, ReadOnlySpan<float> dice)
    {
        float slow = .9f + .3f * dice[2];
        var (a, b) = (Rest(from, dice), Rest(to, dice));
        bool left = dice[0] < .5f;
        Pose Sided(Pose p) => left ? Mirror(p) : p;
        switch (from, to)
        {
            case (Stance.Stand, Stance.Lie):
            {
                // It smells the place first, feels for it with one knee, then the other, sways, and lets its hind end down.
                var smell = a with { Neck = -1.05f, Head = -.55f, Breast = .045f, Aft = -.02f };
                var one = Kneeling(.015f) with { Breast = .215f, Neck = -.75f, Head = -.35f, Aft = -.06f, Roll = .05f, ForeL = Stood(.02f, .06f) };
                one.ForeR.At += new Vector3(0, .055f, -.02f);
                one.ForeR.Lean = .95f;
                var both = Kneeling(.020f) with { Neck = -.55f, Head = -.2f };
                var step = Kneeling(.085f) with { Aft = -.085f, Neck = -.45f, HindR = Stood(.05f, -.10f), HindL = Stood(.02f, -.17f), Roll = .03f };
                var drop = Pose.Mix(step, Lie, .62f) with { Neck = .02f, Head = -.12f, Breast = .420f, Rump = .350f };
                drop.HindL = Lie.HindL with { At = Lie.HindL.At + new Vector3(.05f, .03f, .02f), Lean = -1.15f, Toes = .8f };
                drop.HindR = Lie.HindR with { At = Lie.HindR.At + new Vector3(0, .02f, .04f), Lean = -1.15f, Toes = .8f };
                return new((0, a), (.75f * slow, smell), (1.45f * slow, Sided(one)), (2.0f * slow, Sided(both)), (2.75f * slow, Sided(step)), (3.45f * slow, Sided(drop)), (4.1f * slow, b));
            }
            case (Stance.Lie, Stance.Stand):
            {
                // It rolls off its hip and draws its feet in, throws its head forward, and its hind end comes up on the swing;
                // for a moment it kneels.
                var gather = Lie with { Roll = .26f, Twist = -.16f, Rump = .415f, Neck = -.10f, Head = -.05f, Lids = 0, Sag = .92f };
                gather.HindL.At += new Vector3(.07f, .065f, -.02f);
                gather.HindR.At += new Vector3(.03f, .065f, 0);
                var lunge = Lie with { Aft = -.115f, Rump = .330f, Breast = .435f, Neck = -.42f, Head = .15f, Roll = .10f, Lids = 0, TailSide = -.3f, Sag = .74f };
                lunge.HindL = Stood(.07f, -.14f);
                lunge.HindR = Stood(.06f, -.12f);
                var up = Kneeling(.060f) with { Aft = -.120f, Neck = -.50f, Head = -.05f, HindR = Stood(.05f, -.05f), HindL = Stood(.05f, -.07f) };
                var knee = Kneeling(.010f) with { Neck = -.40f };
                var one = Kneeling(0) with { Breast = .185f, Aft = -.055f, Neck = -.10f, Head = -.02f, ForeL = Stood(.01f, -.06f) };
                one.ForeR.At += new Vector3(0, .060f, .02f);
                one.ForeR.Lean = 1.05f;
                return new((0, a), (.45f * slow, Sided(gather)), (.95f * slow, Sided(lunge)), (1.5f * slow, Sided(up)), (2.0f * slow, Sided(knee)), (2.65f * slow, Sided(one)), (3.3f * slow, b));
            }
            default:
            {
                var half = Pose.Mix(a, b, .5f) with { Lids = to == Stance.Curl ? .55f : .25f };
                return new((0, a), (1.3f * slow, half), (2.7f * slow, b));
            }
        }
    }
}
