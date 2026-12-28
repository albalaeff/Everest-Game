using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

// What people do who stand about: tell something, listen, look in at a window, wait with their arms folded.
internal sealed partial class Acting
{
    /// <summary>What somebody does who stands and talks or waits, with nothing in the hands but beads or a prayer wheel.</summary>
    internal static bool Idle(Clip clip) => clip is >= Clip.Tell and <= Clip.Twirl;

    private static float Seconds(Clip clip) => clip switch
    {
        Clip.Tell => 8, Clip.Explain => 9, Clip.Listen => 10, Clip.Fold => 11, Clip.Browse => 12, Clip.Adjust => 6, Clip.Greet => 2.6f, Clip.Lean => 13, Clip.Count => 9, Clip.Twirl => 8, _ => 5
    };

    private void Hang()
    {
        for (int s = 0; s < 2; s++)
        {
            var (p, g) = Hang(s);
            Reach(s, p, new Basis(g), s == 0 ? .5f : .35f);
        }
    }

    // The hands of somebody at rest are half closed. This opens one, all of it or the forefinger alone, as far as it was modelled.
    private void Open(int side, float all, float fore = 0)
    {
        int palm = _r.Arms[side].End;
        var by = _g[palm].Basis * _r.Bind[palm].Basis.Transposed();
        for (int i = 0; i < 10; i++)
        {
            int joint = _r.Fingers[side][i];
            float much = i is 2 or 3 ? Max(all, fore) : all;
            if (joint <= 0 || much <= 0) continue;
            var now = _g[joint].Basis.GetRotationQuaternion();
            Set(joint, new(new Basis(now.Slerp((by * _r.Bind[joint].Basis).GetRotationQuaternion(), much)), _g[joint].Origin));
        }
    }

    // Two open hands laid together: how far past the middle each grips, so that the palms touch, and how much their fingers
    // lean towards each other to touch up to the tips.
    private float Met => _r.Woman ? .009f : .014f;
    private const float Closing = .08f;

    /// <summary>How high the counter is that somebody leans on, for a figure of size 1, and how far before them its edge.</summary>
    internal const float Counter = .935f, Edge = .19f;
    // A hand that lies flat has its hold so far under the wood.
    private const float Flat = .012f;

    // A talking hand goes from place to place in quick strokes and stays there between them.
    private static Vector3 Strokes(float t, float quick, params ReadOnlySpan<(float At, Vector3 To)> places)
    {
        var p = places[0].To;
        foreach (var (at, to) in places) p = p.Lerp(to, Mathf.SmoothStep(at - quick, at, t));
        return p;
    }

    // The fist stands on its handle, thumb up, and goes round a little with the weight.
    private void Twirl(float t, float rounds) =>
        Hand(1, V(-.235f + .009f * Wave(t, rounds), 1.1f + .004f * Wave(t, rounds, .1f), .285f + .009f * Wave(t, rounds, .25f)), V(.12f, .16f, 1), V(1, .04f, -.12f), 1.05f, 1, .95f);

    /// <summary>How high the wheels of the wall are met, and how far before one who stands in front of them.</summary>
    internal const float High = 1.205f, Before = .56f;

    /// <summary>A hand on them so far through the clip: how far to the left of the middle, and how far off the wheels.</summary>
    internal static (float Along, float Off) Stroke(float t)
    {
        float back = t < .1f ? t + 1 : t;
        return (-.1f - .26f * Cos(Tau * t), .085f * Mathf.SmoothStep(.4f, .58f, back) * (1 - Mathf.SmoothStep(.82f, 1.04f, back)));
    }

    private void Company(Clip clip, float t, float breath)
    {
        switch (clip)
        {
            case Clip.Tell: // The right hand makes the point, turns up at the end of it, and then both of them say the rest
                {
                    float one = Hold(t, .03f, .1f, .44f, .53f), two = Hold(t, .56f, .65f, .87f, .97f), up = Max(one, two);
                    float turned = Mathf.SmoothStep(.33f, .37f, t);
                    float nod = Hold(t, .12f, .15f, .16f, .2f) + Hold(t, .23f, .26f, .27f, .31f) + .7f * Hold(t, .7f, .73f, .75f, .8f);
                    Stand(t, .8f);
                    Torso(.03f + breath + .025f * two, .05f * Wave(t, 1, .1f), 0, .03f + .055f * nod, .12f * Wave(t, 1, .3f) + .1f * Hold(t, .34f, .4f, .5f, .56f), .06f * Wave(t, 1, .55f));
                    Hang();
                    var right = Strokes(t, .035f, (.06f, V(-.17f, 1.02f, .27f)), (.115f, V(-.2f, 1.11f, .27f)), (.15f, V(-.175f, 1.03f, .32f)), (.225f, V(-.2f, 1.1f, .28f)),
                        (.26f, V(-.17f, 1.04f, .325f)), (.37f, V(-.265f, 1.08f, .25f)), (.62f, V(-.13f, 1.02f, .3f)), (.69f, V(-.215f, 1.07f, .29f)), (.735f, V(-.16f, 1, .315f)), (.83f, V(-.2f, 1.06f, .28f)));
                    var left = Strokes(t, .035f, (.6f, V(.14f, 1, .29f)), (.695f, V(.21f, 1.06f, .28f)), (.74f, V(.155f, .995f, .305f)), (.835f, V(.2f, 1.05f, .27f)));
                    Hand(1, right, V(.3f, .2f, 1).Lerp(V(-.25f, .1f, 1), turned), V(.75f, .65f, -.1f).Lerp(V(.35f, 1, -.1f), turned), .1f, up, .9f);
                    Open(1, .7f * up);
                    Hand(0, left, V(-.2f, .15f, 1), V(-.7f, .7f, -.1f), .1f, two, .9f);
                    Open(0, .7f * two);
                    break;
                }
            case Clip.Explain: // About so big, or rather so big, and who is to know
                {
                    float up = Hold(t, .04f, .13f, .85f, .95f), shrug = Hold(t, .6f, .65f, .72f, .78f);
                    Stand(t, .8f);
                    Torso(.04f + breath, .05f * Wave(t, 1, .4f), .02f * Wave(t, 1), .06f + .05f * Hold(t, .15f, .18f, .19f, .24f) + .05f * Hold(t, .36f, .39f, .42f, .47f) - .07f * shrug, .13f * Wave(t, 1, .05f), .1f * shrug);
                    Hang();
                    for (int s = 0; s < 2; s++)
                    {
                        int k = s == 0 ? 1 : -1;
                        var at = Strokes(t + .006f * k, .035f, (.08f, V(k * .15f, 1, .27f)), (.14f, V(k * .125f, 1.08f, .3f)), (.175f, V(k * .12f, 1.03f, .32f)), (.32f, V(k * .2f, 1.1f, .3f)), (.38f, V(k * .215f, 1.04f, .32f)),
                            (.52f, V(k * .15f, 1.05f, .3f)), (.65f, V(k * .27f, 1.1f, .23f)), (.8f, V(k * .15f, 1.02f, .28f)));
                        Hand(s, at, V(-k * .15f + k * .55f * shrug, .15f, 1), V(-k, .25f, 0).Lerp(V(-k * .1f, 1, -.1f), shrug), .05f, up, .85f);
                        Open(s, .8f * up);
                    }
                    break;
                }
            case Clip.Listen: // One hand holding the other wrist, a nod now and then
                {
                    float nod = Hold(t, .18f, .2f, .22f, .25f) + Hold(t, .26f, .28f, .3f, .34f) + .8f * Hold(t, .66f, .685f, .71f, .75f);
                    Stand(t);
                    Torso(.02f + breath, .03f * Wave(t, 1, .2f), 0, .04f + .16f * nod, .06f * Wave(t, 1, .35f), .07f * Wave(t, 1, .6f));
                    Hand(1, V(-.02f, .9f, .2f), V(.75f, -.5f, .3f), V(.2f, -.1f, -1), .2f);
                    Hand(0, V(-.075f, .945f, .225f), V(-.7f, -.45f, .25f), V(-.1f, -.25f, -1), .7f);
                    break;
                }
            case Clip.Fold: // Arms folded, the weight on one leg and then the other
                {
                    Stand(t, 1.2f);
                    Torso(-.02f + breath, .04f * Wave(t, 1, .3f), 0, .02f + .03f * Wave(t, 3), .3f * Wave(t, 1, .1f) + .1f * Wave(t, 3, .2f));
                    var rise = V(0, .006f * Wave(t, 2), .004f * Wave(t, 2));
                    Hand(1, V(.155f, 1.13f, .145f) + rise, V(.85f, .35f, -.15f), V(0, .15f, -1), .3f, 1, .9f);
                    Hand(0, V(-.14f, 1.085f, .195f) + rise, V(-.9f, .1f, -.1f), V(.05f, .1f, -1), .25f, 1, .9f);
                    break;
                }
            case Clip.Browse: // Hands behind the back, bending a little to see what lies in the window
                {
                    float near = Hold(t, .22f, .32f, .52f, .62f);
                    Stand(t, .8f, .12f * near);
                    Torso(.05f + breath + .12f * near, .05f * Wave(t, 1), 0, .1f + .12f * near, .3f * Wave(t, 1, .2f) - .16f * Hold(t, .34f, .4f, .46f, .52f));
                    Hand(0, V(.03f, .9f, -.17f), V(-.85f, -.45f, 0), V(0, -.2f, -1), .4f, 1, .6f);
                    Hand(1, V(-.02f, .93f, -.185f), V(.8f, -.5f, 0), V(0, -.2f, -1), .55f, 1, .6f);
                    break;
                }
            case Clip.Adjust: // The right hand goes to the left shoulder, sets the strap or the shawl right, smooths it down and comes back round the waist
                {
                    float up = Hold(t, .03f, .16f, .76f, .93f), there = Hold(t, .14f, .3f, .62f, .78f), tug = Hold(t, .32f, .37f, .41f, .46f), down = Mathf.SmoothStep(.45f, .6f, t);
                    Stand(t, .6f);
                    Torso(.02f + breath, .05f * there, .03f * tug, .06f * there + .1f * tug, .16f * there);
                    Hang();
                    var strap = V(.115f, 1.31f + .02f * tug, .115f).Lerp(V(.1f, 1.14f, .185f), down);
                    Hand(1, V(-.17f, .99f, .235f).Lerp(strap, there) + V(0, 0, .05f * Sin(PI * there)), V(.35f, .1f, .9f).Lerp(V(.65f, .7f, -.1f).Lerp(V(.8f, .35f, 0), down), there), V(.8f, 0, -.3f).Lerp(V(.1f, -.2f, -1), there), .3f + .35f * tug, up, .9f);
                    break;
                }
            case Clip.Greet: // Namaste: palms together before the heart, and the head bowed over them
                {
                    float up = Hold(t, .02f, .2f, .68f, .92f), bow = Hold(t, .24f, .4f, .5f, .7f);
                    Stand(t, .3f);
                    Torso(.02f + breath + .1f * bow, 0, 0, .02f + .26f * bow);
                    Hang();
                    for (int s = 0; s < 2; s++)
                    {
                        int k = s == 0 ? 1 : -1;
                        // Each comes up on its own side, and they meet where they stay.
                        float meet = Hold(t, .1f, .22f, .66f, .78f);
                        Hand(s, V(k * .16f, 1.06f, .24f).Lerp(V(-k * Met, 1.2f - .015f * bow, .245f + .02f * bow), meet), V(-k * .3f, .75f, .6f).Lerp(V(-k * Closing, 1, .22f + .2f * bow), meet), V(-k, .1f, -.1f).Lerp(In(s), meet), 0, up, .6f);
                        Open(s, up);
                    }
                    break;
                }
            case Clip.Lean: // The weight on one arm and then on the other. Now and then the right hand wipes over the top
                {
                    float side = Wave(t, 1, .1f), up = Hold(t, .5f, .53f, .69f, .73f), wipe = Hold(t, .53f, .56f, .66f, .69f);
                    Stand(t, 1.1f, .1f);
                    Torso(.13f + breath, .05f * side, .035f * side, -.05f + .1f * up + .03f * Wave(t, 2), (.34f * Wave(t, 1, .3f) + .12f * Wave(t, 3)) * (1 - up) - .12f * up, .04f * Wave(t, 1, .5f));
                    for (int s = 0; s < 2; s++)
                    {
                        int k = s == 0 ? 1 : -1;
                        var at = V(k * .265f, (Counter - Flat) / _size, .285f);
                        // Flat on the wood, in small rounds.
                        if (s == 1) at += V(.05f * up + .055f * wipe * Wave(t, 24), .012f * up * (1 - wipe), .03f * up + .035f * wipe * Wave(t, 24, .25f));
                        Hand(s, at, V(-k * .32f, 0, 1), Down, 0, 1, .55f);
                        Open(s, .85f);
                    }
                    break;
                }
            case Clip.Count: // Bead after bead before the heart, the lips moving
                Stand(t);
                Torso(.04f + breath, .03f * Wave(t, 1, .2f), 0, .12f + .03f * Wave(t, 3), .1f * Wave(t, 1, .35f));
                Hang();
                Hand(1, V(-.10f, 1.12f, .27f + .004f * Wave(t, 9)), V(.55f, .55f, .5f), V(.5f, .3f, -.8f), .8f, 1, .9f);
                break;
            case Clip.Twirl:
                Stand(t);
                Torso(.03f + breath, .04f * Wave(t, 1, .2f), 0, .06f + .03f * Wave(t, 2), .16f * Wave(t, 1, .4f));
                Hang();
                Twirl(t, 11);
                break;
            default: // Over there, to the right
                {
                    float up = Hold(t, .1f, .24f, .62f, .84f);
                    Stand(t, .5f);
                    Torso(.02f + breath, -.12f * up, 0, 0, -.4f * Hold(t, .14f, .25f, .46f, .6f));
                    Hang();
                    Hand(1, V(-.25f, 1.02f, .3f).Lerp(V(-.5f, 1.31f + .012f * Wave(t, 4), .43f), Hold(t, .13f, .24f, .62f, .8f)), V(-.72f, .06f, .7f), V(.55f, -.75f, .3f), .55f, up, .8f);
                    Open(1, 0, up);
                    break;
                }
        }
    }
}
