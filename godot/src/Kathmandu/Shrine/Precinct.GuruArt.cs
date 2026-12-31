using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

internal sealed partial class Precinct
{
    // Suraj Belbase's hall, Guru and glass case photographs. The grouping by
    // floor and the obscured backs of the seats are inferred. See the floor sheets.
    private void GuruArt(Node3D lower, Node3D upper)
    {
        var lacquer = Altar.Lacquer();
        new Altar(lower, _figures, _kit).Furnish(lacquer, upper: false);
        new Altar(upper, _figures, _kit).Furnish(lacquer, upper: true);
    }

    // Leave 0.86 m for the turn past the last desk into the side aisles.
    private const float DeskEnd = -5.14f;
    private static (int count, float step) DeskRun(bool upper) => upper ? (2, .60f) : (3, .71f);

    private sealed class Altar(Node3D room, Figures figures, Kit kit)
    {
        private static readonly Color Red = new("94281e"), Black = new("321817"), Oak = new("a85c32"),
            Blue = new("194480"), Jade = new("187566"), Ochre = new("f0ac31"), Cream = new("f5e6bd"),
            Scarlet = new("bb3224"), Leaf = new("ffe296"), Maroon = new("701322");
        private readonly Relief _wood = new(), _metal = new(gilt: true), _silk = new(), _glass = new();

        internal void Furnish(Material lacquer, bool upper)
        {
            float half = upper ? 3.95f : 2.8f, height = upper ? 4.25f : 3.6f;
            Cabinet(half, height, upper ? 7 : 5);
            if (upper)
            {
                // Keep the original high resolution hands, face, lotus and baked
                // normals. The hat and the two layers over the shoulders are new.
                Drum();
                ImageAt(Figures.Fearless, 0, 2.22f, true);
                foreach (int side in new[] { -1, 1 })
                    ImageAt(side < 0 ? Figures.Gilt : Figures.Teaching, side * 2.66f, 1.79f, false);
            }
            else
            {
                ImageAt(Figures.Gilt, 0, 1.86f, false);
                SmallImages();
            }
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (upper ? 1.46f : 1.14f);
                Desks(side * 2.72f, upper);
                Post(x, height);
                Banner(x, height, side);
            }
            Offerings(upper);
            _wood.Place(room, "Lacquer", lacquer);
            _metal.Place(room, "Repousse", kit.Gilt);
            var cloth = Asan.Textiles.Map(Asan.Weave.Twill);
            _silk.Place(room, "Brocade", new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                NormalEnabled = true, NormalTexture = cloth, NormalScale = .78f,
                Uv1Scale = Vector3.One / .064f,
                RoughnessTexture = cloth, RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Blue,
                MetallicSpecular = .22f, CullMode = BaseMaterial3D.CullModeEnum.Disabled
            });
            _glass.Place(room, "CabinetGlass", new StandardMaterial3D
            {
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new(.63f, .83f, .87f, .075f), Roughness = .14f, MetallicSpecular = .42f
            }, false);
        }

        private void Cabinet(float half, float height, int panels)
        {
            _wood.Box(new(0, height / 2, -7.5f), half * 2, height, .08f, Black);
            _wood.Box(new(0, .406f, -6.84f), 2 * half - .08f, .812f, 1.36f, Red);
            _wood.Box(new(0, .84f, -6.77f), 2 * half, .056f, 1.54f, Oak);
            _wood.Box(new(0, .09f, -6.78f), 2 * half, .18f, 1.4f, Black);
            _metal.Box(new(0, .779f, -6.108f), 2 * half - .04f, .038f, .106f, Leaf);
            float span = 2 * half / panels;
            for (int i = 0; i < panels; i++)
            {
                float x = -half + span * (.5f + i);
                _wood.Box(new(x, .465f, -6.14f), span - .075f, .51f, .064f, Maroon);
                foreach (int side in new[] { -1, 1 })
                {
                    _wood.Box(new(x, .465f + side * .23f, -6.09f), span - .09f, .06f, .044f, Oak);
                    _wood.Box(new(x + side * (span / 2 - .08f), .465f, -6.091f), .055f, .40f, .043f, Oak);
                    _metal.Box(new(x, .465f + side * .185f, -6.094f), span - .22f, .024f, .03f, Leaf);
                    _metal.Box(new(x + side * (span / 2 - .12f), .465f, -6.094f), .02f, .346f, .03f, Leaf);
                }
                Rosette(new(x, .465f, -6.101f), .13f);
            }
            foreach (int side in new[] { -1, 1 })
            {
                _wood.Box(new(side * (half - .07f), height / 2, -6.9f), .14f, height, 1.18f, Red);
                Post(side * (half - .087f), height);
            }
            _wood.Box(new(0, height - .08f, -6.88f), 2 * half, .16f, 1.29f, Red);
            _wood.Box(new(0, height - .196f, -6.84f), 2 * half - .03f, .074f, 1.21f, Black);
            _metal.Box(new(0, height - .105f, -6.23f), 2 * half, .062f, .062f, Leaf);
            _glass.Face(new(-half + .1f, .868f, -6.312f), new(half - .1f, .868f, -6.312f),
                new(half - .1f, height - .22f, -6.312f), new(-half + .1f, height - .22f, -6.312f), Colors.White);
        }

        private void Post(float x, float height)
        {
            _wood.Box(new(x, height / 2, -6.34f), .146f, height - .25f, .176f, Black);
            _metal.Box(new(x, height / 2, -6.237f), .095f, height - .29f, .036f, Leaf);
            foreach (float y in new[] { .95f, 1.05f, height - .4f, height - .32f })
                _metal.Box(new(x, y, -6.325f), .17f, .053f, .24f, Leaf);
        }

        private void Rosette(Vector3 p, float r)
        {
            for (int i = 0; i < 8; i++)
            {
                float t = i * Tau / 8;
                Vector3 Edge(float a, float f) => p + new Vector3(Sin(a), Cos(a), 0) * (r * f);
                var a = Edge(t - .42f, .54f);
                var b = Edge(t, 1);
                var c = Edge(t + .42f, .54f);
                var tip = Edge(t, .57f) + Vector3.Back * (r * .25f);
                _metal.Face(p, tip, b, a, Leaf);
                _metal.Face(p, c, b, tip, Leaf);
            }
        }

        private void Desks(float x, bool upper)
        {
            // Long, low reading desks, separate sections with a raised lip on
            // the aisle side. Leave the writing surface free of invented text.
            var (count, step) = DeskRun(upper);
            for (int i = 0; i < count; i++)
            {
                float z = DeskEnd + (i + .5f) * step;
                if (upper)
                {
                    // Bound, covered folios in the upper hall.
                    _silk.Box(new(x, .481f, z), .236f, .082f, .497f, Ochre);
                    foreach (float strap in new[] { -.156f, .156f })
                        _silk.Box(new(x, .482f, z + strap), .243f, .088f, .017f, Maroon);
                }
                _wood.Box(new(x, .419f, z), .56f, .042f, step - .005f, Oak);
                _wood.Box(new(x - Sign(x) * .26f, .449f, z), .037f, .022f, step - .005f, Red);
                _wood.Box(new(x, .36f, z), .508f, .076f, step - .06f, Red);
                _metal.Box(new(x, .37f, z), .52f, .014f, step - .04f, Leaf);
                foreach (int side in new[] { -1, 1 })
                {
                    _wood.Box(new(x, .035f, z + side * (step * .5f - .079f)), .498f, .07f, .092f, Black);
                    foreach (int edge in new[] { -1, 1 })
                        _wood.Box(new(x + .197f * edge, .195f, z + (step * .5f - .079f) * side), .069f, .28f, .07f, Red);
                }
                _wood.Box(new(x, .17f, z), .06f, .055f, step - .14f, Oak);
            }
        }

        private void ImageAt(string who, float x, float size, bool guru)
        {
            const float seat = .868f;
            var foot = new Vector3(x, seat, -7.04f);
            figures.Put(room, who, new Figure(foot, 0, size, Coat.Gilt, .135f, .06f));
            // Each seated figure's own origin is at the *top* of its lotus.
            float baseY = who == Figures.Gilt ? .135f : who == Figures.Teaching ? .125f : .12f;
            var lap = foot + Vector3.Up * (baseY * size);
            var nimbus = new Vector3(x, lap.Y + .805f * size, -7.448f);
            _wood.Disc(nimbus, Vector3.Back, size * .22f, .026f, x == 0 ? Blue : Jade);
            foreach (float r in new[] { .195f, .218f })
                _metal.Arc(nimbus + Vector3.Back * .022f, size * r, size * r, .017f, 0, Tau, Leaf);
            // The carved torana rises from the seat beside the knees.
            float span = size * .51f;
            float high = seat + size * .635f;
            var arch = new Vector3(x, high, -7.375f);
            foreach (int side in new[] { -1, 1 })
            {
                _metal.Box(new(x + side * span, (high + seat) / 2, arch.Z), .096f, high - seat, .124f, Leaf);
                for (int i = 0; i < 5; i++)
                    Rosette(new(x + side * span, seat + (i + .6f) / 5 * (high - seat), arch.Z + .06f), .125f);
            }
            _metal.Arc(arch, span, span * 1.27f, .061f, 0, PI, Leaf);
            _metal.Arc(arch, span - .087f, span * 1.27f - .092f, .022f, 0, PI, Leaf);
            for (int i = 1; i < 18; i++)
            {
                float a = i * PI / 18;
                Rosette(arch + new Vector3(Cos(a) * span, Sin(a) * span * 1.27f, .05f), .098f);
            }
            if (guru) LotusHat(lap, size);
            Stole(lap, size, guru);
        }

        private void LotusHat(Vector3 lap, float scale)
        {
            // Upturned lapels, two borders, jewel and finial. Fit the brim to
            // the hairline in tools/boudha/buddhas.py, leaving both brows clear.
            Vector3 P(float angle, float h, float radius)
            {
                float peak = Pow(Abs(Sin(angle)), 5);
                return lap + new Vector3(radius * Sin(angle), h + peak * .06f, radius * Cos(angle)) * scale;
            }
            (float H, float R, Color Tint)[] rows =
            [
                (.875f, .084f, Blue), (.887f, .112f, Cream), (.897f, .113f, Blue),
                (.910f, .116f, Ochre), (.924f, .123f, Scarlet), (.966f, .151f, Ochre),
                (.974f, .152f, Maroon), (.958f, .101f, Red), (1.067f, .075f, Maroon), (1.102f, .011f, Ochre)
            ];
            for (int i = 0; i < 40; i++)
                for (int j = 1; j < rows.Length; j++)
                {
                    Vector3 At(int a, int b) => P(a * Tau / 40, rows[b].H, rows[b].R);
                    _silk.Face(At(i, j - 1), At(i + 1, j - 1), At(i + 1, j), At(i, j), rows[j - 1].Tint);
                }
            Vector3 crest = P(0, .96f, .15f);
            Rosette(crest, .092f);
            _wood.Disc(crest + Vector3.Back * .02f, Vector3.Back, .041f, .023f, Jade);
            var spire = lap + Vector3.Up * (1.098f * scale);
            _metal.Disc(spire, Vector3.Up, .067f, .041f, Leaf);
            _metal.Disc(spire + Vector3.Up * .077f, Vector3.Up, .021f, .135f, Leaf);
            _metal.Disc(spire + Vector3.Up * .17f, Vector3.Up, .052f, .083f, Leaf);
            // Fine dark moustache tapering into the cheeks above the lip.
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < 10; i++)
                {
                    Vector3 Tip(int k, float thickness)
                    {
                        float t = k * .1f;
                        return lap + new Vector3(side * (.005f + t * .042f),
                            .76f - .014f * Sin(t * 2.5f) + thickness * (1 - .95f * t), .089f - .013f * t * t) * scale;
                    }
                    _silk.Face(Tip(i, 0), Tip(i + 1, 0), Tip(i + 1, .006f), Tip(i, .006f), Black);
                }
        }

        private void Stole(Vector3 lap, float size, bool red)
        {
            // A pair of brocade panels, folding out over the arms at the lap.
            // Keep the lower edge above the hands resting on the thighs.
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 P(int i, int j)
                {
                    float s = i / 24f, t = j / 16f;
                    float fall = 1 - t, x = (.037f + s * .082f) * (1 + fall * .36f);
                    float fold = .007f * Cos(s * Tau * 3 + fall) + .004f * Sin(s * Tau * 6 - fall);
                    return lap + new Vector3(side * x, .267f + .405f * t - .054f * s * t,
                        .059f + .073f * Sin(t * PI) + .134f * Pow(fall, 3) + fold) * size;
                }
                for (int i = 0; i < 24; i++)
                    for (int j = 0; j < 16; j++)
                    {
                        Color shade = i is 1 or 21 || j == 1 ? Ochre : i < 6 ? Cream : red ? Maroon : Scarlet;
                        _silk.Face(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1), shade);
                    }
            }
        }

        private void SmallImages()
        {
            // Small casts on successive shelves, one instance group
            // per shelf so a frontal close-up only resolves the nearest row.
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < 5; i++)
                {
                    var row = new Figure[4];
                    float y = .868f + i * .483f;
                    if (i > 0) _wood.Box(new(1.90f * side, y - .022f, -6.946f), 1.48f, .044f, .79f, Oak);
                    for (int k = 0; k < 4; k++)
                        row[k] = new Figure(new((1.38f + .352f * k) * side, y, -6.72f), 0, .339f,
                            Coat.Gilt, .18f + .03f * (i + k), .11f);
                    figures.Put(room, Figures.Gilt, row);
                }
        }

        private void Offerings(bool upper)
        {
            var cups = new List<Transform3D>();
            var waters = new List<Transform3D>();
            foreach (int side in new[] { -1, 1 })
            {
                waters.Add(At(side * .43f, .868f, -6.146f));
                for (int i = 0; i < 6; i++) cups.Add(At(side * (1.36f + .153f * i), .868f, -6.14f));
                if (upper) kit.Put(room, "Plate", At(side * 2.67f, .868f, -6.157f), 5, 20);
            }
            kit.Many(room, "Waters", waters, null, 5, 20);
            kit.Many(room, "Lamp", cups, null, 6, 20);
            // Reuse the shrine's animated flames, attached to this cullable floor.
            var flames = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
                Mesh = new QuadMesh { Size = Vector2.One, Material = kit.Flame }, InstanceCount = cups.Count
            };
            for (int i = 0; i < cups.Count; i++)
            {
                flames.SetInstanceTransform(i, cups[i].Translated(Vector3.Up * .093f));
                flames.SetInstanceCustomData(i, new(.063f * i, 1, 0));
            }
            room.AddChild(new MultiMeshInstance3D
            {
                Name = "OfferingFlames", Multimesh = flames, VisibilityRangeEnd = 16,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }

        private void Banner(float x, float top, int side)
        {
            // Overlapping pleats gathered at a narrow head, striped woven ends.
            Color[] stripes = [Ochre, Jade, Scarlet, Cream, Blue];
            float width = top > 4 ? .315f : .252f;
            _wood.Box(new(x, top - .25f, -6.168f), width + .11f, .056f, .145f, Maroon);
            Vector3 Fold(int i, int j)
            {
                float u = i / 40f, v = j / 25f;
                float a = 4 * Tau * u + side * v * .72f;
                float z = .032f * Cos(a) + .01f * Sin(2 * a + v);
                return new(x + (u - .5f) * width * (1 - .36f * v) + side * .027f * Sin(5 * v),
                    top - .232f - 1.64f * (1 - v) - .087f * (1 - v) * Sin(PI * u), -6.114f + z);
            }
            for (int i = 0; i < 40; i++)
                for (int j = 0; j < 25; j++)
                {
                    var dye = i is 1 or 38 ? Ochre : stripes[j / 5];
                    _silk.Face(Fold(i, j), Fold(i + 1, j), Fold(i + 1, j + 1), Fold(i, j + 1), dye);
                }
        }

        // The short red canopy visible above each turquoise drum flares
        // out towards the eaves. Gold ribs meet the lip at the lower corners.
        private void Canopy(Vector3 basePoint)
        {
            var p = basePoint + Vector3.Up * 1.82f;
            Vector3 Point(float x, float z, int tier)
            {
                float t = tier / 10f;
                float flare = (1 - t) * (1 - t);
                return p + new Vector3(x * (.224f + .136f * flare), .235f * t, z * (.586f + .174f * flare));
            }
            _metal.Box(p, .731f, .019f, 1.533f, Leaf);
            _wood.Box(p + Vector3.Up * .246f, .464f, .023f, 1.185f, Maroon);
            _metal.Box(p + Vector3.Up * .26f, .467f, .009f, 1.19f, Leaf);
            for (int tier = 0; tier < 10; tier++)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    void Panel(float ax, float az, float bx, float bz, bool rib)
                    {
                        (rib ? _metal : _wood).Face(Point(ax, az, tier), Point(bx, bz, tier),
                            Point(bx, bz, tier + 1), Point(ax, az, tier + 1), rib ? Leaf : Scarlet);
                    }
                    for (int i = 0; i < 6; i++)
                    {
                        float start = 1 - i / 3f, end = 1 - (i + 1) / 3f;
                        Panel(side, side * start, side, side * (start - .014f), true);
                        Panel(side, side * (start - .014f), side, side * end, false);
                    }
                    Panel(-side, side, side, side, false);
                }
            }
        }

        private void Drum()
        {
            foreach (int side in new[] { -1, 1 })
            {
                var p = new Vector3(side * 2.72f, 0, -3.12f);
                Canopy(p);
                var axis = Vector3.Left * side;
                var centre = p + Vector3.Up * 1.12f;
                _wood.Box(p + Vector3.Up * .234f, .67f, .468f, 1.43f, Maroon);
                _wood.Box(p + Vector3.Up * .474f, .694f, .075f, 1.46f, Red);
                _wood.Box(p + Vector3.Up * 1.784f, .72f, .072f, 1.52f, Oak);
                _wood.Box(p + Vector3.Up * 1.724f, .66f, .052f, 1.464f, Maroon);
                foreach (int end in new[] { -1, 1 })
                {
                    _wood.Box(p + new Vector3(0, 1.105f, end * .66f), .532f, 1.2f, .11f, Red);
                    _metal.Box(p + new Vector3(0, 1.6f, end * .66f), .556f, .034f, .127f, Leaf);
                    _metal.Box(p + new Vector3(0, .595f, end * .66f), .556f, .034f, .127f, Leaf);
                    _metal.Box(centre + new Vector3(0, .41f, end * .37f), .022f, .409f, .022f, Leaf);
                    var panel = p + new Vector3(0, .225f, end * .344f) + axis * .339f;
                    _wood.Box(panel, .016f, .363f, .632f, Red);
                    foreach (int edge in new[] { -1, 1 })
                    {
                        _metal.Box(panel + new Vector3(0, .149f * edge, 0), .026f, .022f, .573f, Leaf);
                        _metal.Box(panel + new Vector3(0, 0, .278f * edge), .026f, .28f, .018f, Leaf);
                    }
                    _metal.Disc(panel + axis * .021f, axis, .081f, .026f, Leaf);
                    _wood.Disc(centre + axis * (.274f * end), axis, .506f, .015f, new Color("237f8e"));
                    _metal.Disc(centre + axis * (.285f * end), axis, .048f, .012f, Leaf);
                    for (int i = 0; i < 32; i++)
                    {
                        float a = i * Tau / 32;
                        Vector3 ray = new(0, Cos(a), Sin(a));
                        _metal.Disc(centre + ray * .48f + axis * (.283f * end), axis, .011f, .009f, Leaf);
                    }
                    _metal.Disc(centre + axis * (.244f * end), axis, .55f, .017f, Leaf);
                }
                _wood.Disc(centre, axis, .545f, .541f, Maroon);
                // Fringe tied to the beam, clear of the drum rim.
                _wood.Box(p + Vector3.Up * 4.792f, .136f, .096f, 1.49f, Maroon);
                for (int k = 0; k < 3; k++)
                {
                    var head = p + new Vector3(0, 4.79f, .47f * (k - 1));
                    Color[] colours = [Ochre, Jade, Scarlet, Cream, Blue];
                    Vector3 Pleat(int u, int v) => head + new Vector3(.041f * Sin(u + .27f * v),
                        -2.52f + v * .252f - .07f * (1 - .1f * v) * Sin(.126f * u), (u - 12.5f) * .017f);
                    for (int i = 0; i < 25; i++)
                        for (int j = 0; j < 10; j++)
                            _silk.Face(Pleat(i, j), Pleat(i + 1, j), Pleat(i + 1, j + 1), Pleat(i, j + 1), i is 0 or 24 ? Ochre : colours[j / 2]);
                }
            }
        }

        // Bake a periodic grain at the scale of the lacquered joinery.
        // Shallow planing grooves continue along each member's longest axis.
        internal static StandardMaterial3D Lacquer()
        {
            const int n = 128;
            var depth = new float[n * n];
            var noise = new Random(772);
            for (int i = 0; i < depth.Length; i++)
            {
                float u = Tau * (i % n) / n, v = Tau * (i / n) / n;
                float grain = v * 21 + .48f * Sin(u + v) + .31f * Sin(4 * v - 2 * u);
                depth[i] = .45f * Sin(grain) + .32f * Sin(grain * 2 + u) + .23f * noise.NextSingle();
            }
            float H(int x, int y) => depth[(x + n) % n + n * ((y + n) % n)];
            var bytes = new byte[4 * depth.Length];
            for (int i = 0; i < depth.Length; i++)
            {
                int x = i % n, y = i / n;
                bytes[4 * i] = (byte)(128 + 16 * (H(x - 1, y) - H(x + 1, y)));
                bytes[4 * i + 1] = (byte)(128 + 16 * (H(x, y + 1) - H(x, y - 1)));
                bytes[4 * i + 2] = (byte)(147 + depth[i] * 12);
                bytes[4 * i + 3] = 255;
            }
            using var tile = Image.CreateFromData(n, n, false, Image.Format.Rgba8, bytes);
            tile.GenerateMipmaps();
            var map = ImageTexture.CreateFromImage(tile);
            return new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                Uv1Scale = new(3, 6, 1), NormalEnabled = true, NormalTexture = map,
                RoughnessTexture = map, RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Blue
            };
        }

        // Batch by finish and by floor. The gilt atlas uses the plain band
        // from tools/boudha/shape.py. Never map a mantra onto a piece of trim.
        private sealed class Relief(bool gilt = false)
        {
            private readonly List<Vector3> _v = [], _n = [];
            private readonly List<Vector2> _uv = [];
            private readonly List<float> _tangent = [];
            private readonly List<Color> _colour = [];
            private readonly List<int> _triangles = [];

            public void Place(Node3D root, string name, Material finish, bool shadow = true)
            {
                using var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
                arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray();
                arrays[(int)Mesh.ArrayType.Tangent] = _tangent.ToArray();
                arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
                arrays[(int)Mesh.ArrayType.Color] = _colour.ToArray();
                arrays[(int)Mesh.ArrayType.Index] = _triangles.ToArray();
                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                root.AddChild(new MeshInstance3D
                {
                    Name = name, Mesh = mesh, MaterialOverride = finish,
                    VisibilityRangeEnd = 32, VisibilityRangeEndMargin = 2,
                    CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
                });
            }

            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour)
            {
                int k = _v.Count;
                Vector3 u = b - a, v = d - a;
                var normal = u.Cross(v).Normalized();
                float w = u.Length(), h = v.Length();
                bool along = w >= h;
                Vector3 tangent = (along ? u : v).Normalized();
                void Vertex(Vector3 p, float x, float y)
                {
                    _v.Add(p);
                    _n.Add(normal);
                    _colour.Add(colour);
                    _tangent.Add(tangent.X); _tangent.Add(tangent.Y); _tangent.Add(tangent.Z); _tangent.Add(along ? 1 : -1);
                    _uv.Add(gilt ? new(x / 3, .852f + .046f * y / h) : along ? new(x, y) : new(y, x));
                }
                Vertex(a, 0, 0); Vertex(b, w, 0); Vertex(c, w, h);
                _triangles.Add(k); _triangles.Add(k + 2); _triangles.Add(k + 1);
                if (c == d) return;
                Vertex(d, 0, h);
                _triangles.Add(k); _triangles.Add(k + 3); _triangles.Add(k + 2);
            }

            public void Box(Vector3 p, float w, float h, float d, Color c)
            {
                Vector3 x = Vector3.Right * w / 2, y = Vector3.Up * h / 2, z = Vector3.Back * d / 2;
                void Side(Vector3 a, Vector3 b, Vector3 offset) =>
                    Face(p - a - b + offset, p + a - b + offset, p + a + b + offset, p - a + b + offset, c);
                Side(x, y, z); Side(-x, y, -z);
                Side(-z, y, x); Side(z, y, -x);
                Side(x, -z, y); Side(x, z, -y);
            }

            public void Disc(Vector3 p, Vector3 axis, float radius, float depth, Color c)
            {
                var a = axis.Cross(axis.Y == 0 ? Vector3.Up : Vector3.Right);
                var b = axis.Cross(a);
                var lift = axis * depth / 2;
                int count = radius > .2f ? 48 : 16;
                Vector3 Point(int i) => p + (Cos(Tau * i / count) * a + Sin(Tau * i / count) * b) * radius;
                for (int i = 0; i < count; i++)
                {
                    var l = Point(i);
                    var r = Point(i + 1);
                    Face(l - lift, r - lift, r + lift, l + lift, c);
                    Face(l + lift, r + lift, p + lift, p + lift, c);
                    Face(r - lift, l - lift, p - lift, p - lift, c);
                }
            }

            public void Arc(Vector3 p, float w, float h, float radius, float start, float end, Color c)
            {
                int count = (int)Ceiling(10 * (end - start));
                Vector3 At(int i, int j)
                {
                    float a = start + i * (end - start) / count;
                    float b = j * Tau / 8;
                    float r = radius * Cos(b);
                    return p + new Vector3((w + r) * Cos(a), (h + r) * Sin(a), radius * Sin(b));
                }
                for (int i = 0; i < count; i++)
                    for (int j = 0; j < 8; j++)
                        Face(At(i, j), At(i + 1, j), At(i + 1, j + 1), At(i, j + 1), c);
            }
        }
    }
}
