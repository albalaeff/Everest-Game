using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using static Everest.Core.Kathmandu.Animals.Turns;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>What a dog does with itself. Every act takes its measure from the three dice it was thrown, so that no two takes are alike.</summary>
internal static class DogActs
{
    private static float Sin(float cycles) => MathF.Sin(MathF.Tau * cycles);

    /// <summary>The whole coat shaken out, from the nose to the tail.</summary>
    internal static readonly Act Shake = new("shake", 1.55f, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float rate = 4.6f + .8f * b.Dice[0];
        float On(float late) => Hump(late, late + .18f, .95f + late, 1.25f + late, t);
        p.HeadRoll += .85f * Sin(rate * t) * On(0);
        p.NeckRoll += .42f * Sin(rate * t - .10f) * On(0);
        p.HeadTurn += .12f * Sin(rate * t + .25f) * On(0);
        p.Twist += .55f * Sin(rate * t - .22f) * On(.12f);
        p.Roll += .26f * Sin(rate * t - .42f) * On(.25f);
        p.TailSide += 1.1f * Sin(rate * t - .60f) * On(.30f);
        float low = Hump(0, .2f, 1.1f, 1.5f, t);
        p.Neck -= .55f * low;
        p.Head -= .25f * low;
        p.Lids = Math.Max(p.Lids, Hump(0, .1f, 1.0f, 1.3f, t));
        p.EarsBack += .3f * low;
        p.Rump += .015f * low;
        p.Breast += .015f * low;
        foreach (ref var paw in p.Paws) paw.Aside += .022f * low;
        if (b.At(t, .08f)) b.Cues.Add(("shake", .8f));
    });

    /// <summary>Chest down, forelegs out, rump in the air; then the hind legs out behind, one after the other.</summary>
    internal static readonly Act Stretch = new("stretch", 4.3f, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float bow = Hump(.1f, .9f, 1.7f, 2.3f, t), long_ = Hump(2.2f, 2.8f, 3.5f, 4.2f, t);
        p.Breast += .195f * bow;
        p.Rump -= .012f * bow;
        p.Aft += .075f * bow - .085f * long_;
        p.Arch -= .35f * bow + .15f * long_;
        p.Neck += .12f * bow + .25f * long_;
        p.Head += .28f * bow + .10f * long_;
        p.Tail += .8f * bow;
        p.EarsBack += .55f * bow;
        p.ForeR.Aft -= .165f * bow;
        p.ForeL.Aft -= .150f * bow;
        p.ForeR.Toes += .10f * bow;
        p.Jaw += .55f * Hump(.8f, 1.2f, 1.5f, 1.9f, t);
        p.Tongue += .5f * Hump(.8f, 1.2f, 1.5f, 1.9f, t);
        p.Lids = Math.Max(p.Lids, .95f * Hump(.7f, 1.0f, 1.6f, 2.0f, t));
        ref var hind = ref b.Dice[0] < .5f ? ref p.HindR : ref p.HindL;
        hind.Aft += .10f * long_;
        hind.Lean += .30f * long_;
        p.Rump -= .010f * long_;
    });

    /// <summary>A yawn: the jaw drops as far as it goes, the tongue curls, the eyes close.</summary>
    internal static readonly Act Yawn = new("yawn", 2.2f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float open = Hump(.15f, .85f, 1.25f, 1.75f, t);
        p.Jaw += .78f * open;
        p.Tongue += .55f * open;
        p.Lick += .35f * open;
        p.Lips += .6f * open;
        p.Head += .22f * open;
        p.Neck += .08f * open;
        p.HeadRoll += (b.Dice[0] - .5f) * .3f * open;
        p.Lids = Math.Max(p.Lids, 1.0f * Hump(.3f, .8f, 1.4f, 1.8f, t));
        p.EarsBack += .7f * open;
        if (b.At(t, .75f)) b.Cues.Add(("yawn", .5f));
    });

    /// <summary>Sitting, a hind foot goes to the neck in bursts.</summary>
    internal static readonly Act Scratch = new("scratch", 4.6f, Stance.Sit, (b, t, h) =>
    {
        ref var p = ref h.P;
        float up = Hump(.05f, .55f, 3.9f, 4.4f, t), rate = 5.6f + b.Dice[0];
        // Two or three bouts with a moment between them.
        float bout = Math.Max(Hump(.5f, .65f, 1.6f, 1.75f, t), Math.Max(Hump(2.0f, 2.12f, 2.9f, 3.0f, t), b.Dice[1] < .6f ? Hump(3.2f, 3.3f, 3.75f, 3.9f, t) : 0));
        float beat = Sin(rate * t), s = b.Dice[2] < .5f ? 1 : -1;
        p.Roll -= s * .20f * up;
        p.Aside -= s * .035f * up;
        p.Bend += s * .42f * up;
        p.Twist += s * .12f * up;
        p.Neck -= .42f * up;
        p.Head -= .10f * up;
        p.NeckTurn += s * .10f * up;
        p.HeadTurn += s * (.25f * up + .03f * beat * bout);
        p.HeadRoll += s * (.42f * up + .06f * beat * bout);
        p.Lids = Math.Max(p.Lids, .62f * up);
        p.EarsBack += .4f * up;
        p.Lips += .5f * bout;
        ref var hind = ref s > 0 ? ref p.HindR : ref p.HindL;
        var skin = b.Rig.Skin(Joint.Chest, new(s * .088f, .50f, -.150f));
        var paw = skin + new Vector3(s * .012f, -.030f, .030f) + new Vector3(s * .004f, .024f, .018f) * (beat * bout);
        hind = new Paw { Held = up, Firm = 1, At = paw, Lean = .95f + .30f * beat * bout, Toes = .75f + .35f * beat * bout, Out = .8f, Splay = 0 };
        if (bout > .5f && b.Every(t, 1 / rate)) b.Cues.Add(("scratch", .5f));
    });

    /// <summary>Nose down over the ground, now here, now there.</summary>
    internal static readonly Act Sniff = new("sniff", 0, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float seek = t * .32f + b.Dice[0] * 9;
        float side = .11f * MathF.Sin(seek * 2.3f) + .06f * MathF.Sin(seek * 5.9f + 1), ahead = -.545f - .05f * MathF.Sin(seek * 1.7f + 2) - .02f * MathF.Sin(seek * 7.3f);
        Down(ref p, 1);
        p.HeadTurn += side * .8f;
        // Little quick breaths move the nose.
        float quick = .0022f * Sin(t * 4.3f);
        b.NoseAt = b.World(new(side, .020f + .008f * (1 + MathF.Sin(seek * 4.1f)) + quick, ahead));
        p.EarsBack += .10f;
        p.Lids = Math.Max(p.Lids, .18f);
        if (b.Every(t, 1.9f + b.Dice[1])) b.Cues.Add(("sniff", .35f));
    });

    /// <summary>The nose goes to something: a hand, a wheel, another dog.</summary>
    /// <param name="what">Where that is by now, in the world.</param>
    internal static Act Smell(Func<Vector3> what, float seconds) => new("smell", seconds, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float k = Hump(0, .4f, seconds - .5f, seconds, t);
        var at = what();
        var way = b.World(new(0, at.Y / b.Looks.Size - b.Up, 0)) - at;
        way = way.LengthSquared() > 1e-4f ? Vector3.Normalize(way) : Vector3.Zero;
        // Almost touching, here and there, in little quick breaths.
        b.NoseAt = k > .02f ? at + way * (.030f + .010f * Sin(t * 4.3f)) + new Vector3(.018f * Sin(t * .9f), .022f * Sin(t * .67f), .018f * Sin(t * .53f)) : null;
        p.EarsBack += .15f * k;
        p.Lids = Math.Max(p.Lids, .15f * k);
        p.Head += .02f * Sin(t * 4.3f) * k;
        if (k > .5f && b.Every(t, .95f)) b.Cues.Add(("sniff", .4f));
    });

    // The neck down, the shoulders with it.
    private static void Down(ref Pose p, float k)
    {
        p.Breast += .085f * k;
        p.Rump += .008f * k;
        p.Neck -= 1.35f * k;
        p.Crest -= .15f * k;
        p.Head -= 1.0f * k;
        p.Tail += .12f * k;
    }

    /// <summary>Where the food lies, in the world. It is eaten from there.</summary>
    internal static Act Eat(Vector3 food, float seconds) => new("eat", seconds, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float going = 1 - Ease.Step(seconds - .8f, seconds - .3f, t);
        Down(ref p, going);
        // A few bites, then the head comes up a little to swallow.
        float round = t % 3.4f, gulp = Hump(2.5f, 2.8f, 3.0f, 3.35f, round), bite = Sin(t * 2.7f);
        p.Jaw += (.13f + .13f * bite) * going;
        p.HeadRoll += .14f * Sin(t * .63f) * going;
        p.Tongue += .25f * Math.Max(0, Sin(t * 2.7f - .3f)) * going;
        p.Head += .25f * gulp;
        p.EarsBack += .18f;
        p.Wag += .10f;
        var by = new Vector3(.02f * Sin(t * .41f), .018f + .05f * gulp + .006f * Math.Max(0, bite), .02f * Sin(t * .77f)) * b.Looks.Size;
        b.NoseAt = going > .4f ? food + by : null;
        if (b.Every(t, 1 / 2.7f)) b.Cues.Add(("chew", .4f));
    });

    /// <summary>Two to four barks at what it looks at.</summary>
    internal static readonly Act Bark = new("bark", 2.0f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        int many = 2 + (int)(b.Dice[0] * 2.9f);
        float gap = .36f + .16f * b.Dice[1];
        float ready = Hump(0, .15f, many * gap + .1f, many * gap + .4f, t);
        p.EarsBack -= .30f * ready;
        p.Lids -= .2f * ready;
        p.Tail += .35f * ready;
        p.Neck += .06f * ready;
        p.Breath += .8f * ready;
        for (int i = 0; i < many; i++)
        {
            float u = t - .16f - i * gap;
            if (u is < 0 or > .30f) continue;
            // Down to load, then the head is flung up and forward as the jaw snaps open.
            float open = Hump(.02f, .07f, .12f, .24f, u), kick = Hump(.02f, .08f, .10f, .28f, u), load = Hump(0, .03f, .03f, .08f, u);
            p.Jaw += .52f * open;
            p.Lips += .7f * open;
            p.Head += .22f * kick - .06f * load;
            p.Neck += .13f * kick - .06f * load;
            p.Breast -= .014f * kick - .008f * load;
            p.Aft += .012f * kick;
            p.Tongue += .25f * open;
            if (b.At(t, .16f + i * gap + .05f)) b.Cues.Add(("bark", .85f + .15f * b.Dice[2]));
        }
    });

    /// <summary>Its nose to the sky.</summary>
    internal static readonly Act Howl = new("howl", 5.2f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float up = Hump(.1f, .9f, 4.2f, 5.0f, t), wave = .04f * Sin(t * .8f);
        p.Neck += (.42f + wave) * up;
        p.Crest += .20f * up;
        p.Head += (.95f + wave) * up;
        p.Jaw += (.26f + .05f * Sin(t * 1.3f)) * Hump(.6f, 1.0f, 3.9f, 4.3f, t);
        p.EarsBack += .9f * up;
        p.Lids = Math.Max(p.Lids, .7f * up);
        if (b.At(t, .75f)) b.Cues.Add(("howl", 1));
    });

    /// <summary>Lying, it licks a forepaw.</summary>
    internal static readonly Act LickPaw = new("lickpaw", 0, Stance.Lie, (b, t, h) =>
    {
        ref var p = ref h.P;
        float s = b.Dice[0] < .5f ? 1 : -1, lick = t * 1.75f, stroke = Sin(lick), rest = Hump(3.1f, 3.4f, 3.9f, 4.3f, t % 5.1f);
        p.Neck -= 1.15f;
        p.Crest -= .25f;
        p.Head -= .75f;
        p.HeadTurn -= s * .20f;
        p.NeckTurn += s * .12f;
        p.HeadRoll += s * .28f;
        p.Lids = Math.Max(p.Lids, .45f);
        p.EarsBack += .25f;
        float work = 1 - rest;
        p.Jaw += (.17f + .05f * stroke) * work;
        p.Tongue += (.55f + .5f * stroke) * work;
        p.Lick += .10f * work;
        p.Head += (.05f * stroke + .12f * rest) * 1;
        ref var paw = ref s > 0 ? ref p.ForeR : ref p.ForeL;
        paw.At += new Vector3(-s * .012f, .020f, .030f);
        paw.Lean += .10f;
        b.NoseAt = b.World(paw.At + new Vector3(s * .004f, .062f + .022f * rest + .004f * stroke, .035f + .010f * stroke));
        if (work > .7f && b.Every(t, 1 / 1.75f)) b.Cues.Add(("lick", .3f));
    });

    /// <summary>The tongue goes over the nose, once or twice.</summary>
    internal static readonly Act LickNose = new("licknose", .9f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float one = Hump(.05f, .18f, .24f, .40f, t), two = b.Dice[0] < .5f ? Hump(.42f, .54f, .58f, .75f, t) : 0, k = Math.Max(one, two);
        p.Jaw += .15f * k;
        p.Tongue += 1.0f * k;
        p.Lick += .95f * k;
    });

    /// <summary>Its head on one side at something it doesn't understand.</summary>
    internal static readonly Act Tilt = new("tilt", 1.9f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float s = b.Dice[0] < .5f ? 1 : -1, k = Hump(0, .22f, 1.3f + .3f * b.Dice[1], 1.85f, t);
        p.HeadRoll += s * .46f * k;
        p.EarsBack -= .32f * k;
        p.Lids -= .12f * k;
    });

    /// <summary>Elbows down, rump up, all of the tail going: come on.</summary>
    internal static readonly Act Bow = new("bow", 2.4f, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float k = Hump(0, .22f, 1.9f, 2.3f, t), hop = MathF.Abs(Sin(t * 1.6f)) * k;
        p.Breast += .205f * k - .025f * hop;
        p.Aft += .055f * k;
        p.Arch -= .18f * k;
        p.Neck += .22f * k;
        p.Head += .30f * k;
        p.Tail += .75f * k;
        p.Wag += 1.1f * k;
        p.Jaw += .20f * k;
        p.Tongue += .25f * k;
        p.EarsBack += .15f * k;
        p.ForeR.Aft -= .135f * k;
        p.ForeL.Aft -= .125f * k;
        p.ForeR.Aside += .03f * k;
        p.ForeL.Aside += .03f * k;
        p.Bend += .20f * Sin(t * .8f) * k;
        if (b.At(t, .7f)) b.Cues.Add(("yip", .7f));
    });

    /// <summary>Mouth open, tongue out, for as long as it is hot.</summary>
    internal static readonly Act Pant = new("pant", 0, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float k = Ease.Step(0, .5f, t), shut = Hump(5.2f, 5.35f, 5.9f, 6.1f, t % 9.1f);
        p.Jaw += .30f * k * (1 - shut);
        p.Tongue += 1.0f * k * (1 - shut);
        p.Lips += .35f * k * (1 - shut);
        p.EarsBack += .12f * k;
        if (b.Every(t, .9f)) b.Cues.Add(("pant", .35f));
    });

    /// <summary>A hand on its head: it leans into it, ears back, eyes half shut.</summary>
    internal static readonly Act Petted = new("petted", 0, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        // The hand makes a stroke every 1.75 s. Some dogs press up to meet
        // it, others settle to one side or barely lift their chin.
        float k = Ease.Step(0, .5f, t), more = Ease.Step(2.5f, 5, t);
        float lean = b.Dice[0] < .33f ? -1 : b.Dice[0] < .67f ? 0 : 1;
        float push = Sin(t / 1.75f - .08f * b.Dice[2]) * (.6f + .4f * b.Dice[1]);
        p.EarsBack += .75f * k;
        p.Lids = Math.Max(p.Lids, (.38f + .30f * more + .10f * push) * k);
        p.Neck += (-.07f + .036f * push) * k;
        p.Head += (.12f + .045f * push) * k;
        p.HeadRoll += (.080f * push + .07f * lean * more) * k;
        p.Wag += (.23f - .12f * more) * k;
        p.Aside += .006f * push * k;
        p.Roll += .013f * push * k;
        p.Rump += .010f * k;
        if (b.Dice[1] < .6f)
        {
            p.Jaw += .22f * more;
            p.Tongue += .7f * more;
        }
    });

    /// <summary>Lying, its chin on its paws.</summary>
    internal static readonly Act Rest = new("rest", 0, Stance.Lie, (b, t, h) =>
    {
        ref var p = ref h.P;
        float s = (b.Dice[0] - .5f) * 2, k = Ease.Step(0, 1.2f, t), asleep = Ease.Step(3, 7, t) * (b.Dice[1] < .7f ? 1 : .6f);
        p.Neck -= 1.35f * k;
        p.Crest -= .10f * k;
        p.Head += .04f * k;
        p.NeckTurn += .22f * s * k;
        p.Lids = Math.Max(p.Lids, asleep * (1 - Hump(.2f, .35f, 1.4f, 2.2f, t % (11 + 8 * b.Dice[2]))));
        p.EarsBack += .25f * k;
        b.NoseAt = b.World(new(.070f * s, .058f, -.400f));
    });

    /// <summary>Low, ears flat, tail under: away from what frightened it.</summary>
    internal static readonly Act Cower = new("cower", 1.1f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        if (b.At(t, .06f) && b.Dice[0] < .6f) b.Cues.Add(("yip", .8f));
        float k = Hump(0, .10f, .6f, 1.1f, t);
        p.Rump += .075f * k;
        p.Breast += .050f * k;
        p.Arch += .30f * k;
        p.Neck -= .55f * k;
        p.Head -= .05f * k;
        p.Tail -= 1.1f * k;
        p.Curl -= .10f * k;
        p.EarsBack += 1.0f * k;
        p.Lids -= .25f * k;
    });

    /// <summary>Head up, ears forward, not a hair moving.</summary>
    internal static readonly Act Alert = new("alert", 2.6f, null, (b, t, h) =>
    {
        ref var p = ref h.P;
        float k = Hump(0, .2f, 2.0f, 2.6f, t);
        p.Neck += .16f * k;
        p.Head += .02f * k;
        p.EarsBack -= .38f * k;
        p.Lids -= .16f * k;
        p.Tail += .35f * k;
        p.Rump -= .006f * k;
    });

    /// <summary>One leg up against a post on its right (1) or left (-1).</summary>
    internal static Act Mark(float s) => new("mark", 3.0f, Stance.Stand, (b, t, h) =>
    {
        ref var p = ref h.P;
        float k = Hump(.1f, .6f, 2.3f, 2.8f, t);
        p.Aside -= s * .045f * k;
        p.Roll -= s * .20f * k;
        p.Turn += s * .12f * k;
        p.Rump += .015f * k;
        p.Tail += .30f * k;
        p.HeadTurn += s * .25f * k;
        ref var hind = ref s > 0 ? ref p.HindR : ref p.HindL;
        hind = new Paw { Held = k, Firm = k, At = new(s * .235f, .255f, .360f), Lean = -.55f, Toes = -.35f, Out = 2.6f };
    });

    internal static IReadOnlyDictionary<string, Act> All { get; } = new[] { Shake, Stretch, Yawn, Scratch, Sniff, Bark, Howl, LickPaw, LickNose, Tilt, Bow, Pant, Petted, Rest, Cower, Alert, Mark(1), Eat(default, 8) }.ToDictionary(a => a.Name);
}
