using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

// What people do who stand about: tell something, listen, look in at a window, rest a hand near the hip.
internal sealed partial class Acting
{
    /// <summary>What somebody does who stands and talks or waits, with nothing in the hands but beads or a prayer wheel.</summary>
    internal static bool Idle(Clip clip) => clip is >= Clip.Tell and <= Clip.Twirl;

    private static float Seconds(Clip clip) => clip switch
    {
        Clip.Tell => 3.4f, Clip.Explain => 4.1f, Clip.Listen => 4.6f, Clip.Ease => 7, Clip.Point => 3.2f,
        Clip.Browse => 12, Clip.Adjust => 6, Clip.Greet => 2.2f, Clip.Lean => 13, Clip.Count => 9, Clip.Twirl => 8, _ => 5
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

    // Open the thumb first. The ring and little finger stay softer than the index.
    private void Unfurl(int side, float up, bool point = false)
    {
        int palm = _r.Arms[side].End;
        var by = _g[palm].Basis * _r.Bind[palm].Basis.Transposed();
        for (int i = 0; i < 10; i++)
        {
            int joint = _r.Fingers[side][i];
            if (joint <= 0) continue;
            float reach = (i / 2) switch { 0 => .52f, 1 => point ? 1 : .88f, 2 => .78f, 3 => .64f, _ => .48f };
            if (point && i >= 4) reach = .05f;
            float weight = reach * Mathf.SmoothStep(i * .024f, .96f, up);
            var now = _g[joint].Basis.GetRotationQuaternion();
            var straight = (by * _r.Bind[joint].Basis).GetRotationQuaternion();
            Set(joint, new(new Basis(now.Slerp(straight, weight)), _g[joint].Origin));
        }
    }

    // The raised hand stays on its own side. A wrist turns over as the thought
    // resolves, with a single accent and a longer return to rest.
    private void OfferPalm(int side, float up, float accent, float roll, float spread)
    {
        int k = side == 0 ? 1 : -1;
        var at = V(k * (.19f + .043f * spread), 1.075f + .056f * accent, .285f + .048f * accent);
        Hand(side, at, V(-k * (.22f - .35f * spread), .22f - .14f * accent, 1),
            V(-k * (.8f - .58f * roll), .45f + .5f * roll, -.12f), .09f, up, 1.35f);
        Unfurl(side, up);
    }

    internal void Nod(float angle)
    {
        if (Abs(angle) > .0001f) Turn(_r.Crown, angle, 0, 0);
    }

    // Point along the actual route. Bend at the elbow first and only then extend the index.
    internal void Indicate(int side, Vector3 direction, float by)
    {
        int k = side == 0 ? 1 : -1;
        Vector3 start = _g[_r.Arms[side].Upper].Origin;
        Vector3 target = start + direction * (.47f * _size) - Up * (.14f * _size + .07f * (1 - by));
        Bring(side, target, Script.Grip(direction, V(-k * .36f, -.83f, .08f)), .16f, by, V(k * .07f, -.31f, -.09f));
        Unfurl(side, by, point: true);
    }

    // On the way up the hands pass behind the near edge, then above it.
    internal void ClearCounter(float high, float by)
    {
        for (int side = 0; side < 2; side++)
        {
            var palm = Palm(side);
            var p = palm.Origin;
            float forward = Mathf.SmoothStep(Edge - .13f, Edge, p.Z);
            if (forward <= 0 || p.Y > high + .095f) continue;
            float above = Mathf.SmoothStep(high - .15f, high + .06f, p.Y);
            var to = p with { Z = Min(p.Z, Edge - .1f + above * .32f), Y = Max(p.Y, high + .07f) };
            to.Y = Mathf.Lerp(p.Y, to.Y, above);
            Rest(side, palm with { Origin = p.Lerp(to, forward * by) });
        }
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
            case Clip.Tell:
            case Clip.Explain:
                {
                    bool explain = clip == Clip.Explain;
                    float up = Hold(t, .06f, .24f, .55f, .82f);
                    float accent = Hold(t, .24f, .34f, .37f, .5f);
                    float roll = Hold(t, .22f, .4f, .6f, .76f);
                    float more = explain ? Hold(t, .41f, .55f, .69f, .86f) : 0;
                    Stand(t, .58f);
                    Torso(.014f + breath + .022f * accent, .054f * up - .061f * more, -.018f * more,
                        .036f * Hold(t, .27f, .34f, .36f, .44f));
                    Hang();
                    OfferPalm(1, up, accent, roll, explain ? roll : 0);
                    if (more > 0) OfferPalm(0, .84f * more, .34f * more, more, .7f * more);
                    break;
                }
            case Clip.Listen:
            case Clip.Ease:
                {
                    bool listening = clip == Clip.Listen;
                    Stand(t, listening ? .55f : .85f);
                    Torso(.014f + breath, .023f * Wave(t, 1), -.012f, .022f, .035f * Wave(t, 1, .4f));
                    Hang();
                    float rest = Hold(t, .1f, .28f, .68f, .89f);
                    int side = listening ? 0 : 1, sign = side == 0 ? 1 : -1;
                    Hand(side, V(sign * .177f, .93f + .009f * Wave(t, 2), .134f),
                        V(-sign * .4f, -.79f, .27f), V(-sign * .67f, .16f, -.75f), .06f, .78f * rest, 1.3f);
                    Unfurl(side, rest * .58f);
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
            case Clip.Point:
                // Until the route is known, just make space for the indicating hand.
                Stand(t, .4f);
                Torso(.018f + breath);
                Hang();
                break;
        }
    }
}
