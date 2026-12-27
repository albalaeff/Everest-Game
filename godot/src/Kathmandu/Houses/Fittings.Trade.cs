using System;
using Godot;
using static System.MathF;
using static Everest.Kathmandu.Houses.Shape;

namespace Everest.Kathmandu.Houses;

internal static partial class Fittings
{
    // A painted sheet over a folded steel box. The placed piece's seed picks the lettering.
    private static Shape Lettered(Skin board, Faces lettered)
    {
        var s = new Shape(3, .6f);
        var deep = Span.Of(-.05f, .05f);
        s.Use(board, Dye.First).Box(Whole, Whole, deep, lettered);
        return s.Use(Skin.Enamel, Dye.First).Box(Whole, Whole, deep, Faces.All & ~lettered);
    }

    // One shared pair of models. Width and height are relative to the plot, but bark
    // thickness stays in metres, even on a very narrow mast tree.
    private static Shape GardenTree(bool mast)
    {
        var size = mast ? new Vector3(1.5f, 5.5f, 1.5f) : new Vector3(4, 6, 4);
        var s = new Shape(size.X, size.Y, size.Z);
        var random = new Random(mast ? 352 : 77);
        float R(float a, float b) => float.Lerp(a, b, random.NextSingle());
        var up = Vector3.Up;
        float girth = mast ? .078f : .124f;
        // Short spans follow the same curved centreline as the upper forks
        // when the garden shader bends the leader and its attached limbs.
        (float, float, float) Upper(float t) =>
            (float.Lerp(girth * .42f, .009f, t), float.Lerp(.12f, mast ? .441f : .289f, t), 0);
        s.Use(Skin.Bark, Dye.Wood).Turn(Vector3.Zero, Vector3.Zero, 11, false,
            (girth * 1.48f, -.54f, 0), (girth, -.43f, 0), (girth * .82f, -.18f, 0),
            (girth * .72f, -.105f, 0), (girth * .62f, -.03f, 0), (girth * .52f, .045f, 0),
            Upper(0), Upper(.2f), Upper(.4f), Upper(.6f), Upper(.8f), Upper(1));

        // Short tapered sections, buried into their parent at either end of a fork.
        void Limb(Vector3 a, Vector3 b, float thick, float thin)
        {
            var axis = ((b - a) * size).Normalized();
            var u = axis.Cross(Abs(axis.Y) < .9f ? up : Vector3.Right).Normalized();
            var v = axis.Cross(u);
            Point Root(Vector3 n) => new(a, (n - axis * .6f) * thick);
            Point Tip(Vector3 n) => new(b, (n + axis * .45f) * thin);
            s.Use(Skin.Bark, Dye.Wood);
            for (int i = 0; i < 4; i++)
            {
                s.Quad(Root(u), Root(v), Tip(v), Tip(u));
                (u, v) = (v, -u);
            }
        }

        // Each blade starts exactly on its shoot. At distance merge neighbours
        // into one wider, cheaper blade, leaving the crown outline in place.
        void Blade(Vector3 at, Vector3 tip, Vector3 across, float light, bool keep)
        {
            s.Use(Skin.TreeLeaf, Dye.First, light);
            s.Small();
            s.Blade(at, tip, across, mast);
            s.Small(false);
            if (!keep) return;
            s.Close = false;
            s.Blade(at, tip * 1.52f, across * 2.45f, mast);
            s.Close = true;
        }

        // Monoon longifolium 'Pendula' grows in narrow curtains down the main stem.
        // Guava forks low, spreading into a crown with opposite pairs on each shoot.
        int arms = mast ? 32 : 13;
        for (int i = 0; i < arms; i++)
        {
            float t = i / (arms - 1f);
            float angle = i * 2.39996f + R(-.17f, .17f);
            var radial = new Vector3(Cos(angle), 0, Sin(angle));
            var side = up.Cross(radial);
            float crown = Mathf.SmoothStep(.80f, 1, t);
            float reach = (mast ? .273f - .16f * crown : .29f - .20f * t * t) * R(.81f, 1.02f);
            var basePoint = up * (mast ? -.14f + .58f * t : -.18f + .46f * t);
            float rise = mast ? R(-.065f, -.023f) + .07f * crown : R(.165f, .233f) - .10f * t;
            var fork = basePoint + radial * reach + side * R(-.045f, .045f) + up * rise;
            var elbow = basePoint.Lerp(fork, .51f) + side * R(-.032f, .032f)
                + up * (mast ? .014f : R(-.043f, .025f));
            float r = (mast ? .018f : .053f) * (1 - .56f * t);
            var shoulder = basePoint.Lerp(elbow, .45f) + up * (mast ? .004f : .017f);
            Limb(basePoint, shoulder, r, r * .79f);
            Limb(shoulder, elbow, r * .79f, r * .58f);
            Limb(elbow, fork, r * .58f, r * .32f);
            int shoots = mast ? 6 : 14;
            for (int j = 0; j < shoots; j++)
            {
                float yaw = j * 2.4f + R(-.28f, .28f);
                var way = radial * Cos(yaw) + side * Sin(yaw);
                float fraction = j / (shoots - 1f);
                var start = elbow.Lerp(fork, fraction);
                // Replace the bare leader spike with a brush of fresh apical shoots.
                if (i == arms - 1 && j < 3) start = basePoint;
                float lift = mast ? R(-.128f, -.058f) + crown * .064f : R(-.041f, .089f);
                if (i == arms - 1 && j < 3) lift = mast ? .048f : .105f;
                var end = start + way * R(.054f, .134f) + up * lift;
                s.Small(); // Beyond the block these twigs are narrower than a pixel.
                Limb(start, end, mast ? .008f : .013f, .0045f);
                s.Small(false);
                float light = .62f + .31f * t + .15f * fraction + R(-.10f, .14f);
                for (int k = 0; k < 8; k++)
                {
                    float f = mast ? (k + 1) / 8f : (k / 2 + 1) / 4f;
                    var at = start.Lerp(end, f);
                    var axis = way.Rotated(up, (k % 2 == 0 ? 1 : -1) * (mast ? .9f : 1.17f) + R(-.27f, .27f));
                    var tip = mast ? axis * R(.043f, .081f) - up * R(.025f, .049f)
                        : axis * R(.046f, .067f) + up * R(-.031f, .026f);
                    var across = up.Cross(axis).Rotated(tip.Normalized(), R(-1.14f, 1.14f))
                        * (mast ? R(.026f, .038f) : R(.015f, .020f));
                    Blade(at, tip, across, light + f * .21f, k is 1 or 6);
                }
            }
        }
        return s;
    }
}
