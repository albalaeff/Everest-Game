using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Gate
{
    // The paired panels face the lower garden. Order runs from the musician
    // at the visitor's left to the banner on the visitor's far right.
    private void Kings(int s)
    {
        float x = s * 3.725f;
        Frame = new(Basis.Identity, new(x, 0, 3.5f));
        Box(new(0, .133f, .493f), new(3.25f, .266f, 1.032f), Ox);
        Box(new(0, .293f, .5f), new(3.25f, .058f, 1.065f), Milk);
        for (int i = -9; i <= 9; i++)
            Rod(new(i * .146f, .31f, .984f), new(i * .146f, 1.064f, .984f), .017f, Metal, Skin.Iron, 72);
        foreach (float y in new[] { .41f, .94f, 1.058f })
            Box(new(0, y, .984f), new(2.76f, .043f, .042f), Metal, Skin.Iron);
        Solid(new(0, .54f, .52f), new(2.748f, 1.08f, 1.035f));

        Box(new(0, 2.198f, .079f), new(2.919f, 2.947f, .164f), Ink);
        Box(new(0, 2.198f, .16f), new(2.81f, 2.872f, .028f), new("1b425d"));
        foreach (int face in new[] { -1, 1 })
            Box(new(face * 1.419f, 2.195f, .185f), new(.044f, 2.939f, .05f), Sun, Skin.Incised);
        Box(new(0, .76f, .189f), new(2.9f, .052f, .052f), Sun, Skin.Incised);
        Box(new(0, 3.676f, .154f), new(3.01f, .104f, .28f), Pine);
        Box(new(0, 3.76f, .169f), new(3.06f, .075f, .347f), Sun, Skin.Incised);
        for (int i = -7; i <= 7; i++)
        {
            float px = i * .18f;
            Bud(new(px, 3.61f - .13f * Pow(Abs(i / 7f), 4), .201f),
                new(.297f, .17f, .099f), Sun, Skin.Leaf, 40);
            float y = 3.008f + .226f * Sin(i * 1.516f);
            Bud(new(px, y, .178f), new(.261f, .637f, .035f),
                i % 2 == 0 ? new("83684c") : new("635749"), Skin.Wood, 40, .426f);
            Bud(new(px - .074f, y + .182f, .195f), new(.126f, .216f, .023f),
                i % 2 == 0 ? Milk : new("b2a985"), Skin.Wood, 28, .426f);
            for (int r = 0; r < 2; r++)
                Bud(new(px, .893f + r * .112f + .032f * Sin(i * 2.18f), .211f - r * .011f),
                    new(.296f, .165f, .058f), r == 1 ? new("467e87") : new("205074"), Skin.Wood, 40, .215f);
        }
        for (int j = 0; j < 2; j++)
        {
            float cx = j == 0 ? -.683f : .683f;
            for (int r = 0; r < 6; r++)
            {
                for (int k = -2; k <= 2; k++)
                {
                    float px = cx + .245f * k + .029f * Sin(2.1f * r), py = 1.326f + .308f * r + .075f * Cos(k);
                    var cloud = j == 0 ? (r % 2 == 0 ? new Color("61836b") : new Color("50819b")) :
                        (r % 2 == 0 ? new Color("644c42") : new Color("977b69"));
                    Bud(new(px, py, .21f), new(.358f, .516f, .073f), cloud.Darkened(.35f), Skin.Wood, 40, -.292f);
                    Bud(new(px + .051f, py + .034f, .223f), new(.295f, .217f, .074f), cloud, Skin.Wood, 28, .14f);
                    Bud(new(px - .052f, py, .241f), new(.144f, .158f, .055f), cloud.Lightened(.042f), Skin.Wood, 28);
                    Bud(new(px - .08f, py - .017f, .257f), new(.084f, .081f, .039f), cloud.Darkened(.197f), Skin.Wood, 28);
                }
            }
            Guardian(cx, s < 0 ? j : 2 + j);
        }
        Frame = Transform3D.Identity;
    }

    private void Guardian(float x, int king)
    {
        Vector3 P(float u, float y, float z) => new(x + u, y, z);
        var flesh = king switch { 0 => new Color("f7c999"), 1 => new Color("222337"),
            2 => new Color("a53924"), _ => new Color("d79047") };
        var dark = new Color("302028");
        var green = new Color("326043");
        Bud(P(0, 1.244f, .27f), new(1.159f, .216f, .155f), new("675347"));
        Bud(P(0, 2.617f, .27f), new(.744f, .787f, .124f), Pine);
        for (int k = -9; k <= 9; k++)
        {
            float a = k * .269f;
            var p = P(.383f * Sin(a), 2.61f + .393f * Cos(a), .299f);
            Bud(p, new(.081f, .181f, .052f), Red, Skin.Wood, 40, -.265f - a);
            Bud(p + Vector3.Back * .028f, new(.039f, .083f, .037f), Rust, Skin.Wood, 28, -.256f - a);
        }

        // Armour, split skirt, knee scarves, boots and shoulder plates.
        foreach (int s in new[] { -1, 1 })
        {
            Bud(P(.18f * s, 1.603f, .33f), new(.167f, .479f, .134f), Ox, Skin.Wood, 40, .187f * s);
            Bud(P(.198f * s, 1.652f, .395f), new(.189f, .254f, .058f), Milk, Skin.Wood, 40, .146f * s);
            Bud(P(.226f * s, 1.391f, .384f), new(.214f, .099f, .082f), Beam, Skin.Wood, 40, .138f * s);
            Rod(P(.219f * s, 1.425f, .411f), P(.194f * s, 1.58f, .411f), .019f, Sun, Skin.Leaf, 28);
            Rod(P(.146f * s, 1.348f, .408f), P(.343f * s, 1.374f, .408f), .019f, Sun, Skin.Leaf, 28);
            for (int i = 0; i < 4; i++)
            {
                float v = 1.783f + i * .079f;
                Bud(P(.141f * s, v, .36f), new(.34f - i * .017f, .139f, .139f),
                    i switch { 0 => green, 1 => Rust, _ => Ox }, Skin.Wood, 40, .148f * s);
            }
            Bud(P(.072f * s, 1.71f, .431f), new(.073f, .453f, .038f), Rust, Skin.Wood, 40, .173f * s);
            Bud(P(.293f * s, 2.334f, .343f), new(.189f, .362f, .17f), Ox, Skin.Wood, 40, .531f * s);
            Bud(P(.265f * s, 2.455f, .373f), new(.222f, .121f, .155f), Sun, Skin.Leaf, 40, -.207f * s);
        }
        Bud(P(0, 2.079f, .343f), new(.499f, .401f, .184f), Jade);
        Bud(P(0, 2.288f, .366f), new(.566f, .455f, .186f), Ox);
        Rod(P(0, 2.168f, .454f), P(0, 2.477f, .457f), .023f, Sun, Skin.Leaf, 40);
        Bud(P(0, 2.13f, .422f), new(.517f, .106f, .129f), green);
        Flower(P(0, 2.038f, .445f), .095f, Sun);
        foreach (int s in new[] { -1, 1 })
        {
            Bud(P(.142f * s, 2.294f, .461f), new(.136f, .139f, .048f), Sun, Skin.Leaf);
            Bud(P(.142f * s, 2.294f, .48f), new(.103f, .106f, .04f), green);
        }
        Bud(P(0, 2.66f, .37f), new(.348f, .376f, .187f), dark);
        Bud(P(0, 2.638f, .419f), new(.268f, .319f, .142f), flesh);
        Bud(P(0, 2.622f, .488f), new(.057f, .096f, .051f), flesh.Darkened(.096f), Skin.Wood, 28);
        Bud(P(0, 2.563f, .49f), new(.095f, .026f, .023f), king == 1 ? Milk : Ox, Skin.Wood, 28);
        foreach (int s in new[] { -1, 1 })
        {
            Bud(P(.06f * s, 2.655f, .485f), new(.071f, .027f, .019f), Milk, Skin.Wood, 28, .137f * s);
            Bud(P(.055f * s, 2.655f, .495f), new(.026f, .022f, .012f), Ink, Skin.Wood, 28);
            Bud(P(.069f * s, 2.689f, .487f), new(.097f, .021f, .026f), dark, Skin.Wood, 28, .23f * s);
            Bud(P(.142f * s, 2.604f, .422f), new(.042f, .118f, .043f), Sun, Skin.Leaf);
        }
        for (int i = -2; i <= 2; i++)
        {
            var cap = P(.068f * i, 2.819f - Abs(i) * .014f, .459f);
            Bud(cap, new(.081f, .153f, .064f), Sun, Skin.Leaf, 40, -.185f * i);
            Bud(cap + Vector3.Back * .035f, new(.044f, .085f, .043f), i % 2 == 0 ? Red : Jade, Skin.Wood, 28);
        }

        void Arm(int side, float u, float y)
        {
            var elbow = P(.35f * side, 2.196f, .397f);
            var wrist = P(u, y, .533f);
            Rod(elbow, wrist, .068f, Rust);
            Bud(elbow.Lerp(wrist, .77f), new(.129f, .176f, .129f), Sun, Skin.Leaf);
            Bud(wrist, new(.1f, .114f, .09f), flesh);
            for (int i = -1; i <= 1; i++)
                Bud(wrist + new Vector3(-.036f * side, i * .023f, .037f), new(.103f, .019f, .029f), flesh, Skin.Wood, 28);
        }

        switch (king)
        {
            case 0:
                Rod(P(-.228f, 2.078f, .49f), P(.402f, 2.629f, .49f), .036f, Beam);
                Bud(P(-.19f, 2.097f, .514f), new(.239f, .411f, .106f), Pine, Skin.Wood, 40, -.855f);
                Rod(P(-.208f, 2.115f, .566f), P(.386f, 2.631f, .532f), .008f, Sun, Skin.Leaf, 28);
                Arm(-1, -.248f, 2.163f);
                Arm(1, .226f, 2.46f);
                break;
            case 1:
                Rod(P(-.408f, 2.093f, .514f), P(-.408f, 2.782f, .514f), .029f, Ink, Skin.Iron);
                Bud(P(-.408f, 2.236f, .513f), new(.155f, .065f, .084f), Sun, Skin.Leaf);
                Arm(-1, -.412f, 2.172f);
                Arm(1, .134f, 2.14f);
                break;
            case 2:
                Bud(P(.373f, 2.35f, .485f), new(.131f, .154f, .082f), Milk);
                Bud(P(.373f, 2.293f, .492f), new(.165f, .065f, .092f), Red);
                Arm(-1, -.102f, 2.128f);
                Arm(1, .369f, 2.221f);
                break;
            default:
                Rod(P(-.428f, 2.114f, .487f), P(-.405f, 2.919f, .487f), .017f, Sun, Skin.Leaf);
                Bud(P(-.409f, 2.734f, .485f), new(.221f, .397f, .073f), Red);
                foreach (float h in new[] { 2.609f, 2.824f })
                    Bud(P(-.409f, h, .515f), new(.249f, .067f, .061f), Milk);
                Arm(-1, -.416f, 2.199f);
                Arm(1, .126f, 2.099f);
                break;
        }
    }
}
