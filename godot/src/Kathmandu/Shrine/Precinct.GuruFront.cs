using Godot;
using static System.MathF;
using static Everest.Core.Kathmandu.GuruPlan;
using static Everest.Kathmandu.Shrine.GuruJoinery.Finish;

namespace Everest.Kathmandu.Shrine;

internal sealed partial class Precinct
{
    private void Frontage()
    {
        // The four posts below and the two above carry two different projections.
        foreach (float x in new[] { -5.15f, -1.82f, 1.82f, 5.15f })
            Post(x, Porch, -.18f, 4.47f, .40f);
        foreach (int s in new[] { -1, 1 })
        {
            Post(s * 3.46f, Balcony, -.21f, 4.53f, .48f);
            // Three-part punched openings. The upper transom belongs to the same room.
            float x = s * 5.95f;
            Wall(new(s * 7.78f, 5.29f, -.13f), new(.84f, 9.9f, .26f), Saffron);
            Wall(new(s * 4.08f, 7.80f, -.13f), new(.92f, 4.84f, .26f), Saffron);
            Wall(new(s * 6.35f, 1.01f, -.13f), new(2.02f, 1.34f, .26f), Saffron);
            Window(s * 6.35f, 1.68f, -.12f, 2.02f, 2.44f);
            Wall(new(s * 6.35f, 4.65f, -.13f), new(2.02f, 1.06f, .26f), Saffron);
            Wall(new(x, 5.76f, -.13f), new(2.82f, .76f, .26f), Saffron);
            Window(x, 6.14f, -.12f, 2.82f, 2.33f, 4);
            Wall(new(x, 8.61f, -.13f), new(2.82f, .28f, .26f), Saffron);
            Window(x, 8.75f, -.12f, 2.82f, 1.20f, 4, true);
            foreach (int leaf in new[] { -1, 1 })
            {
                Sash(x + leaf * 1.36f, 9.35f, .075f, 1.37f, 1.13f, leaf);
                Sash(x + leaf * .668f, 7.93f, .073f, 1.32f, 1.04f, leaf);
            }
            Wall(new(x, 10.085f, -.13f), new(2.82f, .27f, .26f), Saffron);
            // Striped upper window hoods and deep painted jambs.
            Cornice(x, 8.54f, .08f, 3.15f, .32f);
            Cornice(x, 4.22f, .055f, 2.83f, .31f);
        }
        Wall(new(0, Balcony - .46f, -.05f), new(10.76f, .56f, .52f), Oxblood);
        Wall(new(0, RoofY - .43f, -.05f), new(7.36f, .46f, .5f), Oxblood);
        // The balcony parapet is solid. Only its seven circular medallions project.
        Wall(new(0, Balcony + .49f, -.11f), new(8.4f, .98f, .28f), "7f3335", new(8.38f, .98f, .29f));
        _j.Box(new(0, Balcony + 1, -.11f), new(8.58f, .09f, .40f), Umber, Timber);
        Cornice(0, Balcony - .48f, .12f, 10.96f, .62f);
        Cornice(0, RoofY - .28f, .12f, 16.54f, .56f);
        for (int i = -3; i <= 3; i++) Jewel(new(i * 1.15f, Balcony + .49f, .073f), .40f, i);
        foreach (float h in new[] { Balcony + .10f, Balcony + .90f })
            _j.Box(new(0, h, .049f), new(8.46f, .052f, .047f), Leaf, Gold);
        // Downward-facing painted soffits are visible from both balconies.
        // The roof has its own shorter, coffered soffit in Arcade.
        {
            const float y = Balcony, width = 10.8f;
            _j.Box(new(0, y - .28f, .34f), new(width, .12f, .92f), Indigo);
            _j.Box(new(0, y - .22f, .78f), new(width + .1f, .24f, .15f), Leaf, Gold);
            for (int i = -10; i <= 10; i++)
                _j.Box(new(width * i / 22, y - .225f, .87f), new(width / 24, .19f, .038f), "d79138", Gold);
        }
        _j.Mount(_guru, "Facade", 165);
        Arcade();
        EntranceBell();
        _j.Mount(_guru, "EntranceBell", 95);
        StairPaint();
        _j.Mount(_guru, "Landing", 27);
    }

    private void Post(float x, float y, float z, float height, float w)
    {
        var foot = new Vector3(x, y, z);
        _j.Box(foot + Vector3.Up * (height / 2), new(w, height, w), Oxblood);
        Hit(foot + Vector3.Up * (height / 2), new(w + .065f, height, w + .065f));
        for (int i = -1; i <= 1; i++)
            _j.Box(foot + new Vector3(i * w * .29f, height * .40f, .5f * w),
                new(.058f, height * .72f, .038f), i == 0 ? Vermilion : "97352d");
        _j.Box(foot + Vector3.Up * .086f, new(w + .13f, .188f, w + .13f), Slate, Stone);
        foreach (var (level, colour) in new[] { (.23f, Leaf), (height - .9f, Indigo), (height - .82f, Leaf), (height - .72f, Teal) })
            _j.Box(foot + Vector3.Up * level, new(w + .095f, .075f, w + .095f), colour);
        for (int i = 0; i < 6; i++)
            _j.Box(foot + Vector3.Up * (height - .61f + .12f * i),
                new(w + .16f + .039f * i * i, .125f, w + .09f + .035f * i), i % 3 == 0 ? Teal : i % 3 == 1 ? Vermilion : Indigo);
        Jewel(foot + new Vector3(0, height - .32f, .5f * w + .16f), .32f, 1);
        _j.Box(foot + Vector3.Up * (height - 1.08f), new(w + .075f, .56f, w + .085f), "ffffff", Floral);
        _j.Box(foot + Vector3.Up * (height - 1.39f), new(w + .096f, .05f, w + .107f), Leaf, Gold);
        foreach (int corner in new[] { -1, 1 })
        {
            _j.Turned(foot + new Vector3(corner * (w * .5f - .036f), (height - 1.14f) * .5f, w * .49f),
                .089f, height - 1.4f, "b84637", Paint);
            _j.Oval(foot + new Vector3(corner * w * .227f, height - 1.437f, .5f * w + .028f),
                new(.136f, .337f, .044f), Teal, Paint, new Basis(Vector3.Back, -.26f * corner));
        }
        foreach (int s in new[] { -1, 1 })
            _j.Rod(foot + new Vector3(s * w / 2, height - .74f, w / 2 + .071f),
                foot + new Vector3(s * .78f, height - .06f, w / 2 + .15f), .061f, Leaf, Gold);
    }

    private void Jewel(Vector3 p, float d, int number)
    {
        _j.Oval(p, new(d, d, .052f), Indigo, Paint);
        _j.Rim(p + Vector3.Back * .025f, d, Leaf);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Tau / 8;
            _j.Oval(p + new Vector3(Sin(a) * .24f * d, Cos(a) * .24f * d, .038f),
                new(.092f * d, .27f * d, .026f), number % 2 == 0 ? Ivory : "e67b56", Paint, new Basis(Vector3.Back, -a));
        }
        _j.Oval(p + Vector3.Back * .054f, new(.27f * d, .27f * d, .05f), Leaf);
    }

    private void Cornice(float x, float y, float z, float w, float d)
    {
        _j.Box(new(x, y, z), new(w, .31f, d), Umber, Timber);
        for (int row = 0; row < 3; row++)
        {
            float h = y + (row - 1) * .115f;
            int n = (int)(w / .205f);
            for (int i = 0; i < n; i++)
                _j.Box(new(x + w * ((i + .5f) / n - .5f), h, z + d / 2 + .016f * row),
                    new(w / n * .53f, .077f, .084f), row == 1 ? Ivory : Saffron);
            _j.Box(new(x, h + .055f, z + d / 2), new(w + .10f, .031f, .16f), row == 2 ? Leaf : Vermilion);
        }
    }

    private void Window(float x, float sill, float z, float w, float h, int panels = 3, bool diamond = false)
    {
        float y = sill + h / 2;
        Hit(new(x, y, z), new(w, h, .14f));
        _j.Box(new(x, y, z), new(w, h, .018f), "92b6b8", Glass);
        foreach (int s in new[] { -1, 1 })
        {
            _j.Box(new(x, y + s * h / 2, z), new(w + .20f, .14f, .32f), Umber, Timber);
            _j.Box(new(x, y + s * (h / 2 - .081f), z), new(w, .045f, .20f), Leaf, Gold);
        }
        float width = w / panels;
        for (int i = 0; i <= panels; i++)
        {
            float at = x + width * i - w / 2;
            if (i == 0 || i == panels)
            {
                float edge = at + (i == 0 ? -.068f : .068f);
                _j.Box(new(edge, y, z), new(.086f, h + .15f, .268f), "dfc596", Floral);
                _j.Box(new(edge, y, z + .146f), new(.022f, h + .12f, .032f), Leaf, Gold);
            }
            _j.Box(new(at, y, z), new(.095f, h, .23f), Oxblood);
            _j.Box(new(at, y, z + .124f), new(.036f, h - .12f, .036f), Vermilion);
            if (i == panels) break;
            float mid = at + width / 2;
            _j.Box(new(mid, y, z), new(width, .066f, .12f), Vermilion);
            _j.Box(new(mid, y, z), new(.05f, h - .12f, .082f), Oxblood);
            foreach (int side in new[] { -1, 1 })
            {
                _j.Box(new(at + width * .5f + side * (width / 2 - .065f), y, z + .063f),
                    new(.027f, h - .12f, .043f), Vermilion);
                _j.Box(new(mid, y + side * (h * .5f - .122f), z + .053f), new(width - .088f, .052f, .056f), Vermilion);
            }
            if (!diamond) continue;
            for (int j = 0; j < 3; j++)
                foreach (int s in new[] { -1, 1 })
                {
                    float t = sill + (j + .5f) * h / 3;
                    var elbow = new Vector3(mid + s * (width / 2 - .05f), t, z + .065f);
                    foreach (int up in new[] { -1, 1 })
                        _j.Rod(elbow, new(mid, t + up * h / 6, z + .065f), .017f, Leaf, Gold);
                }
        }
    }

    private void EntranceBell()
    {
        // In front of the right arcade, within the setback from the kora.
        const float x = 5.02f, z = 1.27f;
        foreach (int s in new[] { -1, 1 })
        {
            var p = new Vector3(x + 1.04f * s, 0, z);
            _j.Box(p + Vector3.Up * 1.58f, new(.19f, 3.16f, .28f), Leaf, Gold);
            Hit(p + Vector3.Up * 1.58f, new(.24f, 3.16f, .32f));
            _j.Box(p + Vector3.Up * .17f, new(.37f, .34f, .43f), Slate, Stone);
            Jewel(p + new Vector3(0, 3.13f, .148f), .27f, 1);
        }
        BellCasting(x, z);
        Hit(new(x, 3.35f, z), new(2.08f, .39f, .30f));
        _j.Turned(new(x, 3.27f, z), .11f, .71f, "79533b", Gold);
        _j.Turned(new(x, 2.33f, z), .046f, .94f, "584440", Steel);
        var clapper = new Vector3(x, 1.814f, z);
        var size = new Vector3(.12f, .27f, .12f);
        _j.Oval(clapper, size, Umber, Steel);
        Hit(clapper, size);
        _j.Rim(new(x, 3.18f, z), .291f, "745534");
        Hit(new(x, 2.45f, z), new(1.16f, 1.27f, 1.16f));
    }

    private void StairPaint()
    {
        // Painted dado under the metal rail. A restrained radial layout stands in
        // for the narrative scenes of the Wheel of Life, without invented lettering.
        var painting = new StandardMaterial3D
        {
            AlbedoTexture = GuruLanding.Painting(), Roughness = .9f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
        };
        _guru.AddChild(new MeshInstance3D
        {
            Name = "ElephantPainting", Position = new(4.346f, Balcony + 3.84f, -6.40f),
            Rotation = Vector3.Up * (PI / 2), VisibilityRangeEnd = 23,
            Mesh = new QuadMesh { Size = new(2.30f, 1.4375f), Material = painting }
        });
        foreach (float y in new[] { Porch, Balcony })
        {
            for (int k = 0; k < 2; k++)
            {
                float x = k == 0 ? 4.354f : 7.986f;
                var a = new Vector3(x, y + .89f + k * 5.04f, -Front);
                var b = new Vector3(x, y + 3.23f + k * .36f, -Rear);
                _j.Rod(a, b, .046f, Umber, Timber);
            }
            var hub = new Vector3(5.38f, y + 3.92f, -7.572f);
            var roundel = new GuruCarving();
            _j.Box(hub, new(1.754f, 1.97f, .018f), "ecd9b3", Floral);
            _j.Box(hub with { Z = hub.Z + .012f }, new(1.625f, 1.822f, .013f), "4f2634");
            _j.Oval(hub + Vector3.Back * .023f, new(1.57f, 1.57f, .011f), "16484c", Paint);
            foreach (var (r, w, tint) in new[] { (.78f, .011f, Leaf), (.741f, .014f, Vermilion), (.682f, .009f, Leaf),
                         (.635f, .015f, Indigo), (.578f, .009f, Saffron), (.31f, .012f, Leaf), (.278f, .01f, Ivory), (.11f, .009f, Saffron) })
                roundel.Stroke(t => hub + new Vector3(Cos(Tau * t) * r, Sin(Tau * t) * r, .035f), w, tint, 96, false);
            for (int ring = 0; ring < 3; ring++)
            {
                int petals = ring switch { 0 => 8, 1 => 16, _ => 36 };
                float lo = ring switch { 0 => .062f, 1 => .328f, _ => .59f };
                float len = ring switch { 0 => .191f, 1 => .235f, _ => .134f };
                for (int i = 0; i < petals; i++)
                {
                    float angle = Tau * i / petals;
                    var radial = new Vector3(Cos(angle), Sin(angle), 0);
                    var side = radial.Cross(Vector3.Back);
                    roundel.Stroke(t => hub + radial * (lo + t * len) + Vector3.Back * .034f,
                        ring == 1 ? .036f : .021f, i % 2 == 0 ? "c04839" : "297997", 10);
                    foreach (int sign in new[] { -1, 1 })
                        roundel.Stroke(t => hub + radial * (lo + t * len) +
                            sign * side * (.29f * len * Sin(t * PI)) + Vector3.Back * .04f, .007f, "f5cb73", 10);
                }
            }
            roundel.Mount(_guru, y == Porch ? "LowerRoundel" : "UpperRoundel", _j, Paint, 14);
            _guru.AddChild(new OmniLight3D
            {
                Position = new(6.14f, y + 4.48f, -5.82f), LightColor = new Color("fff1db"),
                OmniRange = 5.4f, LightEnergy = .64f, DistanceFadeEnabled = true, DistanceFadeBegin = 15, DistanceFadeLength = 8
            });
        }
    }
}
