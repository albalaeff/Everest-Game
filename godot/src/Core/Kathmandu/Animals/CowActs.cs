using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using static Everest.Core.Kathmandu.Animals.Turns;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>What a cow does with itself, none of it in a hurry.</summary>
internal static class CowActs
{
    private static float Sin(float cycles) => MathF.Sin(MathF.Tau * cycles);

    // One turn of the jaw: down and out to one side, across under the upper teeth, closed.
    private static void Grind(ref Pose p, float round, float side, float k)
    {
        float u = round % 1;
        p.Jaw += .080f * Hump(0, .32f, .42f, .74f, u) * k;
        p.Grind += side * (.085f * Hump(.02f, .34f, .40f, .66f, u) - .045f * Hump(.60f, .78f, .82f, 1, u)) * k;
        p.Head -= .012f * Hump(0, .32f, .42f, .74f, u) * k;
    }

    /// <summary>Chewing the cud: some fifty turns of the jaw, always to the same side, then it is swallowed and the next comes up.</summary>
    internal static readonly Act Chew = new("chew", 0, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float rate = 1.02f + .16f * b.Dice[0], long_ = 38 + 14 * b.Dice[1], u = (t + long_ * b.Dice[2]) % long_, s = b.Dice[0] < .5f ? 1 : -1;
        float still = Hump(long_ - 5.2f, long_ - 4.8f, long_ - .5f, long_, u), gulp = Hump(long_ - 4.4f, long_ - 4.0f, long_ - 3.9f, long_ - 3.3f, u), rise = Hump(long_ - 2.1f, long_ - 1.5f, long_ - 1.3f, long_ - .7f, u);
        Grind(ref p, t * rate, s, Ease.Step(0, .6f, t) * (1 - still));
        p.Neck += .05f * gulp - .05f * rise;
        p.Crest += .10f * gulp + .07f * rise;
        p.Head += .06f * gulp + .10f * rise;
        p.EarsOut += .16f;
        p.Lids = Math.Max(p.Lids, .20f + .10f * Sin(t * .06f));
        if (still < .5f && b.Every(t, 1 / rate)) b.Cues.Add(("chew", .22f));
    });

    // The neck down to the ground, the withers with it.
    private static void Down(ref Pose p, float k)
    {
        p.Breast += .035f * k;
        p.Neck -= 1.20f * k;
        p.Crest -= .10f * k;
        p.Head -= .30f * k;
    }

    /// <summary>Nosing along the ground for a peel or a leaf.</summary>
    internal static readonly Act Forage = new("forage", 0, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float seek = t * .23f + b.Dice[0] * 9, k = Ease.Step(0, .8f, t);
        float side = .20f * MathF.Sin(seek * 2.1f) + .06f * MathF.Sin(seek * 5.7f + 1), ahead = -1.13f - .07f * MathF.Sin(seek * 1.6f + 2);
        Down(ref p, k);
        p.HeadTurn += side * .35f;
        float bite = Hump(3.1f, 3.3f, 5.2f, 5.6f, t % 6.4f);
        p.Jaw += .16f * bite * Math.Max(0, Sin(t * 1.4f));
        p.Tongue += .75f * bite * Math.Max(0, Sin(t * 1.4f - .15f));
        p.Lips += .4f * bite;
        b.NoseAt = b.World(new(side, .030f + .012f * (1 + MathF.Sin(seek * 3.7f)), ahead));
        if (b.Every(t, 2.3f)) b.Cues.Add(("snuff", .4f));
    });

    /// <summary>Where the food lies, in the world. The tongue gathers it in, the head comes up and it chews.</summary>
    internal static Act Eat(Vector3 food, float seconds) => new("eat", seconds, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float going = 1 - Ease.Step(seconds - 1.2f, seconds - .4f, t), low = Ease.Step(0, .9f, t) * going;
        float round = t % 7.5f, up = Hump(3.4f, 4.2f, 6.3f, 7.3f, round), pull = Math.Max(0, Sin(round * 1.05f)) * (1 - up);
        Down(ref p, low * (1 - .35f * up));
        p.Jaw += .17f * pull * low;
        p.Tongue += 1.0f * pull * low;
        p.Lick += .25f * pull * low;
        p.HeadTurn += .06f * Sin(t * .5f) * low;
        Grind(ref p, t * 1.35f, b.Dice[0] < .5f ? 1 : -1, up * going);
        var by = new Vector3(.05f * Sin(t * .23f), .030f + .30f * up, .04f * Sin(t * .31f)) * b.Looks.Size;
        b.NoseAt = going > .4f ? food + by : null;
        if (b.Every(t, .74f)) b.Cues.Add((up > .4f ? "chew" : "tear", .4f));
    });

    /// <summary>The head brought round, it licks its shoulder or its flank in long strokes.</summary>
    internal static readonly Act LickFlank = new("lickflank", 7.5f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float s = b.Dice[0] < .5f ? 1 : -1, k = Hump(0, 1.3f, 6.1f, 7.3f, t), rate = .95f + .2f * b.Dice[1], stroke = Sin(t * rate);
        p.Bend += s * .42f * k;
        p.NeckTurn += s * 1.0f * k;
        p.HeadTurn += s * .95f * k;
        p.Neck -= .25f * k;
        p.Head -= .10f * k;
        p.HeadRoll += s * .15f * k;
        p.Lids = Math.Max(p.Lids, .45f * k);
        p.EarsBack += .25f * k;
        float work = Hump(1.2f, 1.5f, 5.9f, 6.2f, t);
        p.Jaw += .16f * work;
        p.Tongue += (.65f + .35f * stroke) * work;
        p.Lick += (.30f + .30f * stroke) * work;
        p.Head += .07f * stroke * work;
        p.HeadTurn += s * .04f * stroke * work;
        var skin = b.Rig.Skin(Joint.Chest, new(s * .262f, .90f - .10f * b.Dice[2], -.13f + .10f * b.Dice[1]));
        if (k > .05f) b.NoseAt = b.World(skin + new Vector3(s * .085f, .040f * stroke, -.03f));
        if (t > 6.2f) b.NoseAt = null;
        if (work > .7f && b.Every(t, 1 / rate)) b.Cues.Add(("lick", .5f));
    });

    /// <summary>The muzzle goes to something: a hand held out, a calf's back.</summary>
    /// <param name="what">Where that is by now, in the world. lick: whether the tongue comes out to it.</param>
    internal static Act Smell(Func<Vector3> what, float seconds, bool lick = false) => new(lick ? "groom" : "smell", seconds, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float k = Hump(0, .8f, seconds - .9f, seconds, t), stroke = Sin(t * .9f);
        var at = what();
        var way = b.World(new(0, at.Y / b.Looks.Size - b.Up, 0)) - at;
        way = way.LengthSquared() > 1e-4f ? Vector3.Normalize(way) : Vector3.Zero;
        b.NoseAt = k > .02f ? at + way * (lick ? .10f : .05f) + new Vector3(0, (lick ? .06f : .015f) * stroke, 0) : null;
        p.EarsBack += (lick ? .2f : -.15f) * k;
        if (lick)
        {
            p.Jaw += .16f * k;
            p.Tongue += (.65f + .35f * stroke) * k;
            p.Lick += (.30f + .30f * stroke) * k;
            p.Lids = Math.Max(p.Lids, .35f * k);
            if (k > .7f && b.Every(t, 1 / .9f)) b.Cues.Add(("lick", .5f));
        }
        else if (k > .5f && b.Every(t, 1.3f)) b.Cues.Add(("snuff", .5f));
    });

    /// <summary>A calf at the udder: it drinks, and butts for more, its tail going.</summary>
    internal static Act Suckle(Func<Vector3> teat, float seconds) => new("suckle", seconds, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float k = Hump(0, .8f, seconds - .9f, seconds, t), butt = Hump(3.0f, 3.15f, 3.25f, 3.6f, t % (4.2f + b.Dice[0]));
        var at = teat();
        b.NoseAt = k > .02f ? at + new Vector3(0, -.03f + .05f * butt + .008f * Sin(t * 1.3f), 0) : null;
        p.Head += .55f * k;
        p.Neck -= .15f * k;
        p.Jaw += (.07f + .035f * Sin(t * 1.3f)) * k;
        p.Tongue += .25f * k;
        p.Lids = Math.Max(p.Lids, .35f * k);
        p.EarsOut += .2f * k;
        p.Aft -= .05f * butt;
        p.Tail += .5f * k;
        p.TailSide += .9f * Sin(t * 1.9f) * k;
        if (b.Every(t, 1 / 1.3f)) b.Cues.Add(("lick", .3f));
    });

    /// <summary>The tongue goes up into one nostril, then the other.</summary>
    internal static readonly Act LickNose = new("licknose", 2.1f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float one = Hump(.05f, .38f, .55f, .95f, t), two = b.Dice[0] < .7f ? Hump(1.0f, 1.32f, 1.5f, 1.9f, t) : 0, k = Math.Max(one, two);
        p.Jaw += .13f * k;
        p.Tongue += 1.15f * k;
        p.Lick += 1.0f * k;
        p.Grind += (b.Dice[1] < .5f ? .05f : -.05f) * (one - two);
        p.Head += .05f * k;
    });

    /// <summary>Flies: the head thrown, the ears clapped, the tail over its back.</summary>
    internal static readonly Act Flies = new("flies", 1.7f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float rate = 2.5f + .7f * b.Dice[0], k = Hump(0, .14f, .85f, 1.35f, t), s = b.Dice[1] < .5f ? 1 : -1;
        p.HeadRoll += .34f * Sin(rate * t) * k;
        p.HeadTurn += .20f * Sin(rate * t - .12f) * k;
        p.NeckRoll += .13f * Sin(rate * t - .10f) * k;
        p.Neck -= .10f * k;
        p.EarsBack += .8f * Sin(rate * 2 * t) * k;
        p.Lids = Math.Max(p.Lids, .7f * k);
        Swish(ref p, t, s, 1);
        if (b.At(t, .1f)) b.Cues.Add(("ears", .5f));
    });

    /// <summary>The tail flung up against one flank and let fall.</summary>
    internal static void Swish(ref Pose p, float t, float side, float k)
    {
        float away = Hump(0, .16f, .20f, .42f, t), over = Hump(.24f, .52f, .60f, 1.15f, t);
        p.TailSide += side * (1.9f * over - .7f * away) * k;
        p.Curl += .16f * over * k;
        p.Tail += .35f * over * k;
    }

    /// <summary>Neck out, head up, a long call from the chest.</summary>
    internal static readonly Act Moo = new("moo", 2.9f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float reach = Hump(0, .55f, 2.0f, 2.8f, t), open = Hump(.35f, .75f, 1.7f, 2.2f, t);
        p.Neck += .10f * reach;
        p.Crest -= .08f * reach;
        p.Head += .42f * reach + .03f * Sin(t * 1.6f) * open;
        p.Jaw += .27f * open;
        p.Tongue += .15f * open;
        p.Lips += .3f * open;
        p.EarsBack += .35f * reach;
        p.Breath += 1.6f * reach;
        p.Breast -= .006f * open;
        if (b.At(t, .45f)) b.Cues.Add(("moo", .9f));
    });

    /// <summary>Head high, ears forward, at something it isn't sure of.</summary>
    internal static readonly Act Alert = new("alert", 0, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float k = Ease.Step(0, .45f, t);
        p.Neck += .30f * k;
        p.Head += .05f * k;
        p.EarsBack -= .30f * k;
        p.EarsOut -= .12f * k;
        p.Lids -= .20f * k;
        p.Aft += .03f * k;
        p.Breath += .3f * k;
        if (b.At(t, 1.4f) && b.Dice[0] < .5f) b.Cues.Add(("snort", .6f));
    });

    /// <summary>A hand on its brow or under its chin: it stretches its neck out for more.</summary>
    internal static readonly Act Petted = new("petted", 0, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float k = Ease.Step(0, .9f, t), push = Sin(t * .33f), more = Ease.Step(3, 7, t);
        p.Neck += (-.02f + .05f * push) * k;
        p.Head += (.16f + .12f * more + .04f * push) * k;
        p.HeadRoll += (b.Dice[0] < .5f ? .10f : -.10f) * (1 + push) * k;
        p.Lids = Math.Max(p.Lids, (.35f + .35f * more) * k);
        p.EarsOut += .40f * k;
        p.EarsBack += .15f * k;
        p.Breath += .3f * k;
    });

    /// <summary>The horns lowered and swung at whoever comes too near.</summary>
    internal static readonly Act Toss = new("toss", 1.5f, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float low = Hump(0, .28f, .42f, .70f, t), up = Hump(.42f, .66f, .74f, 1.35f, t), s = b.Dice[0] < .5f ? 1 : -1;
        p.Neck += -.42f * low + .16f * up;
        p.Head += -.55f * low + .28f * up;
        p.HeadRoll += s * (.12f * low + .42f * up);
        p.HeadTurn += s * .22f * up;
        p.EarsBack += .8f * Math.Max(low, up);
        p.Lids -= .15f * low;
        p.Breast += .03f * low;
        p.Aft -= .03f * up;
        if (b.At(t, .45f)) b.Cues.Add(("snort", .8f));
    });

    /// <summary>Just up, it arches its back and pushes its tail out.</summary>
    internal static readonly Act Stretch = new("stretch", 3.2f, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float hump = Hump(.1f, .9f, 1.4f, 2.0f, t), long_ = Hump(1.6f, 2.2f, 2.5f, 3.1f, t);
        p.Arch += .30f * hump - .16f * long_;
        p.Neck += -.20f * hump + .10f * long_;
        p.Head += -.12f * hump + .22f * long_;
        p.Tail += .6f * Math.Max(hump, long_);
        p.Lids = Math.Max(p.Lids, .5f * hump);
        p.Breath += .6f * hump;
    });

    internal static readonly IReadOnlyDictionary<string, Act> All = new[] { Chew, Forage, LickFlank, LickNose, Flies, Moo, Alert, Petted, Toss, Stretch }.ToDictionary(a => a.Name);
}
