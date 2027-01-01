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
        // Tiny chased details share two short-range surfaces. The underlying
        // sill, cloth, case and carvings retain their silhouette across the room.
        private readonly Relief _inlay = new(), _wire = new(gilt: true);
        private static readonly Color Aged = new("be8945"), Turquoise = new("26b8ae"),
            Cinnabar = new("ca432d"), Wine = new("501723"), Midnight = new("152b4f");

        internal void Furnish(Material lacquer, bool upper)
        {
            float half = upper ? 3.95f : 2.8f, height = upper ? 4.25f : 3.6f;
            Cabinet(half, height, upper ? 7 : 5);
            if (upper)
            {
                // Keep the original high resolution hands, face, lotus and baked
                // normals. The hat and the two layers over the shoulders are new.
                Drum();
                ImageAt(Figures.Fearless, 0, 2.22f, height, true);
                foreach (int side in new[] { -1, 1 })
                    ImageAt(side < 0 ? Figures.Gilt : Figures.Teaching, side * 2.66f, 1.79f, height, false);
            }
            else
            {
                ImageAt(Figures.Gilt, 0, 1.86f, height, false);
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
            _wire.Place(room, "Filigree", kit.Gilt, false, 12);
            _inlay.Place(room, "Inlays", lacquer, false, 12);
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
            _wood.Bevel(new(0, .84f, -6.77f), 2 * half, .056f, 1.54f, .011f, Oak);
            _wood.Bevel(new(0, .09f, -6.78f), 2 * half, .18f, 1.4f, .017f, Black);
            _metal.Bevel(new(0, .837f, -6.004f), 2 * half - .08f, .013f, .01f, .003f, Leaf);
            _wood.Bevel(new(0, .173f, -6.138f), 2 * half - .02f, .07f, .18f, .014f, Red);
            _metal.Bevel(new(0, .202f, -6.08f), 2 * half - .04f, .016f, .057f, .006f, Aged);
            _metal.Box(new(0, .779f, -6.108f), 2 * half - .04f, .038f, .106f, Leaf);
            float span = 2 * half / panels;
            for (int i = 0; i < panels; i++)
            {
                float x = -half + span * (.5f + i);
                _wood.Bevel(new(x, .465f, -6.14f), span - .075f, .51f, .064f, .012f, Maroon);
                foreach (int side in new[] { -1, 1 })
                {
                    _wood.Bevel(new(x, .465f + side * .23f, -6.09f), span - .09f, .06f, .044f, .008f, Oak);
                    _wood.Bevel(new(x + side * (span / 2 - .08f), .465f, -6.091f), .055f, .40f, .043f, .008f, Oak);
                    _metal.Box(new(x, .465f + side * .185f, -6.094f), span - .22f, .024f, .03f, Leaf);
                    _metal.Box(new(x + side * (span / 2 - .12f), .465f, -6.094f), .02f, .346f, .03f, Leaf);
                    var scroll = new Vector3(x + side * .257f, .465f, -6.107f);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        var p = scroll + Vector3.Up * (k * .071f);
                        _wire.Arc(p, .113f, .065f, .008f, 0, Tau, Aged);
                        var bud = p + Vector3.Right * (side * .042f);
                        Blossom(bud, .049f);
                    }
                    _wood.Bevel(new(x + side * (span / 2 - .036f), .465f, -6.13f),
                        .044f, .51f, .072f, .008f, Cinnabar);
                }
                _wood.Disc(new(x, .465f, -6.106f), Vector3.Back, .16f, .015f, Midnight);
                _metal.Ring(new(x, .465f, -6.099f), Vector3.Back, .158f, .009f, Leaf, 48);
                Blossom(new(x, .465f, -6.098f), .145f);
            }
            foreach (int side in new[] { -1, 1 })
            {
                _wood.Box(new(side * (half - .07f), height / 2, -6.9f), .14f, height, 1.18f, Red);
                Post(side * (half - .087f), height);
            }
            _wood.Bevel(new(0, height - .08f, -6.88f), 2 * half, .16f, 1.29f, .023f, Red);
            _wood.Box(new(0, height - .196f, -6.84f), 2 * half - .03f, .074f, 1.21f, Black);
            _metal.Box(new(0, height - .105f, -6.23f), 2 * half, .062f, .062f, Leaf);
            _wood.Bevel(new(0, height - .041f, -6.233f), 2 * half, .071f, .162f, .012f, Maroon);
            _metal.Bevel(new(0, height - .062f, -6.155f), 2 * half - .038f, .015f, .017f, .004f, Aged);
            for (int i = 0; i < panels * 5; i++)
            {
                float x = -half + (i + .5f) * span / 5;
                _wood.Bevel(new(x, height - .18f, -6.205f), .18f, .104f, .075f, .016f, Red);
                _wire.Bead(new(x, height - .181f, -6.168f), Vector3.Back, .032f, .013f, Leaf);
            }
            _glass.Face(new(-half + .1f, .868f, -6.312f), new(half - .1f, .868f, -6.312f),
                new(half - .1f, height - .22f, -6.312f), new(-half + .1f, height - .22f, -6.312f), Colors.White);
        }

        private void Post(float x, float height)
        {
            _wood.Bevel(new(x, height / 2, -6.34f), .146f, height - .25f, .176f, .014f, Black);
            _metal.Bevel(new(x, height / 2, -6.237f), .095f, height - .29f, .036f, .012f, Aged);
            foreach (int s in new[] { -1, 1 })
                _metal.Bevel(new(x + s * .053f, height / 2 + .30f, -6.25f), .016f, height - 1.32f, .038f, .006f, Leaf);
            for (int i = 0; i < 13; i++)
            {
                var flower = new Vector3(x, 1.18f + i * (height - 1.69f) / 12, -6.219f);
                _wire.Bead(flower, Vector3.Up, .017f, .071f, Leaf);
                _inlay.Bead(flower + Vector3.Back * .012f, Vector3.Back, .016f, .013f, i % 2 == 0 ? Turquoise : Cinnabar);
            }
            foreach (float y in new[] { .95f, 1.05f, height - .4f, height - .32f })
                _metal.Box(new(x, y, -6.325f), .17f, .053f, .24f, Leaf);
        }

        // Eight petals cut from the ground, with a raised spine where the
        // sloping halves meet. A separate cabochon sits inside the gold bezel.
        private void Blossom(Vector3 p, float r)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = k * PI / 4;
                var radial = new Vector3(Sin(a), Cos(a), 0);
                var across = new Vector3(Cos(a), -Sin(a), 0);
                Vector3 Petal(int i, int j)
                {
                    float t = i / 6f;
                    float belly = Sin(PI * t);
                    return p + r * (radial * (.14f + .86f * t) +
                        across * (j * (.008f + belly * (.13f + .13f * t))) +
                        Vector3.Back * (.012f + belly * (j == 0 ? .26f : .066f)));
                }
                for (int i = 0; i < 6; i++)
                    for (int j = -1; j <= 0; j++)
                        _wire.Face(Petal(i, j), Petal(i, j + 1), Petal(i + 1, j + 1), Petal(i + 1, j), j == 0 ? Leaf : Aged);
            }
            _wire.Ring(p + Vector3.Back * (.098f * r), Vector3.Back, r * .24f, r * .079f, Leaf, 16);
            _inlay.Bead(p + Vector3.Back * (.095f * r), Vector3.Back, r * .192f, r * .18f, Turquoise, 12);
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
                    _silk.Bevel(new(x, .481f, z), .236f, .082f, .497f, .013f, Ochre);
                    // A raised flap caught under the two woven ties.
                    _silk.Bevel(new(x + .034f, .521f, z), .132f, .006f, .471f, .002f, new Color("f5bf48"));
                    _silk.Box(new(x - .03f, .524f, z), .009f, .002f, .472f, Scarlet);
                    foreach (float strap in new[] { -.156f, .156f })
                    {
                        _silk.Bevel(new(x, .484f, z + strap), .243f, .088f, .017f, .005f, Maroon);
                        _silk.Box(new(x, .528f, z + strap), .233f, .002f, .004f, Cream);
                        _silk.Bead(new(x + .031f, .528f, z + strap), Vector3.Right, .007f, .017f, Red);
                    }
                }
                _wood.Bevel(new(x, .419f, z), .56f, .042f, step - .005f, .009f, Oak);
                _wood.Bevel(new(x - Sign(x) * .26f, .449f, z), .037f, .022f, step - .005f, .006f, Red);
                _wood.Bevel(new(x, .36f, z), .508f, .076f, step - .06f, .008f, Red);
                _metal.Bevel(new(x, .37f, z), .52f, .014f, step - .04f, .005f, Aged);
                foreach (int side in new[] { -1, 1 })
                {
                    float tread = z + side * (step * .5f - .079f);
                    _wood.Bevel(new(x, .035f, tread), .498f, .07f, .092f, .013f, Black);
                    var panel = new Vector3(x + .191f * side, .20f, z);
                    var outward = Vector3.Right * side;
                    _wood.Bevel(panel, .045f, .212f, step - .205f, .01f, Wine);
                    _wood.Bevel(panel + outward * .022f, .019f, .165f, step - .255f, .007f, Red);
                    _metal.Bevel(panel + Vector3.Up * .109f, .068f, .013f, step - .206f, .004f, Leaf);
                    _metal.Bevel(panel - Vector3.Up * .103f, .068f, .016f, step - .206f, .004f, Aged);
                    SideCarving(panel + outward * .032f, outward, .068f);
                    foreach (int edge in new[] { -1, 1 })
                    {
                        var leg = new Vector3(x + .197f * edge, .195f, tread);
                        _wood.Bevel(leg, .069f, .28f, .07f, .011f, Oak);
                        _metal.Bevel(leg + Vector3.Up * .103f, .082f, .022f, .082f, .007f, Aged);
                        _wood.Bevel(leg - Vector3.Up * .11f, .089f, .036f, .081f, .008f, Maroon);
                        _wire.Bead(leg + Vector3.Back * (side * .035f), Vector3.Back, .012f, .006f, Leaf);
                    }
                }
                _wood.Bevel(new(x, .17f, z), .06f, .055f, step - .14f, .006f, Oak);
                foreach (int end in new[] { -1, 1 })
                    _wood.Bevel(new(x, .17f, z + end * (step * .5f - .079f)), .36f, .054f, .04f, .006f, Oak);
            }
        }

        private void SideCarving(Vector3 p, Vector3 axis, float r)
        {
            _wire.Ring(p, axis, r * .90f, r * .085f, Aged);
            _inlay.Bead(p + axis * (r * .064f), axis, r * .23f, r * .18f, Turquoise);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Tau / 8;
                var ray = new Vector3(0, Sin(a), Cos(a));
                _wire.Bead(p + ray * (r * .51f), ray, r * .132f, r * .34f, Leaf);
            }
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < 5; i++)
                {
                    var ray = new Vector3(0, i % 2 == 0 ? .6f : -.6f, .8f * side);
                    _wire.Bead(p + Vector3.Back * (side * r * (1.24f + i * .26f)), ray, r * .11f, r * .37f, Aged);
                }
        }

        private void ImageAt(string who, float x, float size, float cabinetHeight, bool guru)
        {
            const float seat = .868f;
            var foot = new Vector3(x, seat, -7.04f);
            figures.Put(room, who, new Figure(foot, 0, size, Coat.Gilt, .135f, .06f));
            // Each seated figure's own origin is at the *top* of its lotus.
            float baseY = who == Figures.Gilt ? .135f : who == Figures.Teaching ? .125f : .12f;
            var lap = foot + Vector3.Up * (baseY * size);
            var nimbus = new Vector3(x, lap.Y + .805f * size, -7.448f);
            _wood.Disc(nimbus, Vector3.Back, size * .34f, .026f, Midnight);
            _wood.Disc(nimbus + Vector3.Back * .017f, Vector3.Back, size * .275f, .012f, x == 0 ? Blue : Jade);
            foreach (float r in new[] { .254f, .276f, .337f })
                _metal.Ring(nimbus + Vector3.Back * .023f, Vector3.Back, size * r, .013f, Leaf, 80);
            for (int i = 0; i < 36; i++)
            {
                float a = Tau * i / 36;
                var ray = new Vector3(Cos(a), Sin(a), 0);
                var tip = nimbus + ray * (size * .307f) + Vector3.Back * .014f;
                _wire.Bead(tip, ray, size * .019f, size * .029f, Aged);
                _inlay.Bead(tip + Vector3.Back * (size * .014f), Vector3.Back, size * .013f,
                    .019f, i % 2 == 0 ? Cinnabar : Turquoise);
            }
            // The carved torana rises from the seat beside the knees.
            float span = size * .51f;
            float high = seat + size * .635f;
            var arch = new Vector3(x, high, -7.375f);
            foreach (int side in new[] { -1, 1 })
            {
                var column = new Vector3(x + side * span, (high + seat) / 2, arch.Z);
                _wood.Bevel(column, .26f, high - seat, .125f, .026f, Red);
                foreach (int edge in new[] { -1, 1 })
                    _metal.Bevel(column + new Vector3(edge * .112f, 0, .06f), .034f, high - seat, .045f, .012f, Leaf);
                for (int i = 0; i < 5; i++)
                {
                    var medallion = new Vector3(column.X, seat + (i + .52f) / 5 * (high - seat), arch.Z + .062f);
                    _metal.Ring(medallion, Vector3.Back, .093f, .012f, Aged);
                    Blossom(medallion, .085f);
                }
            }
            // Allow for the 0.23 m cornice and the furthest leaf at the apex.
            float tall = Min(span * 1.27f, cabinetHeight - high - .45f);
            _metal.Arc(arch, span, tall, .096f, 0, PI, Aged);
            foreach (int side in new[] { -1, 1 })
                _metal.Arc(arch + Vector3.Back * .04f, span + side * .105f, tall + side * .105f, .029f, 0, PI, Leaf);
            for (int i = 0; i < 23; i++)
            {
                float a = (i + .5f) * PI / 23;
                var pos = arch + new Vector3(Cos(a) * span, Sin(a) * tall, .094f);
                _inlay.Bead(pos, Vector3.Back, .065f, .016f, Wine, 12);
                Blossom(pos + Vector3.Back * .013f, .063f);
                var rim = pos + new Vector3(Cos(a) * .129f, Sin(a) * .129f, -.05f);
                _wire.Bead(rim, new(Cos(a), Sin(a), 0), .045f, .086f, Leaf, 12);
            }
            if (guru) LotusHat(lap, size);
            Stole(lap, size, guru);
            if (guru) FestivalRobe(lap, size);
        }

        private void FestivalRobe(Vector3 lap, float size)
        {
            // Two cloths on the Guru. The lower brocade falls over the
            // seated knees, below the open hand. The ochre scarf passes
            // over the right shoulder and across the front of the torso.
            Vector3 Skirt(int i, int j)
            {
                float u = i / 72f - .5f, t = j / 18f;
                // Crossed shins and the raised band in buddhas.py reach
                // Z 0.26. Turn the cloth over their crest before tucking
                // it in below the hand. Keep the pleat valleys out of the gold.
                float edge = Pow(Abs(2 * u), 4);
                float folds = .009f * Cos(23 * PI * u + t) + .004f * Cos(46 * PI * u + t * 2);
                float turn = Mathf.SmoothStep(.82f, 1, t);
                float front = .289f - .043f * edge + folds;
                return lap + size * new Vector3(u * (.785f - .026f * t),
                    .003f + (.188f + edge * .017f) * t + .007f * Sin(PI * u * 5),
                    front - (.018f + .044f * edge) * turn - .021f * Pow(1 - t, 3));
            }
            for (int i = 0; i < 72; i++)
                for (int j = 0; j < 18; j++)
                {
                    var dye = j is 1 or 3 or 16 || i is 2 or 69 ? Ochre :
                        j < 4 ? Midnight : (i + j / 2) % 9 == 0 ? Red : Maroon;
                    _silk.Face(Skirt(i, j), Skirt(i + 1, j), Skirt(i + 1, j + 1), Skirt(i, j + 1), dye);
                }
            Vector3 Sash(int i, int j)
            {
                float u = i / 32f - .5f, t = j / 32f;
                float folds = .008f * Sin(23 * u + 2.8f * t) + .005f * Sin(39 * u + 3 * t);
                return lap + size * new Vector3(.127f - .219f * t + .14f * u,
                    .259f + .399f * t + .032f * u, .225f - .126f * t + .031f * Sin(t * PI) + folds);
            }
            for (int i = 0; i < 32; i++)
                for (int j = 0; j < 32; j++)
                {
                    var dye = i is 0 or 31 or 5 or 26 ? Maroon : i is 2 or 28 || j is 2 or 4 ? Cream : Ochre;
                    _silk.Face(Sash(i, j), Sash(i + 1, j), Sash(i + 1, j + 1), Sash(i, j + 1), dye);
                }
            for (int j = 5; j < 31; j += 4)
                Blossom(Sash(15, j) + Vector3.Back * .003f, .043f);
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
            const int sections = 80;
            for (int i = 0; i < sections; i++)
                for (int j = 1; j < rows.Length; j++)
                {
                    Vector3 At(int a, int b) => P(a * Tau / sections, rows[b].H, rows[b].R);
                    _silk.Face(At(i, j - 1), At(i + 1, j - 1), At(i + 1, j), At(i, j), rows[j - 1].Tint);
                }
            // Raised front panels of the lotus cap. Separate nested borders
            // wrap back around the crown above the dark brow band.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 Lapel(int i, int j)
                {
                    float t = i / 30f, v = j / 12f;
                    float a = side * (t * 1.83f + .071f * v);
                    float edge = .018f * Sin(t * PI) + .018f * t;
                    return P(a, .925f + v * (.05f + edge), .125f + v * .032f + .005f * Sin(PI * v));
                }
                for (int i = 0; i < 30; i++)
                    for (int j = 0; j < 12; j++)
                    {
                        var tint = j is 0 or 10 || i == 29 ? Ochre : j is 2 or 9 ? Cinnabar : Maroon;
                        _silk.Face(Lapel(i, j), Lapel(i + 1, j), Lapel(i + 1, j + 1), Lapel(i, j + 1), tint);
                    }
            }
            Vector3 crest = P(0, .96f, .156f);
            _metal.Ring(crest, Vector3.Back, .084f, .012f, Leaf, 32);
            Blossom(crest + Vector3.Back * .005f, .082f);
            _inlay.Bead(crest + Vector3.Back * .027f, Vector3.Back, .037f, .022f, Turquoise, 16);
            for (int i = 0; i < 40; i++)
            {
                float angle = Tau * i / 40;
                _wire.Bead(P(angle, .966f, .155f), Vector3.Up, .012f, .019f, Leaf);
                _wire.Bead(P(angle, .912f, .117f), Vector3.Up, .008f, .008f, Aged);
            }
            foreach (int side in new[] { -1, 1 })
            {
                var ear = lap + scale * new Vector3(.089f * side, .716f, .014f);
                _metal.Ring(ear, Vector3.Back, .05f, .01f, Leaf, 40);
                _inlay.Bead(ear - Vector3.Up * .063f, Vector3.Up, .018f, .031f, Turquoise, 12);
                _wire.Ring(ear - Vector3.Up * .063f, Vector3.Up, .018f, .004f, Aged);
            }
            var spire = lap + Vector3.Up * (1.098f * scale);
            _metal.Disc(spire, Vector3.Up, .067f, .041f, Leaf);
            _metal.Disc(spire + Vector3.Up * .077f, Vector3.Up, .021f, .135f, Leaf);
            _metal.Bead(spire + Vector3.Up * .161f, Vector3.Up, .046f, .064f, Aged, 16);
            _wire.Ring(spire + Vector3.Up * .135f, Vector3.Up, .05f, .012f, Leaf);
            _inlay.Bead(spire + Vector3.Up * .212f, Vector3.Up, .019f, .033f, Cinnabar, 12);
            // Fine dark moustache tapering into the cheeks above the lip.
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < 10; i++)
                {
                    Vector3 Tip(int k, float thickness)
                    {
                        float t = k * .1f;
                        return lap + new Vector3(side * (.005f + t * .042f),
                            .764f - .012f * Sin(t * 3.8f) + thickness * (1 - .95f * t), .094f - .017f * t * t) * scale;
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
                    if (i > 0)
                    {
                        _wood.Bevel(new(1.90f * side, y - .022f, -6.946f), 1.48f, .044f, .79f, .008f, Oak);
                        _metal.Bevel(new(1.90f * side, y - .018f, -6.55f), 1.48f, .015f, .014f, .004f, Aged);
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        float x = (1.38f + .352f * k) * side;
                        row[k] = new Figure(new(x, y, -6.72f), 0, .339f, Coat.Gilt, .18f + .03f * (i + k), .11f);
                        _wood.Bevel(new(x, y + .216f, -6.972f), .344f, .438f, .042f, .009f, Wine);
                        _metal.Arc(new(x, y + .26f, -6.946f), .151f, .151f, .008f, 0, PI, Leaf);
                        if (k > 0)
                            _wood.Bevel(new(x - .176f * side, y + .22f, -6.831f), .018f, .44f, .298f, .006f, Oak);
                    }
                    figures.Put(room, Figures.Gilt, row);
                }
        }

        private void Offerings(bool upper)
        {
            var cups = new List<Transform3D>();
            var waters = new List<Transform3D>();
            foreach (int side in new[] { -1, 1 })
            {
                var bowls = At(side * .43f, .868f, -6.146f);
                waters.Add(bowls);
                // Match the profile of the seven small water bowls in court.py.
                for (int i = -3; i <= 3; i++)
                {
                    var foot = bowls.Origin + Vector3.Right * (.088f * i);
                    _wire.Ring(foot + Vector3.Up * .0395f, Vector3.Up, .039f, .0016f, Leaf, 32);
                    _wire.Ring(foot + Vector3.Up * .014f, Vector3.Up, .029f, .0017f, Aged);
                }
                for (int i = 0; i < 6; i++)
                {
                    var cup = At(side * (1.36f + .153f * i), .868f, -6.14f);
                    cups.Add(cup);
                    _wire.Ring(cup.Origin + Vector3.Up * .087f, Vector3.Up, .044f, .0023f, Leaf, 32);
                    _wire.Ring(cup.Origin + Vector3.Up * .032f, Vector3.Up, .010f, .0031f, Aged);
                }
                if (upper)
                {
                    var tray = At(side * 2.67f, .868f, -6.157f);
                    kit.Put(room, "Plate", tray, 5, 20);
                    _wire.Ring(tray.Origin + Vector3.Up * .026f, Vector3.Up, .148f, .0036f, Leaf, 64);
                    Flowers(new Vector3(side * 3.37f, .868f, -6.156f));
                }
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

        private void Flowers(Vector3 foot)
        {
            _metal.Disc(foot + Vector3.Up * .012f, Vector3.Up, .082f, .024f, Aged);
            _wood.Bead(foot + Vector3.Up * .122f, Vector3.Up, .091f, .134f, Midnight, 24);
            _metal.Disc(foot + Vector3.Up * .255f, Vector3.Up, .048f, .108f, Aged);
            _metal.Ring(foot + Vector3.Up * .306f, Vector3.Up, .048f, .009f, Leaf, 32);
            _metal.Ring(foot + Vector3.Up * .118f, Vector3.Up, .091f, .006f, Leaf, 32);
            for (int i = -3; i <= 3; i++)
            {
                var stem = new Vector3(i * .065f, .40f - .021f * Abs(i) + .036f * Cos(i * 4), .053f * Sin(4 * i));
                var root = foot + Vector3.Up * .289f;
                var bloom = root + stem;
                _wood.Bead(root + stem / 2, stem.Normalized(), .007f, stem.Length() * .52f, Jade);
                var leaf = new Vector3(.046f * (i % 2 == 0 ? 1 : -1), .068f, .014f);
                _wood.Bead(root + stem * .45f + leaf / 2, leaf.Normalized(), .016f, .059f, Jade);
                for (int k = 0; k < 11; k++)
                {
                    float a = k * Tau / 11;
                    var ray = new Vector3(Cos(a), Sin(a), .34f).Normalized();
                    _silk.Bead(bloom + ray * .033f, ray, .013f, .032f, i % 2 == 0 ? Cream : Cinnabar);
                }
                _silk.Bead(bloom, Vector3.Back, .029f, .028f, Ochre, 12);
            }
        }

        private void Banner(float x, float top, int side)
        {
            // Overlapping pleats gathered at a narrow head, striped woven ends.
            Color[] stripes = [Ochre, Jade, Scarlet, Cream, Blue];
            float width = top > 4 ? .315f : .252f;
            _wood.Bevel(new(x, top - .25f, -6.168f), width + .11f, .056f, .145f, .011f, Maroon);
            _metal.Bevel(new(x, top - .236f, -6.097f), width + .085f, .019f, .014f, .004f, Leaf);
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
            for (int i = 0; i < 40; i++)
            {
                var foot = Fold(i, 0).Lerp(Fold(i + 1, 0), .5f);
                Fringe(foot, .081f + .014f * Sin(i * 1.9f), i, i % 5 == 0 ? Scarlet : Ochre);
                for (int j = 5; j < 25; j += 5)
                {
                    var a = Fold(i, j) + Vector3.Back * .002f;
                    var b = Fold(i + 1, j) + Vector3.Back * .002f;
                    _silk.Face(a, b, b + Vector3.Up * .01f, a + Vector3.Up * .01f, Cream);
                }
            }
        }

        private void Fringe(Vector3 foot, float length, int i, Color colour)
        {
            Vector3 Strand(int k, int edge)
            {
                float t = k / 6f;
                return foot + Vector3.Down * (length * t) +
                    new Vector3(.005f * Sin(i * 2 + 3 * t) * t, 0, .003f * Cos(i + t) * t) +
                    new Vector3(.0026f, 0, .0031f) * (edge * (.56f + .44f * t));
            }
            for (int k = 0; k < 6; k++)
                _silk.Face(Strand(k, -1), Strand(k, 1), Strand(k + 1, 1), Strand(k + 1, -1), colour);
            if (i % 3 == 0) _wire.Bead(foot, Vector3.Up, .0055f, .009f, Aged);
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
            _metal.Bevel(p, .731f, .019f, 1.533f, .005f, Leaf);
            _wood.Bevel(p + Vector3.Up * .246f, .464f, .023f, 1.185f, .006f, Maroon);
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
                _wood.Bevel(p + Vector3.Up * .234f, .67f, .468f, 1.43f, .015f, Maroon);
                _wood.Bevel(p + Vector3.Up * .474f, .694f, .075f, 1.46f, .014f, Cinnabar);
                _wood.Bevel(p + Vector3.Up * 1.784f, .72f, .072f, 1.52f, .011f, Red);
                _wood.Bevel(p + Vector3.Up * 1.724f, .66f, .052f, 1.464f, .009f, Maroon);
                foreach (int end in new[] { -1, 1 })
                {
                    var post = p + new Vector3(0, 1.105f, end * .66f);
                    _wood.Bevel(post, .532f, 1.2f, .11f, .018f, Red);
                    foreach (float level in new[] { .595f, 1.6f })
                        _metal.Bevel(p + new Vector3(0, level, end * .66f), .556f, .034f, .127f, .007f, Leaf);
                    _metal.Bevel(centre + new Vector3(0, .41f, end * .37f), .022f, .409f, .022f, .005f, Aged);
                    var normal = axis * end;
                    for (int k = -6; k <= 6; k++)
                        _wire.Bead(p + new Vector3(0, 1.776f, k * .111f) + normal * .357f,
                            normal, .019f, .009f, Leaf);
                    foreach (int face in new[] { -1, 1 })
                    {
                        var outwards = axis * face;
                        var panel = p + new Vector3(0, .225f, end * .344f) + outwards * .339f;
                        _wood.Bevel(panel, .016f, .363f, .632f, .006f, Red);
                        foreach (int edge in new[] { -1, 1 })
                        {
                            _metal.Bevel(panel + new Vector3(0, .149f * edge, 0), .026f, .022f, .573f, .006f, Leaf);
                            _metal.Bevel(panel + new Vector3(0, 0, .278f * edge), .026f, .28f, .018f, .005f, Leaf);
                        }
                        SideCarving(panel + outwards * .008f, outwards, .102f);
                        for (int i = -3; i <= 3; i++)
                        {
                            var jewel = post + outwards * .266f + Vector3.Up * (.135f * i);
                            _wire.Bead(jewel, Vector3.Up, .019f, .055f, Aged);
                            _inlay.Bead(jewel + outwards * .016f, outwards, .012f, .009f, Turquoise);
                        }
                    }
                    var faceCentre = centre + normal * .282f;
                    _wood.Disc(centre + normal * .274f, axis, .506f, .015f, new Color("218998"));
                    _wood.Ring(faceCentre - normal * .014f, axis, .512f, .016f, Black, 96);
                    _metal.Ring(faceCentre - normal * .01f, axis, .536f, .007f, Aged, 96);
                    _metal.Ring(faceCentre, axis, .048f, .004f, Leaf, 36);
                    _wood.Bead(faceCentre, axis, .044f, .011f, Cinnabar, 24);
                    for (int i = 0; i < 32; i++)
                    {
                        float a = i * Tau / 32;
                        Vector3 ray = new(0, Cos(a), Sin(a));
                        _wire.Bead(faceCentre + ray * .48f, axis, .011f, .006f, Leaf);
                    }
                    _metal.Ring(centre + normal * .244f, axis, .545f, .009f, Leaf, 96);
                    _wood.Ring(centre + normal * .205f, axis, .545f, .014f, Red, 96);
                }
                _wood.Disc(centre, axis, .545f, .541f, Maroon);
                // Fringe tied to the beam, clear of the drum rim.
                _wood.Box(p + Vector3.Up * 4.792f, .136f, .096f, 1.49f, Maroon);
                for (int k = 0; k < 3; k++)
                {
                    var head = p + new Vector3(0, 4.79f, .47f * (k - 1));
                    Color[] colours = [Ochre, Jade, Scarlet, Cream, Blue];
                    Vector3 Pleat(int u, int v) => head + new Vector3(.043f * Sin(u * .5f + .091f * v + k * .72f),
                        -2.52f + v * .084f - .07f * (1 - v / 30f) * Sin(.063f * u), (u - 25) * .0085f);
                    for (int i = 0; i < 50; i++)
                    {
                        Fringe(Pleat(i, 0), .072f + .013f * Cos(i), i, i % 5 == 0 ? Cream : Ochre);
                        for (int j = 0; j < 30; j++)
                        {
                            var dye = i is 0 or 49 ? Ochre : colours[j / 6];
                            _silk.Face(Pleat(i, j), Pleat(i + 1, j), Pleat(i + 1, j + 1), Pleat(i, j + 1), dye);
                        }
                    }
                }
            }
        }

        // Bake a periodic grain at the scale of the lacquered joinery.
        // Shallow planing grooves continue along each member's longest axis.
        internal static StandardMaterial3D Lacquer()
        {
            const int n = 256;
            var depth = new float[n * n];
            var noise = new Random(772);
            for (int i = 0; i < depth.Length; i++)
            {
                float u = Tau * (i % n) / n, v = Tau * (i / n) / n;
                float grain = v * 21 + .48f * Sin(u + v) + .31f * Sin(4 * v - 2 * u);
                depth[i] = .45f * Sin(grain) + .32f * Sin(grain * 2 + u) +
                    .11f * Sin(grain * 4 + u) + .16f * noise.NextSingle();
            }
            float H(int x, int y) => depth[(x + n) % n + n * ((y + n) % n)];
            var bytes = new byte[4 * depth.Length];
            var stain = new byte[3 * depth.Length];
            for (int i = 0; i < depth.Length; i++)
            {
                int x = i % n, y = i / n;
                bytes[4 * i] = (byte)(128 + 24 * (H(x - 1, y) - H(x + 1, y)));
                bytes[4 * i + 1] = (byte)(128 + 24 * (H(x, y + 1) - H(x, y - 1)));
                bytes[4 * i + 2] = (byte)(147 + depth[i] * 12);
                bytes[4 * i + 3] = 255;
                float value = .52f - .43f * depth[i];
                stain[3 * i] = (byte)(255 - 21 * value);
                stain[3 * i + 1] = (byte)(255 - 26 * value);
                stain[3 * i + 2] = (byte)(255 - 30 * value);
            }
            using var tile = Image.CreateFromData(n, n, false, Image.Format.Rgba8, bytes);
            tile.GenerateMipmaps();
            var map = ImageTexture.CreateFromImage(tile);
            using var colour = Image.CreateFromData(n, n, false, Image.Format.Rgb8, stain);
            colour.GenerateMipmaps();
            return new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                AlbedoTexture = ImageTexture.CreateFromImage(colour),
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

            public void Place(Node3D root, string name, Material finish, bool shadow = true, float reach = 32)
            {
                using var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                if (gilt)
                {
                    // The gilt shader interprets the second UV's Y as satin
                    // roughness. Leave polished ridges bright while darkening
                    // down-facing recesses and the sheltered backs of leaves.
                    var wear = new Vector2[_v.Count];
                    for (int i = 0; i < wear.Length; i++)
                    {
                        Vector3 at = _v[i];
                        float recess = 1 - Mathf.SmoothStep(-.64f, .26f, _n[i].Y);
                        float cloud = .5f + .25f * Sin(at.X * 27 + at.Z * 13) + .25f * Cos(at.Y * 19 - at.Z * 37);
                        float stain = recess * (.24f + .76f * cloud);
                        wear[i] = new(0, .16f + .74f * stain);
                        _colour[i] *= new Color(1 - .26f * stain, 1 - .35f * stain, 1 - .39f * stain, 1 - .29f * stain);
                    }
                    arrays[(int)Mesh.ArrayType.TexUV2] = wear;
                }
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
                    VisibilityRangeEnd = reach, VisibilityRangeEndMargin = 2,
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

            // Indexed rings share vertices, including their analytic normals.
            // The axis can face up, out of a cabinet, or along a drum axle.
            private void Round(Vector3 p, Vector3 axis, float radius, float depth, float hole,
                Color c, int sides, int rows)
            {
                var x = axis.Cross(Abs(axis.Y) < .95f ? Vector3.Up : Vector3.Right).Normalized();
                var y = axis.Cross(x);
                int start = _v.Count;
                bool ring = hole > 0;
                for (int j = 0; j <= rows; j++)
                {
                    float lat = ring ? Tau * j / rows : PI * (j / (float)rows - .5f);
                    float r = hole + radius * Cos(lat);
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = Tau * i / sides;
                        var ray = x * Cos(angle) + y * Sin(angle);
                        var along = axis.Cross(ray);
                        _v.Add(p + ray * r + axis * (depth * Sin(lat)));
                        _n.Add((ray * (depth * Cos(lat)) + axis * (radius * Sin(lat))).Normalized());
                        _tangent.Add(along.X); _tangent.Add(along.Y); _tangent.Add(along.Z); _tangent.Add(1);
                        _uv.Add(gilt ? new(.35f + ray.X * .015f, .875f + .017f * Sin(lat)) :
                            new(r * angle, lat * depth));
                        _colour.Add(c);
                        if (j == rows) continue;
                        int a = start + j * sides + i, b = start + j * sides + (i + 1) % sides;
                        if (ring || j > 0) { _triangles.Add(a); _triangles.Add(b + sides); _triangles.Add(b); }
                        if (ring || j < rows - 1) { _triangles.Add(a); _triangles.Add(a + sides); _triangles.Add(b + sides); }
                    }
                }
            }

            public void Bead(Vector3 p, Vector3 axis, float r, float depth, Color c, int sides = 8) =>
                Round(p, axis, r, depth, 0, c, sides, sides > 10 ? 8 : 5);

            public void Ring(Vector3 p, Vector3 axis, float r, float wire, Color c, int sides = 24) =>
                Round(p, axis, wire, wire, r, c, sides, 6);

            // Six inset fields, twelve sloping arrises and the eight corner cuts.
            // Keep the original outer dimensions for contact with adjacent pieces.
            public void Bevel(Vector3 p, float w, float h, float d, float cut, Color c)
            {
                var hsize = new Vector3(w, h, d) * .5f;
                var inner = hsize - Vector3.One * cut;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 Axis(int i) => i % 3 == 0 ? Vector3.Right : i % 3 == 1 ? Vector3.Up : Vector3.Back;
                    var a = Axis(k);
                    var b = Axis(k + 1);
                    var t = Axis(k + 2) * inner;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var centre = p + a * hsize * s;
                        var side = b * inner * s;
                        Face(centre - side - t, centre + side - t, centre + side + t, centre - side + t, c);
                        for (int u = -1; u <= 1; u += 2)
                        {
                            var edge = p + (a * s + b * u) * inner;
                            var m = edge + a * (cut * s);
                            var n = edge + b * (cut * u);
                            var offset = t * (s * u);
                            Face(m - offset, n - offset, n + offset, m + offset, c.Lightened(.055f));
                            if (k != 0) continue;
                            for (int f = -1; f <= 1; f += 2)
                            {
                                var tip = edge + (t + Vector3.Back * cut) * f;
                                var l = m + t * f;
                                var r = n + t * f;
                                if (f * s * u < 0) (r, l) = (l, r);
                                Face(l, r, tip, tip, c.Lightened(.08f));
                            }
                        }
                    }
                }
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
                int count = radius > .2f ? 96 : radius > .04f ? 32 : 16;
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
                int count = (int)Ceiling((w < .2f ? 5 : 22) * (end - start));
                Vector3 At(int i, int j)
                {
                    float a = start + i * (end - start) / count;
                    float b = j * Tau / 12;
                    float r = radius * Cos(b);
                    return p + new Vector3((w + r) * Cos(a), (h + r) * Sin(a), radius * Sin(b));
                }
                for (int i = 0; i < count; i++)
                    for (int j = 0; j < 12; j++)
                        Face(At(i, j), At(i + 1, j), At(i + 1, j + 1), At(i, j + 1), c);
            }
        }
    }
}
