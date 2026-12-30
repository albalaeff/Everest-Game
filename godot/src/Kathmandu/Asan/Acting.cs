using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal enum Clip
{
    Walk, WalkBag, WalkLoad, Ride, Pedal, Stand, Shuffle, Pray, Rest,
    // Customers with a bag take two of the goods, those without look one over. Low ones go down on their heels for it.
    Choose, ChooseLow, Look, LookLow, Feel, Sip, Offer, Photo,
    // Sellers build up their heaps, weigh or pack out of them, fold, polish and string flowers. Cooks cook.
    Tend, TendLow, Weigh, WeighLow, Pack, Wait, Watch, Call, Sort, Polish, Thread, Steam, Pour, Fry,
    // Cart men: between the shafts, on the move and held up; the shafts down on their props, and up again; crates off
    // the deck and onto it, from its lower and its upper layer; one in both arms, standing, turning on the spot and
    // walking; down on the ground, on another, and on two; empties up off the ground; and a breath after it all.
    Pull, Halt, Park, TakeUp, Lift, LiftTop, Stow, StowTop, Bear, BearTurn, Carry, SetLow, SetMid, SetTop, PickUp, Brow,
    // Round a stupa: along the prayer wheels with the right hand on them, with a string of beads, and with a prayer wheel of
    // one's own. Then up and down the stair of Swayambhu's hill, on its easy flights and on its steep ones, which the city
    // doesn't stage.
    WalkWheels, WalkBeads, WalkMani, Climb, ClimbSteep, Descend, DescendSteep,
    // Short free-hand replies, staged for both the near rig and the street meshes.
    SweepLeft, SweepRight, MarkLeft, MarkRight, DetailLeft, DetailRight,
    DrawLeft, DrawRight, SettleLeft, SettleRight, ShowWidth,
    // Standing about: telling something and explaining it, listening, hands relaxed, looking in at a window,
    // a strap or a shawl set right, pointing the way, the palms together for a greeting, and both of them on
    // a counter as high as Acting.Counter. At the stupa also with the beads or the prayer wheel still going, and there one
    // sets the wheels of the wall turning from in front of them, and lights lamps.
    Tell, Explain, Listen, Ease, Browse, Adjust, Point, Greet, Lean, Count, Twirl, Spin, Light,
    // On the road: at a car's wheel, at a bus's flat one, passengers on a high seat and a low one, a scooter's
    // rider, whoever sits astride behind and whoever sits sideways in a sari. Acting.Cushion says how high.
    Drive, Haul, Sit, Lounge, Scoot, Astride, Aside,
    // On a roadster's or a rickshaw's pedals, a turn of them to the clip. Then each kind of rider coming to a stop,
    // a foot put down in the first Acting.Landing frames, and looking about until there is room to go on.
    Cycle, RideDown, ScootDown, CycleDown
}

/// <summary>The bazaar's gestures, staged for one build of figure: where hips, hands, feet and eyes go
/// through a loop. Joints follow from two-link reaches, so hands meet the goods and soles stay down.</summary>
internal sealed partial class Acting
{
    internal const int Rate = 15;
    /// <summary>The frames in which a rider's foot comes down to the road.</summary>
    internal const int Landing = 7;
    /// <summary>All the frames of a rider's stop.</summary>
    internal const int Halt = 8 * Rate;

    /// <summary>Clips that go with the ground covered, not with time.</summary>
    internal static bool Gait(Clip clip) => clip is Clip.Walk or Clip.WalkBag or Clip.WalkLoad or Clip.Pull or Clip.Carry or Clip.WalkWheels or Clip.WalkBeads or Clip.WalkMani;

    /// <summary>Clips only the temple on the hill needs.</summary>
    internal static bool OnTheHill(Clip clip) => clip is >= Clip.Climb and <= Clip.DescendSteep;

    /// <summary>The cart men's gestures, which don't come round to where they began: a crate is in his arms after one of them.</summary>
    internal static bool Once(Clip clip) => clip is Clip.Park or Clip.TakeUp or Clip.Lift or Clip.LiftTop or Clip.Stow or Clip.StowTop
        or Clip.PickUp or Clip.SetLow or Clip.SetMid or Clip.SetTop or Clip.Brow;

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
        if (Plan(clip) is { } script) return Play(script, Once(clip));
        if (Flight(clip) is var (tread, rise)) return Steps(clip is Clip.Climb or Clip.ClimbSteep, tread, rise);
        bool gait = Gait(clip);
        float seconds = clip switch { Clip.Pray => 7, Clip.Rest => 9, Clip.Ride => 6, Clip.Cycle => 2, Clip.Spin => 1.9f, >= Clip.Drive => 8, _ when Idle(clip) => Seconds(clip), _ => 1 };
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

    private void Reach(int side, Vector3 at, Basis grip, float curl, float weight = 1, float drop = 1, Vector3? elbow = null)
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
        var pole = (elbow ?? new Vector3(s * .62f, -.8f * drop, -.5f)).Slide(way).Normalized();
        float along = (a * a + d * d - b * b) / (2 * d);
        var bend = way * along + pole * Sqrt(Max(0, a * a - along * along));
        var normal = way.Cross(pole).Normalized();
        Basis Frame(Vector3 v) => new(v, normal.Cross(v), normal);
        Set(upper, new(Frame(bend.Normalized()), _g[upper].Origin));
        Set(lower, new(Frame((way * d - bend).Normalized()), _g[lower].Origin));
        Set(end, new(grip, _g[end].Origin));
        for (int i = 0; i < 10; i++)
        {
            int finger = _r.Fingers[side][i];
            if (finger > 0) Turn(finger, new Quaternion(grip.Z.Normalized(), curl * weight * (i < 2 ? .45f : i % 2 == 0 ? .8f : 1.25f)));
        }
    }

    private static readonly Vector3 Fore = Vector3.Back, Up = Vector3.Up, Down = Vector3.Down;
    private static Vector3 In(int side) => side == 0 ? Vector3.Left : Vector3.Right;

    /// <summary>Where a porter's hand has the strap that runs from his brow to the load: beside the ear, on the skull as modelled.</summary>
    internal static Vector3 Namlo(Rig r, int side) => r.Bind[r.Crown].Origin + V(side == 0 ? .125f : -.125f, .109f, -.008f);

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    // Seat the hips at a height with the feet flat in front.
    private void Sit(float seat, float reach, float apart, float open, float lean = 0)
    {
        float hip = _r.Stand[_r.Legs[0].Upper].Origin.Y;
        Shift(V(0, seat + .1f - hip, 0));
        Turn(_r.Pelvis, -.18f + lean, 0, 0);
        for (int s = 0; s < 2; s++) Leg(s, V((s == 0 ? 1 : -1) * apart, 0, reach), .25f, open);
    }

    /// <summary>How high above the ground each way of travelling sits: soles below it, or on their pegs.</summary>
    internal static float Cushion(Clip clip) => clip switch
    {
        Clip.Ride or Clip.RideDown => .808f, Clip.Scoot or Clip.ScootDown => .797f, Clip.Cycle or Clip.CycleDown => .9f, Clip.Astride or Clip.Aside => .9f, Clip.Drive => .27f, Clip.Haul => .47f, Clip.Lounge => .28f, _ => .43f
    };

    /// <summary>The middle of the steering wheel, from the point on the ground under the seat.</summary>
    internal static Vector3 Helm(Clip clip) => V(0, Cushion(clip) + (clip == Clip.Haul ? .31f : .29f), .45f);

    // Eyes on the road, with a look to the mirrors now and then.
    private static float Glance(float t) => .3f * Hold(t, .12f, .17f, .24f, .3f) - .34f * Hold(t, .56f, .61f, .69f, .75f) + .05f * Wave(t, 2);

    // A car's cushion gives, a bus's bench doesn't.
    private const float Sunk = .035f;

    // Hips on a cushion, feet each at their own place.
    private void Perch(float seat, float tilt, float at, Func<int, Vector3> foot, float open, float heel = 0, float above = .09f)
    {
        float hip = _r.Stand[_r.Legs[0].Upper].Origin.Y;
        Shift(V(0, seat + above - hip, at));
        Turn(_r.Pelvis, tilt, 0, 0);
        for (int s = 0; s < 2; s++) Leg(s, foot(s == 0 ? 1 : -1), .08f, open, heel);
    }

    // From the pegs or the boards to one foot on the ground. At no part of it the pose is the riding one.
    private void Stop(bool scooter, float down, float look, float breath)
    {
        float seat = Cushion(scooter ? Clip.Scoot : Clip.Ride), lift = Sin(PI * down) * .05f;
        var peg = scooter ? V(.085f, seat - .452f, .06f) : V(.175f, seat - .498f, -.1f);
        Shift(V(.035f * down, 0, .02f * down));
        Perch(seat, scooter ? .04f : .1f, -.2f, i => i < 0 ? peg with { X = -peg.X } : peg.Lerp(V(.35f, .016f, .02f), down) + V(0, lift, 0), scooter ? .12f : .3f);
        Torso((scooter ? .08f : .2f) - .05f * down + breath, 0, 0, scooter ? -.08f : -.14f + .06f * down, look);
        for (int s = 0; s < 2; s++)
            Reach(s, scooter ? V(s == 0 ? .265f : -.265f, seat + .205f, .312f) : V(s == 0 ? .285f : -.285f, seat + .218f, .325f), Script.Grip(V(0, scooter ? -.3f : -.25f, 1), Down), .95f);
    }

    // The pedals turn .165 m round an axle .29 m up, a little ahead of the hips. To put a foot down the rider
    // slides off the saddle over the bar.
    private void Cycle(float t, float down, float look)
    {
        float seat = Cushion(Clip.Cycle), roll = Wave(t, 1) * (1 - down);
        Shift(V(.012f * roll + .03f * down, 0, 0));
        Vector3 Pedal(int i)
        {
            float a = Tau * (t + (i > 0 ? .5f : 0));
            return V(i * .115f, .302f + .165f * Cos(a), -.055f + .165f * Sin(a));
        }
        Perch(seat - .085f * down, .12f, -.2f + .15f * down, i => i < 0 ? Pedal(i) : Pedal(i).Lerp(V(.34f, .034f, .06f), down) + V(0, .04f * Sin(PI * down), 0), .06f + .12f * down);
        Torso(.13f, 0, .02f * roll, -.1f, look);
        for (int s = 0; s < 2; s++)
        {
            int side = s == 0 ? 1 : -1;
            Reach(s, V(side * .272f, 1.006f, .181f), Script.Grip(V(-side * .75f, -.25f, .62f), Down), .95f);
        }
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

    // Where a fist closes on its shaft, at the height the shaft is then, and how it lies on it.
    private static Vector3 Shaft(int side, float high) => V((side == 0 ? 1 : -1) * Station.Apart, high, -Station.Trail);
    private static Basis Shafted(int side) => Script.Grip(V(0, -1, -.12f), In(side));

    internal static bool Sales(Clip clip) => clip is >= Clip.SweepLeft and <= Clip.ShowWidth;

    // A palm on each end of a crate, its fingers under the rim, for a base at some point.
    private static Vector3 End(int side, Vector3 at, float off = 0) => at + V((side == 0 ? 1 : -1) * (Station.Crate.X / 2 + .014f + off), Station.Grasp, 0);
    private static readonly Vector3 Along = V(0, -.32f, 1);
    private Vector3 Carried => Station.Carried with { Y = Station.Carried.Y * _size };

    private void Embrace(Vector3 by)
    {
        for (int s = 0; s < 2; s++) Reach(s, End(s, Carried + by), Script.Grip(Along, In(s)), .45f);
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
            case Clip.WalkLoad: // Bent under a doko, both hands on the strap that it hangs from
                Torso(.52f + .02f * Wave(t, 2), .05f * Wave(t, 1), 0, -.3f);
                for (int s = 0; s < 2; s++)
                {
                    int k = s == 0 ? 1 : -1;
                    var at = _g[_r.Crown] * (_r.Bind[_r.Crown].AffineInverse() * Namlo(_r, s));
                    var down = at.DirectionTo(_g[_r.Spine2] * (_r.Bind[_r.Spine2].AffineInverse() * (_r.Bind[_r.Spine2].Origin + V(k * .245f, -.025f, -.29f))));
                    Reach(s, at, Script.Grip(down.Cross(In(s)) * k, In(s).Slide(down)), 1.05f, elbow: V(k * .6f, -.35f, .75f));
                }
                break;
            case Clip.WalkWheels: // Close along the wall, the right palm passing from wheel to wheel
                Torso(.03f, -.16f, -.02f, .1f, -.34f);
                Reach(1, V(-.47f, 1.13f + .012f * Wave(t, 4), .20f + .045f * Wave(t, 2)), Script.Grip(V(-.25f, .35f, 1), V(-1, .1f, .1f)), .16f, 1, .8f);
                Stroll();
                break;
            case Clip.WalkBeads: // Beads told one by one before the heart
                Torso(.05f, 0, 0, .16f);
                Hand(1, V(-.10f, 1.12f, .27f + .004f * Wave(t, 2)), V(.55f, .55f, .5f), V(.5f, .3f, -.8f), .8f, 1, .9f);
                Stroll();
                break;
            case Clip.WalkMani: // Small rounds of the fist keep it turning
                Torso(.04f, 0, 0, .1f);
                Twirl(t, 2);
                Stroll();
                break;
            case Clip.Spin: // From beside the right shoulder across to the left, and back clear of the wheels
                {
                    var (along, off) = Stroke(t);
                    float to = (along + .1f) / .26f;
                    Stand(t, .25f, .06f);
                    Shift(V(.012f * to, 0, 0));
                    Torso(.09f + breath, .1f * to - .06f, 0, .12f, .16f * to);
                    Hang();
                    Reach(1, V(along, High, Before - .018f - off), Script.Grip(V(.25f + .25f * to, .8f, .25f), V(0, .1f, 1)), .22f, 1, .75f);
                    break;
                }
            case Clip.Pull: // The weight of the load hangs back from both arms, and the whole body leans away from it
                {
                    float heave = .5f + .5f * Wave(t, 2, .1f);
                    Turn(_r.Pelvis, .1f, 0, 0);
                    foreach (var leg in _r.Legs) Turn(leg.Upper, -.1f, 0, 0);
                    Torso(.27f + .035f * heave, .045f * Wave(t, 1), .02f * Wave(t, 1, .25f), -.2f);
                    for (int s = 0; s < 2; s++) Reach(s, Shaft(s, Station.Drawn), Shafted(s), 1.05f);
                    break;
                }
            case Clip.Carry: // Leaning back a little against a crate's weight
                Torso(-.07f + .012f * Wave(t, 2), .02f * Wave(t, 1), .012f * Wave(t, 1, .25f), .08f);
                Stroll();
                Embrace(V(0, .007f * Wave(t, 2), 0));
                break;
            case Clip.Shuffle or Clip.BearTurn: // Turning on the spot, one foot and then the other
                {
                    Shift(V(.02f * Wave(t, 1), -.008f, 0));
                    for (int s = 0; s < 2; s++)
                    {
                        var foot = _r.Stand[_r.Legs[s].End].Origin;
                        float lift = Max(0, Wave(t, 1, s * .5f));
                        Leg(s, V(foot.X, .035f * lift, foot.Z + (s == 0 ? .03f : -.04f)), .12f, .1f, .18f * lift);
                    }
                    Torso(clip == Clip.BearTurn ? -.05f : .03f);
                    if (clip == Clip.BearTurn) { Embrace(Vector3.Zero); break; }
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
                        var at = V(-k * Met, 1.2f + .28f * brow, .25f - .01f * brow);
                        at = pivot + tilt * (at - pivot);
                        Hand(s, at, tilt * V(-k * Closing, 1, .22f), In(s), 0, 1, .6f);
                        Open(s, 1);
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
                    float seat = Cushion(clip);
                    Perch(seat, .1f, -.2f, i => V(i * .175f, seat - .498f, -.1f), .3f);
                    Torso(.2f + .01f * Wave(t, 3), 0, 0, -.14f, Glance(t));
                    for (int s = 0; s < 2; s++) Reach(s, V(s == 0 ? .285f : -.285f, seat + .218f, .325f), Script.Grip(V(0, -.25f, 1), Down), .95f);
                    break;
                }
            case Clip.Scoot: // Feet side by side on the boards, back straight
                {
                    float seat = Cushion(clip);
                    Perch(seat, .04f, -.2f, i => V(i * .085f, seat - .452f, .06f), .12f);
                    Torso(.08f + .01f * Wave(t, 3), 0, 0, -.08f, Glance(t));
                    for (int s = 0; s < 2; s++) Reach(s, V(s == 0 ? .265f : -.265f, seat + .205f, .312f), Script.Grip(V(0, -.3f, 1), Down), .95f);
                    break;
                }
            case Clip.Astride: // Behind the rider, hands at the rider's sides
                {
                    float seat = Cushion(clip);
                    Perch(seat, .02f, 0, i => V(i * .185f, seat - .5f, .1f), .35f);
                    Torso(.1f + .01f * Wave(t, 3), .04f, 0, -.05f, Glance(t + .3f) * 1.5f);
                    for (int s = 0; s < 2; s++) Hand(s, V(s == 0 ? .15f : -.15f, (seat + .2f) / _size, .2f), V(0, -.2f, 1), In(s), .5f);
                    break;
                }
            case Clip.Aside: // Sideways behind the rider, knees together, one hand on the rider's shoulder
                {
                    float seat = Cushion(clip);
                    Perch(seat, .02f, .02f, i => V(-.05f + i * .055f, seat - .48f + (i < 0 ? .03f : 0), .3f), .03f);
                    Torso(.06f + .01f * Wave(t, 3), -.34f, 0, 0, -.45f + Glance(t) * 1.6f);
                    Hand(1, V(-.33f, (seat + .42f) / _size, .06f), V(-1, 0, .1f), Down, .35f);
                    Hand(0, V(.02f, (seat + .17f) / _size, .24f), V(-.9f, -.1f, .4f), Down, .25f);
                    break;
                }
            case Clip.Drive or Clip.Haul:
                {
                    bool high = clip == Clip.Haul;
                    float seat = Cushion(clip), tilt = high ? .61f : 1.12f, r = high ? .222f : .18f;
                    if (high) Perch(seat, -.12f, .04f, i => V(i * .13f, 0, .42f), .2f, -.25f);
                    else Perch(seat, -.36f, .04f, i => V(i * .12f, .02f, .58f), .16f, -.4f, Sunk);
                    // The wheel is worked a little even on a straight road.
                    float turn = .05f * Wave(t, 3) + .03f * Wave(t, 5, .2f);
                    Torso(high ? .2f : .13f, 0, 0, high ? .02f : .16f, Glance(t));
                    for (int s = 0; s < 2; s++)
                    {
                        // Hands at ten and two; one goes up as the other comes down.
                        float a = .35f + (s == 0 ? turn : -turn);
                        var rim = V((s == 0 ? 1 : -1) * Cos(a), Sin(a) * Sin(tilt), Sin(a) * Cos(tilt));
                        Reach(s, Helm(clip) + rim * r, Script.Grip(V(0, -Cos(tilt), Sin(tilt)), -rim), 1.05f);
                    }
                    break;
                }
            case Clip.Sit or Clip.Lounge: // A passenger, looking out and about
                {
                    float seat = Cushion(clip);
                    bool low = clip == Clip.Lounge;
                    if (low) Perch(seat, -.36f, .02f, i => V(i * .12f, 0, .48f), .2f, 0, Sunk);
                    else Perch(seat, -.14f, .02f, i => V(i * .12f, 0, .4f), .2f);
                    Torso(.1f + breath, 0, .015f * Wave(t, 1), low ? .18f : .04f, .5f * Wave(t, 1, .1f) + .22f * Wave(t, 3, .4f));
                    for (int s = 0; s < 2; s++) Hand(s, V(s == 0 ? .1f : -.1f, (seat + .15f) / _size, .3f), V(s == 0 ? -.35f : .35f, -.1f, 1), Down, .3f);
                    break;
                }
            case Clip.Cycle: // Upright, bars swept back beside the hips
                Cycle(t, 0, 0);
                break;
            case Clip.RideDown or Clip.ScootDown or Clip.CycleDown: // The left foot on the road, the bike leant on it
                {
                    float f = t * Halt, down = Mathf.SmoothStep(0, Landing, f), u = Max(0, (f - Landing) / (Halt - Landing));
                    // Up the road, across to the other side, up the road again.
                    float look = .5f * Hold(u, .1f, .16f, .3f, .36f) - .42f * Hold(u, .52f, .58f, .74f, .8f) + .05f * Wave(u, 3);
                    if (clip == Clip.CycleDown) Cycle(0, down, look);
                    else Stop(clip == Clip.ScootDown, down, look, .01f * Wave(u, 2));
                    break;
                }
            case >= Clip.SweepLeft and <= Clip.ShowWidth:
                Sell(clip, t, breath);
                break;
            case >= Clip.Tell and <= Clip.Twirl:
                Company(clip, t, breath);
                break;
            case Clip.Pedal: // Round and round, bars held low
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
            default:
                throw new ArgumentOutOfRangeException(nameof(clip), clip, "Nobody has shown how this is done.");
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
