using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Hall
{
    // Turned foot, hollow cup, rolled lip and a shallow fill. Radii in metres.
    private readonly Mesh _water = Turning((0, .001f), (0, .064f), (.01f, .067f),
        (.024f, .047f), (.033f, .05f), (.047f, .076f), (.075f, .098f),
        (.101f, .11f), (.105f, .114f), (.111f, .112f), (.111f, .105f),
        (.084f, .095f), (.059f, .079f), (.05f, .061f), (.045f, .001f));
    private readonly Mesh _lamp = Turning((0, .001f), (0, .097f), (.016f, .101f),
        (.033f, .092f), (.047f, .078f), (.052f, .082f), (.092f, .042f), (.11f, .036f),
        (.145f, .053f), (.161f, .048f), (.19f, .029f), (.232f, .034f), (.243f, .072f),
        (.266f, .079f), (.289f, .12f), (.332f, .149f), (.39f, .164f), (.401f, .173f),
        (.411f, .168f), (.41f, .16f), (.35f, .141f), (.336f, .001f));

    private static ArrayMesh Turning(params (float Y, float R)[] rows)
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        const int count = 40;
        for (int j = 0; j < rows.Length; j++)
            for (int i = 0; i < count; i++)
            {
                float a = i * Tau / count;
                tool.AddVertex(new Vector3(Sin(a) * rows[j].R, rows[j].Y, Cos(a) * rows[j].R));
                int u = j * count + i, v = j * count + (i + 1) % count;
                if (j == 0) continue;
                foreach (int q in new[] { u - count, u, v - count, v - count, u, v }) tool.AddIndex(q);
            }
        tool.GenerateNormals();
        return tool.Commit();
    }

    private void Altar()
    {
        // A continuous shrine case, lit downwards from the top of the case.
        // Chased rims and the heads of all three figures clear the lintel.
        Piece(new(0, .75f, -19.64f), new(13.96f, 1.5f, 4.69f), _red);
        Piece(new(0, 4.92f, -21.875f), new(13.94f, 8.71f, .19f), _pine, Skin.Brocade);
        Piece(new(0, 8.73f, -19.62f), new(13.99f, 1.33f, 4.71f), _ox);
        Block(new(0, 4.65f, -19.59f), new(13.98f, 9.3f, 4.81f));
        foreach (int side in new[] { -1, 1 })
            Piece(new(6.885f * side, 4.77f, -19.6f), new(.19f, 6.55f, 4.67f), _red);
        foreach (float x in new[] { -6.88f, -2.3f, 2.3f, 6.88f })
        {
            Piece(new(x, 4.79f, -17.31f), new(.18f, 6.69f, .22f), _ox);
            Piece(new(x, 4.79f, -17.18f), new(.08f, 6.69f, .046f), _gold, Skin.Leaf);
            Piece(new(x, 4.79f, -17.15f), new(.039f, 6.69f, .021f), _red);
        }
        foreach (float y in new[] { .18f, 1.33f, 1.46f, 8.1f, 8.29f, 8.97f, 9.12f })
        {
            Piece(new(0, y, -17.195f), new(13.98f, .108f, .234f), _jade);
            Piece(new(0, y, -17.065f), new(13.99f, .046f, .06f), _gold, Skin.Leaf);
        }
        foreach (float x in new[] { -4.6f, 0, 4.6f })
        {
            Canopy(x);
            Piece(new(x, 8.626f, -17.23f), new(4.4f, .53f, .287f), _red, Skin.Brocade);
            Piece(new(x, 8.047f, -17.55f), new(3.72f, .052f, .132f), _cream, Skin.Lacquer);
            Light(new(x, 7.98f, -17.51f), new(x, 4.2f, -19.55f), 8.3f, 43, 4.1f, false);
        }
        _root.AddChild(new MeshInstance3D
        {
            Name = "ShrineGlass", Position = new(0, 4.785f, -17.32f),
            Mesh = new QuadMesh { Size = new(13.67f, 6.55f) },
            MaterialOverride = new StandardMaterial3D
            {
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = .12f,
                AlbedoColor = new Color(.69f, .86f, .91f, .052f)
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 42
        });
        for (int i = -7; i <= 7; i++)
        {
            float x = .916f * i;
            Piece(new(x, .76f, -17.26f), new(.85f, .93f, .095f), _ox);
            Piece(new(x, .76f, -17.2f), new(.72f, .81f, .056f), _red, Skin.Brocade);
            Piece(new(x, .76f, -17.16f), new(.34f, .34f, .041f), _gold, Skin.Leaf, roll: PI * .25f);
            Piece(new(x, .76f, -17.13f), new(.299f, .299f, .032f), _jade, roll: PI * .25f);
        }
        foreach (int side in new[] { -1, 1 })
            Offerings(side);
        Dais();
    }

    // Gilt stems climbing either side of the seated figures, turning in under
    // the pelmet. Leave the central flame and the two head-dresses unobscured.
    private void Canopy(float x)
    {
        foreach (int s in new[] { -1, 1 })
        {
            float post = x + s * 1.98f;
            Piece(new(post, 5.08f, -20.055f), new(.155f, 5.62f, .2f), _gold, Skin.Leaf, _disc);
            for (int i = 0; i < 17; i++)
            {
                float y = 3.25f + i * .262f;
                float edge = post + s * .108f * Cos(i * PI * .5f);
                Piece(new(edge, y, -19.943f), new(.226f, .511f, .124f),
                    i % 2 == 0 ? _gold : _yellow, Skin.Leaf, _bud, roll: s * (.52f + .73f * Sin(i * PI * .5f)));
                Piece(new(edge, y + .076f, -19.893f), new(.075f, .296f, .073f), _cream,
                    Skin.Leaf, _bud, roll: s * (.52f + .73f * Sin(i * PI * .5f)));
            }
            for (int i = 0; i < 14; i++)
            {
                float a = i / 13f;
                float u = x + s * (1.965f - 1.89f * a);
                float y = 7.39f + .389f * Sin(PI * .5f * a);
                Piece(new(u, y, -20), new(.165f, .45f, .226f), _gold, Skin.Leaf, _bud,
                    roll: s * (.45f + a * .64f));
                Piece(new(u, y + .048f, -19.875f), new(.082f, .105f, .071f),
                    i % 2 == 0 ? _jade : _red, Skin.Leaf, _bud);
            }
        }
    }

    private void Offerings(int side)
    {
        float x = 4.26f * side;
        Block(new(x, .502f, -16.57f), new(5.14f, 1.004f, 1.04f));
        Piece(new(x, .45f, -16.57f), new(4.94f, .9f, .929f), _ox);
        Piece(new(x, .927f, -16.57f), new(5.11f, .088f, 1.028f), _oak, Skin.Timber);
        Piece(new(x, .985f, -16.57f), new(5.14f, .028f, 1.04f), _yellow, Skin.Brocade);
        Piece(new(x, .102f, -16.57f), new(5.06f, .204f, .99f), _oak, Skin.Timber);
        for (int i = -2; i <= 2; i++)
        {
            float u = x + i * .976f;
            Piece(new(u, .54f, -16.083f), new(.895f, .565f, .094f), _red);
            Piece(new(u, .54f, -16.02f), new(.8f, .482f, .051f), _jade, Skin.Brocade);
            Piece(new(u, .74f, -15.983f), new(.624f, .018f, .032f), _gold, Skin.Leaf);
            Piece(new(u, .34f, -15.983f), new(.624f, .018f, .032f), _gold, Skin.Leaf);
            foreach (int edge in new[] { -1, 1 })
                Piece(new(u + .317f * edge, .54f, -15.983f), new(.018f, .418f, .032f), _gold, Skin.Leaf);
            float scale = i == 0 ? 1.41f : Abs(i) == 1 ? 1.19f : .97f;
            Piece(new(u, 1, -16.77f), Vector3.One * scale, _gold, Skin.Leaf, _lamp);
            Piece(new(u, 1 + .383f * scale, -16.77f), new(.299f * scale, .006f, .299f * scale), _cream, Skin.Silk, _disc);
            Piece(new(u, 1 + .409f * scale, -16.77f), new(.009f, .059f * scale, .009f), _oak, Skin.Timber, _disc);
            Piece(new(u, 1 + .45f * scale, -16.77f), new(.026f, .068f * scale, .026f), _yellow, Skin.Wick, _bud);
        }
        for (int i = -3; i <= 3; i++)
        {
            float u = x + i * .574f;
            Piece(new(u, 1, -16.278f), Vector3.One * 1.31f, _gold, Skin.Leaf, _water);
            Piece(new(u, 1.125f, -16.278f), new(.251f, .004f, .251f), new("afaf94"), Skin.Leaf, _disc);
        }
    }

    private void Dais()
    {
        // Vacant central seat. Leave the middle of the case visible above it.
        Block(new(0, .63f, -16.08f), new(2.49f, 1.26f, 2.01f));
        Block(new(0, 1.51f, -16.91f), new(2.014f, 3.02f, .37f));
        Piece(new(0, .55f, -16.08f), new(2.24f, 1.1f, 1.82f), _red, Skin.Brocade);
        foreach (float y in new[] { .074f, .98f, 1.09f })
        {
            Piece(new(0, y, -16.08f), new(2.46f, .1f, 1.98f), _ox);
            Piece(new(0, y + .039f, -16.08f), new(2.49f, .025f, 2.01f), _gold, Skin.Leaf);
        }
        Piece(new(0, 1.239f, -15.987f), new(2.3f, .21f, 1.456f), _yellow, Skin.Silk, _pillow);
        Piece(new(0, 2.04f, -16.91f), new(2.014f, 2, .37f), _red, Skin.Brocade);
        Piece(new(0, 2.158f, -16.71f), new(1.79f, 1.539f, .076f), _yellow, Skin.Brocade);
        Piece(new(0, 2.128f, -16.626f), new(1.589f, 1.346f, .159f), _ox, Skin.Silk);
        Piece(new(0, 3.075f, -16.91f), new(2.148f, .105f, .454f), _gold, Skin.Leaf);
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * .968f;
            Piece(new(x, 2.09f, -16.659f), new(.142f, 1.849f, .141f), _gold, Skin.Leaf, _disc);
            Piece(new(x, 1.422f, -16), new(.26f, .3f, 1.31f), _red, Skin.Brocade, _pillow);
            Piece(new(s * .777f, 2.176f, -16.502f), new(.183f, 1.536f, .132f), _cream, Skin.Silk, _flute);
        }
        Piece(new(0, .666f, -15.074f), new(1.062f, .93f, .047f), _lapis, Skin.Brocade);
        Piece(new(0, .208f, -15.068f), new(1.066f, .052f, .052f), _yellow, Skin.Silk);
    }
}
