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
        s.Use(Skin.Bark, Dye.Wood).Turn(Vector3.Zero, Vector3.Zero, 9, false,
            (girth * 1.48f, -.54f, 0), (girth, -.43f, 0), (girth * .82f, -.18f, 0),
            (girth * .42f, .12f, 0), (.009f, mast ? .48f : .32f, 0));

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

        // A whole blade from its attachment to its point. Keep the same UV diagonal
        // on both sides so the midrib and flutter stay locked to that attachment.
        void Blade(Vector3 at, Vector3 tip, Vector3 across, float light, bool keep)
        {
            var n = (tip * size).Cross(across * size).Normalized();
            void Draw(float scale)
            {
                Point P(Vector3 delta) => new(at + delta * scale, Vector3.Zero);
                var a = P(Vector3.Zero);
                var b = P(tip * .43f + across);
                var c = P(tip);
                var d = P(tip * .43f - across);
                s.Quad(a, b, c, d, false, -n);
                s.Quad(a, d, c, b, false, n);
            }
            s.Use(Skin.TreeLeaf, Dye.First, light);
            s.Small();
            Draw(1);
            s.Small(false);
            if (!keep) return;
            s.Close = false;
            Draw(1.56f);
            s.Close = true;
        }

        // Monoon longifolium 'Pendula' grows in narrow curtains down the main stem.
        // Guava forks low, spreading into a crown with opposite pairs on each shoot.
        int arms = mast ? 20 : 9;
        for (int i = 0; i < arms; i++)
        {
            float t = i / (arms - 1f);
            float angle = i * 2.39996f + R(-.17f, .17f);
            var radial = new Vector3(Cos(angle), 0, Sin(angle));
            var side = up.Cross(radial);
            float reach = (mast ? .26f - .18f * Pow(t, 4) : .26f - .15f * t * t) * R(.83f, 1.06f);
            var basePoint = up * (mast ? -.14f + .62f * t : -.18f + .47f * t);
            var elbow = basePoint + radial * (reach * .55f) + up * (mast ? -.015f : R(.02f, .085f));
            var fork = basePoint + radial * reach + side * R(-.035f, .035f)
                + up * (mast ? -.052f : .24f - .16f * t + R(-.035f, .018f));
            Limb(basePoint, elbow, (mast ? .021f : .057f) * (1 - t * .45f), mast ? .011f : .023f);
            Limb(elbow, fork, mast ? .011f : .023f, mast ? .007f : .013f);
            int shoots = mast ? 4 : 9;
            for (int j = 0; j < shoots; j++)
            {
                float yaw = j * 2.4f + R(-.28f, .28f);
                var way = radial * Cos(yaw) + side * Sin(yaw);
                var start = elbow.Lerp(fork, .34f + .66f * j / (shoots - 1));
                var end = start + way * R(.055f, .123f) + up * (mast ? R(-.125f, -.072f) : R(-.048f, .092f));
                s.Small(); // Beyond the block these twigs are narrower than a pixel.
                Limb(start, end, .009f, .003f);
                s.Small(false);
                float light = .62f + .4f * t + R(-.09f, .18f);
                for (int k = 0; k < 8; k++)
                {
                    float f = mast ? (k + 1) / 8f : (k / 2 + 1) / 4f;
                    var at = start.Lerp(end, f);
                    var axis = way.Rotated(up, (k % 2 == 0 ? 1 : -1) * (mast ? .9f : 1.17f) + R(-.27f, .27f));
                    var tip = mast ? axis * R(.038f, .072f) - up * R(.04f, .076f)
                        : axis * R(.054f, .084f) + up * R(-.039f, .036f);
                    var across = up.Cross(axis).Rotated(tip.Normalized(), R(-.88f, .88f)) * (mast ? .034f : .019f);
                    Blade(at, tip, across, light + f * .21f, k is 1 or 4 or 7);
                }
            }
        }
        return s;
    }
}
