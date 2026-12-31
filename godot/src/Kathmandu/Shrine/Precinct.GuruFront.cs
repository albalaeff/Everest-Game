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
            Window(x, 6.14f, -.12f, 2.82f, 2.33f);
            Wall(new(x, 8.61f, -.13f), new(2.82f, .28f, .26f), Saffron);
            Window(x, 8.75f, -.12f, 2.82f, 1.20f);
            Wall(new(x, 10.085f, -.13f), new(2.82f, .27f, .26f), Saffron);
            // Striped upper window hoods and deep painted jambs.
            Cornice(x, 8.54f, .08f, 3.15f, .32f);
            Cornice(x, 4.22f, .055f, 2.83f, .31f);
        }
        Wall(new(0, Balcony - .46f, -.05f), new(10.76f, .56f, .52f), Oxblood);
        Wall(new(0, RoofY - .43f, -.05f), new(7.36f, .46f, .5f), Oxblood);
        // The balcony parapet is solid. Only its seven circular medallions project.
        Wall(new(0, Balcony + .49f, -.11f), new(8.4f, .98f, .28f), "7f3335");
        _j.Box(new(0, Balcony + 1, -.11f), new(8.58f, .09f, .40f), Umber, Timber);
        Cornice(0, Balcony - .48f, .12f, 10.96f, .62f);
        Cornice(0, RoofY - .28f, .12f, 16.54f, .56f);
        for (int i = -3; i <= 3; i++) Jewel(new(i * 1.15f, Balcony + .49f, .073f), .40f, i);
        foreach (float h in new[] { Balcony + .10f, Balcony + .90f })
            _j.Box(new(0, h, .049f), new(8.46f, .052f, .047f), Leaf, Gold);
        // Downward-facing painted soffits are visible from both balconies.
        foreach (float y in new[] { Balcony, RoofY })
        {
            float width = y == RoofY ? 8.3f : 10.8f;
            _j.Box(new(0, y - .28f, .34f), new(width, .12f, .92f), Indigo);
            _j.Box(new(0, y - .22f, .78f), new(width + .1f, .24f, .15f), Leaf, Gold);
            for (int i = -10; i <= 10; i++)
                _j.Box(new(width * i / 22, y - .225f, .87f), new(width / 24, .19f, .038f), "d79138", Gold);
        }
        _j.Mount(_guru, "Facade", 165);
        EntranceBell();
        _j.Mount(_guru, "EntranceBell", 160);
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
                new(.058f, height * .72f, .049f), i == 0 ? Vermilion : "97352d");
        _j.Box(foot + Vector3.Up * .09f, new(w + .13f, .18f, w + .13f), Slate, Stone);
        foreach (var (level, colour) in new[] { (.23f, Leaf), (height - .9f, Indigo), (height - .82f, Leaf), (height - .72f, Teal) })
            _j.Box(foot + Vector3.Up * level, new(w + .095f, .075f, w + .095f), colour);
        for (int i = 0; i < 6; i++)
            _j.Box(foot + Vector3.Up * (height - .61f + .12f * i),
                new(w + .16f + .039f * i * i, .125f, w + .09f + .035f * i), i % 3 == 0 ? Teal : i % 3 == 1 ? Vermilion : Indigo);
        Jewel(foot + new Vector3(0, height - .32f, .5f * w + .16f), .32f, 1);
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
            _j.Box(new(at, y, z), new(.095f, h, .23f), Oxblood);
            _j.Box(new(at, y, z + .124f), new(.036f, h - .12f, .036f), Vermilion);
            if (i == panels) break;
            float mid = at + width / 2;
            _j.Box(new(mid, y, z), new(width, .066f, .12f), Vermilion);
            _j.Box(new(mid, y, z), new(.05f, h - .12f, .082f), Oxblood);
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
        Vector3 Arch(int i) => new(x + 1.04f * Cos(i * PI / 20), 3.12f + .50f * Sin(i * PI / 20), z);
        for (int i = 0; i < 20; i++)
        {
            _j.Rod(Arch(i), Arch(i + 1), .26f, Leaf, Gold);
            _j.Rod(Arch(i) + Vector3.Up * .15f, Arch(i + 1) + Vector3.Up * .15f, .062f, "ca872b", Gold);
        }
        Hit(new(x, 3.35f, z), new(2.08f, .39f, .30f));
        _j.Turned(new(x, 3.27f, z), .11f, .71f, "79533b", Gold);
        _j.Turned(new(x, 2.84f, z), .77f, .41f, "a78057", Gold);
        _j.Turned(new(x, 2.28f, z), 1.19f, .77f, "a78057", Gold, true, new Basis(Vector3.Right, PI));
        _j.Turned(new(x, 1.90f, z), 1.26f, .09f, "85633c", Gold);
        var clapper = new Vector3(x, 1.814f, z);
        var size = new Vector3(.12f, .27f, .12f);
        _j.Oval(clapper, size, Umber, Steel);
        Hit(clapper, size);
        foreach (float y in new[] { 2.71f, 2.93f, 3f }) _j.Turned(new(x, y, z), .81f, .026f, "cba568", Gold);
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
            var hub = new Vector3(5.38f, y + 3.92f, -7.539f);
            _j.Oval(hub, new(1.52f, 1.52f, .036f), "173f51", Paint);
            foreach (float d in new[] { 1.48f, 1.12f, .42f }) _j.Rim(hub + Vector3.Back * .014f, d, "bd7841", Paint);
            for (int i = 0; i < 12; i++)
            {
                var v = new Vector3(Sin(i * Tau / 12), Cos(i * Tau / 12), 0);
                _j.Rod(hub + v * .18f + Vector3.Back * .026f, hub + v * .67f + Vector3.Back * .026f, .021f, Leaf, Paint);
                _j.Oval(hub + v * .43f + Vector3.Back * .028f, new(.135f, .146f, .018f), i % 2 == 0 ? Teal : Vermilion, Paint);
            }
            _guru.AddChild(new OmniLight3D
            {
                Position = new(6.14f, y + 4.48f, -5.82f), LightColor = new Color("fff1db"),
                OmniRange = 5.4f, LightEnergy = .64f, DistanceFadeEnabled = true, DistanceFadeBegin = 15, DistanceFadeLength = 8
            });
        }
    }
}
