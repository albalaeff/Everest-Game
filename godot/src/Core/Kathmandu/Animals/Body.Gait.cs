using System;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;

namespace Everest.Core.Kathmandu.Animals;

// Its feet, and what the trunk does over them.
internal sealed partial class Body
{
    private float _phase, _going, _speed;
    private Going _gait = null!;

    /// <summary>The point where a foot touches the ground in the city, and whether it does.</summary>
    internal (Vector2 Spot, bool Down) Print(int leg) => (_feet[leg].At * Looks.Size, !_feet[leg].Up);

    private void Go(ref Pose p, float speed, float dt)
    {
        float legs = Looks.Legs;
        _speed += (speed - _speed) * Ease.Near(8, dt);
        _gait = Breed.At(Math.Max(speed, .05f) / legs);
        // Shorter steps when it is slow, and no less than a part of one.
        float stride = _gait.Stride * legs * Math.Clamp(speed / (Breed.Goings[0].Speed * legs), .55f, 1);
        bool moving = speed > .06f;
        if (moving)
        {
            if (_going < .02f && _speed < .15f)
                // Off with a hind foot, whichever is further back.
                _phase = _gait.Beats[In(_feet[2].At).Y > In(_feet[3].At).Y ? 2 : 3] + _gait.Hind - .01f;
            Walk(speed, stride, dt);
        }
        else Shuffle(dt);
        _going += ((moving ? 1 : 0) - _going) * Ease.Near(moving ? 5 : 6, dt);
        if (_going < .004f) return;

        float k = _going, turn = MathF.Tau * _phase;
        float midFore = MathF.Tau * (_gait.Beats[0] + _gait.Fore / 2), midHind = MathF.Tau * (_gait.Beats[2] + _gait.Hind / 2);
        float hinds = MathF.Tau * ((_gait.Beats[2] + _gait.Beats[3]) / 2 + _gait.Hind / 2);
        if (_gait.Rock < .06f) hinds = midHind;
        p.Breast -= k * _gait.Bob * MathF.Cos(2 * (turn - midFore));
        p.Rump -= k * _gait.Bob * .85f * MathF.Cos(2 * (turn - midHind));
        float rock = _gait.Rock * MathF.Cos(turn - hinds - .5f), long_ = Breed.Shape.Between(Joint.Hips, Joint.Chest);
        p.Breast -= k * rock * long_ * .6f;
        p.Rump += k * rock * long_ * .45f;
        p.Arch += k * _gait.Hump * MathF.Cos(turn - MathF.Tau * (_gait.Beats[2] - .08f));
        float sway = _gait.Sway * MathF.Cos(turn - MathF.Tau * (_gait.Beats[2] + .03f)), drop = _gait.Sway * .7f * MathF.Cos(turn - MathF.Tau * (_gait.Beats[2] + _gait.Hind + (1 - _gait.Hind) / 2));
        p.Turn -= k * sway;
        p.Bend += k * sway * 1.1f;
        p.Roll += k * drop;
        p.Twist -= k * drop * 1.4f;
        p.Neck += k * (_gait.Nod * MathF.Cos(2 * (turn - midFore) + .6f) - rock * .5f);
        p.Head += k * (_gait.Nod * .4f * MathF.Cos(2 * (turn - midFore) + 1.2f) + rock * .15f);
        p.TailSide += k * sway * 1.6f;
        // It leans into a bend, and its spine follows it.
        float lean = Math.Clamp(_speed * Looks.Size * _turning / 9.81f, -.35f, .35f);
        p.Roll += lean * .8f * k;
        p.Bend += Math.Clamp(_turning * .16f, -.32f, .32f);
        p.NeckTurn += Math.Clamp(_turning * .10f, -.25f, .25f);
        // Going, the head comes down and forward, the more the faster.
        float fast = Math.Clamp(_speed / (Breed.Cow ? 3 : 5), 0, 1);
        p.Neck -= k * (Breed.Cow ? .06f + .10f * fast : .22f + .30f * fast);
        p.Crest -= k * (Breed.Cow ? 0 : .10f);
        p.Head -= k * (Breed.Cow ? -.05f : .07f - .10f * fast);
        p.Rump += k * (Breed.Cow ? .01f : .02f * fast);
        p.Breast += k * (Breed.Cow ? .005f : .02f * fast);
        p.Breath = Math.Max(p.Breath, 1 + fast * 1.5f);
    }

    private void Walk(float speed, float stride, float dt)
    {
        float round = stride / speed;
        _phase = (_phase + dt / round) % 1;
        for (int i = 0; i < 4; i++)
        {
            ref var f = ref _feet[i];
            float duty = i < 2 ? _gait.Fore : _gait.Hind, beat = (_phase + 2 - _gait.Beats[i]) % 1;
            var home = Home(i, default);
            float reach = stride * duty / 2;
            if (!f.Up)
            {
                // Setting off, the one that has been left behind goes first; and none is left too far behind.
                float trails = In(f.At).Y - home.Z;
                f.Toes = -.55f * Math.Max(Ease.Step(duty - .20f, duty, beat), Ease.Step(reach * .6f, reach * 1.1f, trails)) * Math.Min(1, speed / .5f);
                if (beat < duty && trails < reach * 1.12f + .02f) continue;
                (f.Up, f.From, f.Gone, f.Left) = (true, f.At, 0, beat);
                f.High = i < 2 ? _gait.LiftFore : _gait.LiftHind;
            }
            // One that was already in the air when it set off comes down first.
            float gone = beat < duty ? f.Gone + dt / Math.Max(.4f * round * (1 - duty), .05f) : Math.Max(f.Gone, (beat - Math.Min(f.Left, duty)) / Math.Max(1 - Math.Min(f.Left, duty), .05f));
            gone = Math.Min(gone, 1);
            float left = (1 - gone) * (1 - duty) * round, ahead = left + duty * round / 2;
            // Where it will be wanted, by the time the body has gone on and round.
            float yaw = Bearing + _turning * ahead;
            var way = new Vector2(MathF.Sin(yaw), -MathF.Cos(yaw));
            float half = Bearing + _turning * ahead / 2;
            var to = Spot + new Vector2(MathF.Sin(half), -MathF.Cos(half)) * (speed * ahead) + new Vector2(-way.Y, way.X) * home.X - way * home.Z;
            Fly(ref f, gone, to, yaw, i < 2);
        }
    }

    private void Fly(ref Foot f, float gone, Vector2 to, float yaw, bool fore)
    {
        f.Gone = gone;
        float u = gone, high = f.High / (Breed.Cow ? .10f : .085f);
        f.At = Vector2.Lerp(f.From, to, u * u * (3 - 2 * u));
        f.Lift = f.High * MathF.Pow(Math.Max(0, MathF.Sin(MathF.PI * MathF.Pow(u, .85f))), 1.25f);
        f.Fold = Math.Min(1, high * .85f) * Turns.Hump(0, .38f, .42f, .92f, u);
        // Off over the toes, folded under it, then out in front with the toes up.
        f.Toes = (-.55f * (1 - Ease.Step(0, .3f, u)) - (fore ? 1.15f : .85f) * Turns.Hump(0, .28f, .40f, .80f, u) + .22f * Turns.Hump(.62f, .84f, .88f, 1, u)) * Math.Min(1, .35f + .65f * high);
        f.Way += Ease.Turn(f.Way, yaw) * Ease.Step(0, 1, u);
        if (gone < 1) return;
        (f.Up, f.Toes, f.Lift, f.Fold) = (false, 0, 0, 0);
        Cues.Add((Breed.Cow ? "hoof" : "paw", Math.Min(1, .25f + _speed * .25f)));
    }

    // Standing, or going down or up: one foot after another to where it belongs.
    private void Shuffle(float dt)
    {
        var want = _way is null ? _shown : _way[_wayFor + .25f];
        int next = -1;
        float worst = Breed.Careless;
        int busy = 0;
        for (int i = 0; i < 4; i++)
        {
            ref var f = ref _feet[i];
            if (_shown.Paws[i].Held > .05f || want.Paws[i].Held > .3f)
            {
                if (f.Up) Fly(ref f, Math.Min(1, f.Gone + dt / .15f), f.At, Bearing, i < 2);
                continue;
            }
            var place = Home(i, want.Paws[i]);
            var home = Out(place.X, place.Z);
            if (f.Up)
            {
                Fly(ref f, Math.Min(1, f.Gone + dt / (Breed.Shift * (_way is null ? 1 : .8f))), home, Bearing, i < 2);
                busy++;
                continue;
            }
            f.Toes += (0 - f.Toes) * Ease.Near(9, dt);
            float off = Vector2.Distance(f.At, home) + .06f * MathF.Abs(Ease.Turn(f.Way, Bearing));
            if (off > worst) (worst, next) = (off, i);
        }
        if (busy > 0 || next < 0) return;
        ref var g = ref _feet[next];
        (g.Up, g.From, g.Gone, g.Left) = (true, g.At, 0, 0);
        g.High = (Breed.Cow ? .05f : .028f) * Math.Clamp(worst / (Breed.Careless * 3), .5f, 1.2f);
    }
}
