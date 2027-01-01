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
        var carving = new Openwork();
        foreach (int side in new[] { -1, 1 })
            Offerings(carving, side);
        Dais(carving);
        carving.Fit(this);
    }

    // Gilt stems climbing either side of the seated figures, turning in under
    // the pelmet. Leave the central flame and the two head-dresses unobscured.
    private void Canopy(float x)
    {
        foreach (int s in new[] { -1, 1 })
        {
            float post = x + s * 1.98f;
            Piece(new(post, 4.79f, -20.055f), new(.155f, 6.58f, .2f), _gold, Skin.Leaf, _disc);
            Piece(new(post, 1.62f, -20.055f), new(.264f, .24f, .279f), _red);
            Piece(new(post, 1.755f, -20.055f), new(.26f, .053f, .28f), _gold, Skin.Leaf, _disc);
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

    private void Offerings(Openwork metal, int side)
    {
        float x = 4.26f * side;
        Block(new(x, .502f, -16.54f), new(5.14f, 1.004f, 1.13f));
        Piece(new(x, .45f, -16.57f), new(4.94f, .9f, .929f), _ox);
        Piece(new(x, .927f, -16.57f), new(5.11f, .088f, 1.028f), _oak, Skin.Timber);
        Piece(new(x, .985f, -16.57f), new(5.14f, .028f, 1.04f), _indigo, Skin.Brocade);
        Piece(new(x, .102f, -16.57f), new(5.06f, .204f, .99f), _oak, Skin.Timber);
        Piece(new(x, .185f, -16.058f), new(5.06f, .033f, .049f), _gold, Skin.Leaf);
        Piece(new(x, .22f, -16.074f), new(4.99f, .04f, .077f), _red);
        // An indigo apron falling in front of the lower rail. The underside
        // turns out at the corners. The two outer silk scarves overlap it.
        Drapery(metal, x, -16.05f, 1, 5.14f, .381f, _indigo, 28, 0);
        for (int i = -2; i <= 2; i++)
        {
            float u = x + i * .976f;
            Piece(new(u, .501f, -16.09f), new(.895f, .508f, .094f), _red);
            Piece(new(u, .448f, -16.054f), new(.753f, .323f, .054f), _ox);
            Piece(new(u, .606f, -16.022f), new(.772f, .014f, .032f), _gold, Skin.Leaf);
            Piece(new(u, .29f, -16.022f), new(.772f, .014f, .032f), _gold, Skin.Leaf);
            foreach (int edge in new[] { -1, 1 })
                Piece(new(u + .388f * edge, .45f, -16.022f), new(.016f, .33f, .032f), _gold, Skin.Leaf);
            if (Abs(i) == 2)
            {
                Drapery(metal, u, -16.05f, 1.008f, .62f, .79f, _scarf, 5, .054f);
                Block(new(u, .631f, -15.951f), new(.623f, .736f, .081f));
                Bouquet(metal, new(u, .999f, -16.75f), i + 3 * side);
                Block(new(u, 1.46f, -16.75f), new(.604f, .93f, .60f));
                continue;
            }
            FoliatePanel(metal, new(u, .446f, -16.017f), .324f);
            float scale = i == 0 ? 1.36f : 1.12f;
            Lamp(metal, new(u, .999f, -16.77f), scale);
            Block(new(u, 1 + .25f * scale, -16.77f), new(.35f * scale, .505f * scale, .35f * scale));
        }
        for (int i = -3; i <= 3; i++)
        {
            float u = x + i * .574f;
            Piece(new(u, .999f, -16.278f), Vector3.One * 1.31f, _gold, Skin.Leaf, _water);
            Piece(new(u, 1.125f, -16.278f), new(.251f, .004f, .251f), new("afaf94"), Skin.Leaf, _disc);
            metal.Ring(new(u, 1.119f, -16.278f), .142f, .0034f, _honey);
            Block(new(u, 1.073f, -16.278f), new(.30f, .15f, .30f));
        }
    }

    private void Dais(Openwork relief)
    {
        // Only the crest, finial and gilt foliage break the sight line over
        // the back of the empty seat. Light comes through between the branches.
        Block(new(0, .418f, -16.08f), new(2.49f, .836f, 2.01f));
        Block(new(0, 1.796f, -16.896f), new(1.99f, 1.56f, .311f));
        Block(new(0, 2.743f, -16.846f), new(.328f, .412f, .16f));
        Block(new(0, 1.049f, -16.282f), new(1.94f, .444f, 1.038f));
        Piece(new(0, .406f, -16.08f), new(2.24f, .812f, 1.82f), _red, Skin.Timber);
        Piece(new(0, .022f, -16.08f), new(2.38f, .044f, 1.93f), _inside, Skin.Timber);
        foreach (float y in new[] { .074f, .663f, .781f })
        {
            Piece(new(0, y, -16.08f), new(2.46f, .1f, 1.98f), _ox);
            Piece(new(0, y + .039f, -16.08f), new(2.49f, .025f, 2.01f), _gold, Skin.Leaf);
        }
        Piece(new(0, .404f, -15.15f), new(2.14f, .412f, .076f), _ox);
        for (int i = -1; i <= 1; i++)
            FoliatePanel(relief, new(.69f * i, .409f, -15.108f), .302f);
        for (int j = 0; j < 3; j++)
        {
            float w = 1.949f - j * .065f;
            Piece(new(0, .898f + j * .124f, -16.282f), new(w, .153f, 1.026f - j * .036f),
                j == 1 ? _yellow : _indigo, Skin.Brocade, _pillow);
        }
        Piece(new(0, 1.465f, -16.91f), new(1.633f, 1.266f, .193f), _ox, Skin.Timber);
        Piece(new(0, 1.59f, -16.805f), new(1.417f, .96f, .074f), _scarf, Skin.Silk);
        Piece(new(0, 1.597f, -16.766f), new(1.26f, .788f, .049f), _red, Skin.Brocade);
        Piece(new(0, 1.586f, -16.732f), new(1.146f, .683f, .045f), _indigo, Skin.Brocade);
        foreach (int s in new[] { -1, 1 })
        {
            Piece(new(.765f * s, 1.49f, -16.818f), new(.114f, 1.241f, .107f), _red);
            foreach (int edge in new[] { -1, 1 })
                Piece(new(.765f * s + .056f * edge, 1.49f, -16.759f), new(.015f, 1.243f, .019f), _gold, Skin.Leaf);
            for (int i = 0; i < 7; i++)
                Tendril(relief, new(.765f * s, 1.082f + i * .14f, -16.765f), s * (i % 2 == 0 ? 1 : -1), .046f);
            Piece(new(s * .67f, 1.322f, -16.395f), new(.302f, .295f, .564f), _yellow, Skin.Silk, _pillow, roll: s * .13f);
        }
        Crest(relief);
        ReadingTable(relief);
    }
}
