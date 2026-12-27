using System;
using System.Numerics;
using static System.MathF;
using static Everest.Core.Swayambhu.Monkeys.Turns;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>What sets one monkey's bearing apart from the next one's: chosen once, for life.</summary>
public sealed record Manner(float Seed, float Hunch, float Splay, float Tempo, int Sit, bool Left)
{
    public static Manner Of(Random dice) => new(dice.NextSingle() * 100, dice.NextSingle(), dice.NextSingle(), .85f + .3f * dice.NextSingle(), dice.Next(5), dice.Next(3) == 0);
    /// <summary>The hand it eats and reaches with, and the other one.</summary>
    public Paw Hand => Left ? Paw.HandL : Paw.HandR;
    public Paw Other => Left ? Paw.HandR : Paw.HandL;
    public Paw Foot => Left ? Paw.FootL : Paw.FootR;
    internal float Side => Left ? -1 : 1;
}

/// <summary>How a macaque holds itself in everything it does. Each writes a pose for a moment t, in seconds since the act
/// began. The movements follow film of free-ranging rhesus macaques; docs/swayambhu-design.md lists them.</summary>
public static class Stances
{
    private static float Wave(float x) => .5f - .5f * Cos(Tau * x);
    /// <summary>Up between a and b, held, and down between c and d.</summary>
    private static float Hump(float t, float a, float b, float c, float d) => Ease(a, b, t) * (1 - Ease(c, d, t));

    // Everyone alive breathes, blinks and shifts a little.
    private static void Live(Pose p, float t, Manner m, float calm = 1)
    {
        p.Breath = Sin(t * 2.6f * m.Tempo + m.Seed) * calm;
        float blink = (t * .23f * m.Tempo + m.Seed) % 1, twice = (t * .31f + m.Seed * 1.7f) % 1;
        p.Lids = Max(p.Lids, Max(Hump(blink, .02f, .035f, .04f, .065f), .9f * Hump(twice, .52f, .535f, .54f, .565f)));
        p.Spine += new Vector3(.03f * Drift(t * .5f, m.Seed), .05f * Drift(t * .37f, m.Seed + 4), .02f * Drift(t * .43f, m.Seed + 9));
        p.Neck += new Vector3(.05f * Drift(t * .45f, m.Seed + 13), .06f * Drift(t * .33f, m.Seed + 17), 0);
        // Now and then the ears twitch back, and the brows go up for a moment.
        p.Ears = Max(p.Ears, .55f * Hump((t * .19f * m.Tempo + m.Seed * 2.3f) % 1, .30f, .325f, .335f, .39f));
        p.Brow = Max(p.Brow, .6f * calm * Hump((t * .083f + m.Seed * 3.1f) % 1, .60f, .615f, .65f, .68f));
    }

    public static void Stand(Pose p, float t, Manner m)
    {
        p.Stand();
        p.Spine = new(-.06f - .06f * m.Hunch, 0, 0);
        Live(p, t, m);
        p.TailPose = (.1f, .15f * Drift(t * .6f, m.Seed + 2), .05f, .1f);
    }

    /// <summary>Walking and running: the body goes with the legs' beat. V is for a grown male, beat a stride's number.</summary>
    public static void Go(Pose p, float t, Manner m, float v, float beat, float carry)
    {
        p.Stand();
        float run = Ease(1.35f, 2.2f, v), fast = Ease(2.2f, 5, v), a = Tau * beat, walk = Ease(0, .5f, v) * (1 - run);
        p.Pelvis = new(.010f * Sin(a) * walk, .345f - .012f * run - .03f * fast + .008f * Cos(2 * a + .6f) * walk + (.018f + .028f * fast) * Sin(a - .5f) * run, .140f);
        // At a gallop the back bends and stretches with every bound.
        p.PelvisTurn = new((-.10f * Sin(a + .5f) - .05f) * run - .16f * fast * Sin(a + .5f), .055f * Sin(a) * walk, .05f * Sin(a + .4f) * walk);
        p.Spine = new(-.09f - .05f * m.Hunch + (.24f + .32f * fast) * Sin(a + .5f) * run - .06f * run, -.09f * Sin(a) * walk, -.05f * Sin(a + .4f) * walk);
        p.Neck = new(.02f - .10f * run - .10f * fast - (.08f + .12f * fast) * Sin(a + .5f) * run + .03f * Cos(2 * a) * walk, .03f * Sin(a) * walk, 0);
        p.Head = new(-.03f + .06f * fast - .04f * Cos(2 * a) * walk, 0, 0);
        p.Pair(true, Contact.Ground, new(.056f, 0, -.170f), curl: .12f);
        p.Pair(false, Contact.Ground, new(.052f, 0, .120f), curl: .12f);
        p.TailPose = (Mix(.12f, .75f, run) + .3f * carry, .22f * Sin(a) * walk, Mix(.05f, -.35f, run) - .25f * carry, .2f + .3f * carry);
        p.Jaw = .05f * fast;
        p.Ears = .7f * run;
        Live(p, t, m, 1 + run);
    }

    /// <summary>Up on a wall or a trunk: the same gait, close to it, with arms and legs wide.</summary>
    public static void Climb(Pose p, float t, Manner m, float beat, float v)
    {
        p.Stand();
        float a = Tau * beat, go = Ease(0, .3f, v);
        p.Pelvis = new(.014f * Sin(a) * go, .135f + .012f * Cos(2 * a) * go, .110f);
        p.PelvisTurn = new(.16f, .10f * Sin(a) * go, 0);
        p.Spine = new(-.02f, -.16f * Sin(a) * go, 0);
        // It looks where its hands go.
        p.Neck = new(.10f, 0, 0);
        p.Head = new(.02f, 0, 0);
        p.Pair(true, Contact.Ground, new(.088f, 0, -.300f), new(0, -.15f, 0), .45f, .5f);
        p.Pair(false, Contact.Ground, new(.100f, 0, .125f), new(0, -.35f, 0), .5f, .75f);
        p.TailPose = (.10f, .2f * Sin(a), .1f, .1f);
        Live(p, t, m);
        p.Looks = .35f;
    }

    /// <summary>Sitting on its seat pads. Five ways of it, from upright to asleep on its knees.</summary>
    public static void Sit(Pose p, float t, Manner m, float doze = 0)
    {
        p.Stand();
        float hunch = .35f + .4f * m.Hunch + .45f * doze, wide = .062f + .028f * m.Splay;
        p.Pelvis = new(.006f * Drift(t * .2f, m.Seed), .083f, .058f);
        p.PelvisTurn = new(1.42f - .25f * hunch, .06f * Drift(t * .11f, m.Seed + 3), .03f * Drift(t * .17f, m.Seed + 5));
        p.Spine = new(-.34f - .62f * hunch, .05f * Drift(t * .13f, m.Seed + 6), 0);
        p.Neck = new(-.34f - .35f * doze, 0, 0);
        p.Head = new(-.34f + .10f * hunch - .45f * doze, 0, .10f * doze * m.Side);
        // The knees stand in front of the chest and the soles lie flat.
        p.Pair(false, Contact.Ground, new(wide, 0, -.172f - .018f * m.Splay), new(0, -.16f - .25f * m.Splay, 0), .12f, .12f + .4f * m.Splay);
        float knee = .185f;
        switch (m.Sit)
        {
            case 0: // both forearms on the knees, hands hanging
                p.Pair(true, Contact.Free, new(wide + .002f, knee - .030f, -.185f), new(-.95f, .15f, 0), .35f, .25f);
                break;
            case 1: // both hands on the ground between the feet
                p.Pair(true, Contact.Ground, new(.024f, 0, -.200f), new(0, .15f, 0), .2f, .1f);
                p.Spine += new Vector3(-.14f, 0, 0);
                break;
            case 2: // one hand holds the other foot, one rests on a knee
                p.Put(m.Hand, Contact.Free, new(m.Side * (wide + .006f), knee, -.165f), new(-.65f, 0, 0), .4f, .25f);
                p.Put(m.Other, Contact.Free, new(-m.Side * (wide - .010f), .046f, -.185f), new(-.35f, m.Side * -.3f, 0), .6f, .15f);
                p.Spine += new Vector3(-.10f, 0, m.Side * -.05f);
                break;
            case 3: // hands on the shins, a little drawn up
                p.Pair(true, Contact.Free, new(wide + .014f, .120f, -.165f), new(-.75f, .45f, 0), .55f, .4f);
                break;
            default: // one straight arm props it at the side
                p.Put(m.Other, Contact.Ground, new(-m.Side * .125f, 0, -.060f), new(0, m.Side * -.35f, 0), .15f, .1f);
                p.Put(m.Hand, Contact.Free, new(m.Side * (wide + .004f), knee - .02f, -.180f), new(-.85f, 0, 0), .35f, .25f);
                p.Spine += new Vector3(0, 0, m.Side * -.12f);
                break;
        }
        p.TailPose = (1.12f, m.Side * .35f, .20f, 0);
        p.Lids = Max(.14f, .98f * doze);
        p.Looks = 1 - doze;
        Live(p, t, m, .8f);
        if (doze > .5f) p.Head += new Vector3(-.10f * Max(0, Sin(t * .5f + m.Seed)), 0, 0);
    }

    /// <summary>Eats what it holds: bites, chews, turns it, looks round.</summary>
    public static void Eat(Pose p, float t, Manner m)
    {
        Sit(p, t, m);
        float turn = (t * .30f * m.Tempo + m.Seed) % 1, bite = Hump(turn, .02f, .14f, .30f, .42f);
        Vector3 rest = new(m.Side * .035f, .215f, -.195f), mouth = new(m.Side * .012f, .335f, -.190f);
        p.Put(m.Hand, Contact.Free, Vector3.Lerp(rest, mouth, bite), new(.55f + .25f * bite, m.Side * .55f, m.Side * 1.3f), .8f, .45f);
        if (m.Sit % 2 == 0) p.Put(m.Other, Contact.Free, Vector3.Lerp(rest with { X = -m.Side * .025f, Y = .19f }, mouth with { X = -m.Side * .012f, Y = .318f }, bite * .8f), new(.45f, -m.Side * .55f, -m.Side * 1.2f), .7f, .45f);
        p.Neck += new Vector3(-.16f * bite, 0, 0);
        p.Jaw = bite > .5f ? .55f * Hump(turn, .08f, .13f, .17f, .20f) : .16f * Wave(t * 2.3f * m.Tempo) * Ease(.36f, .46f, turn) + .05f;
        p.Pout = .55f * Hump(turn, .06f, .11f, .15f, .22f) + .18f * Wave(t * 2.3f * m.Tempo + .4f);
        p.Looks = 1 - .9f * bite;
    }

    /// <summary>Picks small things off the ground and puts them into its mouth. At is where they lie; which hand works changes.</summary>
    public static void Forage(Pose p, float t, Manner m)
    {
        float beat = t * .62f * m.Tempo + m.Seed;
        float turn = beat - Floor(beat);
        bool swap = Floor(beat) % 5 >= 3;
        var hand = swap ? m.Other : m.Hand;
        float s = swap ? -m.Side : m.Side, dig = Hump(turn, .0f, .16f, .40f, .60f), bite = Hump(turn, .50f, .64f, .74f, .90f);
        if (m.Sit < 2)
        {
            // Standing on three, head low.
            p.Stand();
            p.Pelvis = new(0, .330f, .140f);
            p.PelvisTurn = new(-.12f, 0, 0);
            p.Spine = new(-.42f, .10f * s * dig, 0);
            p.Neck = new(-.52f + .25f * bite, 0, 0);
            p.Head = new(-.30f, 0, 0);
            float reach = .03f * Drift(Floor(beat) * 1.7f, m.Seed);
            Vector3 low = new(s * (.030f + reach), .017f, -.275f), mouth = new(s * .008f, .155f, -.285f);
            p.Put(hand, dig + bite > .02f ? Contact.Free : Contact.Ground, Vector3.Lerp(low + Vector3.UnitY * .03f * (1 - dig), mouth, bite), new(-.15f + .9f * bite, s * .4f, s * 1.1f * bite), .25f + .65f * Ease(.22f, .36f, turn) * (1 - Ease(.8f, .92f, turn)), .3f);
            Live(p, t, m);
            p.TailPose = (.05f, .2f * Drift(t * .5f, m.Seed), .1f, 0);
        }
        else
        {
            Sit(p, t, m);
            p.PelvisTurn += new Vector3(-.14f * dig, 0, 0);
            p.Spine += new Vector3(-.40f * dig, .10f * s * dig, 0);
            float reach = Drift(Floor(beat) * 1.7f, m.Seed);
            Vector3 low = new(s * (.045f + .05f * reach), .017f, -.215f - .025f * reach), mouth = new(s * .010f, .325f, -.190f);
            p.Put(swap ? m.Hand : m.Other, Contact.Ground, new(-s * .092f, 0, -.150f), new(0, s * .25f, 0), .15f, .1f);
            p.Put(hand, Contact.Free, Vector3.Lerp(Vector3.Lerp(new(s * .06f, .10f, -.2f), low, dig), mouth, bite), new(-.2f + .8f * bite, s * .3f, s * 1.2f * bite), .25f + .65f * Ease(.22f, .36f, turn) * (1 - Ease(.8f, .92f, turn)), .4f);
        }
        p.Jaw = .35f * Hump(turn, .55f, .62f, .68f, .74f) + .14f * Wave(t * 2.6f) * (1 - dig);
        p.Pout = .6f * Hump(turn, .52f, .62f, .68f, .76f);
        p.Looks = .25f * (1 - dig) * (1 - bite);
        p.Head += new Vector3(-.12f * dig, 0, 0);
    }

    /// <summary>Scratches its side with a hind foot, in bursts, leaning into it with its eyes half shut.</summary>
    public static void Scratch(Pose p, float t, Manner m)
    {
        Sit(p, t, m);
        float s = m.Side, on = Ease(0, .35f, t), burst = Ease(-.2f, .3f, Sin(t * 3.4f + .6f)), rub = Sin(t * Tau * 7.2f) * burst;
        p.PelvisTurn += new Vector3(-.10f * on, 0, s * .22f * on);
        p.Spine += new Vector3(0, -s * .16f * on, -s * .34f * on);
        p.Put(m.Foot, Contact.Free, new(s * (.112f - .004f * rub), .185f + .022f * rub, -.035f + .020f * rub), new(1.15f, s * .9f, s * .7f), .55f, 1.2f);
        p.Put(m.Other, Contact.Ground, new(-s * .100f, 0, -.085f), new(0, s * .2f, 0), .12f, .1f);
        p.Put(m.Hand, Contact.Ground, new(s * .022f, 0, -.225f), new(0, s * .1f, 0), .15f, .1f);
        p.Neck += new Vector3(.12f * on, -s * .18f * on, s * .22f * on);
        p.Lids = Max(p.Lids, .55f * on);
        p.Jaw = .06f * on;
        p.Grin = .22f * on;
        p.Ears = .6f * on;
        p.Looks = .2f;
    }

    /// <summary>Scratches an arm or its chest with a hand.</summary>
    public static void Pick(Pose p, float t, Manner m)
    {
        Sit(p, t, m);
        float s = m.Side, rub = Sin(t * Tau * 4.6f) * Ease(-.1f, .4f, Sin(t * 2.2f));
        p.Put(m.Other, Contact.Free, new(-s * .085f, .150f, -.165f), new(-.7f, 0, 0), .3f, .5f);
        p.Put(m.Hand, Contact.Free, new(-s * (.074f - .006f * rub), .215f + .020f * rub, -.120f), new(-.3f, s * 1.0f, -s * .7f), .62f, .7f);
        p.Neck += new Vector3(-.22f, s * .28f, 0);
        p.Looks = .15f;
    }

    /// <summary>Goes through another's coat with both hands. Where is the place it works at, in its own space.</summary>
    public static void Groom(Pose p, float t, Manner m, Vector3 where)
    {
        Sit(p, t, m);
        p.Contacts[0] = p.Contacts[1] = Contact.Free;
        float beat = t * 1.15f * m.Tempo, part = Sin(beat * Tau), pinch = Hump(beat % 1, .3f, .45f, .55f, .7f);
        // Now and then something is found and eaten.
        float find = (t * .11f + m.Seed) % 1, bite = Hump(find, .80f, .86f, .91f, .96f);
        p.PelvisTurn += new Vector3(-.12f, 0, 0);
        p.Spine += new Vector3(-.18f, 0, 0);
        var mouth = new Vector3(m.Side * .010f, .325f, -.205f);
        var work = where + new Vector3(m.Side * (.018f + .014f * part), .012f * Sin(beat * 2.1f), 0);
        p.Put(m.Hand, Contact.Free, Vector3.Lerp(work, mouth, bite), new(-.05f + .4f * bite, m.Side * .65f, m.Side * .55f), .35f + .4f * pinch, .55f);
        p.Put(m.Other, Contact.Free, where + new Vector3(-m.Side * (.026f + .010f * part), -.012f, .002f), new(-.10f, -m.Side * .6f, -m.Side * .5f), .28f, .55f);
        p.Neck += new Vector3(-.10f, 0, .06f * Sin(t * .7f));
        // Its lips smack softly.
        float smack = Ease(-.3f, .3f, Sin(t * .8f + m.Seed));
        p.Jaw = .09f * Wave(t * 5.5f) * smack;
        p.Pout = (.35f + .45f * Wave(t * 5.5f + .5f)) * smack;
        p.Looks = .75f;
        p.Lids = Max(p.Lids, .22f);
    }

    /// <summary>Being groomed: slack, eyes nearly shut, an arm lifted for more.</summary>
    public static void Enjoy(Pose p, float t, Manner m)
    {
        Sit(p, t, m);
        float s = m.Side, lift = Ease(-.2f, .5f, Sin(t * .21f + m.Seed));
        p.Spine += new Vector3(-.22f, 0, s * .10f * lift);
        p.Neck += new Vector3(-.18f, -s * .15f, s * .12f);
        p.Put(m.Hand, Contact.Free, Vector3.Lerp(new(s * .078f, .155f, -.160f), new(s * .135f, .285f, -.165f), lift), new(-.6f + .5f * lift, 0, 0), .3f, .5f + .6f * lift);
        p.Lids = Max(p.Lids, .62f + .3f * lift);
        p.Looks = .1f;
    }

    /// <summary>Flat on its belly on something warm, limbs hanging down each side.</summary>
    public static void Sprawl(Pose p, float t, Manner m)
    {
        p.Stand();
        p.Pelvis = new(0, .088f, .150f);
        p.PelvisTurn = new(-.02f, 0, .05f * m.Side);
        p.Spine = new(-.10f, .12f * m.Side, 0);
        p.Neck = new(-.10f, .35f * m.Side, 0);
        p.Head = new(-.10f, .25f * m.Side, .25f * m.Side);
        p.Pair(true, Contact.Free, new(.125f, -.035f, -.200f), new(-.5f, -.3f, -.4f), .35f, .5f);
        p.Pair(false, Contact.Free, new(.130f, -.030f, .110f), new(-.4f, -.5f, -.3f), .35f, .8f);
        p.TailPose = (.10f, .2f * Drift(t * .5f, m.Seed), .10f, 0);
        p.Lids = .5f + .4f * Drift(t * .2f, m.Seed);
        p.Looks = .4f;
        Live(p, t, m, .8f);
    }

    /// <summary>Up on its hind legs to see further, or to ask.</summary>
    public static void Rise(Pose p, float t, Manner m, float up = 1)
    {
        p.Stand();
        float sway = .012f * Drift(t * 1.1f, m.Seed);
        p.Pelvis = new(sway, .345f + .012f * up, .045f);
        p.PelvisTurn = new(1.12f, 0, sway * 2);
        p.Spine = new(-.02f - .15f * m.Hunch, 0, 0);
        p.Neck = new(-.42f, 0, 0);
        p.Head = new(-.42f, 0, 0);
        p.Pair(false, Contact.Ground, new(.064f, 0, .020f), new(0, -.2f, 0), .1f, .15f);
        p.Pair(true, Contact.Free, new(.075f, .335f, -.170f), new(-1.1f, .2f, 0), .4f, .3f);
        p.TailPose = (.65f, 0, .05f, 0);
        Live(p, t, m);
    }

    /// <summary>Asks a visitor for food: a hand held out, palm up, eyes on the bag.</summary>
    public static void Beg(Pose p, float t, Manner m, float standing)
    {
        if (standing > .5f) Rise(p, t, m);
        else Sit(p, t, m);
        float s = m.Side, high = standing > .5f ? .47f : .27f, far = standing > .5f ? -.235f : -.300f, ask = Ease(0, .6f, t) * (.8f + .2f * Sin(t * 2.1f));
        p.Put(m.Hand, Contact.Free, Vector3.Lerp(new(s * .07f, high * .7f, -.18f), new(s * .045f, high + .012f * Sin(t * 5), far), ask), new(.35f, s * .1f, s * 2.6f), .12f + .25f * Wave(t * .9f), .35f);
        // It coos, its lips round.
        float coo = Hump((t * .27f + m.Seed) % 1, .1f, .2f, .45f, .6f);
        p.Jaw = .05f + .10f * coo;
        p.Pout = .9f * coo;
        p.Brow = .5f + .5f * coo;
        p.Looks = 1;
    }

    /// <summary>A quick lunge with both arms at something, on the way past.</summary>
    public static void Snatch(Pose p, float t, Manner m, Vector3 what)
    {
        Rise(p, t, m);
        float go = Hump(t, 0, .13f, .22f, .5f);
        p.PelvisTurn = new(Mix(1.0f, .85f, go), 0, 0);
        p.Spine = new(.12f * go, 0, 0);
        p.Neck = new(-.20f, 0, 0);
        p.Put(m.Hand, Contact.Free, Vector3.Lerp(new(m.Side * .05f, .40f, -.20f), what, go), new(.35f, m.Side * .3f, m.Side * .4f), .1f + .8f * Ease(.12f, .2f, t), .3f);
        p.Put(m.Other, Contact.Free, Vector3.Lerp(new(-m.Side * .05f, .38f, -.18f), what + new Vector3(-m.Side * .05f, -.02f, .03f), go * .8f), new(.2f, -m.Side * .3f, -m.Side * .4f), .1f + .6f * Ease(.14f, .22f, t), .3f);
        p.Brow = 1;
        p.Jaw = .25f;
        p.Pout = .4f;
        p.Ears = .8f;
    }

    /// <summary>Stares with brows up and mouth open, stiff on its arms, and lunges a little: the last warning before a chase.</summary>
    public static void Threaten(Pose p, float t, Manner m)
    {
        p.Stand();
        float bob = Hump((t * .85f) % 1, .1f, .2f, .3f, .5f);
        p.Pelvis = new(0, .335f, .150f - .02f * bob);
        p.PelvisTurn = new(-.06f - .10f * bob, 0, 0);
        p.Spine = new(-.02f, 0, 0);
        p.Neck = new(-.28f - .16f * bob, 0, 0);
        p.Head = new(.16f + .10f * bob, 0, 0);
        p.Pair(true, Contact.Ground, new(.075f, 0, -.205f), curl: .1f, swivel: .2f);
        p.Pair(false, Contact.Ground, new(.066f, 0, .110f));
        p.TailPose = (.9f, 0, -.05f, .25f);
        // The mouth is open and round, and no teeth show; the ears lie flat.
        p.Jaw = .46f + .16f * bob;
        p.Pout = .85f;
        p.Ears = .85f;
        p.Lids = 0;
        p.Brow = 1;
        Live(p, t, m, 1.6f);
        p.Lids = 0;
    }

    /// <summary>Gives way: crouched, looking aside, lips drawn back from the teeth.</summary>
    public static void Cower(Pose p, float t, Manner m)
    {
        p.Stand();
        p.Pelvis = new(0, .235f, .120f);
        p.PelvisTurn = new(.12f, .15f * m.Side, 0);
        p.Spine = new(-.55f, .22f * m.Side, .05f * m.Side);
        p.Neck = new(-.20f, .40f * m.Side, 0);
        p.Head = new(.05f, .25f * m.Side, 0);
        p.Pair(true, Contact.Ground, new(.060f, 0, -.130f), curl: .15f, swivel: .35f);
        p.Pair(false, Contact.Ground, new(.068f, 0, .080f), swivel: .2f);
        p.TailPose = (-.35f, 0, -.05f, 0);
        p.Jaw = .10f + .03f * Sin(t * 11);
        p.Grin = 1;
        p.Ears = 1;
        p.Looks = .15f;
        Live(p, t, m, 2);
    }

    /// <summary>A yawn, which bares the great canines and says as much.</summary>
    public static void Yawn(Pose p, float t, Manner m)
    {
        Sit(p, t, m);
        float open = Hump(t, .15f, .75f, 1.35f, 1.9f);
        p.Jaw = 1.0f * open;
        p.Neck += new Vector3(.22f * open, 0, 0);
        p.Head += new Vector3(.30f * open, 0, 0);
        p.Lids = Max(p.Lids, .75f * open);
        p.Grin = .85f * open;
        p.Ears = .7f * open;
        p.Looks = 1 - open;
    }

    /// <summary>Gathers itself for a leap: g is how deep, 0 to 1.</summary>
    public static void Crouch(Pose p, float t, Manner m, float g)
    {
        p.Stand();
        p.Pelvis = new(0, .345f - .160f * g, .140f + .030f * g);
        p.PelvisTurn = new(.32f * g, 0, 0);
        p.Spine = new(-.12f - .15f * g, 0, 0);
        p.Neck = new(.05f, 0, 0);
        p.Head = new(-.05f, 0, 0);
        p.Pair(true, Contact.Ground, new(.060f, 0, -.175f));
        p.Pair(false, Contact.Ground, new(.066f, 0, .085f), swivel: .2f);
        p.TailPose = (.25f, 0, .1f, 0);
        p.Brow = .4f;
        Live(p, t, m);
    }

    /// <summary>In the air: k runs from take-off at 0 to landing at 1. First stretched out, then arms and legs reaching ahead.</summary>
    public static void Fly(Pose p, float k, Manner m, float steep)
    {
        p.Stand();
        float off = 1 - Ease(.05f, .45f, k), land = Ease(.50f, .92f, k);
        p.Pelvis = new(0, .300f, .110f);
        p.PelvisTurn = new(.42f * off - .12f * land + steep * (.6f - k), 0, .10f * m.Side * Sin(PI * k));
        p.Spine = new(.30f * off - .28f * land, 0, 0);
        p.Neck = new(.05f, 0, 0);
        p.Head = new(.02f + .10f * land, 0, 0);
        Vector3 armsOff = new(.070f, .33f, -.330f), armsLand = new(.085f, .105f, -.400f), legsOff = new(.055f, .135f, .430f), tuck = new(.075f, .165f, .04f), legsLand = new(.080f, .07f, -.09f);
        p.Pair(true, Contact.Free, Vector3.Lerp(armsOff, armsLand, land), new(Mix(-.5f, .25f, land), .1f, 0), .05f, .15f);
        p.Pair(false, Contact.Free, Vector3.Lerp(Vector3.Lerp(tuck, legsOff, off), legsLand, land), new(Mix(-2.0f * off - .3f, .30f, land), 0, 0), .05f, .25f);
        p.TailPose = (.35f + .55f * land, 0, .05f, 0);
        p.Brow = .6f;
        p.Looks = .8f;
    }

    /// <summary>Let down from its mother: hands leave her last, feet feel for the ground.</summary>
    public static void Down(Pose p, float k, Manner m)
    {
        p.Stand();
        float land = Ease(.35f, 1, k);
        p.Pelvis = new(0, .330f, .130f);
        p.Spine = new(-.22f * (1 - land), 0, .05f * m.Side * (1 - land));
        p.Neck = new(.05f, 0, 0);
        p.Pair(true, Contact.Free, Vector3.Lerp(new(.080f, .240f, -.270f), new(.064f, .010f, -.185f), land), new(Mix(.7f, .05f, land), .1f, 0), Mix(.6f, .1f, land), .3f);
        p.Pair(false, Contact.Free, Vector3.Lerp(new(.085f, .110f, .060f), new(.062f, .008f, .100f), Ease(.1f, .8f, k)), new(Mix(-.45f, 0, land), 0, 0), .1f, .3f);
        p.TailPose = (.25f, 0, .05f, 0);
        p.Looks = .5f;
    }

    /// <summary>Hangs by its hands under a line and swings, feet kicking or drawn up. Beat moves one hand past the other.</summary>
    public static void Hang(Pose p, float t, Manner m, float play)
    {
        p.Stand();
        float swing = Sin(t * 2.7f + m.Seed) * (.10f + .28f * play), kick = Sin(t * 5.1f + m.Seed) * play;
        p.Pelvis = new(.02f * swing, -.535f, .015f + .11f * swing);
        p.PelvisTurn = new(1.42f + .30f * swing, .12f * Drift(t * .8f, m.Seed), 0);
        p.Spine = new(.10f - .20f * swing, .15f * Drift(t * .6f, m.Seed + 3), 0);
        p.Neck = new(-.45f, .2f * Drift(t * .7f, m.Seed + 5), 0);
        p.Head = new(-.65f, 0, 0);
        p.Pair(true, Contact.Grip, new(.045f, 0, 0), new(1.35f, 0, 0), .95f, -.1f);
        float draw = .5f + .5f * Drift(t * .45f, m.Seed + 11);
        Vector3 legs = new(.062f, -.780f + .12f * draw, -.045f - .06f * draw + .05f * swing);
        p.Put(Paw.FootR, Contact.Free, legs + new Vector3(0, .03f * kick, -.05f * kick), new(-.9f, -.2f, 0), .3f, .2f);
        p.Put(Paw.FootL, Contact.Free, legs with { X = -legs.X } + new Vector3(0, -.03f * kick, .05f * kick), new(-.9f, .2f, 0), .3f, .2f);
        p.TailPose = (.3f + .3f * swing, .3f * Drift(t, m.Seed), .1f, 0);
        p.Jaw = .28f * play;
        p.Ears = .4f * play;
        Live(p, t, m, 1.4f);
    }

    /// <summary>Rides a rail on its seat, leaning back, feet out in front on both sides.</summary>
    public static void Slide(Pose p, float t, Manner m, float v)
    {
        p.Stand();
        float lean = Ease(.5f, 4, v), wobble = Sin(t * 6.3f + m.Seed) * .5f + Drift(t * 3, m.Seed) * .5f;
        p.Pelvis = new(0, .078f, .060f);
        p.PelvisTurn = new(1.12f + .28f * lean, 0, .10f * wobble);
        p.Spine = new(-.55f + .18f * lean, .06f * wobble, -.12f * wobble);
        p.Neck = new(-.35f - .15f * lean, 0, -.05f * wobble);
        p.Head = new(-.30f - .12f * lean, 0, 0);
        p.Put(Paw.FootR, Contact.Free, new(.058f, -.012f, -.175f), new(.25f, -.25f, -.5f), .35f, .5f);
        p.Put(Paw.FootL, Contact.Free, new(-.058f, -.012f, -.165f), new(.25f, .25f, .5f), .35f, .5f);
        float up = Ease(1.2f, 3.4f, v) * Ease(.2f, .6f, Drift(t * .7f, m.Seed + 31) * .5f + .5f);
        p.Put(m.Other, Contact.Free, new(-m.Side * .012f, .012f, -.055f), new(-.05f, 0, m.Side * .4f), .85f, .3f);
        p.Put(m.Hand, Contact.Free, Vector3.Lerp(new(m.Side * .012f, .012f, -.085f), new(m.Side * .17f, .36f + .03f * wobble, -.10f), up), new(-.05f + .8f * up, 0, m.Side * -.4f * (1 - up)), .85f - .6f * up, .3f + .7f * up);
        p.TailPose = (1.25f + .25f * lean, .15f * wobble, .16f, .1f);
        p.Jaw = .30f * Ease(1, 3, v);
        p.Ears = .9f * Ease(1, 4, v);
        p.Brow = .5f;
        Live(p, t, m, 1.4f);
    }

    /// <summary>Wrestling: one is over the other, mouths open and soft, all hands busy. K is -1 underneath, 1 on top; both use one clock.</summary>
    public static void Wrestle(Pose p, float t, Manner m, float k)
    {
        float a = t * 3.1f, b = t * 4.7f + 1;
        p.Stand();
        if (k > 0)
        {
            p.Pelvis = new(.02f * Sin(a), .255f + .02f * Sin(b), .100f);
            p.PelvisTurn = new(.18f + .14f * Sin(a), .20f * Sin(a * .7f), .16f * Sin(b * .6f));
            p.Spine = new(-.55f + .12f * Sin(b), .25f * Sin(a * .8f), 0);
            p.Neck = new(-.45f + .2f * Sin(b * 1.1f), .3f * Sin(a), 0);
            p.Head = new(-.15f, .15f * Sin(b), .2f * Sin(a));
            p.Put(Paw.HandR, Contact.Free, new(.070f + .02f * Sin(b), .135f + .03f * Sin(a * 1.2f), -.225f), new(-.3f, .3f, .2f), .55f, .4f);
            p.Put(Paw.HandL, Contact.Free, new(-.070f + .02f * Sin(a), .130f + .03f * Sin(b), -.215f), new(-.3f, -.3f, -.2f), .55f, .4f);
            p.Pair(false, Contact.Ground, new(.085f, 0, .070f), new(0, -.3f, 0), .3f, .4f);
        }
        else
        {
            // On its back, all four up.
            p.Pelvis = new(.02f * Sin(b), .085f, .050f);
            p.PelvisTurn = new(2.75f + .15f * Sin(a), .15f * Sin(b * .7f), .30f * Sin(a * .6f));
            p.Spine = new(-.55f, .2f * Sin(a), .15f * Sin(b * .7f));
            p.Neck = new(-.55f, .2f * Sin(b), 0);
            p.Head = new(-.30f, 0, .2f * Sin(a));
            p.Put(Paw.HandR, Contact.Free, new(.075f, .265f + .035f * Sin(a), .235f + .02f * Sin(b)), new(1.6f, 0, 0), .5f, .5f);
            p.Put(Paw.HandL, Contact.Free, new(-.075f, .255f + .035f * Sin(b), .225f + .02f * Sin(a)), new(1.6f, 0, 0), .5f, .5f);
            p.Put(Paw.FootR, Contact.Free, new(.085f, .250f + .05f * Sin(b * 1.3f), -.030f), new(1.7f, 0, 0), .45f, .5f);
            p.Put(Paw.FootL, Contact.Free, new(-.085f, .240f + .05f * Sin(a * 1.4f), -.040f), new(1.7f, 0, 0), .45f, .5f);
        }
        p.TailPose = (.2f * Sin(a), .4f * Sin(b * .6f), .1f, 0);
        // The face of play: the mouth wide, the lips slack.
        p.Jaw = .42f + .18f * Sin(b * .9f);
        p.Pout = .25f;
        p.Ears = .5f;
        p.Lids = .25f;
        p.Looks = .2f;
        Live(p, t, m, 2);
    }

    /// <summary>A mother with a small one at her breast.</summary>
    public static void Nurse(Pose p, float t, Manner m)
    {
        Sit(p, t, m with { Sit = 0, Hunch = Max(.6f, m.Hunch) });
        p.Put(m.Other, Contact.Free, new(-m.Side * .050f, .150f, -.160f), new(-.2f, m.Side * -.9f, m.Side * -.7f), .3f, .55f);
        p.Neck += new Vector3(-.12f, 0, 0);
        p.Looks = .8f;
    }

    /// <summary>A small one holding on under its mother's belly or riding on her loins. Its own space is upside down for the first.</summary>
    public static void Cling(Pose p, float t, Manner m, bool ride)
    {
        p.Stand();
        if (ride)
        {
            p.Pelvis = new(0, .165f, .100f);
            p.PelvisTurn = new(.30f, 0, 0);
            p.Spine = new(-.35f, 0, 0);
            p.Neck = new(-.05f, 0, 0);
            p.Head = new(-.05f, 0, 0);
            p.Pair(true, Contact.Free, new(.090f, .030f, -.200f), new(-.2f, .2f, .5f), .8f, .4f);
            p.Pair(false, Contact.Free, new(.125f, -.020f, .050f), new(-.1f, -.3f, .7f), .8f, .7f);
        }
        else
        {
            p.Pelvis = new(0, .115f, .120f);
            p.PelvisTurn = new(.05f, 0, 0);
            p.Spine = new(-.20f, 0, 0);
            p.Neck = new(.10f, 0, 0);
            p.Head = new(-.10f, .25f * m.Side, 0);
            // Its hands and feet hold the fur of her flanks from outside.
            p.Pair(true, Contact.Free, new(.182f, -.040f, -.105f), new(.1f, .7f, -1.0f), .5f, .35f);
            p.Pair(false, Contact.Free, new(.172f, -.045f, .070f), new(.1f, -.3f, -1.05f), .45f, .9f);
        }
        p.TailPose = (0, .2f * Drift(t, m.Seed), .1f, 0);
        p.Looks = .7f;
        Live(p, t, m, 1.5f);
    }

    /// <summary>Looks at something in its hands, turning it over: it can't be eaten, but it shines.</summary>
    public static void Wonder(Pose p, float t, Manner m)
    {
        Sit(p, t, m);
        float turn = Sin(t * 1.9f), sniff = Hump((t * .19f + m.Seed) % 1, .3f, .42f, .55f, .68f);
        Vector3 hold = Vector3.Lerp(new(0, .205f, -.215f), new(0, .312f, -.215f), sniff);
        p.Put(m.Hand, Contact.Free, hold + new Vector3(m.Side * .022f, .006f * turn, 0), new(.35f + .3f * turn, m.Side * .7f, m.Side * 1.0f), .7f, .5f);
        p.Put(m.Other, Contact.Free, hold + new Vector3(-m.Side * .022f, -.006f * turn, .004f), new(.35f - .3f * turn, -m.Side * .7f, -m.Side * 1.0f), .62f, .5f);
        p.Neck += new Vector3(-.24f, 0, .10f * turn);
        p.Looks = .25f;
        p.Jaw = .25f * Ease(.45f, .55f, sniff) * Wave(t * 1.8f);
        p.Brow = .5f;
    }
}
