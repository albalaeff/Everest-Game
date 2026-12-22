using Godot;
using System;
using static System.MathF;

namespace Everest.Kathmandu;

// Each mesh contains one side and its right corner. The same quadrants as the
// northwest shrine keep the gilding, dark timbers and baked clay consistent.
internal sealed partial class DurbarShrine
{
    private static readonly Color Limestone = new("e4dfcd"), Sand = new("968675"), Basalt = new("544e4a");

    private static Vector3 Up(float y) => Vector3.Up * y;

    private static void Pinnacle(Batch mesh, Vector3 p, float scale, bool centre = false) =>
        mesh.Turn(p, Gilt, scale, centre, (.32f, 0), (.36f, .09f), (.25f, .15f), (.14f, .23f),
            (.23f, .29f), (.24f, .36f), (.12f, .49f), (.16f, .54f), (.12f, .61f), (.04f, .67f), (.008f, .96f));

    internal static void Canopies(Node3D root, Vector3 p, ShaderMaterial material, float scale, int tiers, bool gilded)
    {
        var art = new DurbarShrine();
        for (int i = 0; i < tiers; i++)
        {
            float half = 5 - i * 1.35f;
            float y = 5 + i * 4.4f;
            bool top = i + 1 == tiers;
            art.Roof(Up(y), half + 2.25f, top ? .21f : half - 1.42f, top ? 2.48f : 1.94f, false, gilded);
            if (top) Pinnacle(art._body, Up(y + 2.41f), gilded ? 2.6f : 1.75f, true);
            for (float x = .42f - half; x < half; x += 1.17f)
            {
                art._trim.Box(new(x, y - .67f, half + .13f), .38f, .21f, .35f, Cut);
                art._trim.Box(new(x, y - .86f, half + .2f), .28f, .11f, .24f, Sal);
            }
        }
        art._body.Place(root, p, material, "TempleHips", 0, scale);
        art._trim.Place(root, p, material, "TempleEaves", 90, scale);
        art._fine.Place(root, p, material, "TempleClappers", 33, scale);
    }

    // One profile section of a square shaft. The negative slope at the lip
    // produces the underside and its shadow as well as the sunlit coping.
    private void Cornice(float y, float half, Color c)
    {
        SquareBand(.001f, y, half, y, c.Darkened(.31f));
        SquareBand(half, y, half + .16f, y + .09f, c.Darkened(.23f));
        SquareBand(half + .16f, y + .09f, half + .16f, y + .21f, c);
        SquareBand(half + .16f, y + .21f, .001f, y + .21f, c);
    }

    private void SquareBand(float r, float y, float next, float top, Color c) =>
        _body.Face(new(-r, y, r), new(r, y, r), new(next, top, next), new(-next, top, next), c, Surface.Stone);

    // Recessed bays stay open to the dark inner wall. Split the arch through the
    // crown and give both halves a return so it holds up when seen obliquely.
    private void Arcade(Vector3 p, float pitch, float height, Color stone)
    {
        float w = pitch * .43f, h = height - .21f;
        Vector3 Point(float t) => p + new Vector3(w * t, h - pitch * (.11f + .27f * (1 - Sqrt(Max(0, 1 - t * t)))), 0);
        for (int i = 0; i < 10; i++)
        {
            var a = Point(i / 5f - 1);
            var b = Point((i + 1) / 5f - 1);
            var depth = Vector3.Forward * .24f;
            _body.Face(a, b, b with { Y = p.Y + h }, a with { Y = p.Y + h }, stone, Surface.Stone);
            _body.Face(b, a, a + depth, b + depth, Basalt, Surface.Stone);
            _trim.Beam(a, b, .067f, .08f, stone.Lightened(.11f), Surface.Stone);
        }
        _body.Box(p + new Vector3(0, height - .11f, -.12f), pitch, .23f, .31f, stone.Darkened(.12f), Surface.Stone);
        foreach (int side in new[] { -1, 1 })
        {
            var foot = p + new Vector3(side * (w + .076f), 0, -.12f);
            _body.Box(foot + Up(h / 2), .17f, h, .24f, stone, Surface.Stone);
            _trim.Box(foot + Up(.19f), .23f, .38f, .29f, stone.Darkened(.18f), Surface.Stone);
            _trim.Box(foot + Up(h - pitch * .38f), .26f, .13f, .35f, stone, Surface.Stone);
        }
    }

    // Domed stone pavilions over the two storeys of arcades at Krishna Mandir.
    private void Pavilion(Vector3 p, float width, float height)
    {
        Arcade(p, width, height, Sand);
        float r = width * .5f;
        _body.Box(p + new Vector3(0, height + .075f, -r), width + .12f, .15f, width + .12f, Sand, Surface.Stone);
        for (int side = -1; side <= 1; side += 2)
            _body.Box(p + new Vector3(side * (r - .12f), height * .5f, -width + .12f), .23f, height, .23f, Sand, Surface.Stone);
        var crown = p + new Vector3(0, height + .15f, -r);
        _body.Turn(crown, Sand, width, false, (.48f, 0), (.49f, .05f), (.405f, .089f),
            (.38f, .18f), (.32f, .255f), (.24f, .315f), (.12f, .36f));
        Pinnacle(_body, crown + Up(width * .36f), width * .45f);
    }

    // Convex stone tower with projecting ribs. The central lantern is repeated
    // through all four sides. The subsidiary pinnacles sit on the shoulders.
    private void Spire(float start, float height, float r, Color c)
    {
        Vector3 Profile(float t, float x)
        {
            float radius = r * (1 - .12f * t - .56f * t * t);
            return new(radius * x, start + height * t, radius);
        }
        for (int j = 0; j < 12; j++)
        {
            float t = j / 12f, next = (j + 1) / 12f;
            _body.Face(Profile(t, -1), Profile(t, 1), Profile(next, 1), Profile(next, -1), c, Surface.Stone);
            for (int x = -2; x <= 2; x++)
            {
                float w = x == 0 ? .27f : .155f;
                _body.Beam(Profile(t, x * .35f), Profile(next, x * .35f), w * r, w * r, c, Surface.Stone);
            }
        }
        Cornice(start + height, r * .42f, c);
        Pinnacle(_body, Up(start + height + .21f), r, true);
    }

    internal static void Patan(Node3D root, Vector3 p, ShaderMaterial material)
    {
        var art = new DurbarShrine();
        art.SquareBand(8.18f, -2, 8.18f, .3f, Basalt);
        for (int i = 0; i < 4; i++)
        {
            float r = 8.18f - .4f * i, y = .3f + .36f * i;
            art.Cornice(y, r, Sand);
            if (i < 3) art.SquareBand(r - .4f, y + .21f, r - .4f, y + .36f, Basalt);
        }
        art.SquareBand(3.88f, 1.59f, 3.88f, 4.6f, Basalt);
        for (int j = 0; j < 8; j++)
            art.Arcade(new((j - 3.5f) * 1.64f, 1.59f, 6.6f), 1.64f, 3.01f, Sand);
        art.Cornice(4.6f, 6.78f, Sand);
        for (int j = 0; j < 27; j++)
        {
            float x = (j - 13) * .49f;
            art._trim.Box(new(x, 5.025f, 6.54f), .45f, .43f, .13f, j % 3 == 0 ? Basalt : Sand, Surface.Stone);
            art._trim.Box(new(x, 5.035f, 6.62f), .17f, .26f, .07f, Sand.Lightened(.08f), Surface.Stone);
        }
        art._trim.Box(new(0, 5.28f, 6.54f), 13.26f, .1f, .21f, Sand, Surface.Stone);
        // Sixteen pavilion tips, four shoulder tips and the centre make twenty-one.
        art.SquareBand(3.65f, 4.81f, 3.65f, 7.59f, Basalt);
        art.Pavilion(new(0, 4.81f, 6.29f), 2.53f, 2.6f);
        art.Pavilion(new(5, 4.81f, 6.29f), 2.53f, 2.6f);
        art.Cornice(7.59f, 4.27f, Sand);
        art.SquareBand(2.07f, 7.8f, 2.07f, 10.37f, Basalt);
        art.Pavilion(new(0, 7.8f, 4.24f), 2.08f, 2.35f);
        art.Pavilion(new(3.18f, 7.8f, 4.24f), 2.08f, 2.35f);
        art.Cornice(10.37f, 2.72f, Sand);
        Pinnacle(art._body, new(2.4f, 10.58f, 2.4f), 1.18f);
        art.Spire(10.58f, 5.91f, 2.18f, Sand);
        art._body.Place(root, p, material, "KrishnaMandir", 0);
        art._trim.Place(root, p, material, "KrishnaMandirCarving", 88);
    }

    internal static void HillTower(Node3D root, Vector3 p, ShaderMaterial material)
    {
        var art = new DurbarShrine();
        art.SquareBand(1.76f, -.22f, 1.76f, .72f, Sand);
        art.Cornice(.72f, 1.76f, Basalt);
        art.SquareBand(1.54f, .93f, 1.54f, 3.71f, Limestone);
        art._body.Box(new(0, 2.11f, 1.56f), 1.24f, 2.28f, .12f, Dark);
        art.Cornice(3.71f, 1.58f, Brick);
        art.Spire(3.92f, 6.84f, 1.49f, Limestone);
        art._body.Place(root, p, material, "SwayambhuShikhara", 0);
    }
}
