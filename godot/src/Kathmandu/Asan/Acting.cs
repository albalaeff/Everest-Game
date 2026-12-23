using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal enum Clip
{
    Walk, WalkBag, WalkLoad, Push, Stand, Weigh, Sell, Call, Bag, Show, Thread, Fry, Steam, Pour, Bargain, Browse, Pick, Sip, Try, Pray,
    Offer, Rest, Photo, Ride, Pedal, Point
}

/// <summary>The bazaar's gestures, staged for one figure: where hips, hands, feet and eyes go through
/// a loop. Joints follow from two-link reaches, so hands meet the scales and soles stay down.</summary>
internal sealed class Acting
{
    internal const int Rate = 12;

    internal static float Seconds(Clip clip) => clip switch
    {
        Clip.Stand => 5, Clip.Weigh => 6, Clip.Sell => 6.5f, Clip.Call => 5, Clip.Bag => 5, Clip.Show => 5.5f, Clip.Thread => 4.5f, Clip.Fry => 4,
        Clip.Steam => 6, Clip.Pour => 5, Clip.Bargain => 6, Clip.Browse => 6, Clip.Pick => 6, Clip.Sip => 6, Clip.Try => 5, Clip.Pray => 7,
        Clip.Offer => 7, Clip.Rest => 7, Clip.Photo => 5, Clip.Ride => 2, Clip.Pedal => 1, Clip.Point => 4, _ => 1.2f
    };

    /// <summary>Below the counter height a clip sits: the seat it was staged for.</summary>
    internal static bool Seated(Clip clip) => clip is Clip.Weigh or Clip.Sell or Clip.Thread or Clip.Rest or Clip.Ride or Clip.Pedal;

    private readonly Rig _r;
    private readonly Transform3D[] _g;
    private readonly float _size;

    internal Acting(Rig rig)
    {
        _r = rig;
        _g = new Transform3D[rig.Count];
        _size = rig.Stand[rig.Crown].Origin.Y / 1.55f;
    }

    /// <summary>All frames of a clip and one more, a copy of the first, to blend the loop shut.</summary>
    internal Transform3D[][] Stage(Clip clip)
    {
        bool gait = clip is Clip.Walk or Clip.WalkBag or Clip.WalkLoad or Clip.Push;
        int n = gait ? _r.Walk.Length : (int)Round(Seconds(clip) * Rate);
        var frames = new Transform3D[n + 1][];
        for (int f = 0; f < n; f++)
        {
            Array.Copy(gait ? _r.Walk[f] : _r.Stand, _g, _g.Length);
            Pose(clip, (float)f / n);
            frames[f] = (Transform3D[])_g.Clone();
        }
        frames[n] = frames[0];
        return frames;
    }

    private static float Wave(float t, float turns, float phase = 0) => Sin(Tau * (t * turns + phase));
    // 0 before a, 1 between b and c, 0 after d, eased.
    private static float Hold(float t, float a, float b, float c, float d) => Mathf.SmoothStep(a, b, t) - Mathf.SmoothStep(c, d, t);

    private void Turn(int bone, Quaternion by)
    {
        var pivot = _g[bone].Origin;
        var basis = new Basis(by);
        foreach (int b in _r.Below[bone]) _g[b] = new(basis * _g[b].Basis, pivot + basis * (_g[b].Origin - pivot));
    }

    private void Turn(int bone, float pitch, float yaw, float roll) => Turn(bone, Basis.FromEuler(new(pitch, yaw, roll)).GetRotationQuaternion());

    private void Shift(Vector3 by)
    {
        for (int b = 0; b < _g.Length; b++) _g[b].Origin += by;
    }

    // Lean from the waist, twist through the back and look with neck and head.
    private void Torso(float lean, float twist = 0, float tilt = 0, float nod = 0, float look = 0, float cock = 0)
    {
        Turn(_r.Spine1, lean * .55f, twist * .5f, tilt * .5f);
        Turn(_r.Spine2, lean * .45f, twist * .5f, tilt * .5f);
        Turn(_r.Neck, nod * .4f, look * .4f, cock * .4f);
        Turn(_r.Crown, nod * .6f, look * .6f, cock * .6f);
    }

    private void Leg(int side, Vector3 foot, float yaw = 0, float open = .25f, float heel = 0)
    {
        var (upper, lower, end) = _r.Legs[side];
        int s = side == 0 ? 1 : -1;
        var ankle = _r.Stand[end];
        var turn = Basis.FromEuler(new(heel, s * yaw, 0));
        var target = foot + Vector3.Up * (ankle.Origin.Y + .11f * Sin(Abs(heel)));
        var hip = _g[upper].Origin;
        float a = _r.Stand[upper].Origin.DistanceTo(_r.Stand[lower].Origin), b = _r.Stand[lower].Origin.DistanceTo(ankle.Origin);
        var way = hip.DirectionTo(target);
        float d = Math.Clamp(hip.DistanceTo(target), Abs(a - b) + .02f, a + b - .004f);
        var pole = new Vector3(s * open, .25f, 1).Slide(way).Normalized();
        float along = (a * a + d * d - b * b) / (2 * d);
        var knee = way * along + pole * Sqrt(Max(0, a * a - along * along));
        var hinge = way.Cross(pole).Normalized();
        Swing(upper, _r.Stand[upper], _r.Stand[lower].Origin - _r.Stand[upper].Origin, knee.Normalized(), hinge);
        Swing(lower, _r.Stand[lower], ankle.Origin - _r.Stand[lower].Origin, (way * d - knee).Normalized(), hinge);
        Set(end, new(turn * ankle.Basis, _g[end].Origin));
    }

    // Take a leg bone from its standing direction and hinge to new ones.
    private void Swing(int bone, Transform3D rest, Vector3 along, Vector3 to, Vector3 hinge)
    {
        static Basis Frame(Vector3 x, Vector3 n)
        {
            x = x.Normalized();
            n = n.Slide(x).Normalized();
            return new(x, n.Cross(x), n);
        }
        Set(bone, new(Frame(to, hinge) * Frame(along, Vector3.Left).Transposed() * rest.Basis, _g[bone].Origin));
    }

    private void Set(int bone, Transform3D to)
    {
        var by = to * _g[bone].AffineInverse();
        foreach (int b in _r.Below[bone]) _g[b] = by * _g[b];
    }

    /// <summary>Bring a palm to a point: fingers along <paramref name="fingers"/>, the palm facing <paramref name="palm"/>.</summary>
    private void Hand(int side, Vector3 at, Vector3 fingers, Vector3 palm, float curl = .3f, float weight = 1, float drop = 1)
    {
        if (weight <= .001f) return;
        var (upper, lower, end) = _r.Arms[side];
        int s = side == 0 ? 1 : -1;
        var x = fingers.Normalized();
        var y = palm.Slide(x).Normalized();
        var grip = new Basis(x, y, x.Cross(y));
        // Blend from wherever the arm hangs now, then solve once.
        var now = _g[end];
        var target = (at * _size - grip * new Vector3(.066f, .035f, 0)).Lerp(now.Origin, 1 - weight);
        grip = new Basis(now.Basis.GetRotationQuaternion().Slerp(grip.GetRotationQuaternion(), weight));
        var start = _g[upper].Origin;
        float a = start.DistanceTo(_g[lower].Origin), b = _g[lower].Origin.DistanceTo(now.Origin);
        float need = start.DistanceTo(target) - a - b;
        if (need > -.05f)
        {
            var collar = _g[_r.Collar[side]].Origin;
            var swing = new Quaternion(collar.DirectionTo(start), collar.DirectionTo(target));
            Turn(_r.Collar[side], Quaternion.Identity.Slerp(swing, Mathf.SmoothStep(-.05f, .12f, need) * .8f));
            start = _g[upper].Origin;
        }
        var way = start.DirectionTo(target);
        float d = Math.Clamp(start.DistanceTo(target), Abs(a - b) + .01f, a + b - .002f);
        var pole = new Vector3(s * .62f, -.8f * drop, -.5f).Slide(way).Normalized();
        float along = (a * a + d * d - b * b) / (2 * d);
        var elbow = way * along + pole * Sqrt(Max(0, a * a - along * along));
        var normal = way.Cross(pole).Normalized();
        Basis Frame(Vector3 v) => new(v, normal.Cross(v), normal);
        Set(upper, new(Frame(elbow.Normalized()), _g[upper].Origin));
        Set(lower, new(Frame((way * d - elbow).Normalized()), _g[lower].Origin));
        Set(end, new(grip, _g[end].Origin));
        for (int i = 0; i < 10; i++)
        {
            int finger = _r.Fingers[side][i];
            if (finger > 0) Turn(finger, new Quaternion(grip.Z.Normalized(), curl * weight * (i < 2 ? .45f : i % 2 == 0 ? .8f : 1.25f)));
        }
    }

    private static readonly Vector3 Fore = Vector3.Back, Up = Vector3.Up, Down = Vector3.Down;
    private static Vector3 In(int side) => side == 0 ? Vector3.Left : Vector3.Right;
    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    // Seat the hips at a height with the feet flat in front.
    private void Sit(float seat, float reach, float apart, float open, float lean = 0)
    {
        float hip = _r.Stand[_r.Legs[0].Upper].Origin.Y;
        Shift(V(0, seat + .1f - hip, 0));
        Turn(_r.Pelvis, -.18f + lean, 0, 0);
        for (int s = 0; s < 2; s++) Leg(s, V((s == 0 ? 1 : -1) * apart, 0, reach), .25f, open);
    }

    private void Stand(float t, float sway = 1)
    {
        // Weight passes from one hip to the other while both soles stay put.
        float over = Wave(t, 1) * .022f * sway;
        Shift(V(over, -.006f - .004f * Abs(over) * 30, 0));
        Turn(_r.Pelvis, 0, over * .8f, -over * 1.2f);
        for (int s = 0; s < 2; s++)
        {
            var foot = _r.Stand[_r.Legs[s].End].Origin;
            Leg(s, V(foot.X, 0, foot.Z + (s == 0 ? .03f : -.04f)), .12f, .1f);
        }
    }

    private void Pose(Clip clip, float t)
    {
        float breath = Wave(t, 2) * .012f;
        switch (clip)
        {
            case Clip.Walk:
                break;
            case Clip.WalkBag:
                Hand(1, V(-.25f, .7f + .012f * Wave(t, 2), .05f + .03f * Wave(t, 1)), Down, In(1), .95f);
                break;
            case Clip.WalkLoad: // Bent under a doko, hands to the strap at the brow
                Torso(.52f + .02f * Wave(t, 2), .05f * Wave(t, 1), 0, -.3f);
                for (int s = 0; s < 2; s++) Hand(s, V((s == 0 ? .19f : -.19f), 1.42f, .33f), V(s == 0 ? -.2f : .2f, .9f, -.3f), In(s), .8f);
                break;
            case Clip.Push:
                Torso(.24f, .03f * Wave(t, 1), 0, -.12f);
                for (int s = 0; s < 2; s++) Hand(s, V((s == 0 ? .24f : -.24f), .98f, .5f), Fore, Down, .95f);
                break;
            case Clip.Stand:
                Stand(t);
                Torso(.03f + breath, .1f * Wave(t, 1, .2f), 0, .05f + .04f * Wave(t, 2, .3f), .35f * Wave(t, 1, .1f));
                Hand(0, V(.12f, .98f, .2f), V(-.9f, .1f, .3f), Down, .4f);
                Hand(1, V(-.1f, .96f, .23f), V(.9f, .1f, .2f), Down, .4f);
                break;
            case Clip.Point:
                {
                    Stand(t);
                    float up = Hold(t, .1f, .25f, .7f, .85f);
                    Torso(.04f, -.25f * up, 0, 0, -.5f * up + .2f * Wave(t, 1));
                    Hand(1, V(-.3f - .18f * up, 1.05f + .38f * up, .25f + .25f * up), V(-.6f * up - .05f, .2f * up - .3f, 1), V(.4f, -1, 0), .15f + .3f * (1 - up));
                    break;
                }
            case Clip.Weigh: // The beam rises from the right hand while the left feeds the pan
                {
                    Sit(.17f, .38f, .17f, .62f);
                    float lift = Hold(t, .3f, .42f, .74f, .86f), add = Hold(t, .04f, .14f, .2f, .3f) + .7f * Hold(t, .46f, .52f, .56f, .62f);
                    Torso(.34f - .16f * lift + breath, -.12f * lift + .1f * add, 0, .22f - .16f * lift, .16f * add - .22f * lift);
                    Hand(1, V(-.13f, .56f + .3f * lift, .42f), V(.5f, .1f, .8f), Down, 1);
                    Hand(0, V(.2f - .06f * add, .38f + .14f * add + .12f * lift, .5f + .1f * (1 - add)), V(-.3f, -.35f, 1), V(-.2f, add > .5f ? 1 : -1, .1f), .55f);
                    break;
                }
            case Clip.Sell: // Sprinkle water, turn the best side out, hold one up to a passer-by
                {
                    Sit(.17f, .38f, .17f, .62f);
                    float show = Hold(t, .55f, .64f, .8f, .9f), tidy = 1 - show;
                    Torso(.36f - .24f * show + breath, .16f * Wave(t, 2) * tidy, 0, .3f - .42f * show, .3f * Wave(t, 1) * tidy + .25f * show);
                    Hand(1, V(-.2f + .16f * Wave(t, 3) * tidy, .3f + .05f * Wave(t, 6) + .55f * show, .56f - .1f * show), V(.1f, -.4f + 1.1f * show, 1), V(0, show > .5f ? 1 : -1, .3f), .5f);
                    Hand(0, V(.22f + .1f * Wave(t, 2, .3f) * tidy, .31f + .04f * Wave(t, 4), .55f), V(-.2f, -.4f, 1), Down, .45f);
                    break;
                }
            case Clip.Call: // A hand to the mouth, then sweeping people in
                {
                    Stand(t, .8f);
                    float shout = Hold(t, .05f, .15f, .38f, .48f), beckon = Hold(t, .5f, .58f, .9f, .98f);
                    Torso(.02f + .05f * beckon, .2f * Wave(t, 1), 0, -.12f * shout, .45f * Wave(t, 1, .1f));
                    Hand(1, V(-.3f, .95f, .12f).Lerp(V(-.07f, 1.5f, .19f), shout), V(.1f, .2f + .8f * shout, .8f), V(.8f, 0, 0), .35f);
                    float stir = Wave(t, 5) * beckon;
                    Hand(0, V(.3f, .95f, .12f).Lerp(V(.34f - .1f * stir, 1.2f + .08f * stir, .45f), beckon), V(-.2f - .5f * stir, .4f, 1), V(-.5f, -.8f, 0), .2f + .3f * Max(0, stir));
                    break;
                }
            case Clip.Bag: // Scoop, tip into the bag, twist it shut, hand it over
                {
                    Stand(t, .6f);
                    float scoop = Hold(t, .02f, .12f, .18f, .28f) + Hold(t, .34f, .42f, .46f, .54f), give = Hold(t, .74f, .84f, .92f, .99f);
                    Torso(.24f * scoop + .08f + .06f * give, -.12f * scoop, 0, .32f - .3f * give, -.1f * scoop);
                    Hand(1, V(-.12f - .08f * scoop, 1.12f - .24f * scoop, .33f + .16f * scoop + .05f * give), V(.3f, -.2f - .4f * scoop, 1), V(.7f, scoop > .5f ? .8f : -.3f, 0), .7f);
                    Hand(0, V(.08f, 1.02f + .04f * give, .34f + .22f * give), V(-.6f, -.1f, .8f), V(-.3f, .9f, 0), .75f);
                    break;
                }
            case Clip.Show: // A length of cloth shaken out between both hands
                {
                    Stand(t, .7f);
                    float open = Hold(t, .06f, .2f, .62f, .76f), high = Hold(t, .2f, .3f, .55f, .66f);
                    Torso(.06f - .05f * high, .12f * Wave(t, 1), 0, .12f - .16f * high, .3f * Wave(t, 1, .2f));
                    for (int s = 0; s < 2; s++)
                    {
                        int k = s == 0 ? 1 : -1;
                        Hand(s, V(k * (.13f + .3f * open), 1.08f + .22f * high + .025f * Wave(t, 5) * open, .4f), V(-k * .3f, .1f, 1), V(-k * .2f, -1, 0), .9f);
                    }
                    break;
                }
            case Clip.Thread: // Needle in the right hand, drawing a long thread out and back
                {
                    Sit(.3f, .42f, .13f, .3f);
                    float pull = .5f - .5f * Cos(Tau * t * 2);
                    Torso(.24f + breath, .05f * pull, 0, .42f, .1f - .16f * pull);
                    Hand(0, V(.09f, .74f, .3f), V(-.8f, .1f, .6f), V(0, .5f, -.8f), .8f);
                    Hand(1, V(-.06f - .27f * pull, .75f + .1f * pull, .31f + .03f * pull), V(.7f, .2f, .6f), V(0, -.4f, -.9f), .85f);
                    break;
                }
            case Clip.Fry: // Turning rounds in the pan, one wrist flick at a time
                {
                    Stand(t, .5f);
                    float flick = Pow(Max(0, Wave(t, 4)), 3);
                    Torso(.14f, .08f * Wave(t, 1), 0, .34f, .14f * Wave(t, 1));
                    Hand(1, V(-.2f + .06f * Cos(Tau * t * 4), 1.12f + .07f * flick, .42f + .05f * Sin(Tau * t * 4)), V(.1f, -.45f + .5f * flick, 1), V(.5f, -.6f, 0), .95f);
                    Hand(0, V(.24f, .98f, .3f), V(-.1f, -.2f, 1), Down, .7f);
                    break;
                }
            case Clip.Steam: // Lift the lid off a cloud, set dumplings, put it back
                {
                    Stand(t, .6f);
                    float lid = Hold(t, .08f, .2f, .68f, .8f), set = Hold(t, .24f, .3f, .6f, .66f) * (.5f + .5f * Wave(t, 6));
                    Torso(.1f + .1f * set, .14f * lid, 0, .26f - .1f * lid, .1f);
                    Hand(0, V(.12f + .24f * lid, 1.42f + .06f * lid - .3f * Hold(t, .22f, .3f, .6f, .68f), .4f), V(-.4f, -.2f, 1), Down, .9f);
                    Hand(1, V(-.2f + .08f * set, 1.1f + .16f * set, .34f + .12f * set), V(.2f, -.3f, 1), Down, .7f);
                    break;
                }
            case Clip.Pour: // Tea drawn long from the kettle into a glass
                {
                    Stand(t, .6f);
                    float high = Hold(t, .12f, .34f, .52f, .66f);
                    Torso(.08f, -.1f * high, 0, .3f, -.16f * high);
                    Hand(1, V(-.17f, 1.16f + .3f * high, .34f), V(.75f, -.1f, .5f), V(0, -.2f, -1), .95f);
                    Hand(0, V(.07f, 1.06f - .12f * high, .38f), V(-.8f, .1f, .5f), V(0, .2f, -1), .8f);
                    break;
                }
            case Clip.Bargain: // Name a price, shake the head, count it on the fingers, hands open
                {
                    Stand(t, 1.2f);
                    float count = Hold(t, .1f, .18f, .4f, .5f), shrug = Hold(t, .58f, .66f, .8f, .9f);
                    Torso(.08f + .03f * Wave(t, 3), .14f * Wave(t, 2), 0, .1f * Wave(t, 5) * count, .34f * Wave(t, 5) * shrug, .13f * Wave(t, 4));
                    Hand(1, V(-.16f - .15f * shrug, 1.05f + .2f * count + .1f * shrug + .02f * Wave(t, 8), .33f + .05f * count), V(.1f - .5f * shrug, .5f, .8f), V(.5f, shrug > .4f ? .9f : -.2f, -.3f), .35f + .3f * count);
                    Hand(0, V(.14f + .17f * shrug, 1.02f + .12f * count + .1f * shrug, .3f + .06f * count), V(-.1f + .4f * shrug, .3f, .9f), V(-.3f, .9f, -.2f), .3f);
                    break;
                }
            case Clip.Browse: // Lean in, lift something, turn it over and put it back
                {
                    Stand(t);
                    float reach = Hold(t, .06f, .16f, .22f, .32f) + Hold(t, .74f, .84f, .88f, .97f), look = Hold(t, .3f, .38f, .64f, .74f);
                    Torso(.13f + .28f * reach, -.12f * reach, 0, .32f + .1f * look, .16f * Wave(t, 1) * (1 - reach));
                    Hand(1, V(-.16f + .07f * look, .98f - .14f * reach + .14f * look, .32f + .24f * reach), V(.3f, -.4f + .5f * look, 1), V(.4f, look > .5f ? .8f : -1, -.2f * look), .6f);
                    Hand(0, V(.15f - .06f * look, .98f + .1f * look, .24f + .07f * look), V(-.7f, .1f, .7f), V(-.2f, .6f, -.5f), .45f);
                    break;
                }
            case Clip.Pick: // Down on the heels among the baskets, choosing
                {
                    float hip = _r.Stand[_r.Legs[0].Upper].Origin.Y;
                    float s1 = Wave(t, 2);
                    Shift(V(.02f * s1, .3f - hip, -.12f));
                    Turn(_r.Pelvis, .12f, 0, 0);
                    Leg(0, V(.13f, 0, .12f), .3f, .55f, .28f);
                    Leg(1, V(-.13f, 0, .02f), .3f, .5f, .5f);
                    float keep = Hold(t, .4f, .5f, .62f, .74f);
                    Torso(.34f - .1f * keep, .12f * s1, 0, .26f, .2f * s1);
                    Hand(1, V(-.16f + .14f * Wave(t, 3), .2f + .06f * Wave(t, 6) + .22f * keep, .52f - .12f * keep), V(.2f, -.6f, 1), Down, .55f);
                    Hand(0, V(.2f, .36f + .03f * s1, .36f), V(-.4f, -.2f, .9f), V(-.5f, .5f, 0), .55f);
                    break;
                }
            case Clip.Sip: // A glass held by its rim, blown on, sipped
                {
                    Stand(t);
                    float sip = Hold(t, .2f, .32f, .42f, .54f) + .9f * Hold(t, .7f, .78f, .84f, .93f);
                    Torso(.03f, .08f * Wave(t, 1), 0, .06f + .12f * sip, .4f * Wave(t, 1, .55f) * (1 - sip));
                    Hand(1, V(-.13f, 1.12f, .3f).Lerp(V(-.035f, 1.49f, .2f), sip), V(.8f, .2f, .3f), V(.3f, 0, -1), .75f);
                    Hand(0, V(.16f, 1, .16f), V(-.9f, .3f, .3f), V(0, -.2f, -1), .4f);
                    break;
                }
            case Clip.Try: // Bangles over the knuckles, a wrist turned to the light
                {
                    Stand(t);
                    float push = Hold(t, .1f, .2f, .3f, .42f), admire = Hold(t, .46f, .56f, .84f, .95f);
                    Torso(.1f, .08f * admire, 0, .3f - .06f * admire, .22f * admire);
                    Hand(0, V(.12f + .06f * admire, 1.08f + .14f * admire, .34f + .08f * admire), V(-.5f, .3f + .4f * admire, .8f), V(-.2f, -.7f + .9f * Wave(t, 2) * admire, -.5f), .12f);
                    Hand(1, V(-.02f - .14f * (1 - push), 1.07f - .1f * admire, .3f), V(.8f, .1f, .5f), V(.2f, .4f, -.8f), .6f);
                    break;
                }
            case Clip.Pray: // Palms together, to the brow, a deep bow
                {
                    float bow = Hold(t, .42f, .55f, .68f, .82f), brow = Hold(t, .22f, .34f, .74f, .88f);
                    Stand(t, .2f);
                    Shift(V(0, -.03f * bow, -.06f * bow));
                    for (int s = 0; s < 2; s++)
                    {
                        var foot = _r.Stand[_r.Legs[s].End].Origin;
                        Leg(s, V(foot.X * .8f, 0, foot.Z), .1f, .1f);
                    }
                    Torso(.04f + .6f * bow + breath, 0, 0, .14f + .3f * bow);
                    // Hands travel with the bowing chest.
                    var tilt = new Basis(Vector3.Right, .6f * bow);
                    var pivot = _r.Stand[_r.Spine1].Origin / _size;
                    for (int s = 0; s < 2; s++)
                    {
                        int k = s == 0 ? 1 : -1;
                        var at = V(k * .012f, 1.2f + .28f * brow, .25f - .01f * brow);
                        at = pivot + tilt * (at - pivot);
                        Hand(s, at, tilt * V(0, 1, .22f), In(s), .02f, 1, .6f);
                    }
                    break;
                }
            case Clip.Offer: // Set down a lamp, touch the stone and the brow, ring the bell
                {
                    float down = Hold(t, .06f, .18f, .3f, .4f), brow = Hold(t, .42f, .48f, .54f, .62f), bell = Hold(t, .66f, .74f, .88f, .96f);
                    Stand(t, .3f);
                    Shift(V(0, -.05f * down, -.1f * down));
                    for (int s = 0; s < 2; s++)
                    {
                        var foot = _r.Stand[_r.Legs[s].End].Origin;
                        Leg(s, V(foot.X, 0, foot.Z + (s == 0 ? .1f : -.08f)), .1f, .12f);
                    }
                    Torso(.06f + .62f * down, 0, 0, .12f + .16f * down - .4f * bell);
                    Hand(1, (V(-.12f, 1.05f, .28f).Lerp(V(-.08f, .84f, .66f), down)).Lerp(V(-.02f, 1.6f, .17f), brow).Lerp(V(-.08f, 1.88f + .03f * Wave(t, 14), .34f), bell),
                        V(.2f, .2f - .6f * down + .9f * (brow + bell), .8f), V(.4f, down > .5f ? -1 : 0, -.4f), .3f);
                    Hand(0, V(.1f, 1.05f - .12f * down, .27f + .28f * down), V(-.6f, .4f, .7f), V(-.6f, .4f, -.3f), .2f);
                    break;
                }
            case Clip.Rest: // On a bench or a temple step, a glass of tea, watching the square
                {
                    Sit(.42f, .36f, .15f, .22f);
                    float sip = Hold(t, .3f, .4f, .5f, .6f);
                    Torso(.2f + breath - .04f * sip, .1f * Wave(t, 1), 0, -.02f + .1f * sip, .55f * Wave(t, 1, .1f) * (1 - sip));
                    Hand(1, V(-.13f, .78f, .36f).Lerp(V(-.035f, 1.02f, .3f), sip), V(.8f, .1f, .5f), V(.2f, 0, -1), .75f);
                    Hand(0, V(.16f, .62f, .4f), V(-.1f, -.2f, 1), Down, .3f);
                    break;
                }
            case Clip.Photo:
                {
                    Stand(t, .5f);
                    Torso(.02f, .3f * Wave(t, 1), 0, .02f, .05f * Wave(t, 1));
                    for (int s = 0; s < 2; s++)
                    {
                        int k = s == 0 ? 1 : -1;
                        var at = V(k * .075f, 1.5f + .015f * Wave(t, 2), .36f).Rotated(Up, .3f * Wave(t, 1));
                        Hand(s, at, V(-k * .4f, .8f, .3f), V(-k * .8f, 0, -.5f), .5f, 1, .8f);
                    }
                    break;
                }
            case Clip.Ride: // Knees round the tank, hands on the bars
                {
                    float hip = _r.Stand[_r.Legs[0].Upper].Origin.Y;
                    Shift(V(0, .86f - hip, -.22f));
                    Turn(_r.Pelvis, .1f, 0, 0);
                    for (int s = 0; s < 2; s++) Leg(s, V((s == 0 ? 1 : -1) * .2f, .24f, .1f), .1f, .3f);
                    Torso(.16f + .01f * Wave(t, 2), 0, 0, -.1f, .18f * Wave(t, 1));
                    for (int s = 0; s < 2; s++) Hand(s, V((s == 0 ? .3f : -.3f), 1.02f, .38f), Fore, Down, .95f);
                    break;
                }
            default: // Pedal: round and round, bars held low
                {
                    float hip = _r.Stand[_r.Legs[0].Upper].Origin.Y;
                    Shift(V(.012f * Wave(t, 1), .95f - hip, -.24f));
                    Turn(_r.Pelvis, .2f, 0, .02f * Wave(t, 1));
                    for (int s = 0; s < 2; s++)
                    {
                        float a = Tau * (t + s * .5f);
                        Leg(s, V((s == 0 ? 1 : -1) * .11f, .2f + .165f * Cos(a), .02f + .165f * Sin(a)), .02f, .06f);
                    }
                    Torso(.26f, 0, .02f * Wave(t, 1), -.22f);
                    for (int s = 0; s < 2; s++) Hand(s, V((s == 0 ? .25f : -.25f), 1.0f, .36f), Fore, Down, .95f);
                    break;
                }
        }
    }

    /// <summary>Skinning matrices for a clip: three texels a bone, one row a frame.</summary>
    internal void Write(List<Transform3D[]> rows, Half[] into)
    {
        int width = _r.Count * 12, at = 0;
        var back = new Transform3D[_r.Count];
        for (int b = 0; b < _r.Count; b++) back[b] = _r.Bind[b].AffineInverse();
        foreach (var row in rows)
        {
            for (int b = 0; b < _r.Count; b++)
            {
                var m = row[b] * back[b];
                for (int k = 0; k < 3; k++)
                {
                    int o = at + b * 12 + k * 4;
                    into[o] = (Half)m.Basis.X[k];
                    into[o + 1] = (Half)m.Basis.Y[k];
                    into[o + 2] = (Half)m.Basis.Z[k];
                    into[o + 3] = (Half)m.Origin[k];
                }
            }
            at += width;
        }
    }
}
