using System;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>A way of going: how long each foot is down, when it comes down, and what the trunk does over it.</summary>
/// <param name="Speed">m/s, at the size of the model, it is used at.</param>
/// <param name="Stride">Metres from one print of a foot to its next.</param>
/// <param name="Fore">Part of the stride a forefoot is on the ground. Hind: the same behind.</param>
/// <param name="Beats">When in the stride each foot lands: right and left in front, right and left behind.</param>
/// <param name="Bob">How far the trunk rises over the middle of each step; below nothing it sinks there and springs.</param>
/// <param name="Rock">How far it pitches once a stride, fore feet up as the hind ones land. Hump: how far the back bends to it.</param>
/// <param name="Sway">How far the hips turn to each step. Nod: the head's.</param>
internal sealed record Going(float Speed, float Stride, float Fore, float Hind, float[] Beats, float LiftFore, float LiftHind, float Bob, float Rock, float Hump, float Sway, float Nod);

/// <summary>What a dog or a cow is like, whichever it is: where its joints are and how it uses them.</summary>
internal sealed class Breed
{
    internal readonly Anatomy Shape;
    internal readonly bool Cow;
    internal readonly Going[] Goings;
    /// <summary>The middle of what a foot stands on, right in front and right behind, as modelled and where it stands at ease.</summary>
    internal readonly Vector3 ForePad, HindPad, ForeHome, HindHome;
    /// <summary>The tip of the nose, and of the lower lip.</summary>
    internal readonly Vector3 Nose, Chin;
    /// <summary>A cow's right teat.</summary>
    internal readonly Vector3 Udder = new(.06f, .50f, .40f);
    /// <summary>What the lids of the right eye turn about, and how far each turns to shut it.</summary>
    internal readonly Vector3 Hinge;
    internal readonly float LidUp, LidLow;
    /// <summary>How quick its head is, in radians a second of its own swing, and how far it turns.</summary>
    internal readonly float Quick, Turns;
    /// <summary>How long a foot takes to be moved while it stands, and how far out of place it may be left.</summary>
    internal readonly float Shift, Careless;
    /// <summary>Where a hand goes over it: down a dog's head and neck to its withers, down a cow's brow.</summary>
    internal readonly (Joint On, Vector3 At, Vector3 Out)[] Nap;
    /// <summary>What it lies on: places on the skin of its trunk and thighs, and the bones that carry them.</summary>
    internal readonly (Joint On, Vector3 At)[] Sides;

    internal Breed(Anatomy shape, bool cow)
    {
        (Shape, Cow) = (shape, cow);
        if (cow)
        {
            var (f, h, n) = (shape[Joint.FingerR], shape[Joint.ToeR], shape[Joint.Head]);
            (ForePad, HindPad) = (new(f.X, 0, f.Z - .035f), new(h.X, 0, h.Z - .035f));
            (ForeHome, HindHome) = (ForePad, HindPad + new Vector3(0, 0, -.02f));
            (Nose, Chin) = (n + new Vector3(0, -.335f, -.325f), n + new Vector3(0, -.368f, -.250f));
            (Hinge, LidUp, LidLow, Quick, Turns, Shift, Careless) = (new(.252f, .643f, .724f), .86f, .38f, 4.2f, 1.7f, .62f, .10f);
            // One foot after another, and an unhurried trot when it must.
            Goings =
            [
                new(.35f, .95f, .70f, .68f, [.75f, .25f, .5f, 0], .075f, .06f, .006f, 0, 0, .035f, .030f),
                new(.95f, 1.45f, .64f, .62f, [.75f, .25f, .5f, 0], .10f, .08f, .010f, 0, 0, .045f, .045f),
                new(2.6f, 2.15f, .46f, .46f, [1, .5f, .5f, 0], .15f, .13f, -.030f, 0, 0, .035f, .01f),
                new(5f, 2.9f, .38f, .38f, [1.55f, .67f, .12f, 0], .24f, .20f, .0f, .11f, .10f, .02f, .02f)
            ];
        }
        else
        {
            var (f, h) = (shape[Joint.FingerR], shape[Joint.ToeR]);
            (ForePad, HindPad) = (new(f.X, 0, f.Z - .024f), new(h.X, 0, h.Z - .024f));
            (ForeHome, HindHome) = (ForePad + new Vector3(-.006f, 0, .012f), HindPad + new Vector3(-.014f, 0, -.105f));
            (Nose, Chin) = (new(0, .666f, -.468f), new(0, .625f, -.438f));
            (Hinge, LidUp, LidLow, Quick, Turns, Shift, Careless) = (new(.921f, 0, .389f), .92f, .36f, 9, 1.28f, .20f, .035f);
            Goings =
            [
                new(.45f, .52f, .68f, .66f, [.75f, .25f, .5f, 0], .038f, .030f, .005f, 0, 0, .05f, .02f),
                new(1.05f, .82f, .60f, .58f, [.75f, .25f, .5f, 0], .055f, .042f, .009f, 0, 0, .07f, .035f),
                new(2.0f, 1.06f, .46f, .46f, [1, .5f, .5f, 0], .085f, .065f, -.014f, 0, 0, .045f, .01f),
                new(3.0f, 1.36f, .40f, .40f, [1, .5f, .5f, 0], .10f, .08f, -.018f, .01f, 0, .04f, .01f),
                new(5.2f, 1.95f, .30f, .32f, [1.53f, .66f, .12f, 0], .15f, .12f, .0f, .15f, .30f, .02f, .02f),
                new(9.5f, 3.0f, .22f, .24f, [1.52f, .64f, .12f, 0], .18f, .15f, .0f, .17f, .50f, .02f, .02f)
            ];
        }
        // The furthest out all round, slice by slice from its breast to its haunches. Of its legs only what is near the trunk:
        // they find room for the rest themselves.
        var hide = shape.Levels[1];
        var trunk = Enumerable.Range(0, hide.Count).Select(i => (On: (Joint)hide.Bones[i * 4], At: new Vector3(hide.Points[i * 3], hide.Points[i * 3 + 1], hide.Points[i * 3 + 2])))
            .Where(s => s.On is <= Joint.Throat or Joint.ThighR or Joint.ThighL or Joint.ScapulaR or Joint.ScapulaL or Joint.UpperArmR or Joint.UpperArmL)
            .Where(s => !cow || s.At.Z is < -.06f or > .24f) // Between them a cow's paunch gives.
            .Where(s => s.On <= Joint.Throat || s.At.Y > shape[s.On].Y - (cow ? .16f : .07f)).ToList();
        var (front, back) = (trunk.Min(s => s.At.Z), trunk.Max(s => s.At.Z));
        Sides = [.. trunk.GroupBy(s => Math.Min(9, (int)(10 * (s.At.Z - front) / (back - front))))
            .SelectMany(slice => Enumerable.Range(-8, 17).Select(k => new Vector2(MathF.Sin(k * .22f), -MathF.Cos(k * .22f))).Select(way => slice.MaxBy(s => Vector2.Dot(new(s.At.X, s.At.Y), way))))
            .Distinct()];
        Nap = [.. Enumerable.Range(0, 7).Select(i => Middle(i / 6f))];
    }

    // A place on its skin, along the line a hand follows.
    private (Joint, Vector3, Vector3) Middle(float t)
    {
        var hide = Shape.Levels[0];
        var (head, chest) = (Shape[Joint.Head], Shape[Joint.Chest]);
        float best = float.MinValue;
        int found = 0;
        for (int i = 0; i < hide.Count; i++)
        {
            var p = new Vector3(hide.Points[i * 3], hide.Points[i * 3 + 1], hide.Points[i * 3 + 2]);
            if (hide.Kinds[i] != 0 || MathF.Abs(p.X) > .03f) continue;
            // The furthest up over a dog's back, the furthest forward down a cow's face.
            float off = Cow ? p.Y - (head.Y + .02f - .26f * t) : p.Z - (head.Z - .05f + (chest.Z - .02f - head.Z) * t);
            float worth = (Cow ? -p.Z : p.Y) - 6 * MathF.Abs(off) - 2 * MathF.Abs(p.X);
            if (worth > best) (best, found) = (worth, i);
        }
        int most = found * 4;
        for (int k = 1; k < 4; k++) if (hide.Weights[found * 4 + k] > hide.Weights[most]) most = found * 4 + k;
        return ((Joint)hide.Bones[most], new(0, hide.Points[found * 3 + 1], hide.Points[found * 3 + 2]), Vector3.Normalize(new(0, hide.Normals[found * 3 + 1], hide.Normals[found * 3 + 2])));
    }

    /// <summary>How it goes at a speed: between the two it knows best.</summary>
    internal Going At(float speed)
    {
        int i = 1;
        while (i < Goings.Length - 1 && Goings[i].Speed < speed) i++;
        var (a, b) = (Goings[i - 1], Goings[i]);
        float t = Math.Clamp((speed - a.Speed) / (b.Speed - a.Speed), 0, 1);
        // The feet fall in one order or the other: it changes over within a part of the way.
        float order = Pigeons.Ease.Step(.3f, .7f, t);
        float L(float x, float y) => x + (y - x) * t;
        float O(float x, float y) => x + (y - x) * order;
        return new(speed, L(a.Stride, b.Stride), O(a.Fore, b.Fore), O(a.Hind, b.Hind), [O(a.Beats[0], b.Beats[0]), O(a.Beats[1], b.Beats[1]), O(a.Beats[2], b.Beats[2]), O(a.Beats[3], b.Beats[3])],
            L(a.LiftFore, b.LiftFore), L(a.LiftHind, b.LiftHind), O(a.Bob, b.Bob), O(a.Rock, b.Rock), O(a.Hump, b.Hump), L(a.Sway, b.Sway), L(a.Nod, b.Nod));
    }
}

/// <summary>What sets one animal apart from the next: its size, build, ears and tail.</summary>
/// <param name="Size">Against the model. Legs, Girth, Skull: the length of its legs, how stout it is, its head, for its size.</param>
/// <param name="Flop">How far the tips of its ears hang over. Sickle: how far its tail is carried curled over its back.</param>
/// <param name="Horns">How long a cow's horns are; a calf has none. Spread: how far they are turned out and down.</param>
/// <param name="Young">How much of a puppy or a calf it is, beside its size: short in the muzzle and the neck, thick in the legs and paws.</param>
internal sealed record Looks(float Size = 1, float Legs = 1, float Girth = 1, float Skull = 1, float Flop = 0, float Sickle = 0, float Horns = 1, float Spread = 0, float Udder = 1, float Young = 0);
