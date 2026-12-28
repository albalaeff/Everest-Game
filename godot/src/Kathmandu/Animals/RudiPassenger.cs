using Everest.Core.Kathmandu.Animals;
using Everest.Core.Kathmandu.Pigeons;
using Point = System.Numerics.Vector3;
using Posture = Everest.Core.Kathmandu.Animals.Pose;
using static System.MathF;

namespace Everest.Kathmandu.Animals;

internal sealed partial class RudiModel
{
    private void Settle(ref Posture p)
    {
        // Every part of the descent runs on the same reversible clock. Opening
        // the door halfway through a nap lifts the chin before the chest.
        float hip = Ease.Step(0, .64f, _lie);
        float elbows = Ease.Step(.12f, .80f, _lie);
        float chin = Ease.Step(.36f, 1, _lie);
        float watch = 1 - Ease.Step(0, .54f, _lie);
        float t = _body.Time;

        var sitting = Stances.Dog.Rest(Stance.Sit, _body.Dice);
        float lean = .018f * _shift * watch;
        float sniff = Turns.Hump(.5f, 1.2f, 1.5f, 2.6f, t % 11.3f) * watch;
        sitting.Aside = lean;
        sitting.Roll = -.8f * lean;
        sitting.Bend = p.NeckTurn * .25f * watch;
        sitting.Neck = -.080f - .15f * sniff;
        sitting.Breast += .014f * sniff;
        sitting.Head = p.Head - .19f * sniff;
        sitting.ForeR = new() { Held = 1, At = new(.066f, 0, -.158f), Lean = -.30f };
        sitting.ForeL = new() { Held = 1, At = new(-.066f, 0, -.158f), Lean = -.30f };
        sitting.HindR.At = new(.097f, 0, .134f);
        sitting.HindL.At = new(-.097f, 0, .134f);
        sitting.HindR.Held = sitting.HindL.Held = 1;

        // Lie along the cushion diagonal, with the hips near the door. The
        // shoulders carry the turn. Let the four neck links place the skull
        // above the wrists without pulling the muzzle back against the chest.
        var lying = Stances.Dog.Rest(Stance.Lie, _body.Dice);
        lying.Turn = .395f;
        lying.Bend = .55f;
        lying.Arch = .22f;
        lying.Aside = -.174f;
        lying.Aft = .098f;
        lying.ForeR.At = new(.229f, 0, -.190f);
        lying.ForeL.At = new(.120f, 0, -.226f);
        lying.ForeR.Splay = .78f;
        lying.ForeL.Splay = -.78f;
        lying.HindR.At = new(-.026f, 0, .241f);
        lying.HindL.At = new(-.202f, 0, .200f);
        lying.HindR.Splay += .18f;
        lying.HindL.Splay -= .18f;

        var rest = Posture.Mix(sitting, lying, elbows);
        rest.Aside = Ease.Lerp(sitting.Aside, lying.Aside, hip);
        rest.Aft = Ease.Lerp(sitting.Aft, lying.Aft, hip);
        rest.Turn = lying.Turn * hip;
        for (int i = 0; i < 4; i++)
        {
            // Transfer weight and step the forepaws in turn. Keep both
            // planted through the final fold of the elbows and all of sleep.
            float step = i switch
            {
                0 => Ease.Step(.07f, .40f, _lie),
                1 => Ease.Step(.34f, .67f, _lie),
                _ => hip
            };
            ref var paw = ref rest.Paws[i];
            paw.At = Point.Lerp(sitting.Paws[i].At, lying.Paws[i].At, step);
            paw.At.Y += (i < 2 ? .036f : .012f) * (4 * step * (1 - step));
            paw.Splay = Ease.Lerp(sitting.Paws[i].Splay, lying.Paws[i].Splay, step);
        }

        // Body.Face supplies the respiratory rhythm. An occasional deeper
        // breath and a small shift onto one cheek leave the pads undisturbed.
        float sigh = Turns.Hump(.2f, 1.7f, 2, 4.2f, t % 24.7f) * _asleep;
        float shift = Turns.Hump(1, 2.6f, 6, 9.2f, t % 31.6f) * _asleep;
        rest.Breath = 1 + .25f * chin + .55f * sigh;
        rest.Roll += .032f * shift;
        rest.Twist -= .024f * shift;
        // Bow from the base, gradually levelling out towards the skull.
        // This keeps the nape from folding sharply just behind the ears.
        rest.Neck = Ease.Lerp(sitting.Neck, -1.45f, chin) + .035f * sigh;
        rest.Crest = .32f * chin;
        rest.Head = Ease.Lerp(sitting.Head, -.14f, chin) + .025f * sigh;
        rest.NeckTurn = p.NeckTurn * watch + .11f * chin;
        rest.HeadTurn = p.HeadTurn * watch + .12f * chin + .040f * shift;
        rest.HeadRoll = p.HeadRoll * watch - .055f * chin + .079f * shift;
        rest.Lids = Ease.Lerp(p.Lids, 1, _asleep);
        rest.Tail = .13f;
        rest.TailSide = 1.66f;
        var blend = Posture.Mix(p, rest, _sit);
        // Stepping under the hips shortens the stance by about 17 cm.
        // Tuck one foot at a time on the way down, untuck in reverse order.
        if (_sit is > 0 and < 1)
        {
            for (int leg = 2; leg < 4; leg++)
            {
                float start = leg == 2 ? .02f : .36f;
                float step = Ease.Step(start, start + .62f, _sit);
                ref var pad = ref blend.Paws[leg];
                pad.At = Point.Lerp(p.Paws[leg].At, rest.Paws[leg].At, step);
                pad.At.Y += .045f * Sin(PI * step);
            }
        }
        p = blend;
    }
}
