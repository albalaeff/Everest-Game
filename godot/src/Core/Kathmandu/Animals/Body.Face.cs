using System;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;

namespace Everest.Core.Kathmandu.Animals;

// Where it looks, its ears, eyes and tongue, how it breathes, and what swings after the rest.
internal sealed partial class Body
{
    /// <summary>Something in the world it looks at, if anything, and how keenly: 0 a glance of the eyes, 1 all of its head.</summary>
    internal Vector3? LookAt;
    internal float Keen = 1;
    /// <summary>Something in the world its nose is held to.</summary>
    internal Vector3? NoseAt;
    /// <summary>What it feels like: how lively (0 asleep, 1 roused), how glad, how afraid, and how much it has run.</summary>
    internal float Lively = .5f, Glad, Fear, Heat;

    private Spring _side, _up, _nosed, _eyeSide, _eyeUp;
    private Vector3 _nose;
    private bool _lifts;
    private float _breath, _breathing, _blink, _headSide, _headUp, _wagging, _underHand;
    private readonly Spring[] _ears = new Spring[6], _tailUp = new Spring[7], _tailSide = new Spring[7];
    private readonly float[] _flick = new float[2], _aimEar = new float[2];
    private Spring _belly, _throatSide, _throatUp, _bellySide;
    private Vector3 _trunkWas, _trunkPace;

    private void Mood(float dt, float speed)
    {
        Heat = Math.Clamp(Heat + dt * (speed > 2.5f ? .05f : speed > 1.5f ? .008f : -.012f), 0, 1);
        _slow += dt;
    }

    private void Look(ref Pose p, float dt)
    {
        float side = 0, up = 0, eyeSide = 0, eyeUp = 0;
        bool asleep = p.Lids > .8f;
        if (LookAt is { } it && !asleep)
        {
            var head = Rig[Joint.Head].At;
            if (head == default) head = Breed.Shape[Joint.Head];
            // A nearby hand can be directly above the dog's head. Measure from
            // the centreline, so leaning to one side never reverses the cue.
            if (!Breed.Cow) head = new(0, head.Y, Breed.Shape[Joint.Head].Z);
            var way = Vector3.Transform(Own(it) - head, Quaternion.Conjugate(Rig.Ahead));
            float flat = MathF.Sqrt(way.X * way.X + way.Z * way.Z);
            float yaw = MathF.Atan2(way.X, -way.Z), pitch = MathF.Atan2(way.Y, flat);
            // Let the eyes finish a sideways glance, then leave the rest of
            // the turn to the feet. Under the target, look up without twisting.
            float sees = 1 - Ease.Step(Breed.Turns, Breed.Turns + (Breed.Cow ? .5f : 1.16f), MathF.Abs(yaw));
            float across = Breed.Cow ? 1 : Ease.Step(.025f, .32f, flat);
            float horizontal = sees * across, vertical = sees + (1 - sees) * (1 - across);
            side = Math.Clamp(yaw, -Breed.Turns, Breed.Turns) * horizontal * Keen;
            up = Math.Clamp(pitch, -.9f, .8f) * vertical * Keen;
            (eyeSide, eyeUp) = (yaw * horizontal, pitch * vertical);
        }
        float quick = Breed.Quick * (.55f + .6f * Lively);
        _side.Step(side, quick, 1, dt);
        _up.Step(up, quick, 1, dt);
        float room = 1 - _nosed.Now;
        p.NeckTurn += _side.Now * .52f * room;
        p.HeadTurn += _side.Now * .48f * room;
        // It cocks its head a little as it turns.
        p.HeadRoll += _side.Now * .10f * room;
        p.Bend += _side.Now * .07f * room;
        p.Neck += _up.Now * .22f * room;
        p.Head += _up.Now * .72f * room;
        // The eyes are there first and hold on while the head comes round.
        var (gazeSide, gazeUp) = (Math.Clamp(eyeSide - _side.Now - p.HeadTurn * .1f, -.42f, .42f), Math.Clamp(eyeUp - _up.Now * .9f, -.28f, .28f));
        if (LookAt is null)
        {
            // Little jumps from one thing to the next.
            float beat = MathF.Floor(Time * .9f + 13 * _dice[0]);
            float H(float n) => (MathF.Sin(n * 91.7f) * 43758.5f % 1 + 1) % 1 - .5f;
            (gazeSide, gazeUp) = (.38f * H(beat), .16f * H(beat + 40) - .04f);
        }
        _loose.GazeSide = _eyeSide.Step(gazeSide, 38, 1, dt);
        _loose.GazeUp = _eyeUp.Step(gazeUp, 38, 1, dt);

        if (NoseAt is { } to)
        {
            var own = Own(to);
            if (_nosed.Now < .05f) (_nose, _lifts) = (own, false);
            // From one thing to another that is far from it the head comes up first.
            else if (Vector3.Distance(own, _nose) > (Breed.Cow ? .35f : .22f)) _lifts = true;
            if (!_lifts) _nose = Vector3.Lerp(_nose, own, Ease.Near(Breed.Cow ? 9 : 16, dt));
        }
        // A passing hand can slip behind the shoulders. Let it go before
        // trying to pull the muzzle back through the dog's own chest.
        float reach = !Breed.Cow && Doing == "smell" ? Ease.Step(.32f, .51f, -_nose.Z) : 1;
        _nosed.Step(NoseAt is null || _lifts ? 0 : reach, Breed.Cow ? 4.5f : 8.5f, 1, dt);
    }

    private void Face(ref Pose p, float dt)
    {
        // Breath: slow asleep, quick after a run, and panting when hot.
        float pant = p.Tongue > .3f && p.Jaw > .1f ? 1 : 0;
        float rate = Breed.Cow ? .38f + .25f * Heat : (.32f + .25f * Lively) * (1 - pant) + pant * (2.6f + 1.4f * Heat) + (1 - pant) * Heat * 1.2f;
        _breathing = (_breathing + rate * dt) % 1;
        // In quicker than out.
        float w = _breathing < .42f ? _breathing / .42f : 1 - (_breathing - .42f) / .58f;
        _breath = (Ease.Step(0, 1, w) - .5f) * (Breed.Cow ? .022f : .034f) * (pant > 0 ? .8f : 1);
        if (pant > 0)
        {
            p.Jaw += .05f * MathF.Sin(MathF.Tau * _breathing);
            p.Tongue += .10f * MathF.Sin(MathF.Tau * _breathing + .8f);
            p.Breast -= .0025f * MathF.Sin(MathF.Tau * _breathing);
        }

        if ((_blink -= dt) < 0) _blink = _chance.NextSingle() < .2f ? .30f : 1.8f + 5.5f * _chance.NextSingle();
        // The last moments of the wait are the blink itself.
        float shut = _blink < .17f ? MathF.Sin(MathF.PI * _blink / .17f) : 0;
        p.Lids = Math.Max(p.Lids + .25f * Glad * (1 - Math.Clamp(p.Lids, 0, 1)), Math.Min(1, shut * 1.15f));
        p.EarsBack += .55f * Glad * (Breed.Cow ? .3f : 1) + .9f * Fear;

        // Ears: each on its own, twitching at a fly or turned to a sound.
        var h = Rig[Joint.Head];
        float headSide = MathF.Atan2(-h.Z.X, h.Z.Z), headUp = MathF.Asin(Math.Clamp(-h.Z.Y, -1, 1));
        float turned = Math.Clamp(Ease.Turn(_headSide, headSide) / Math.Max(dt, 1e-3f), -14, 14), nodded = Math.Clamp((headUp - _headUp) / Math.Max(dt, 1e-3f), -14, 14);
        (_headSide, _headUp) = (headSide, headUp);
        for (int side = 0; side < 2; side++)
        {
            float s = side == 0 ? 1 : -1;
            if ((_flick[side] -= dt) < -.34f)
            {
                _flick[side] = (Breed.Cow ? .5f : 1.5f) + (Breed.Cow ? 5 : 9) * _chance.NextSingle();
                _aimEar[side] = p.Lids > .8f ? 0 : (_chance.NextSingle() - .35f) * .5f;
            }
            float twitch = _flick[side] < 0 ? MathF.Sin(-_flick[side] / .34f * MathF.PI * 4) * (1 + _flick[side] / .34f) : 0;
            float back = p.EarsBack + _aimEar[side] * (1 - Math.Clamp(MathF.Abs(p.EarsBack), 0, 1)) + twitch * (Breed.Cow ? .55f : .30f);
            _loose.EarBack[side] = Math.Clamp(_ears[side].Step(back * (Breed.Cow ? .9f : 1.15f) - nodded * .035f - (Breed.Cow ? s * turned * .03f : 0), Breed.Cow ? 14 : 24, .45f, dt), -.9f, 1.7f);
            _loose.EarOut[side] = Math.Clamp(_ears[2 + side].Step(p.EarsOut + .35f * Math.Max(0, p.EarsBack) * (Breed.Cow ? .5f : .8f) - s * turned * (Breed.Cow ? 0 : .03f) - (Breed.Cow ? nodded * .05f : 0), Breed.Cow ? 12 : 22, .4f, dt), -.8f, 1.4f);
            _loose.EarTip[side] = Math.Clamp(_ears[4 + side].Step(Looks.Flop * (Breed.Cow ? .5f : 1.75f) + (Looks.Flop > 0 || Breed.Cow ? nodded * .09f - MathF.Abs(turned) * .02f : 0), Breed.Cow ? 11 : 15, .32f, dt), -.8f, 2.3f);
        }
    }

    private static float Lying(in Pose p) => Ease.Step(.6f, 1, p.Sag);

    private void Swing(ref Pose p, float dt)
    {
        _loose.Rests += Math.Clamp(Lying(p) - _loose.Rests, -3 * dt, 1.6f * dt);
        // The tail follows its root, each joint a little later than the last.
        float carried = Looks.Sickle * Math.Clamp(1 - 1.4f * Fear, 0, 1) * (Stance is Stance.Stand ? 1 : Stance is Stance.Sit ? .3f : 0);
        _loose.Limp += ((Stance is Stance.Lie or Stance.Flat or Stance.Curl ? 1 - .6f * Math.Clamp(p.Wag + Glad, 0, 1) : 0) - _loose.Limp) * Ease.Near(2.5f, dt);
        float wag = Math.Clamp(p.Wag + Glad * .9f, 0, 1.4f);
        _wagging = (_wagging + dt * (Breed.Cow ? .8f : 1.9f + 1.4f * Math.Min(1, wag) + .5f * Lively)) % 1000;
        for (int i = 0; i < 7; i++)
        {
            float up, side;
            if (Breed.Cow)
            {
                up = p.Tail * (i < 2 ? .5f : 0) + p.Curl;
                side = p.TailSide * (i < 3 ? .22f : .12f);
                _loose.TailUp[i] = _tailUp[i].Step(up, 9 - .5f * i, .5f, dt);
                _loose.TailSide[i] = _tailSide[i].Step(side, 9 - .6f * i, .32f, dt);
            }
            else
            {
                up = (i < 3 ? (p.Tail + carried * 1.35f - Fear * 1.1f) / 3 : 0) + p.Curl + carried * (.38f - .03f * i) + wag * .10f;
                side = p.TailSide * (i < 2 ? .30f : .16f) + wag * MathF.Sin(MathF.Tau * _wagging - i * .42f) * (i == 0 ? .50f : i == 1 ? .22f : .10f);
                _loose.TailUp[i] = _tailUp[i].Step(up, 20 - 1.5f * i, .7f, dt);
                _loose.TailSide[i] = _tailSide[i].Step(side, 34 - 1.5f * i, .7f, dt);
            }
        }
        // The tail keeps wagging while the shoulders settle under the palm.
        // Fade the motion back in only once the hand has had time to lift.
        bool petted = !Breed.Cow && ReferenceEquals(_act, DogActs.Petted);
        _underHand += ((petted ? 1 : 0) - _underHand) * Ease.Near(petted ? 12 : 2, dt);
        if (!Breed.Cow && wag > .55f && Stance == Stance.Stand)
        {
            float w = (wag - .55f) * (1 - _underHand) * MathF.Sin(MathF.Tau * _wagging + .5f);
            p.Turn += .16f * w;
            p.Bend -= .20f * w;
        }
        // Loose skin and the belly go on when the rest of it stops.
        var c = Rig[Joint.Chest].At + new Vector3(0, Up, 0);
        var pace = (c - _trunkWas) / Math.Max(dt, 1e-3f);
        if (_trunkWas == default || (pace - _trunkPace).Length() > 4) pace = _trunkPace;
        var push = _trunkPace - pace;
        (_trunkWas, _trunkPace) = (c, pace);
        float big = Breed.Cow ? .03f : .008f;
        _belly.Pace += push.Y * .6f;
        _bellySide.Pace += push.X * .6f;
        _throatUp.Pace += push.Y * .8f;
        _throatSide.Pace += push.X * .9f - _turning * dt * .15f;
        float hang = MathF.Sin(p.Roll) * p.Sag;
        // The road holds the belly of one that lies.
        _loose.Belly = (1 - _loose.Rests) * new Vector3(Math.Clamp(_bellySide.Step(hang * big * 1.6f, 13, .22f, dt), -big * 2, big * 2), Math.Clamp(_belly.Step(-MathF.Abs(hang) * big, 14, .25f, dt), -big, big), 0);
        _loose.Throat = new(Math.Clamp(_throatSide.Step(hang * big, 10, .18f, dt), -big * 1.6f, big * 1.6f), Math.Clamp(_throatUp.Step(0, 12, .22f, dt), -big, big), 0);
    }
}
