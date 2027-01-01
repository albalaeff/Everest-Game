using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

// What people do who stand about: tell something, listen, look in at a window, rest a hand near the hip.
internal sealed partial class Acting
{
    /// <summary>What somebody does who stands and talks or waits, with nothing in the hands but beads or a prayer wheel.</summary>
    internal static bool Idle(Clip clip) => clip is >= Clip.SweepLeft and <= Clip.Twirl;

    private static float Seconds(Clip clip) => clip switch
    {
        Clip.SweepLeft or Clip.SweepRight => 2.8f, Clip.MarkLeft or Clip.MarkRight => 2.2f,
        Clip.DetailLeft or Clip.DetailRight => 2.6f, Clip.DrawLeft or Clip.DrawRight => 2.45f,
        Clip.SettleLeft or Clip.SettleRight => 3, Clip.ShowWidth => 3.2f,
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

    internal void Incline(float angle)
    {
        if (Abs(angle) > .0001f) Turn(_r.Crown, 0, 0, angle);
    }

    internal void Nod(float angle)
    {
        if (Abs(angle) > .0001f) Turn(_r.Crown, angle, 0, 0);
    }

    // A quick hello from one side of the counter. No repeated waves.
    internal void Acknowledge(int side, float by)
    {
        int k = side == 0 ? 1 : -1;
        Bring(side, V(k * .232f, 1.24f, .26f) * _size, Script.Grip(V(k * .09f, .96f, .32f), V(-k * .35f, -.1f, 1)),
            .06f, by, V(k * .085f, -.29f, -.065f));
        Unfurl(side, by);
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
            float lifted = Mathf.Lerp(p.Y, Max(p.Y, high + .07f), above);
            float across = Mathf.SmoothStep(high + .002f, high + .065f, lifted);
            var to = p with { Z = Min(p.Z, Edge - .1f + across * .32f), Y = lifted };
            var delta = (to - p) * (forward * by);
            if (delta.LengthSquared() < 1e-8f) continue;
            var arm = _r.Arms[side];
            // Keep the current elbow pole. A new default pole would pop the
            // elbow out even for a correction of just a few millimetres.
            Crook(side, _g[arm.End].Origin + delta, _g[arm.Lower].Origin - _g[arm.Upper].Origin);
            Set(arm.End, new(palm.Basis, _g[arm.End].Origin));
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
            case Clip.Browse:
                {
                    // Keep the back clear of the pack, the hands away from the window.
                    float near = Hold(t, .22f, .32f, .52f, .62f);
                    Stand(t, .8f, .1f * near);
                    Torso(.03f + breath + .094f * near, .038f * Wave(t, 1), 0,
                        .075f + .104f * near, .23f * Wave(t, 1, .2f) - .13f * Hold(t, .34f, .4f, .46f, .52f));
                    Hang();
                    Hand(1, V(-.208f, .91f, .105f), V(.45f, -.85f, .1f), V(.7f, .1f, -.63f), .05f, .7f * near, 1.25f);
                    break;
                }
            case Clip.Adjust:
                {
                    // A small tug on the same side of a strap or wrap, clear of the other arm.
                    float up = Hold(t, .08f, .23f, .56f, .79f), there = Hold(t, .18f, .32f, .49f, .64f);
                    float tug = Hold(t, .34f, .4f, .43f, .51f);
                    Stand(t, .45f);
                    Torso(.017f + breath, -.035f * there, -.018f * tug, .08f * there, -.11f * there);
                    Hang();
                    Hand(1, V(-.21f, 1, .223f).Lerp(V(-.14f, 1.29f - .038f * tug, .154f), there),
                        V(.2f, .18f, 1).Lerp(V(.23f, .94f, -.14f), there), V(.85f, 0, -.32f).Lerp(V(.25f, -.1f, -1), there),
                        .075f + .31f * tug, up, 1.3f);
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
