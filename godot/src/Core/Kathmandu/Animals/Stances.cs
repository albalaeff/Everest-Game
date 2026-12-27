using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>How a dog or a cow stands, sits and lies, and how it gets from one to the other.</summary>
internal abstract partial class Stances
{
    internal static readonly Stances Dog = new DogStances(), Cow = new CowStances();

    /// <summary>At rest in a stance. Dice: three numbers from 0 to 1 that make each time a little different.</summary>
    internal abstract Pose Rest(Stance stance, ReadOnlySpan<float> dice);

    protected abstract Motion Between(Stance from, Stance to, ReadOnlySpan<float> dice);

    /// <summary>The stances one can go straight to from another.</summary>
    protected abstract IReadOnlyDictionary<Stance, Stance[]> Steps { get; }

    /// <summary>The way towards another stance, as far as the first one on it.</summary>
    internal Motion Way(Stance from, Stance to, ReadOnlySpan<float> dice, out Stance through)
    {
        through = First(from, to);
        return Between(from, through, dice);
    }

    private Stance First(Stance from, Stance to)
    {
        // The shortest way round: there are five of them at most.
        var came = new Dictionary<Stance, Stance> { [to] = to };
        var next = new Queue<Stance>([to]);
        while (next.TryDequeue(out var at))
            foreach (var (before, on) in Steps)
                if (Array.IndexOf(on, at) >= 0 && came.TryAdd(before, at)) next.Enqueue(before);
        return came.TryGetValue(from, out var first) ? first : throw new ArgumentException($"no way from {from} to {to}");
    }

    protected static Paw Stood(float aside, float aft) => new() { Aside = aside, Aft = aft };
    protected static Paw Laid(float x, float y, float z, float lean, float toes = 0, float out_ = 0, float splay = 0) => new() { Held = 1, At = new(x, y, z), Lean = lean, Firm = 1, Toes = toes, Out = out_, Splay = splay };

    /// <summary>The same thing done to the other side.</summary>
    protected static Pose Mirror(Pose p)
    {
        (p.Aside, p.Roll, p.Twist, p.Bend, p.Turn) = (-p.Aside, -p.Roll, -p.Twist, -p.Bend, -p.Turn);
        (p.NeckTurn, p.HeadTurn, p.NeckRoll, p.HeadRoll, p.TailSide) = (-p.NeckTurn, -p.HeadTurn, -p.NeckRoll, -p.HeadRoll, -p.TailSide);
        (p.ForeR, p.ForeL, p.HindR, p.HindL) = (p.ForeL, p.ForeR, p.HindL, p.HindR);
        foreach (ref var paw in p.Paws) paw.At.X = -paw.At.X;
        return p;
    }
}

internal sealed class DogStances : Stances
{
    protected override IReadOnlyDictionary<Stance, Stance[]> Steps { get; } = new Dictionary<Stance, Stance[]>
    {
        [Stance.Stand] = [Stance.Sit, Stance.Lie], [Stance.Sit] = [Stance.Stand, Stance.Lie], [Stance.Lie] = [Stance.Stand, Stance.Sit, Stance.Flat, Stance.Curl],
        [Stance.Flat] = [Stance.Lie], [Stance.Curl] = [Stance.Lie]
    };

    private static readonly Pose Stand = new() { Rump = .012f, Breath = 1 };

    private static readonly Pose Sit = new()
    {
        Rump = .355f, Breast = .155f, Aft = -.07f, Breath = 1, Tail = .75f, Curl = .02f, TailSide = .25f, Neck = .04f,
        ForeR = Stood(-.004f, 0), ForeL = Stood(-.004f, 0),
        HindR = new() { Aside = .022f, Aft = -.29f, Lean = -1.42f, Firm = 1, Out = .55f, Splay = .30f },
        HindL = new() { Aside = .018f, Aft = -.27f, Lean = -1.42f, Firm = 1, Out = .50f, Splay = .26f }
    };

    // On its chest, forelegs out in front, like a sphinx, a little over on one hip.
    private static readonly Pose Lie = new()
    {
        Rump = .368f, Breast = .283f, Roll = .10f, Twist = -.08f, Breath = 1, Tail = -.25f, Curl = 0, TailSide = -.8f, Neck = -.06f, Sag = 1,
        ForeR = Laid(.058f, 0, -.372f, -1.28f, 0, .05f), ForeL = Laid(-.064f, 0, -.352f, -1.28f, 0, .08f),
        HindR = Laid(.135f, 0, .175f, -1.42f, 0, .9f, .15f), HindL = Laid(-.150f, 0, .205f, -1.42f, 0, 1.1f, .25f)
    };

    // Flat out on its right side.
    private static readonly Pose Flat = new()
    {
        Rump = .423f, Breast = .413f, Roll = 1.47f, Twist = .02f, Arch = .10f, Breath = 1.15f, Lids = 1, Sag = 1,
        Neck = -.75f, Crest = .05f, Head = -.35f, NeckTurn = .10f, HeadTurn = .02f, Tail = -.15f, TailSide = .30f, EarsBack = .25f,
        ForeR = Laid(-.400f, .030f, -.215f, .05f, -.75f), ForeL = Laid(-.405f, .105f, -.300f, .20f, -.9f),
        HindR = Laid(-.400f, .032f, .395f, -.10f, -.55f), HindL = Laid(-.385f, .098f, .310f, -.05f, -.6f)
    };

    // Rolled up on its right side, its nose under its tail.
    private static readonly Pose Curl = new()
    {
        Rump = .408f, Breast = .345f, Roll = 1.18f, Twist = -.10f, Arch = 1.65f, Bend = -.20f, Aft = -.06f, Aside = .10f, Breath = 1.1f, Lids = 1, Sag = 1,
        Neck = -.95f, Crest = -.45f, Head = -1.55f, NeckTurn = .05f, HeadTurn = .05f, Tail = -1.15f, Curl = -.17f, TailSide = .3f, EarsBack = .35f,
        ForeR = Laid(-.20f, .020f, -.02f, .9f, -1.1f), ForeL = Laid(-.22f, .070f, .00f, .9f, -1.1f),
        HindR = Laid(-.20f, .025f, .10f, -1.1f, .2f), HindL = Laid(-.22f, .075f, .07f, -1.1f, .2f)
    };

    internal override Pose Rest(Stance stance, ReadOnlySpan<float> dice) => stance switch
    {
        Stance.Sit => Sit, Stance.Lie => Lie, Stance.Flat => Flat, Stance.Curl => Curl, _ => Stand
    };

    protected override Motion Between(Stance from, Stance to, ReadOnlySpan<float> dice)
    {
        float slow = .9f + .35f * dice[0];
        var (a, b) = (Rest(from, dice), Rest(to, dice));
        switch (from, to)
        {
            case (Stance.Stand, Stance.Sit):
            {
                // The hind feet come up under it as it folds down on to them.
                var half = Pose.Mix(a, b, .5f) with { Rump = .150f, Breast = .030f, Aft = .010f, Neck = -.12f, Head = .02f, Tail = -.2f, Tuck = -.10f };
                return new((0, a), (.34f * slow, half), (.80f * slow, b));
            }
            case (Stance.Sit, Stance.Stand):
            {
                var half = Pose.Mix(a, b, .5f) with { Rump = .150f, Breast = .040f, Aft = -.100f, Neck = -.30f, Head = -.05f, Tail = .1f };
                return new((0, a), (.30f * slow, half), (.66f * slow, b));
            }
            case (Stance.Stand, Stance.Lie):
            {
                // Haunches first, then the forelegs walk out in front of it.
                var haunches = Pose.Mix(a, b, .45f) with { Rump = .25f, Breast = .08f, Aft = .03f, Neck = -.35f, Head = -.12f, ForeR = Stood(0, -.03f), ForeL = Stood(0, -.02f) };
                haunches.HindR = Sit.HindR;
                haunches.HindL = Sit.HindL;
                var down = b with { Rump = .350f, Breast = .185f, Neck = -.25f, Aft = .02f };
                down.ForeR = b.ForeR with { At = b.ForeR.At + new Vector3(0, .030f, .02f), Lean = -.75f, Toes = -.35f };
                return new((0, a), (.50f * slow, haunches), (.92f * slow, down), (1.35f * slow, b));
            }
            case (Stance.Lie, Stance.Stand):
            {
                var half = Pose.Mix(a, b, .5f) with { Rump = .300f, Breast = .070f, Neck = -.20f, Aft = .010f, ForeR = Stood(0, -.05f), ForeL = Stood(0, -.03f) };
                half.HindR = Sit.HindR with { Aft = -.20f, Out = .4f };
                half.HindL = Sit.HindL with { Aft = -.18f, Out = .4f };
                var push = Pose.Mix(half, b, .6f) with { Rump = .090f, Breast = .010f, Aft = -.045f, Neck = -.25f };
                return new((0, a), (.42f * slow, half), (.74f * slow, push), (1.05f * slow, b));
            }
            case (Stance.Sit, Stance.Lie):
            {
                var half = Pose.Mix(a, b, .5f) with { Rump = .358f, Breast = .215f, Neck = -.22f };
                half.ForeR = b.ForeR with { At = b.ForeR.At + new Vector3(0, .032f, .05f), Lean = -.7f, Toes = -.35f };
                half.ForeL = Stood(0, -.05f);
                return new((0, a), (.38f * slow, half), (.85f * slow, b));
            }
            case (Stance.Lie, Stance.Sit):
            {
                var half = Pose.Mix(a, b, .5f) with { Rump = .360f, Breast = .190f, Neck = -.12f, ForeR = Stood(0, -.04f), ForeL = Stood(0, -.01f) };
                return new((0, a), (.36f * slow, half), (.74f * slow, b));
            }
            case (Stance.Lie, Stance.Flat):
            {
                var over = Pose.Mix(a, b, .5f) with { Roll = .75f, Twist = .25f, Lids = .3f, Neck = -.35f, NeckRoll = -.45f, Rump = .395f, Breast = .350f, Head = -.1f };
                return new((0, a), (.55f * slow, over), (1.05f * slow, b with { Lids = .4f }), (1.9f * slow, b));
            }
            case (Stance.Flat, Stance.Lie):
            {
                // The head comes up first.
                var head = a with { Lids = .1f, NeckTurn = -.55f, HeadTurn = -.20f, Neck = -.45f, Roll = 1.32f };
                var over = Pose.Mix(a, b, .55f) with { Lids = 0, Roll = .62f, Twist = -.18f, Neck = -.2f, Rump = .390f, Breast = .345f };
                return new((0, a), (.40f * slow, head), (.85f * slow, over), (1.25f * slow, b));
            }
            case (Stance.Lie, Stance.Curl):
            {
                var half = Pose.Mix(a, b, .5f) with { Lids = .25f, Rump = .390f, Breast = .330f };
                return new((0, a), (.8f * slow, half), (1.7f * slow, b with { Lids = .5f }), (2.6f * slow, b));
            }
            default:
            {
                var head = Pose.Mix(a, b, .25f) with { Lids = .15f, Neck = -.25f, Crest = 0, Head = -.10f, NeckTurn = -.6f, HeadTurn = -.2f };
                return new((0, a), (.5f * slow, head), (1.25f * slow, b));
            }
        }
    }
}

internal sealed class CowStances : Stances
{
    protected override IReadOnlyDictionary<Stance, Stance[]> Steps { get; } = new Dictionary<Stance, Stance[]> { [Stance.Stand] = [Stance.Lie], [Stance.Lie] = [Stance.Stand] };

    internal override Pose Rest(Stance stance, ReadOnlySpan<float> dice) => default;

    protected override Motion Between(Stance from, Stance to, ReadOnlySpan<float> dice) => new((0, Rest(from, dice)), (1, Rest(to, dice)));
}
