using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

internal sealed partial class DurbarShrine
{
    // Boudha has square gold courses. Swayambhu has an annular, dark-shadowed
    // cone. The skyline, eye painting and whitewash live in the persistent LOD.
    internal static void Stupa(Node3D root, Vector3 p, ShaderMaterial material, bool hill)
    {
        var art = new DurbarShrine();
        float baseY = hill ? 2.6f : 4.2f;
        float radius = hill ? 13.8f : 11.6f;
        if (hill)
        {
            art.Ring(14.55f, -.06f, 14.55f, 2.4f, Limestone);
            art.Ring(14.55f, 2.4f, 13.8f, 2.6f, Limestone);
        }
        else art.Terraces();
        for (int j = 0; j < 17; j++)
        {
            float a = j * 1.362f / 17, b = (j + 1) * 1.362f / 17;
            art.Ring(radius * Cos(a), baseY + 10 * Sin(a), radius * Cos(b), baseY + 10 * Sin(b), new("fff9ed"));
        }
        float y = baseY + 9.51f;
        art.SquareBand(3.14f, y, 3.14f, y + 3.28f, new("e3b976"));
        art.Painting(y);
        art._body.Box(new(0, y + 3.34f, 3.15f), 6.62f, .29f, .32f, Bronze, Surface.Brass);
        art._body.Box(new(0, y + 3.52f, 3.24f), 6.85f, .117f, .39f, Gilt, Surface.Brass);
        for (int i = 0; i < 38; i++)
        {
            Vector3 Fold(int j, bool top)
            {
                float t = j / 38f;
                return new((t - .5f) * 6.74f, y + (top ? 3.35f : 2.94f - .29f * Sin(PI * t)),
                    3.35f + j % 2 * .047f);
            }
            art._body.Face(Fold(i, false), Fold(i + 1, false), Fold(i + 1, true), Fold(i, true), Fringe, Surface.Cloth);
        }
        float spire = y + 3.58f;
        art.SquareBand(3.32f, spire, .01f, spire, Bronze);
        for (int j = 0; j < 13; j++)
        {
            float half = 3.12f - .18f * j, low = spire + .67f * j;
            if (hill)
            {
                art.Ring(half, low, half - .063f, low + .32f, Gilt, Surface.Brass);
                art.Ring(half - .063f, low + .32f, half - .18f, low + .67f, new("533523"), Surface.Brass);
            }
            else
            {
                art._body.Face(new(-half, low, half), new(half, low, half), new(half, low + .62f, half),
                    new(-half, low + .62f, half), Gilt, Surface.Brass);
                art.SquareBand(half, low + .62f, half - .18f, low + .67f, Bronze);
                for (int k = -3; k <= 3; k++)
                    art._trim.Box(new(k * .25f * half, low + .31f, half + .004f), .015f, .62f, .011f, Bronze, Surface.Brass);
            }
        }
        if (hill)
        {
            for (int k = -1; k < 1; k++)
                art._body.Face(new(k * 2.15f, spire, 3.165f), new((k + 1) * 2.15f, spire, 3.165f),
                    new((k + 1) * .44f, spire + 1.64f, 3.165f), new(k * .44f, spire + 1.64f, 3.165f), Gilt, Surface.Brass);
            Pinnacle(art._body, new(3.15f, spire, 3.15f), 1.12f);
        }
        float top = spire + 8.71f;
        art._body.Turn(Up(top), Gilt, 1, true, (.79f, 0), (1.13f, .11f), (1.18f, .31f),
            (.72f, .49f), (.66f, .81f), (1.72f, 1.02f), (1.84f, 1.17f), (1.75f, 1.53f),
            (1.53f, 1.83f), (1.11f, 2.11f), (.61f, 2.3f), (.18f, 2.32f));
        Pinnacle(art._body, Up(top + 2.28f), 1.53f, true);
        for (int j = 0; j < 14; j++)
        {
            float a = j * PI / 28;
            art._trim.Turn(new(1.74f * Sin(a), top + .68f, 1.74f * Cos(a)), Gilt, 1, false,
                (.022f, 0), (.05f, .074f), (.025f, .1f), (.014f, .44f));
        }
        string name = hill ? "Swayambhu" : "Boudhanath";
        float scale = hill ? .56f : 1;
        art._body.Place(root, p, material, name, 0, scale);
        art._trim.Place(root, p, material, name + "Trim", 137, scale);
    }

    private void Ring(float r, float y, float next, float top, Color c, Surface finish = Surface.Stone)
    {
        Vector3 Point(int i, float radius, float height)
        {
            float a = i * PI / 32;
            return new(Sin(a) * radius, height, Cos(a) * radius);
        }
        for (int j = 0; j < 16; j++)
            _body.Face(Point(j, r, y), Point(j + 1, r, y), Point(j + 1, next, top), Point(j, next, top), c, finish);
    }

    private void Terraces()
    {
        // Recessed corners and axial projections read in oblique views over the
        // low perimeter. Close each terrace with a fan under the next landing.
        Vector2[] edge = [new(-.76f, .76f), new(-.48f, .76f), new(-.48f, .89f), new(-.24f, .89f),
            new(-.24f, 1), new(.24f, 1), new(.24f, .89f), new(.48f, .89f), new(.48f, .76f), new(.76f, .76f)];
        for (int layer = 0; layer < 3; layer++)
        {
            float r = 17.8f - layer * 1.95f, y = 1.3f + .78f * layer;
            Vector3 Point(int i, float h, float outset = 0) => new(edge[i].X * (r + outset), y + h, edge[i].Y * (r + outset));
            for (int i = 0; i + 1 < edge.Length; i++)
            {
                _body.Face(Point(i, 0), Point(i + 1, 0), Point(i + 1, .7f), Point(i, .7f), Limestone, Surface.Stone);
                _body.Face(Point(i, .7f), Point(i + 1, .7f), Point(i + 1, .78f, .05f), Point(i, .78f, .05f), Slab, Surface.Stone);
                _body.Face(Point(i, .78f, .05f), Point(i + 1, .78f, .05f), Up(y + .78f), Up(y + .78f), Slab, Surface.Stone);
            }
        }
        Ring(12.12f, 3.64f, 12.12f, 3.89f, Limestone);
        Ring(12.12f, 3.89f, 11.65f, 4.06f, Limestone);
        Ring(11.65f, 4.06f, 11.6f, 4.2f, Slab);
    }

    private void Painting(float y)
    {
        Color navy = new("192136"), vermilion = new("a3201c"), chalk = new("fff9f0");
        Vector3 At(float x, float h, float depth) => new(x, y + h, 3.14f + depth);
        void Disc(float x, float h, float r, float z, Color c)
        {
            Vector3 Rim(int i) => At(x + r * Cos(i * Tau / 20), h + r * Sin(i * Tau / 20), z);
            for (int i = 0; i < 20; i++)
                _body.Face(Rim(i), Rim(i + 1), At(x, h, z), At(x, h, z), c, Surface.Cloth);
        }
        // Layered almond shapes, eyelids and brow are part of the four faces,
        // never billboarded. The centre spiral has no dependence on font shaping.
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 Lens(int j, float height, float scale, float z)
            {
                float t = side * j / 10.01f, x = side * (1.47f + 1.15f * t * scale);
                return At(x, 1.81f + .145f * t + height * (1 - t * t), z);
            }
            for (int i = -10; i < 10; i++)
            {
                void Paint(float h, float size, float z, Color c) =>
                    _body.Face(Lens(i, -h, size, z), Lens(i + 1, -h, size, z),
                        Lens(i + 1, h, size, z), Lens(i, h, size, z), c, Surface.Cloth);
                Paint(.42f, 1, .012f, navy);
                Paint(.335f, .92f, .023f, vermilion);
                Paint(.268f, .84f, .033f, chalk);
                Vector3 Arch(int j, float dy)
                {
                    float t = side * j * .1f;
                    return At(side * (1.49f + 1.29f * t), 2.28f + .12f * t - .27f * t * t + dy * (1.4f - t), .016f);
                }
                _body.Face(Arch(i, 0), Arch(i + 1, 0), Arch(i + 1, .089f), Arch(i, .089f), navy, Surface.Cloth);
            }
            Disc(1.47f * side, 1.81f, .247f, .046f, navy);
            Disc(1.47f * side - .05f, 1.88f, .059f, .057f, chalk);
        }
        Disc(0, 2.31f, .144f, .019f, vermilion);
        Disc(0, 2.31f, .07f, .028f, chalk);
        Vector3 Spiral(int j)
        {
            float a = Min(j, 39) * .245f, r = .027f + j * .0095f;
            return At(-r * Cos(a) + Max(0, j - 39) * .018f, 1.21f - r * Sin(a) - Max(0, j - 39) * .14f, .021f);
        }
        for (int j = 0; j < 45; j++)
            _body.Beam(Spiral(j), Spiral(j + 1), .078f, .075f, vermilion, Surface.Cloth);
    }
}
