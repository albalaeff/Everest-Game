using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Local dressing in the arrivals hall. The existing immigration barrier, trigger,
/// gate and walking surface stay in the level. Dimensions are in metres.</summary>
internal sealed class ArrivalBay(Node3D root, StreetMesh city)
{
    // Match arrival_bay.gdshader. One batch per shape, including all trim and fixtures.
    private enum Surface { Paint, Floor, Timber, Rail, Metal, Light, Stone, Upholstery, Inlay }
    private readonly Dictionary<Mesh, List<(Transform3D, Color)>> _pieces = [];
    private readonly BoxMesh _box = new();
    private readonly CylinderMesh _round = new() { Height = 1, RadialSegments = 24, Rings = 1 };
    private readonly Color _wood = new("925035"), _rosewood = new("582f27"), _bronze = new("c99554"),
        _slate = new("163139"), _dark = new("172129"), _alloy = new("adb4af"), _cream = new("e8dac0"),
        _glow = new("ffd69a"), _linen = new("f6ecd9"), _green = new("40dcac");
    private const float East = Mathf.Pi / 2;

    internal void Build()
    {
        Part(677, 0, 150, 23, .04f, 24, new("c0b49e"), Surface.Floor);
        Roof();
        foreach (int s in new[] { -1, 1 })
        {
            foreach (float x in new[] { 677.9f, 683.91f }) Pier(x, 150.55f + s * 4.96f);
            foreach (float x in new[] { 679.55f, 683.35f }) Seats(x, 150 + s * 7.56f, s);
            WaitingWall(s);
        }
        Queues();
        for (int z = 141; z <= 157; z += 4) Counter(z, (z - 137) / 4);
        Directory();
        ExitTransom();
        Bake();
    }

    private void Part(float x, float y, float z, float dx, float dy, float dz, Color color,
        Surface surface = Surface.Paint, Mesh? shape = null, float angle = 0)
    {
        var mesh = shape ?? _box;
        if (!_pieces.TryGetValue(mesh, out var list)) _pieces[mesh] = list = [];
        var basis = new Basis(Vector3.Right, angle) * Basis.FromScale(new(dx, dy, dz));
        color.A = (int)surface / 15f;
        list.Add((new(basis, new(x, y, z)), color));
    }

    private void Disc(float x, float y, float z, float diameter, float h, Color color, Surface surface) =>
        Part(x, y, z, diameter, h, diameter, color, surface, _round);

    private void Bake()
    {
        var pixels = new byte[256 * 256 * 3];
        new Random(598).NextBytes(pixels);
        using var noise = Image.CreateFromData(256, 256, false, Image.Format.Rgb8, pixels);
        noise.GenerateMipmaps();
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/arrival_bay.gdshader") };
        material.SetShaderParameter("flecks", ImageTexture.CreateFromImage(noise));
        material.SetShaderParameter("fabric_scan", GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg"));
        material.SetShaderParameter("stone_colour", GD.Load<Texture2D>("res://textures/rock_albedo.jpg"));
        material.SetShaderParameter("stone_bump", GD.Load<Texture2D>("res://textures/rock_normal.jpg"));
        material.SetShaderParameter("stone_rough", GD.Load<Texture2D>("res://textures/rock_rough.jpg"));
        foreach (var (mesh, instances) in _pieces)
        {
            var batch = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = mesh,
                InstanceCount = instances.Count
            };
            for (int i = 0; i < instances.Count; i++)
            {
                batch.SetInstanceTransform(i, instances[i].Item1);
                batch.SetInstanceColor(i, instances[i].Item2);
            }
            root.AddChild(new MultiMeshInstance3D
            {
                Multimesh = batch,
                MaterialOverride = material,
                VisibilityRangeEnd = 70,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
    }

    private void Pool(float x, float y, float z, Color color, float power, float cone)
    {
        root.AddChild(new SpotLight3D
        {
            Position = new(x, y, z),
            RotationDegrees = new(-90, 0, 0),
            LightColor = color,
            LightEnergy = power,
            SpotRange = y + 1.9f,
            SpotAngle = cone,
            SpotAngleAttenuation = 1.28f,
            SpotAttenuation = .74f,
            LightSpecular = .54f,
            DistanceFadeEnabled = true,
            DistanceFadeBegin = 17,
            DistanceFadeLength = 9
        });
    }

    private void Roof()
    {
        // Recesses have their own pans, reveals and twin light strips. Each structural
        // crossbeam has a dark shadow gap between two walnut rails.
        Part(677, 4.52f, 150, 22.9f, .18f, 23.72f, _dark);
        for (int i = 0; i < 18; i++)
            for (int j = 0; j < 20; j++)
            {
                float x = 666.88f + i * 1.16f, z = 138.98f + j * 1.16f;
                if (i % 3 == 1 && j % 3 == 0)
                {
                    Part(x, 4.403f, z, 1.14f, .065f, 1.14f, _alloy);
                    Part(x, 4.35f, z, 1.07f, .05f, 1.03f, _dark);
                    foreach (int s in new[] { -1, 1 })
                    {
                        Part(x, 4.317f, z + s * .204f, .945f, .02f, .248f, _linen, Surface.Light);
                        Part(x, 4.29f, z + s * .38f, .993f, .081f, .036f, _alloy, Surface.Metal);
                    }
                }
                else Part(x, 4.35f, z, 1.143f, .148f, 1.143f, new("d1cec0"), Surface.Stone);
            }
        foreach (float x in new[] { 671.25f, 677.9f, 683.91f })
        {
            Part(x, 4.12f, 150, .52f, .42f, 23.71f, _rosewood, Surface.Rail);
            Part(x, 3.892f, 150, .48f, .048f, 23.7f, _dark);
            Part(x, 3.836f, 150, .37f, .071f, 23.7f, _wood, Surface.Rail);
            foreach (int s in new[] { -1, 1 })
            {
                Part(x + s * .29f, 4.209f, 150, .089f, .15f, 23.7f, _wood, Surface.Rail);
                Part(x + s * .305f, 4.123f, 150, .036f, .026f, 23.7f, _glow, Surface.Light);
            }
            for (int j = -4; j <= 4; j++)
            {
                Disc(x, 3.79f, 150.55f + j * 2.35f, .2f, .032f, _dark, Surface.Metal);
                Disc(x, 3.768f, 150.55f + j * 2.35f, .132f, .014f, _glow, Surface.Light);
            }
        }
        foreach (float z in new[] { 145.59f, 155.51f })
        {
            Part(677, 4.112f, z, 21.5f, .287f, .41f, _rosewood, Surface.Rail);
            for (int s = -1; s <= 1; s += 2)
                Part(677, 3.936f, z + s * .134f, 21.5f, .07f, .096f, _wood, Surface.Rail);
        }
        Pool(677.94f, 3.71f, 150.46f, new("ffdbad"), 4.6f, 37);
        Pool(682.17f, 4.16f, 150.7f, new("fff2e4"), 4.1f, 38);
        Pool(675.67f, 3.03f, 149, new("ffe1bd"), 3.14f, 42);
        foreach (float z in new[] { 143f, 157f }) Pool(680.24f, 4.16f, z, new("dbebff"), 4.65f, 46);
        Pool(670.4f, 3.68f, 150, new("fff5df"), 3.6f, 45);
    }

    private void Pier(float x, float z)
    {
        city.Wall(new(x, 1.92f, z), new(.84f, 3.84f, .84f));
        Part(x, .068f, z, .91f, .1f, .91f, _dark);
        Part(x, .238f, z, .85f, .25f, .85f, new("a1927f"), Surface.Stone);
        Part(x, .378f, z, .88f, .038f, .88f, _bronze, Surface.Metal);
        Part(x, 2.01f, z, .712f, 3.26f, .712f, _rosewood, Surface.Timber);
        foreach (int s in new[] { -1, 1 })
        {
            for (int j = -3; j <= 3; j++)
            {
                Part(x + s * .365f, 1.96f, z + j * .088f, .061f, 3.06f, .073f, _wood, Surface.Timber);
                Part(x + j * .088f, 1.96f, z + s * .365f, .073f, 3.06f, .061f, _wood, Surface.Timber);
            }
            Part(x + s * .401f, 1.96f, z, .045f, 1.62f, .34f, _rosewood, Surface.Timber);
            Part(x + s * .429f, 1.96f, z, .021f, 1.44f, .24f, _bronze, Surface.Metal);
            Part(x + s * .449f, 1.96f, z, .021f, 1.32f, .16f, _glow, Surface.Light);
            for (int k = -3; k <= 3; k++)
                Part(x + s * .464f, 1.96f + k * .172f, z, .025f, .017f, .191f, _rosewood);
        }
        Part(x, 3.538f, z, .814f, .089f, .814f, _bronze, Surface.Metal);
        Part(x, 3.65f, z, .95f, .16f, .95f, _wood, Surface.Rail);
        Part(x, 3.79f, z, 1.07f, .13f, 1.07f, _rosewood, Surface.Rail);
    }

    private void Queues()
    {
        foreach (float z in new[] { 147.5f, 152.6f })
        {
            city.Wall(new(681.2f, .86f, z), new(6.4f, .09f, .035f));
            for (int i = 0; i < 5; i++)
            {
                float x = 678 + i * 1.6f;
                Disc(x, .045f, z, .35f, .05f, _dark, Surface.Paint);
                Disc(x, .079f, z, .328f, .023f, _alloy, Surface.Metal);
                Disc(x, .108f, z, .119f, .054f, _dark, Surface.Metal);
                Disc(x, .501f, z, .059f, .76f, _alloy, Surface.Metal);
                Disc(x, .872f, z, .086f, .148f, _slate, Surface.Paint);
                Disc(x, .959f, z, .09f, .025f, _bronze, Surface.Metal);
                if (i == 4) continue;
                Part(x + .8f, .86f, z, 1.54f, .078f, .012f, _slate, Surface.Upholstery);
                Part(x + .8f, .88f, z, 1.54f, .007f, .014f, _bronze);
            }
        }
    }

    private void Counter(float z, int lane)
    {
        bool open = lane == 3;
        // Exact size of the original solid desk. Trim is inset under the worktop.
        city.Wall(new(676, .55f, z), new(1.14f, 1.1f, 2.75f));
        Part(676, .137f, z, 1.03f, .246f, 2.61f, _dark);
        Part(676, .207f, z, 1.105f, .034f, 2.73f, _alloy, Surface.Metal);
        Part(676, .62f, z, 1.124f, .821f, 2.75f, _rosewood, Surface.Rail);
        for (int i = -18; i <= 18; i++)
            Part(676.573f, .604f, z + i * .072f, .058f, .707f, .06f, i % 3 == 0 ? _rosewood : _wood, Surface.Timber);
        Part(676.614f, .623f, z, .034f, .388f, 1.437f, _slate);
        Part(676.637f, .623f, z, .014f, .316f, 1.363f, _wood, Surface.Rail);
        Part(676.599f, .991f, z, .073f, .032f, 2.7f, _bronze, Surface.Metal);
        Part(676.61f, 1.036f, z, .046f, .02f, 2.67f, open ? _glow : _alloy, open ? Surface.Light : Surface.Paint);
        Part(676, 1.115f, z, 1.32f, .11f, 2.91f, _cream, Surface.Stone);
        Part(676.653f, 1.113f, z, .025f, .033f, 2.878f, _bronze, Surface.Metal);
        foreach (int s in new[] { -1, 1 })
        {
            Part(676.06f, 2.207f, z + 1.285f * s, .168f, 2.067f, .115f, _rosewood, Surface.Timber);
            Part(676.153f, 2.197f, z + 1.285f * s, .024f, 1.992f, .025f, _bronze, Surface.Metal);
            Part(675.83f, 1.452f, z + 1.29f * s, .82f, .564f, .038f, _slate);
        }
        // Terminal on an articulated stand, document reader, status lamp and cable grommet.
        Part(676.18f, 1.187f, z - .72f, .24f, .033f, .39f, _dark);
        Part(676.192f, 1.335f, z - .72f, .06f, .27f, .071f, _alloy, Surface.Metal);
        Part(676.097f, 1.542f, z - .72f, .067f, .352f, .58f, _dark);
        Part(676.06f, 1.542f, z - .72f, .011f, .299f, .52f, _slate);
        for (int i = -5; i <= 5; i++)
            Part(676.134f, 1.621f, z - .72f + i * .028f, .01f, .056f, .012f, _slate);
        Disc(676.37f, 1.173f, z - .93f, .074f, .006f, _dark, Surface.Paint);
        Part(676.446f, 1.197f, z + .688f, .31f, .055f, .31f, _dark);
        Part(676.452f, 1.229f, z + .688f, .241f, .012f, .211f, _slate);
        Part(676.603f, 1.21f, z + .688f, .009f, .009f, .074f, open ? _green : _alloy, open ? Surface.Light : Surface.Paint);
        Part(675.763f, 1.186f, z - .578f, .176f, .028f, .449f, _slate);
        if (open)
        {
            Part(676.292f, 1.177f, z, .43f, .014f, .608f, new("334449"), Surface.Upholstery);
            Part(676.301f, 1.185f, z, .413f, .003f, .585f, _slate);
            Part(676.177f, 1.194f, z - .207f, .141f, .013f, .012f, _bronze, Surface.Metal);
            Part(676.143f, 1.194f, z - .207f, .037f, .015f, .013f, _dark);
            Part(676.305f, 1.243f, z + .887f, .166f, .142f, .081f, _slate);
            Part(676.39f, 1.273f, z + .887f, .01f, .028f, .047f, _green, Surface.Light);
        }
        Part(676, 2.721f, z, .41f, .574f, 2.78f, _rosewood, Surface.Rail);
        Part(676.215f, 2.721f, z, .051f, .501f, 2.69f, _dark);
        Part(676.246f, 2.721f, z + .926f, .028f, .482f, .72f, open ? new("077455") : _slate);
        city.Sign(new(676.273f, 2.724f, z + .926f), East, $"{lane:00}", .277f, _linen);
        if (open)
        {
            city.Sign(new(676.263f, 2.724f, z - .293f), East, "Open", .213f, _green);
            Part(676.268f, 2.722f, z - .95f, .032f, .121f, .121f, _green, Surface.Light);
            Part(676, 2.424f, z, .268f, .024f, 2.33f, _glow, Surface.Light);
        }
        else city.Sign(new(676.263f, 2.725f, z - .317f), East, "Closed", .148f, _alloy);
    }

    private void Directory()
    {
        Part(676, 3.396f, 150, .54f, .776f, 23.61f, _rosewood, Surface.Rail);
        for (int i = -74; i <= 74; i++)
            Part(676.285f, 3.39f, 150 + i * .157f, .081f, .68f, .092f, _wood, Surface.Timber);
        Part(676.328f, 3.048f, 150, .029f, .026f, 23.5f, _bronze, Surface.Metal);
        Part(676.342f, 3.416f, 150.55f, .13f, .784f, 7.23f, _dark);
        Part(676.423f, 3.416f, 150.55f, .045f, .697f, 7.104f, _slate);
        Part(676.464f, 3.416f, 150.57f, .017f, .393f, .013f, _bronze, Surface.Metal);
        city.Sign(new(676.461f, 3.414f, 152.02f), East, "अध्यागमन", .32f, _linen);
        city.Sign(new(676.461f, 3.414f, 148.9f), East, "Passport control", .289f, _linen);
        // Original folded ridge mark. It repeats in miniature on the service counters.
        void Ridge(float x, float y, float z, float scale)
        {
            foreach (int s in new[] { -1, 1 })
            {
                Part(x, y, z + s * .114f * scale, .019f, .027f * scale, .33f * scale, _glow, Surface.Light, angle: s * .792f);
                Part(x, y - .054f * scale, z + s * .063f * scale, .019f, .022f * scale, .173f * scale, _bronze, Surface.Metal, angle: s * .792f);
            }
        }
        Ridge(676.476f, 3.422f, 153.526f, 1.34f);
        for (int z = 141; z <= 157; z += 4) Ridge(676.659f, .625f, z, .76f);
    }

    private void ExitTransom()
    {
        Part(666.31f, 3.61f, 150, .061f, 1.42f, 4.08f, _rosewood, Surface.Rail);
        Part(666.36f, 3.55f, 150, .061f, .739f, 3.96f, _slate);
        Part(666.38f, 3.048f, 150, .102f, .035f, 4.08f, _glow, Surface.Light);
        city.Sign(new(666.41f, 3.553f, 150.97f), East, "बाहिर", .258f, _linen);
        city.Sign(new(666.41f, 3.553f, 149.56f), East, "Exit   ↑", .259f, _linen);
        foreach (int side in new[] { -1, 1 })
        {
            float z = 150 + side * 7;
            Part(666.22f, .186f, z, .091f, .33f, 9.91f, _slate);
            Part(666.23f, 1.266f, z, .079f, .125f, 9.91f, new("657b7f"));
            Part(666.23f, 1.397f, z, .079f, .014f, 9.91f, _alloy, Surface.Metal);
            Part(666.23f, 3.162f, z, .098f, .067f, 9.91f, _slate);
            Part(666.346f, 1.457f, 150 + side * 2.043f, .116f, 2.914f, .112f, _rosewood, Surface.Timber);
        }
    }

    private void WaitingWall(int side)
    {
        // A shallow, original ridge inlay breaks up the expanse of brick behind each seat bank.
        float z = 150 + side * 11.76f;
        Part(681.44f, .261f, z, 10.74f, .478f, .108f, _rosewood, Surface.Rail);
        Part(681.44f, 2.34f, z, 8.29f, 2.28f, .126f, _rosewood, Surface.Rail);
        Part(681.44f, 2.34f, z - side * .074f, 8.13f, 2.128f, .031f, _bronze, Surface.Metal);
        Part(681.44f, 2.34f, z - side * .098f, 8.034f, 2.03f, .031f, _cream, Surface.Inlay);
        Part(681.44f, 3.525f, z - side * .083f, 8.319f, .086f, .218f, _wood, Surface.Rail);
        Part(681.44f, 3.476f, z - side * .154f, 8.238f, .016f, .032f, _glow, Surface.Light);
    }

    private void Seats(float x, float z, int side)
    {
        // Linked terminal seats. Each shell follows the same curved cross section.
        city.Wall(new(x, .479f, z), new(2.285f, .917f, .716f));
        Part(x, .291f, z, 2.24f, .083f, .107f, _slate);
        foreach (int s in new[] { -1, 1 })
        {
            Part(x + s * .755f, .168f, z, .092f, .241f, .163f, _alloy, Surface.Metal);
            Part(x + s * .755f, .055f, z, .106f, .064f, .626f, _alloy, Surface.Metal);
        }
        Vector2[] profile = [new(-.327f,.391f),new(-.3f,.44f),new(-.254f,.466f),
            new(.074f,.431f),new(.124f,.443f),new(.166f,.49f),new(.213f,.65f),
            new(.266f,.868f),new(.305f,.973f),new(.347f,.981f)];
        for (int i = 0; i < 4; i++)
        {
            float cx = x + (i - 1.5f) * .571f;
            for (int j = 1; j < profile.Length; j++)
            {
                var a = profile[j - 1]; var b = profile[j];
                var mid = (a + b) * .5f;
                float angle = -side * (b - a).Angle();
                Part(cx, mid.Y, z + side * mid.X, .514f, .05f, a.DistanceTo(b) + .01f, new("275469"), Surface.Upholstery, angle: angle);
                foreach (int s in new[] { -1, 1 })
                    Part(cx + .258f * s, mid.Y, z + side * mid.X, .02f, .051f, a.DistanceTo(b) + .012f, _alloy, Surface.Metal, angle: angle);
            }
        }
        for (int i = -2; i <= 2; i++)
        {
            Part(x + i * .571f, .473f, z, .04f, .357f, .059f, _alloy, Surface.Metal);
            Part(x + i * .571f, .663f, z - side * .074f, .061f, .041f, .368f, _dark);
        }
    }
}
