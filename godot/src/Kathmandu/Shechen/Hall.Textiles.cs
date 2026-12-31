using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Hall
{
    // A soft welt around a hollowed centre and a separate seam. Reuse one
    // indexed cushion and one actual folded banner profile for the whole room.
    private readonly Mesh _pillow = Cushion();
    private readonly Mesh _flute = Flute();

    private static ArrayMesh Cushion()
    {
        using var cloth = new SurfaceTool();
        cloth.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Point(float u, float y, float radius)
        {
            float Round(float x) => CopySign(Pow(Abs(x), .22f), x);
            float x = Round(Sin(Tau * u)), z = Round(Cos(Tau * u));
            return new(x * radius, y + .03f * radius * Cos(9 * x + 5 * z), z * radius);
        }
        (float Y, float Radius)[] seam =
        [
            (-.5f, .001f), (-.5f, .44f), (-.38f, .49f), (-.15f, .495f),
            (-.07f, .5f), (.02f, .493f), (.33f, .482f), (.44f, .44f),
            (.5f, .33f), (.46f, .17f), (.36f, .03f), (.36f, .001f)
        ];
        for (int j = 0; j < seam.Length; j++)
            for (int i = 0; i < 40; i++)
            {
                int a = j * 40 + i, b = j * 40 + (i + 1) % 40;
                cloth.AddVertex(Point(i / 40f, seam[j].Y, seam[j].Radius));
                if (j == 0) continue;
                foreach (int v in new[] { a - 40, a, b - 40, b - 40, a, b }) cloth.AddIndex(v);
            }
        cloth.GenerateNormals();
        return cloth.Commit();
    }

    private static ArrayMesh Flute()
    {
        using var silk = new SurfaceTool();
        silk.Begin(Mesh.PrimitiveType.Triangles);
        const int panels = 24;
        for (int j = 0; j <= 10; j++)
            for (int i = 0; i < panels; i++)
            {
                float y = j * .1f, a = Tau * i / panels + .26f * Sin(5 * y);
                float r = (i % 2 == 0 ? .48f : .34f) * (1 - .11f * y + .05f * Cos(14 * y + a));
                silk.AddVertex(new Vector3(r * Sin(a), y - .5f, r * Cos(a)));
                int a0 = j * panels + i, a1 = j * panels + (i + 1) % panels;
                if (j == 0) continue;
                foreach (int v in new[] { a0 - panels, a0, a1 - panels, a1 - panels, a0, a1 })
                    silk.AddIndex(v);
            }
        silk.GenerateNormals();
        return silk.Commit();
    }

    private void Pendant(float x, float z, int offset)
    {
        Color[] colours = [_lapis, _yellow, _jade, _red, _cream, _red, _jade];
        // The high shoulder orbit can reach the tassels. Sweep the lens against
        // two widths so the open floor and either side of the fringe stay clear.
        Block(new(x, 4.313f, z), new(.535f, 2.91f, .535f));
        Block(new(x, 7.278f, z), new(.766f, 3.028f, .766f));
        Piece(new(x, 8.96f, z), new(.041f, .36f, .041f), _gold, Skin.Leaf, _disc);
        Piece(new(x, 8.74f, z), new(.85f, .12f, .85f), _gold, Skin.Leaf, _disc);
        Piece(new(x, 8.52f, z), new(.79f, .34f, .79f), _red, Skin.Brocade, _disc);
        for (int k = 0; k < 7; k++)
        {
            float y = 8.32f - .694f * k;
            float width = .83f - k * .049f;
            Piece(new(x, y - .354f, z), new(width, .743f, width), colours[(k + offset) % 7],
                k % 2 == 0 ? Skin.Brocade : Skin.Silk, _flute);
            Piece(new(x, y, z), new(width * .93f, .069f, width * .93f), _gold, Skin.Silk, _disc);
        }
        for (int i = 0; i < 18; i++)
        {
            float a = Tau * i / 18;
            float h = .35f + .26f * Abs(Sin(a * 3));
            Piece(new(x + .16f * Cos(a), 3.47f - h * .5f, z + .16f * Sin(a)),
                new(.056f, h, .054f), colours[(i + offset) % 7], Skin.Silk, yaw: a, roll: .06f * Sin(3 * a));
        }
        Piece(new(x, 3.472f, z), new(.434f, .06f, .434f), _yellow, Skin.Brocade, _disc);
    }

    private void Seats()
    {
        var shuffle = new Random(899);
        foreach (int s in new[] { -1, 1 })
        {
            // Cloth hangs at the jambs and stops above the sill.
            foreach (float z in new[] { -3, -8, -13, -18 })
            {
                Piece(new(12.83f * s, 4.21f, z), new(.19f, .36f, 3.08f), _yellow, Skin.Brocade);
                Piece(new(12.82f * s, 4.01f, z), new(.22f, .054f, 3.09f), _ox, Skin.Silk);
                foreach (int end in new[] { -1, 1 })
                {
                    Block(new(12.79f * s, 2.68f, z + 1.31f * end), new(.36f, 2.75f, .4f));
                    Piece(new(12.79f * s, 2.68f, z + 1.31f * end), new(.39f, 2.75f, .42f), _yellow, Skin.Silk, _flute);
                    Piece(new(12.79f * s, 2.24f, z + 1.31f * end), new(.41f, .1f, .45f), _red, Skin.Brocade, _disc);
                }
            }
            foreach (float row in new[] { 2.72f, 4.54f, 8.32f, 11.54f })
            {
                float x = row * s;
                float way = (row is 2.72f or 8.32f ? -1 : 1) * s;
                Piece(new(x, .043f, -9.56f), new(.94f, .086f, 6.96f), _ox, Skin.Wool);
                Block(new(x, .133f, -9.56f), new(.94f, .266f, 6.96f));
                for (int i = 0; i < 8; i++)
                {
                    float z = -6.53f - .864f * i;
                    float y = .17f + shuffle.NextSingle() * .046f;
                    var colour = _ox.Lerp(new("bf2533"), shuffle.NextSingle() * .56f);
                    Piece(new(x + .046f * (shuffle.NextSingle() - .5f), .086f + y * .5f, z),
                        new(.78f, y, .795f), colour, Skin.Wool, _pillow, .083f * (shuffle.NextSingle() - .5f));
                }
                if (row > 6) continue;
                // Low desks only on the inner runs. No open texts or ritual in progress.
                float desk = x + .69f * way;
                for (int i = 0; i < 4; i++)
                {
                    float z = -6.98f - 1.722f * i;
                    Piece(new(desk, .406f, z), new(.43f, .064f, 1.66f), _oak, Skin.Timber);
                    Piece(new(desk, .366f, z), new(.416f, .018f, 1.645f), _yellow);
                    Piece(new(desk, .289f, z), new(.299f, .14f, 1.55f), _red);
                    Block(new(desk, .22f, z), new(.43f, .44f, 1.66f));
                    foreach (int end in new[] { -1, 1 })
                    {
                        Piece(new(desk, .18f, z + end * .74f), new(.35f, .36f, .076f), _oak, Skin.Timber);
                        Piece(new(desk, .035f, z + end * .74f), new(.399f, .07f, .123f), _ox);
                    }
                }
            }
        }
    }
}
