using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Hall
{
    private readonly Color _indigo = new("201a51"), _honey = new("c47b26"), _scarf = new("fff7e1"),
        _edge = new("ffe799"), _inside = new("42141d");
    private readonly HashSet<Mesh> _altarClose = [];

    /// <summary>Batch the carved and folded surfaces by finish. Only tiny relief,
    /// the stamens and the extra veins are retired at the far end of the hall.</summary>
    private sealed class Openwork
    {
        private sealed class Sheet
        {
            internal readonly List<Vector3> Positions = [], Normals = [];
            internal readonly List<Vector2> Texels = [];
            internal readonly List<Color> Colours = [];
            internal readonly List<int> Index = [];

            internal Mesh Commit()
            {
                using var data = new Godot.Collections.Array();
                data.Resize((int)Mesh.ArrayType.Max);
                data[(int)Mesh.ArrayType.Vertex] = Positions.ToArray();
                data[(int)Mesh.ArrayType.Normal] = Normals.ToArray();
                data[(int)Mesh.ArrayType.Color] = Colours.ToArray();
                data[(int)Mesh.ArrayType.TexUV] = Texels.ToArray();
                data[(int)Mesh.ArrayType.Index] = Index.ToArray();
                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
                return mesh;
            }
        }

        private readonly Dictionary<(Skin, bool), Sheet> _sheets = [];

        internal void Fit(Hall hall)
        {
            foreach (var ((skin, close), data) in _sheets)
            {
                var mesh = data.Commit();
                hall.Piece(Vector3.Zero, Vector3.One, Colors.White, skin, mesh);
                if (close) hall._altarClose.Add(mesh);
            }
        }

        internal void Surface(Skin skin, Color colour, int across, int along,
            Func<float, float, Vector3> at, bool wrap = false, bool close = false,
            Vector2 span = default, Func<float, float, Color>? tone = null)
        {
            if (!_sheets.TryGetValue((skin, close), out var sheet)) _sheets[(skin, close)] = sheet = new();
            int first = sheet.Positions.Count, cols = wrap ? across : across + 1;
            for (int row = 0; row <= along; row++)
                for (int col = 0; col < cols; col++)
                {
                    float u = (float)col / across, v = (float)row / along;
                    sheet.Positions.Add(at(u, v));
                    sheet.Colours.Add(tone == null ? colour : tone(u, v));
                    sheet.Texels.Add(span == default ? default : new(4 + u * span.X, (1 - v) * span.Y));
                }

            for (int row = 0; row <= along; row++)
                for (int col = 0; col < cols; col++)
                {
                    int a = first + row * cols + col;
                    int b = col + 1 < cols ? a + 1 : wrap ? a + 1 - cols : a;
                    int prev = col > 0 ? a - 1 : wrap ? a + cols - 1 : a;
                    var du = sheet.Positions[b] - sheet.Positions[prev];
                    var dv = sheet.Positions[row == along ? a : a + cols] - sheet.Positions[row == 0 ? a : a - cols];
                    var normal = du.Cross(dv).Normalized();
                    sheet.Normals.Add(normal == Vector3.Zero ? Vector3.Back : normal);
                    if (row == along || col == across) continue;
                    sheet.Index.Add(a); sheet.Index.Add(a + cols); sheet.Index.Add(b);
                    sheet.Index.Add(b); sheet.Index.Add(a + cols); sheet.Index.Add(b + cols);
                }
        }

        // Follow the tangent down a curved stem. Sides are elliptical, so a
        // flattened sweep can be used for the red lacquer under the gilt edges.
        internal void Stem(Func<float, Vector3> curve, float r, Color tint, int steps = 12,
            Skin skin = Skin.Leaf, bool close = false, float depth = 1, bool horizontal = false)
        {
            Vector3 point = default, lateral = default, forward = default;
            Surface(skin, tint, steps >= 40 ? 10 : 6, steps, (u, v) =>
            {
                if (u == 0)
                {
                    point = curve(v);
                    var tangent = (curve(Min(v + .001f, 1)) - curve(Max(v - .001f, 0))).Normalized();
                    var axis = horizontal ? Vector3.Up : Vector3.Back;
                    if (Abs(tangent.Dot(axis)) > .997f) axis = Vector3.Right;
                    lateral = tangent.Cross(axis).Normalized();
                    forward = lateral.Cross(tangent);
                }
                return point + r * (lateral * Sin(u * Tau) + forward * (depth * Cos(u * Tau)));
            }, true, close);
        }

        internal void Ring(Vector3 at, float radius, float bead, Color colour) =>
            Stem(t => at + new Vector3(Sin(Tau * t), 0, Cos(Tau * t)) * radius,
                bead, colour, 36, close: true, horizontal: true);

        // A folded, tapered blade. The closed cross section keeps the petals
        // opaque from both sides when seen obliquely across the offerings.
        internal void Blade(Vector3 start, Vector3 end, Vector3 bow, Vector3 width,
            Color tint, Color tip, Skin skin = Skin.Leaf, bool close = false, int steps = 9)
        {
            var normal = width.Cross(end - start).Normalized();
            float thickness = width.Length() * .23f;
            Surface(skin, tint, 8, steps, (u, v) =>
            {
                float w = .017f + Sqrt(Max(0, Sin(PI * v))) * (.66f + .54f * v);
                return start.Lerp(end, v) + bow * (4 * v * (1 - v)) +
                    (width * Sin(Tau * u) + normal * (thickness * Cos(Tau * u))) * w;
            }, true, close, tone: (u, v) => tint.Lerp(tip, .14f + .69f * v + .14f * Cos(Tau * u)));
        }
    }

    private void Tendril(Openwork metal, Vector3 start, int side, float radius, bool close = true)
    {
        Vector3 Coil(float t)
        {
            float a = 1.21f + 1.24f * Tau * t;
            float r = (.97f - .812f * t) * radius;
            return start + new Vector3(side * (Sin(a) * r - .83f * radius),
                -Cos(a) * r + radius * .34f, radius * .16f * Sin(t * PI));
        }
        metal.Stem(Coil, radius * .108f, _gold, 21, close: close);
        for (int j = 0; j < 4; j++)
        {
            float t = j * .145f + .039f;
            var p = Coil(t);
            float a = 1.21f + 1.24f * Tau * t;
            var outwards = new Vector3(side * Sin(a), -Cos(a), 0) * radius;
            var along = new Vector3(side * Cos(a), Sin(a), 0) * radius;
            metal.Blade(p, p + along * .64f + outwards * .256f, outwards * .16f + Vector3.Back * (.19f * radius),
                outwards * .217f, _honey, _edge, close: close, steps: 6);
        }
    }

    private void FoliatePanel(Openwork metal, Vector3 at, float radius)
    {
        foreach (int s in new[] { -1, 1 })
        {
            metal.Stem(t => at + new Vector3(s * t * radius, .078f * Sin(Tau * t), .003f),
                .008f, _gold, 18, close: true);
            Tendril(metal, at + new Vector3(s * radius * .94f, -.042f, 0), s, .081f);
            metal.Blade(at + new Vector3(.168f * s, -.016f, 0), at + new Vector3(.259f * s, .088f, .014f),
                new(-s * .03f, .009f, .008f), new(-.026f * s, .024f, 0), _honey, _edge, close: true);
        }
        for (int i = 0; i < 8; i++)
        {
            float a = Tau * i / 8;
            var direction = new Vector3(Sin(a), Cos(a), 0);
            metal.Blade(at, at + direction * .123f, Vector3.Back * .019f, direction.Cross(Vector3.Back) * .026f,
                _honey, _gold, close: true);
        }
        Piece(at + Vector3.Back * .015f, new(.071f, .071f, .046f), _jade, Skin.Leaf, _bud);
    }

    private void Crest(Openwork metal)
    {
        const float z = -16.859f;
        Piece(new(0, 2.088f, z), new(1.641f, .068f, .164f), _red);
        Piece(new(0, 2.121f, z), new(1.658f, .026f, .183f), _gold, Skin.Leaf);
        // Profile of one half of the five-lobed crest. The two fine gilded
        // fillets follow the actual normal of the red rail around each hollow.
        Vector2[] profile =
        [
            new(0, 2.605f), new(.13f, 2.605f), new(.2f, 2.548f), new(.233f, 2.453f),
            new(.33f, 2.521f), new(.451f, 2.445f), new(.478f, 2.334f),
            new(.599f, 2.401f), new(.675f, 2.313f), new(.707f, 2.211f),
            new(.744f, 2.079f), new(.914f, 2.109f), new(.925f, 2.215f)
        ];
        Vector2 Profile(float t)
        {
            float f = 4 * Math.Clamp(t, 0, 1);
            int n = Math.Min(3, (int)f), k = 3 * n;
            float a = f - n, b = 1 - a;
            return b * b * b * profile[k] + 3 * a * b * b * profile[k + 1]
                + 3 * a * a * b * profile[k + 2] + a * a * a * profile[k + 3];
        }
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 Rail(float t, float offset, float front)
            {
                var d = (Profile(t + .002f) - Profile(t - .002f)).Normalized();
                var p = Profile(t) + new Vector2(-d.Y, d.X) * offset;
                return new(s * p.X, p.Y, z + front);
            }
            metal.Stem(t => Rail(t, 0, 0), .042f, _red, 84, Skin.Lacquer, depth: 1.96f);
            metal.Stem(t => Rail(t, -.037f, .043f), .011f, _edge, 84);
            metal.Stem(t => Rail(t, .036f, .032f), .013f, _gold, 84);
            for (int i = 0; i < 33; i++)
                Piece(Rail((i + .5f) / 44, -.043f, .049f), new(.016f, .016f, .013f), _honey, Skin.Leaf, _bud);

            // Leaves alternate with the polished edges of the tightly rolled
            // stems. Leave the holes between them open all the way through.
            for (int j = 0; j < 3; j++)
            {
                float x = (.187f + j * .172f) * s;
                float rise = .366f - .081f * j;
                var start = new Vector3(x - s * .048f, 2.111f, z + .019f);
                Vector3 Vine(float v) => start + new Vector3(s * (.046f * v + .035f * Sin(Tau * v)),
                    rise * v, .032f * Sin(PI * v));
                metal.Stem(Vine, .014f, _gold, 21);
                for (int i = 0; i < 5; i++)
                {
                    float v = .106f + i * .181f;
                    int sign = i % 2 == 0 ? s : -s;
                    var pos = Vine(v);
                    metal.Blade(pos, pos + new Vector3(.079f * sign, .067f, .022f),
                        new(.017f * sign, -.009f, .017f), new(-sign * .016f, .025f, .008f), _honey, _edge);
                }
                Tendril(metal, Vine(.528f), -s, .071f - j * .009f, false);
            }
            metal.Stem(t => new(s * (.039f + .583f * t), 2.121f + .108f * Sin(PI * t), z + .079f),
                .017f, _honey, 30);
            FinalLeaf(metal, new(.92f * s, 2.196f, z), .58f, _jade);
        }

        // Pierced wheel in the middle, below the small jewelled palmette.
        var hub = new Vector3(0, 2.32f, z + .063f);
        metal.Stem(t => new(0, 2.122f + .452f * t, z + .041f), .022f, _gold);
        foreach (float r in new[] { .042f, .127f, .148f })
            metal.Stem(t => hub + new Vector3(Sin(Tau * t), Cos(Tau * t), 0) * r,
                .011f, r > .14f ? _edge : _gold, 42);
        for (int j = 0; j < 8; j++)
        {
            var axis = new Vector3(Sin(PI * j / 4), Cos(PI * j / 4), 0);
            metal.Stem(t => hub + axis * (.138f * t), .01f, _gold, 5);
            Piece(hub + axis * .088f, new(.024f, .024f, .034f), _edge, Skin.Leaf, _bud);
        }
        Piece(hub, new(.086f, .086f, .059f), _honey, Skin.Leaf, _bud);
        Piece(hub + Vector3.Back * .026f, new(.054f, .054f, .032f), _jade, Skin.Leaf, _bud);
        FinalLeaf(metal, new(0, 2.632f, z), 1, _jade);
    }

    private void FinalLeaf(Openwork metal, Vector3 foot, float size, Color jewel)
    {
        Vector3 At(float x, float y, float d) => foot + size * new Vector3(x, y, d);
        metal.Stem(t => At(0, .26f * t, 0), .021f * size, _gold, 10);
        foreach (int s in new[] { -1, 1 })
        {
            metal.Blade(At(0, .027f, 0), At(s * .087f, .203f, .025f),
                new Vector3(s * .035f, 0, .037f) * size, new Vector3(.03f, -.018f * s, 0) * size, _honey, _edge);
            metal.Stem(t => At(s * .113f * Sin(PI * t), .017f + .123f * t, .016f),
                .009f * size, _gold, 17);
        }
        Piece(At(0, .024f, 0), new Vector3(.172f, .053f, .114f) * size, _gold, Skin.Leaf, _bud);
        Piece(At(0, .114f, .021f), new Vector3(.121f, .211f, .089f) * size, _gold, Skin.Leaf, _bud);
        Piece(At(0, .124f, .058f), new Vector3(.089f, .151f, .056f) * size, jewel, Skin.Leaf, _bud);
        metal.Blade(At(0, .184f, 0), At(.042f, .305f, .004f), At(-.025f, 0, .019f) - foot,
            new Vector3(.034f, -.013f, 0) * size, _honey, _edge);
    }

    // The hanging part uses the same yarn coordinates as the quarter-turn
    // over the edge. Curl the hem forward, with a little slack on either side.
    private void Drapery(Openwork silk, float x, float z, float y, float width, float fall,
        Color dye, int folds, float over)
    {
        bool white = dye == _scarf;
        Vector3 Hang(float u, float v)
        {
            float phase = Tau * folds * u;
            float drop = Max(0, 1 - v / .8f);
            float turn = Max(0, v - .8f) * 2.5f * PI;
            float wave = Sin(phase + .93f * Sin(6 * u) + .47f * drop);
            float pleat = (.012f * wave + .003f * Cos(phase * 2)) * drop;
            float radius = .063f + over;
            float loose = fall + .013f * Cos(phase - 1) + .021f * Sin(10 * u) - .057f * Pow(2 * u - 1, 4);
            float front = z + radius * Cos(turn) + pleat + .01f * Pow(drop, 5);
            float h = y + radius * .097f * (Sin(turn) - 1) - loose * drop;
            return new(x + (u - .5f) * width + .008f * Sin(8 * u + 3 * v) * drop, h, front);
        }
        var skin = white ? Skin.Silk : Skin.Brocade;
        int segments = Math.Max(28, folds * 7);
        silk.Surface(skin, dye, segments, 15, Hang, span: new(width, fall + .075f));
        silk.Surface(skin, dye.Darkened(.14f), segments, 9, (u, v) =>
            Hang(1 - u, v) - Vector3.Back * .003f, span: new(width, fall + .075f));
        // The loose ends tuck back under the top cloth. There is no exposed
        // cut above the tabletop, even where several layers overlap.
        silk.Surface(skin, dye, segments, 3, (u, v) =>
            Hang(u, 1) - new Vector3(0, .019f * v * v, .026f * v), span: new(width, .03f));
        silk.Stem(t => Hang(t, 0), .0058f, white ? _cream : _gold, segments, Skin.Silk);
        silk.Stem(t => Hang(t, .034f) + Vector3.Back * .002f, .0051f, white ? _scarf : _yellow,
            segments, Skin.Silk, true);
        foreach (float u in new[] { 0, 1 })
            silk.Stem(t => Hang(u, t), .0042f, white ? _scarf : _gold, 18, Skin.Silk);
    }

    private readonly Mesh _caddy = Turning((0, .001f), (0, .067f), (.011f, .073f), (.015f, .069f),
        (.038f, .064f), (.123f, .067f), (.127f, .071f), (.136f, .071f), (.142f, .054f),
        (.154f, .036f), (.157f, .019f), (.164f, .021f), (.169f, .016f), (.172f, .001f));
    private readonly Mesh _silver = Turning((0, .001f), (0, .057f), (.013f, .059f), (.022f, .045f),
        (.032f, .047f), (.04f, .081f), (.063f, .089f), (.068f, .098f), (.079f, .098f),
        (.084f, .091f), (.115f, .097f), (.122f, .104f), (.127f, .105f),
        (.129f, .093f), (.094f, .085f), (.059f, .071f), (.051f, .001f));

    private void ReadingTable(Openwork work)
    {
        // A small desk on the front of the dais. The altar eye line still
        // passes over the brass vessels and the low cloth-wrapped support.
        // Both front feet remain on the dais. The long scarf falls clear
        // of its projecting gold rail at z = -15.075.
        const float z = -15.395f, top = 1.323f;
        Block(new(0, 1.09f, z + .087f), new(1.511f, .515f, .758f));
        Block(new(0, 1.428f, z + .02f), new(1.151f, .239f, .5f));
        Piece(new(0, .879f, z), new(1.465f, .089f, .54f), _ox, Skin.Timber);
        Piece(new(0, .925f, z), new(1.44f, .025f, .537f), _gold, Skin.Leaf);
        Piece(new(0, 1.083f, z), new(1.337f, .295f, .46f), _red);
        Piece(new(0, 1.243f, z), new(1.445f, .04f, .516f), _gold, Skin.Leaf);
        Piece(new(0, 1.286f, z), new(1.481f, .046f, .554f), _oak, Skin.Timber);
        Piece(new(0, 1.314f, z), new(1.511f, .018f, .563f), _indigo, Skin.Brocade);
        foreach (int side in new[] { -1, 1 })
            foreach (int end in new[] { -1, 1 })
            {
                var leg = new Vector3(side * .658f, 1.075f, z + end * .212f);
                Piece(leg, new(.073f, .355f, .076f), _oak, Skin.Timber);
                foreach (float y in new[] { .943f, 1.204f })
                    Piece(leg with { Y = y }, new(.093f, .037f, .096f), _gold, Skin.Leaf);
            }

        // Allow for two opposing 15 mm pleats and the raised gold hems.
        float front = z + .282f;
        Drapery(work, 0, front, top, 1.508f, .375f, _indigo, 9, 0);
        Drapery(work, .119f, front, top + .008f, .528f, .851f, _red, 4, .044f);
        Drapery(work, .117f, front, top + .016f, .436f, .535f, _yellow, 4, .092f);
        Drapery(work, -.483f, front, top + .009f, .319f, .859f, _scarf, 3, .046f);

        // Raised hems, a silver cup with a repousse band, the adjacent
        // lidded brass vessel and a folded dark silk cover. No invented text.
        Piece(new(-.313f, 1.37f, z - .114f), new(.522f, .094f, .194f), _inside, Skin.Timber);
        Piece(new(-.313f, 1.423f, z - .114f), new(.538f, .017f, .217f), _ox, Skin.Brocade);
        Drapery(work, -.313f, z - .006f, 1.432f, .538f, .088f, _ox, 4, 0);
        var bowl = new Vector3(.011f, top + .015f, z + .157f);
        var jar = new Vector3(.225f, top + .015f, z + .072f);
        var silver = new Color("d6b4a0");
        Piece(bowl - Vector3.Up * .0075f, new(.245f, .015f, .224f), _honey, Skin.Leaf, _disc);
        Piece(bowl, Vector3.One, silver, Skin.Leaf, _silver);
        work.Ring(bowl + Vector3.Up * .073f, .098f, .004f, _gold);
        work.Ring(bowl + Vector3.Up * .122f, .103f, .003f, _honey);
        for (int i = 0; i < 21; i++)
        {
            float a = Tau * i / 21;
            Piece(bowl + new Vector3(.094f * Sin(a), .098f, .094f * Cos(a)),
                new(.015f, .029f, .008f), _honey, Skin.Leaf, _bud, a, PI / 5);
        }
        Piece(jar - Vector3.Up * .0075f, new(.184f, .015f, .184f), _gold, Skin.Leaf, _disc);
        Piece(jar, Vector3.One, _gold, Skin.Leaf, _caddy);
        foreach (float h in new[] { .016f, .042f, .101f, .125f })
            work.Ring(jar + Vector3.Up * h, h is .042f or .101f ? .066f : .071f, .003f, _honey);
        Piece(jar + Vector3.Up * .183f, new(.039f, .044f, .039f), _edge, Skin.Leaf, _bud);
        work.Blade(jar + Vector3.Up * .198f, jar + Vector3.Up * .236f,
            new(.004f, 0, .001f), new(.011f, 0, 0), _honey, _edge);
        var ribbon = new Color("075745");
        Piece(new(.501f, top + .007f, z + .075f), new(.111f, .014f, .444f), ribbon, Skin.Silk);
        Drapery(work, .501f, front, top + .017f, .114f, .325f, ribbon, 2, .043f);
    }

    private void Lamp(Openwork metal, Vector3 baseAt, float scale)
    {
        Piece(baseAt, Vector3.One * scale, _gold, Skin.Leaf, _lamp);
        Vector3 Axis(float h) => baseAt + Vector3.Up * (scale * h);
        Piece(Axis(.383f), new(.299f * scale, .006f, .299f * scale), _cream, Skin.Silk, _disc);
        Piece(Axis(.409f), new(.009f, .059f * scale, .009f), _oak, Skin.Timber, _disc);
        Piece(Axis(.449f), new(.026f, .058f * scale, .026f), _yellow, Skin.Wick, _bud);
        metal.Blade(Axis(.428f), Axis(.5f) + new Vector3(.009f, 0, 0), new(-.004f, 0, 0),
            new(.009f, 0, 0), new("fff8cb"), new("ff970a"), Skin.Wick);
        foreach (var (y, radius) in new[] { (.018f, .1f), (.055f, .079f), (.155f, .05f),
                     (.252f, .075f), (.389f, .164f), (.409f, .168f) })
            metal.Ring(Axis(y), radius * scale, .0046f * scale, _honey);
        for (int i = 0; i < 16; i++)
        {
            float a = i * Tau / 16;
            var radial = new Vector3(Sin(a), 0, Cos(a)) * scale;
            var across = Vector3.Up.Cross(radial);
            metal.Blade(Axis(.272f) + radial * .087f, Axis(.379f) + radial * .163f,
                radial * .023f, across * .021f, _honey, _edge, close: true, steps: 7);
        }
    }

    private readonly Mesh _vase = Turning((0, .001f), (0, .104f), (.016f, .112f), (.034f, .096f),
        (.144f, .129f), (.203f, .121f), (.248f, .096f), (.272f, .099f), (.279f, .102f),
        (.285f, .097f), (.285f, .091f), (.265f, .089f), (.22f, .079f), (.19f, .001f));

    // The visitor photographs show tall open pink lilies with unopened buds,
    // thin lanceolate leaves and tiny pale filler flowers in short gold pots.
    private void Bouquet(Openwork work, Vector3 foot, int seed)
    {
        var green = new Color("406132");
        var light = new Color("92a94c");
        Piece(foot, Vector3.One, _honey, Skin.Leaf, _vase);
        Piece(foot + Vector3.Up * .091f, new(.246f, .049f, .246f), _scarf, Skin.Silk, _disc);
        foreach (float y in new[] { .071f, .118f, .281f })
            work.Ring(foot + y * Vector3.Up, y < .1f ? .121f : y < .2f ? .124f : .101f, .005f, _gold);
        for (int i = 0; i < 7; i++)
        {
            float a = seed * 1.39f + 2.398f * i;
            float h = .502f + .14f * (.5f + .5f * Sin(i + seed)) + (i > 3 ? .154f : .013f);
            float reach = i < 4 ? .171f : .11f;
            var outwards = new Vector3(Sin(a), 0, Cos(a));
            var side = Vector3.Up.Cross(outwards);
            Vector3 Stalk(float t) => foot + Vector3.Up * (.209f + (h - .209f) * t) +
                outwards * (reach * (.22f + .78f * t * t)) + side * (.031f * Sin(t * PI));
            work.Stem(Stalk, .0044f, green, 10, Skin.Lacquer);
            for (int j = 0; j < 3; j++)
            {
                float t = .29f + .174f * j;
                float s = j % 2 == 0 ? 1 : -1;
                var baseLeaf = Stalk(t);
                var tip = baseLeaf + outwards * .13f + side * (.123f * s) + Vector3.Up * (.095f - t * .085f);
                work.Blade(baseLeaf, tip, Vector3.Up * .073f, side * .026f, green, light, Skin.Lacquer);
            }
            if (i < 4)
                Lily(work, Stalk(1), outwards, side, i != 3);
            else
            {
                var bud = Stalk(1);
                work.Blade(bud, bud + outwards * .086f + Vector3.Up * .119f,
                    Vector3.Up * .013f, side * .025f, light, new("e3abc3"), Skin.Lacquer);
                for (int j = 0; j < 5; j++)
                {
                    var start = Stalk(.53f + .068f * j);
                    var end = start + outwards * (.081f + .042f * Sin(j * 2)) + side * (.066f * Cos(j)) +
                        Vector3.Up * (.052f + .036f * Sin(j * 3));
                    work.Stem(t => start.Lerp(end, t), .0019f, green, 4, Skin.Lacquer, true);
                    Piece(end, new(.019f, .024f, .021f), _scarf, Skin.Lacquer, _bud);
                }
            }
        }
    }

    private void Lily(Openwork work, Vector3 cup, Vector3 radial, Vector3 side, bool pink)
    {
        var axis = (radial + Vector3.Up * .79f).Normalized();
        var cross = axis.Cross(side);
        for (int i = 0; i < 6; i++)
        {
            float a = Tau * i / 6;
            var outwards = side * Cos(a) + cross * Sin(a);
            var tangent = outwards.Cross(axis);
            var end = cup + outwards * .106f + axis * (i % 2 == 0 ? .064f : .086f);
            var bow = axis * .044f - outwards * .022f;
            Color throat = pink ? new("9f2c58") : new("d4792b");
            Color edge = pink ? new("ffc2dc") : new("fff6bd");
            work.Blade(cup, end, bow, tangent * .035f, throat, edge, Skin.Lacquer, steps: 12);
            var stamen = cup + axis * .089f + outwards * .021f;
            work.Stem(t => cup.Lerp(stamen, t), .0016f, _cream, 3, Skin.Lacquer, true);
            work.Blade(stamen - tangent * .005f, stamen + tangent * .007f, axis * .002f,
                axis * .0028f, _oak, _honey, Skin.Lacquer, true, 4);
        }
    }
}
