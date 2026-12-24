using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal enum Clip
{
    Walk, WalkBag, WalkLoad, Push, Ride, Pedal, Stand, Shuffle, Pray, Rest,
    // Customers with a bag take two of the goods, those without look one over. Low ones go down on their heels for it.
    Choose, ChooseLow, Look, LookLow, Feel, Sip, Offer, Photo,
    // Sellers build up their heaps, weigh or pack out of them, fold, polish and string flowers. Cooks cook.
    Tend, TendLow, Weigh, WeighLow, Pack, Wait, Watch, Call, Sort, Polish, Thread, Steam, Pour, Fry
}

/// <summary>The bazaar's gestures, staged for one build of figure: where hips, hands, feet and eyes go
/// through a loop. Joints follow from two-link reaches, so hands meet the goods and soles stay down.</summary>
internal sealed partial class Acting
{
    internal const int Rate = 15;

    /// <summary>Clips that go with the ground covered, not with time.</summary>
    internal static bool Gait(Clip clip) => clip is Clip.Walk or Clip.WalkBag or Clip.WalkLoad or Clip.Push;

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
    internal Staged Stage(Clip clip)
    {
        if (Plan(clip) is { } script) return Play(script);
        bool gait = Gait(clip);
        float seconds = clip switch { Clip.Pray => 7, Clip.Rest => 9, Clip.Ride => 2, _ => 1 };
        int n = gait ? _r.Walk.Length : (int)Round(seconds * Rate);
        var frames = new Transform3D[n + 1][];
        for (int f = 0; f < n; f++)
        {
            Array.Copy(gait ? _r.Walk[f] : _r.Stand, _g, _g.Length);
            Pose(clip, (float)f / n);
            frames[f] = (Transform3D[])_g.Clone();
        }
        frames[n] = frames[0];
        return new(frames, []);
    }

    /// <summary>Where a palm-sized fruit sits in a hand, turned with the hand.</summary>
    internal Transform3D Palm(Transform3D[] pose, int side) => pose[_r.Arms[side].End] * new Transform3D(Basis.Identity, Within);

    private static readonly Vector3 Within = new(.066f, .035f, 0);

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
        Reach(side, at * _size, Script.Grip(fingers, palm), curl, weight, drop);
    }

    private void Reach(int side, Vector3 at, Basis grip, float curl, float weight = 1, float drop = 1)
    {
        var (upper, lower, end) = _r.Arms[side];
        int s = side == 0 ? 1 : -1;
        // Blend from wherever the arm hangs now, then solve once.
        var now = _g[end];
        var target = (at - grip * Within).Lerp(now.Origin, 1 - weight);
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

    private void Stand(float t, float sway = 1, float lean = 0)
    {
        // Weight passes from one hip to the other while both soles stay put. Leaning over, the hips go back.
        float over = Wave(t, 1) * .022f * sway;
        Shift(V(over, -.006f - .004f * Abs(over) * 30 - .03f * lean, -Back * lean));
        Turn(_r.Pelvis, 0, over * .8f, -over * 1.2f);
        Turn(_r.Pelvis, Hinge * lean, 0, 0);
        for (int s = 0; s < 2; s++)
        {
            var foot = _r.Stand[_r.Legs[s].End].Origin;
            Leg(s, V(foot.X, 0, foot.Z + (s == 0 ? .03f : -.04f)), .12f, .1f);
        }
    }

    // The recorded walk is a brisk one. In the bazaar heels come up less behind, or a sari's hem would fly.
    private void Stroll()
    {
        foreach (var (upper, lower, end) in _r.Legs)
        {
            float low = _r.Stand[end].Origin.Y, up = _g[end].Origin.Y - low;
            if (up <= .02f) continue;
            var (hip, knee, foot) = (_g[upper].Origin, _g[lower].Origin, _g[end]);
            var to = foot.Origin with { Y = low + .02f + (up - .02f) * .55f };
            float a = hip.DistanceTo(knee), b = knee.DistanceTo(foot.Origin), d = Min(hip.DistanceTo(to), a + b - .002f);
            var way = hip.DirectionTo(to);
            var pole = (knee - hip).Slide(way).Normalized();
            float along = (a * a + d * d - b * b) / (2 * d);
            var bend = hip + way * along + pole * Sqrt(Max(0, a * a - along * along));
            Turn(upper, new Quaternion(hip.DirectionTo(knee), hip.DirectionTo(bend)));
            Turn(lower, new Quaternion(_g[lower].Origin.DirectionTo(_g[end].Origin), _g[lower].Origin.DirectionTo(hip + way * d)));
            // The foot keeps pointing as it did, a little flatter.
            Set(end, new(new Basis(foot.Basis.GetRotationQuaternion().Slerp(_r.Stand[end].Basis.GetRotationQuaternion(), .3f * Mathf.SmoothStep(.02f, .12f, up))), _g[end].Origin));
        }
    }

    private void Pose(Clip clip, float t)
    {
        float breath = Wave(t, 2) * .012f;
        switch (clip)
        {
            case Clip.Walk:
                Stroll();
                break;
            case Clip.WalkBag: // The bag hangs plumb from the left hand
                Reach(0, _g[_r.Arms[0].Upper].Origin * V(1, 0, 1) + V(.075f, .75f * _size + .008f * Wave(t, 2), .02f + .05f * Wave(t, 1, .25f)), Script.Grip(V(0, -1, .1f), In(0)), .95f);
                Stroll();
                break;
            case Clip.WalkLoad: // Bent under a doko, hands to the strap at the brow
                Torso(.52f + .02f * Wave(t, 2), .05f * Wave(t, 1), 0, -.3f);
                for (int s = 0; s < 2; s++) Hand(s, V((s == 0 ? .19f : -.19f), 1.42f, .33f), V(s == 0 ? -.2f : .2f, .9f, -.3f), In(s), .8f);
                break;
            case Clip.Push:
                Torso(.24f, .03f * Wave(t, 1), 0, -.12f);
                for (int s = 0; s < 2; s++) Hand(s, V((s == 0 ? .24f : -.24f), .98f, .5f), Fore, Down, .95f);
                break;
            case Clip.Shuffle: // Turning on the spot, one foot and then the other
                {
                    Shift(V(.02f * Wave(t, 1), -.008f, 0));
                    for (int s = 0; s < 2; s++)
                    {
                        var foot = _r.Stand[_r.Legs[s].End].Origin;
                        float lift = Max(0, Wave(t, 1, s * .5f));
                        Leg(s, V(foot.X, .035f * lift, foot.Z + (s == 0 ? .03f : -.04f)), .12f, .1f, .18f * lift);
                    }
                    Torso(.03f);
                    for (int s = 0; s < 2; s++) { var (p, g) = Hang(s); Reach(s, p, new Basis(g), s == 0 ? .9f : .35f); }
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
            case Clip.Rest: // On a bench or a temple step, a glass of tea, watching the square
                {
                    Sit(.44f, .36f, .15f, .22f);
                    float sip = Hold(t, .3f, .4f, .5f, .6f);
                    Torso(.2f + breath - .04f * sip, .1f * Wave(t, 1), 0, -.02f + .1f * sip, .55f * Wave(t, 1, .1f) * (1 - sip));
                    Hand(1, V(-.13f, .78f, .36f).Lerp(V(-.035f, 1.02f, .3f), sip), V(.8f, .1f, .5f), V(.2f, 0, -1), .75f);
                    Hand(0, V(.16f, .62f, .4f), V(-.1f, -.2f, 1), Down, .3f);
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
