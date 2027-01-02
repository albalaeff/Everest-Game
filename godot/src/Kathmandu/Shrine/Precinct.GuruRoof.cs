using Godot;
using static System.MathF;
using static Everest.Core.Kathmandu.GuruPlan;
using static Everest.Kathmandu.Shrine.GuruJoinery.Finish;

namespace Everest.Kathmandu.Shrine;

internal sealed partial class Precinct
{
    // Fit the existing double-sided casting to the view from the terrace.
    // Keep the lotus feet, eight spokes and chased hub. The outside of the
    // rim rises to a point, unlike the perfectly circular hub. Work on private
    // arrays at load time, never on the shared shrine mesh or its material.
    private static ArrayMesh GiltProfile(Mesh source)
    {
        static Vector2 Profile(float x, float y)
        {
            if (Abs(x) < .56f)
            {
                float rim = Mathf.SmoothStep(1.36f, 1.683f, y);
                float peak = .14f * rim * Exp(-Abs(x) * 6.2f);
                return new(x, y - .129f * Mathf.SmoothStep(.10f, .59f, y) + peak);
            }
            // Narrow, low mouldings under the folded legs. Retain the detail
            // of the muzzle and ears and widen the gap beside the wheel.
            float neck = Mathf.SmoothStep(.5f, .845f, y);
            float baseDrop = .109f * Mathf.Clamp((y - .06f) / .193f, 0, 1);
            return new(x + Sign(x) * .093f * neck, y - baseDrop - .063f * neck);
        }

        var mesh = new ArrayMesh();
        using var wear = new FastNoiseLite { Seed = 898, Frequency = 18 };
        for (int surface = 0; surface < source.GetSurfaceCount(); surface++)
        {
            using var data = source.SurfaceGetArrays(surface);
            var points = data[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals = data[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var colours = data[(int)Mesh.ArrayType.Color].AsColorArray();
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                var q = Profile(p.X, p.Y);
                points[i] = new(q.X, q.Y, p.Z);
                // Transform the normals with the inverse transpose of the local fit.
                const float h = .001f;
                var a = (Profile(p.X + h, p.Y) - Profile(p.X - h, p.Y)) / (2 * h);
                var b = (Profile(p.X, p.Y + h) - Profile(p.X, p.Y - h)) / (2 * h);
                var n = normals[i];
                normals[i] = new Vector3(b.Y * n.X - a.Y * n.Y, a.X * n.Y - b.X * n.X, a.Cross(b) * n.Z).Normalized();
                // Tarnish pools along creases and on the lower flanks. Keep
                // the polished shoulders and the projecting edges of the scrolls.
                float hollow = Abs(p.X) > .56f ? 1 - Mathf.SmoothStep(-.45f, .58f, n.Y) :
                    1 - Mathf.SmoothStep(.035f, .075f, Abs(p.Z));
                float worn = Mathf.SmoothStep(.06f, .53f, wear.GetNoise3D(p.X, p.Y, p.Z)) * hollow;
                colours[i] *= new Color(.98f - .42f * worn, .95f - .47f * worn, .90f - .46f * worn, 1);
            }
            data[(int)Mesh.ArrayType.Vertex] = points;
            data[(int)Mesh.ArrayType.Normal] = normals;
            data[(int)Mesh.ArrayType.Color] = colours;
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            mesh.SurfaceSetMaterial(surface, source.SurfaceGetMaterial(surface));
        }
        return mesh;
    }

    private void LampCourt()
    {
        // A separate finish for exposed paving. The roof map keeps the steps and rooms dry.
        _roofStone = CourtStone();
        _terrace.AddChild(new MeshInstance3D
        {
            Name = "ExposedStone", Mesh = new BoxMesh { Size = new(10.24f, .018f, 4.08f), Material = _roofStone },
            Position = new(-.92f, -.005f, -2.04f), VisibilityRangeEnd = 90
        });
        Wall(new(0, RoofY + .445f, -.12f), new(16.4f, .89f, .34f), "75302f", new(16.39f, .89f, .34f));
        _j.Box(new(0, RoofY + .882f, -.12f), new(16.43f, .086f, .41f), "514033", Stone);
        foreach (int s in new[] { -1, 1 })
        {
            Wall(new(s * 8.08f, RoofY + .51f, -3.95f), new(.24f, 1.02f, 7.68f), Saffron);
            _j.Box(new(s * 8.08f, RoofY + 1.05f, -3.95f), new(.29f, .09f, 7.71f), Slate, Stone);
            _j.Box(new(s * 5.01f, RoofY + .975f, -.12f), new(6.42f, .13f, .51f), "604333", Stone);
            foreach (float x in new[] { 2.6f, 3.75f, 4.9f, 6.05f, 7.2f }) Jewel(new(x * s, RoofY + .43f, .076f), .35f, 2);
            _j.Box(new(s * 7.71f, RoofY + 1.045f, .12f), new(.57f, .13f, .48f), Umber);
            Hit(new(s * 1.15f, RoofY + 1.62f, -.12f), new(.98f, .78f, .36f));
        }
        Hit(new(0, RoofY + 1.16f, -.12f), new(3.6f, .50f, .62f));
        Hit(new(0, RoofY + 2.15f, -.12f), new(1.24f, 1.70f, .30f));
        // Modest stair headhouse. Open onto the court through a side doorway.
        Wall(new(6.19f, RoofY + 1.81f, -.17f), new(4.01f, 1.84f, .22f), Saffron);
        Wall(new(8.09f, RoofY + 1.88f, -3.96f), new(.22f, 1.72f, 7.36f), Saffron);
        Wall(new(6.18f, RoofY + 1.37f, -7.69f), new(4.04f, 2.74f, .22f), Saffron);
        Wall(new(4.24f, RoofY + 1.37f, -4.866f), new(.19f, 2.74f, 5.83f), "c9874f");
        Wall(new(4.24f, RoofY + 1.37f, -.356f), new(.19f, 2.74f, .20f), Oxblood);
        Wall(new(4.24f, RoofY + 2.51f, -1.18f), new(.21f, .45f, 1.61f), Oxblood);
        Wall(new(6.18f, RoofY + 2.79f, -3.95f), new(4.16f, .16f, 7.76f), Slate);
        // Rear chamber with grouped casements and low golden hipped roof.
        Wall(new(-1, RoofY + 1.29f, -7.69f), new(10.35f, 2.58f, .22f), Saffron);
        Wall(new(-6.03f, RoofY + 1.29f, -6.14f), new(.18f, 2.58f, 2.88f), Saffron);
        foreach (float x in new[] { -3.84f, 1.87f })
        {
            Wall(new(x, RoofY + .38f, -4.7f), new(2.64f, .76f, .2f), Saffron);
            Window(x, RoofY + .76f, -4.7f, 2.64f, 1.42f, 3, true);
            Wall(new(x, RoofY + 2.38f, -4.7f), new(2.64f, .4f, .2f), Saffron);
            Cornice(x, RoofY + 2.21f, -4.61f, 2.92f, .31f);
        }
        Wall(new(-5.59f, RoofY + 1.29f, -4.7f), new(.86f, 2.58f, .20f), Saffron);
        Wall(new(3.68f, RoofY + 1.29f, -4.7f), new(.98f, 2.58f, .20f), Saffron);
        Wall(new(-2.30f, RoofY + 1.29f, -4.7f), new(.44f, 2.58f, .20f), Saffron);
        Window(-1.79f, RoofY + .74f, -4.7f, .58f, 1.41f, 1, true);
        Wall(new(-1.79f, RoofY + .37f, -4.7f), new(.58f, .74f, .2f), Saffron);
        Wall(new(.245f, RoofY + 1.29f, -4.7f), new(.61f, 2.58f, .20f), Saffron);
        Wall(new(-1.07f, RoofY + 2.365f, -4.7f), new(2.03f, .43f, .22f), Oxblood);
        foreach (float x in new[] { -1.5f, -.06f })
        {
            _j.Box(new(x, RoofY + 1.08f, -4.7f), new(.12f, 2.16f, .31f), Umber, Timber);
            Hit(new(x, RoofY + 1.08f, -4.7f), new(.12f, 2.16f, .31f));
        }
        Wall(new(-.8f, RoofY + .28f, -7.02f), new(2.15f, .56f, 1.01f), Oxblood);
        Hit(new(-.8f, RoofY + 1.34f, -7.02f), new(1.03f, 1.56f, .97f));
        _figures.Put(_terrace, Figures.Gilt, new Figure(new(-.8f, .56f, -7.02f), 0, 1.46f, Coat.Gilt, .28f, .12f));
        _terrace.AddChild(new OmniLight3D { Position = new(-.8f, 2.14f, -5.66f), OmniRange = 3.1f, LightEnergy = .48f,
            LightColor = new Color("ffe0ae"), DistanceFadeEnabled = true, DistanceFadeBegin = 13, DistanceFadeLength = 5 });
        Wall(new(-.96f, RoofY + 2.6f, -6.06f), new(10.51f, .1f, 3.96f), Umber);
        // Lower edge of the projecting fascia, above headroom but in reach
        // of the shoulder camera while looking down over the lamps.
        Hit(new(-.96f, RoofY + 2.558f, -4.035f), new(10.65f, .24f, .143f));
        // Low lamp kiosk seen to the left of the shrine in the October 2023 view.
        Wall(new(-7.06f, RoofY + 1.1f, -7.68f), new(1.9f, 2.2f, .2f), Saffron);
        Wall(new(-7.97f, RoofY + 1.57f, -4.98f), new(.13f, 1.1f, 5.12f), Oxblood);
        Wall(new(-7.04f, RoofY + .57f, -4.98f), new(1.8f, 1.14f, 4.96f), "df913c");
        Wall(new(-7.04f, RoofY + 2.21f, -4.98f), new(2.12f, .12f, 5.14f), Slate);
        foreach (float z in new[] { -2.57f, -4.67f, -7.39f })
            _j.Box(new(-6.16f, RoofY + 1.65f, z), new(.075f, 1.08f, .075f), Umber, Timber);
        foreach (bool near in new[] { false, true })
        {
            var metal = new CourtMetal();
            CopperRoof(metal, near);
            foreach (int s in new[] { -1, 1 }) Finial(metal, new(s * 7.71f, RoofY + 1.11f, .145f), 1.04f, near);
            foreach (int i in new[] { -1, 0, 1 })
                Finial(metal, new(-.96f + i * 3.25f, RoofY + 3.54f, -6.06f), i == 0 ? 1.27f : .93f, near);
            if (!near) _j.Mount(_guru, "Court", 900);
            _guru.AddChild(new MeshInstance3D
            {
                Name = near ? "GildedRoof" : "DistantGildedRoof", Mesh = metal.Build(_kit.Gilt),
                VisibilityRangeBegin = near ? 0 : 34, VisibilityRangeEnd = near ? 34 : 900
            });
        }
        Kit.Align(_guru, 2);
        CourtEdge();
        CourtDoors();
        ShrinePanels();
        LampKiosk();
        _j.Mount(_guru, "CourtTrim", 46);
        var cups = LampBowl().Build(_kit.Gilt);
        foreach (float x in new[] { -4.89f, -3.14f, 1.47f })
        {
            var table = new Vector3(x, RoofY + .69f, -3.61f);
            _j.Box(table, new(1.31f, .075f, 1.08f), "393433", Steel);
            Hit(table - Vector3.Up * .31f, new(1.31f, .77f, 1.08f));
            Tray(table, cups);
        }
        _j.Mount(_guru, "Trays", 46);
    }

    // A worn cement terrace in the October 2023 photograph. Keep the
    // existing wetness response. Small aggregate and joints catch the light
    // through the moving specular highlight without lifting the walking plane.
    private StandardMaterial3D CourtStone()
    {
        var stone = (StandardMaterial3D)_j.Surface(Stone).Duplicate();
        stone.VertexColorUseAsAlbedo = false;
        stone.AlbedoColor = new Color("94816e");
        stone.Roughness = .79f;
        stone.Uv1Scale = Vector3.One * .54f;
        const int n = 256;
        var values = new float[n * n];
        var colour = new byte[n * n * 3];
        var slope = new byte[colour.Length];
        var random = new System.Random(3606);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x * Tau / n, v = y * Tau / n, chip = random.NextSingle() - .5f;
                float stain = Sin(3 * v + Sin(u)) * Cos(2 * u + Sin(4 * v));
                float vein = Sin(17 * u + 8 * v + 3 * Sin(3 * u)) * Sin(8 * v - 2 * Cos(7 * u));
                float cut = x == 0 || y == 0 ? .95f : x == 1 || y == 1 || x == n - 1 || y == n - 1 ? .22f : 0;
                int k = y * n + x;
                values[k] = .22f * chip + .1f * vein + .08f * stain - .72f * cut;
                float light = Min(1, .923f + .06f * stain + .03f * vein + .14f * chip - .23f * cut);
                colour[k * 3] = (byte)(light * 250);
                colour[k * 3 + 1] = (byte)(light * 252);
                colour[k * 3 + 2] = (byte)(light * 255);
            }
        float Height(int x, int y) => values[(y & 255) * n + (x & 255)];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int k = (y * n + x) * 3;
                var normal = new Vector3(Height(x - 1, y) - Height(x + 1, y), Height(x, y - 1) - Height(x, y + 1), 1).Normalized();
                slope[k] = (byte)(127.5f * (1 + normal.X));
                slope[k + 1] = (byte)(127.5f * (1 + normal.Y));
                slope[k + 2] = (byte)(127.5f * (1 + normal.Z));
            }
        using var tint = Image.CreateFromData(n, n, false, Image.Format.Rgb8, colour);
        using var relief = Image.CreateFromData(n, n, false, Image.Format.Rgb8, slope);
        tint.GenerateMipmaps();
        relief.GenerateMipmaps(true);
        stone.AlbedoTexture = ImageTexture.CreateFromImage(tint);
        stone.NormalTexture = ImageTexture.CreateFromImage(relief);
        return stone;
    }

    // Weathered stone visible beneath the gilt feet in DSC_3602. The dark
    // inside face and thin coping stop below the original casting seat.
    private void CourtEdge()
    {
        foreach (int s in new[] { -1, 1 })
        {
            _j.Box(new(5.01f * s, RoofY + .829f, -.31f), new(6.4f, .069f, .081f), "54322c", Timber);
            _j.Box(new(5.01f * s, RoofY + .915f, -.363f), new(6.41f, .024f, .036f), "775b46", Stone);
            for (int i = 0; i < 8; i++)
            {
                float x = s * (2.201f + .802f * i);
                _j.Box(new(x, RoofY + 1.036f, -.119f), new(.797f, .027f, .516f), i % 3 == 0 ? "9b886d" : "908064", Stone);
                _j.Box(new(x, RoofY + 1.012f, -.378f), new(.793f, .03f, .018f), "8c7458", Stone);
            }
            _j.Box(new(s * 5.95f, RoofY + .102f, -.308f), new(3.96f, .216f, .061f), "702925");
            _j.Box(new(s * 1.795f, RoofY + .92f, -.439f), new(.078f, .257f, .035f), "594032", Stone);
        }
        _j.Box(new(0, RoofY + .082f, -.301f), new(7.96f, .164f, .043f), "612627");
        _j.Box(new(0, RoofY + .807f, -.365f), new(3.68f, .067f, .138f), "512818", Timber);
        _j.Box(new(0, RoofY + 1.026f, -.431f), new(3.59f, .064f, .029f), "857157", Stone);
        _j.Rod(new(-1.8f, RoofY + .994f, -.443f), new(1.8f, RoofY + .994f, -.443f), .012f, "a28b65", Steel);
        for (int i = -6; i <= 6; i++)
            _j.Oval(new(.279f * i, RoofY + 1.021f, -.447f), new(.019f, .019f, .008f), "c79a52");
    }

    private void CourtDoors()
    {
        // Narrow black borders around both groups of red casements, buff
        // reveals and a continuous red plinth below the ochre plaster.
        foreach (float x in new[] { -3.84f, 1.87f })
        {
            _j.Box(new(x, RoofY + .57f, -4.587f), new(3.12f, .135f, .038f), "322e29", Timber);
            _j.Box(new(x, RoofY + .666f, -4.567f), new(2.88f, .065f, .05f), "dfbb7f", Stone);
            foreach (int side in new[] { -1, 1 })
            {
                _j.Box(new(x + side * 1.483f, RoofY + 1.49f, -4.589f), new(.135f, 1.84f, .035f), "302c28", Timber);
                _j.Box(new(x + side * 1.4f, RoofY + 1.43f, -4.563f), new(.046f, 1.61f, .021f), "e4bd88", Stone);
                _j.Box(new(x + side * 1.366f, RoofY + 1.46f, -4.553f), new(.034f, 1.52f, .025f), "963627");
            }
        }
        foreach (var (x, width) in new[] { (-3.805f,4.47f), (2.10f,4.20f) })
            _j.Box(new(x, RoofY + .077f, -4.591f), new(width, .154f, .039f), "9d402e", Stone);
        foreach (int side in new[] { -1, 1 })
        {
            float x = -.78f + .72f * side;
            _j.Box(new(x, RoofY + 1.057f, -4.541f), new(.125f, 2.114f, .046f), "472921", Timber);
            _j.Box(new(x, RoofY + 1.115f, -4.516f), new(.073f, 1.951f, .025f), "f0d6b4", Lacquer);
            _j.Rod(new(x - side * .05f, RoofY + .12f, -4.512f), new(x - side * .05f, RoofY + 2.13f, -4.512f),
                .014f, "cf8e54", Gold);
            _j.Box(new(x, RoofY + .068f, -4.532f), new(.121f, .135f, .081f), "725142", Steel);
            foreach (float h in new[] { .29f, 1.09f, 1.94f })
            {
                _j.Box(new(x, RoofY + h, -4.86f), new(.1f, .088f, .026f), "604232", Steel);
                _j.Turned(new(x - side * .041f, RoofY + h, -4.877f), .028f, .115f, "a68055", Steel);
                _j.Oval(new(x + side * .016f, RoofY + h, -4.877f), new(.019f, .019f, .012f), Leaf);
            }
        }
        _j.Box(new(-1.07f, RoofY + 2.303f, -4.56f), new(2.12f, .28f, .148f), "332321", Timber);
        _j.Box(new(-1.07f, RoofY + 2.321f, -4.479f), new(2.11f, .12f, .032f), "ddcebc", Floral);
        foreach (float h in new[] { 2.204f, 2.417f })
            _j.Box(new(-1.07f, RoofY + h, -4.463f), new(2.16f, .058f, .105f), "813628", Timber);

        // Reconstructed stair head. Dress the two returns of the masonry
        // opening, leaving the full lintel height and existing exit width.
        foreach (int side in new[] { -1, 1 })
        {
            float x = 4.24f + .103f * side;
            foreach (float z in new[] { -.39f, -2.018f })
            {
                _j.Box(new(x, RoofY + 1.138f, z), new(.044f, 2.256f, .127f), "602820", Timber);
                _j.Box(new(x + side * .023f, RoofY + 1.218f, z), new(.023f, 2.066f, .063f), "b44029");
                _j.Box(new(x, RoofY + .092f, z), new(.071f, .184f, .13f), "544738", Steel);
                foreach (float h in new[] { .22f, 2.187f })
                    _j.Box(new(x + side * .026f, RoofY + h, z), new(.024f, .036f, .129f), "bb8b50", Gold);
            }
            _j.Box(new(x, RoofY + 2.394f, -1.204f), new(.11f, .206f, 1.81f), Umber, Timber);
            _j.Box(new(x + side * .058f, RoofY + 2.407f, -1.204f), new(.052f, .118f, 1.75f), "dec4a3", Lacquer);
            _j.Box(new(x + side * .032f, RoofY + 2.52f, -1.204f), new(.117f, .045f, 1.89f), "b7653d", Timber);
        }
        _j.Box(new(4.127f, RoofY + .142f, -3.342f), new(.063f, .296f, 2.48f), "933528", Stone);
    }
}
