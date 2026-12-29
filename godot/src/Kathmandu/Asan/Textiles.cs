using Godot;
using System;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Metric 64 mm swatches with tangent normals, roughness and thread brightness.
/// The crowd array also carries a 480 mm sheet for wrinkles between the modelled folds.</summary>
internal static class Textiles
{
    private const int Side = 128;
    private enum Yarn { Poplin, Knit, Twill, Ripstop, Hide, Crepe, Rib, Thread, Felt, Spacer }
    // Preserve this order in crowd.gdshader. Only the array has the extra pressure map.
    private static readonly Texture2D?[] Single = new Texture2D?[Enum.GetValues<Yarn>().Length];

    internal static Texture2D Map(Weave weave)
    {
        var kind = weave switch
        {
            Weave.Wool => Yarn.Knit,
            Weave.Denim or Weave.Twill => Yarn.Twill,
            Weave.Quilt or Weave.Shell => Yarn.Ripstop,
            Weave.Leather => Yarn.Hide,
            Weave.Rubber => Yarn.Crepe,
            Weave.Rib => Yarn.Rib,
            Weave.Binding => Yarn.Thread,
            Weave.Felt => Yarn.Felt,
            Weave.Spacer => Yarn.Spacer,
            _ => Yarn.Poplin
        };
        if (Single[(int)kind] is { } map && GodotObject.IsInstanceValid(map)) return map;
        using var tile = Tile(kind);
        return Single[(int)kind] = ImageTexture.CreateFromImage(tile);
    }

    internal static Texture2DArray Loom()
    {
        var tiles = new Godot.Collections.Array<Image>();
        foreach (var kind in Enum.GetValues<Yarn>()) tiles.Add(Tile(kind));
        tiles.Add(Creases());
        var loom = new Texture2DArray();
        var status = loom.CreateFromImages(tiles);
        foreach (var image in tiles) image.Dispose();
        if (status != Error.Ok) throw new InvalidOperationException($"Weave maps: {status}");
        return loom;
    }

    private static byte Pack(float f) => (byte)Math.Clamp((int)(f * 255 + .5f), 0, 255);

    private static Image Tile(Yarn yarn)
    {
        var relief = new float[Side * Side];
        var shade = new float[relief.Length];
        var random = new Random(191 + (int)yarn);
        float rough = yarn switch
        {
            Yarn.Ripstop => .53f, Yarn.Hide => .49f, Yarn.Knit => .88f, Yarn.Felt => .91f,
            Yarn.Twill => .73f, Yarn.Crepe => .85f, Yarn.Thread => .68f, Yarn.Spacer => .77f, Yarn.Rib => .82f, _ => .78f
        };
        // Integer repeat counts keep both the yarn and the central differences periodic.
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                float u = Tau * x / Side, v = Tau * y / Side;
                float lint = random.NextSingle() - .5f;
                float plain = .46f * (Cos(32 * u) + Cos(32 * v)) + .38f * Cos(16 * u) * Cos(16 * v);
                // The softer mottling survives at ordinary street distances, after the
                // individual threads have disappeared into a mip level.
                float slub = .48f * Sin(5 * v + Sin(3 * u)) + .31f * Cos(3 * u + 4 * v)
                    + .21f * Sin(7 * u - 9 * v + Cos(4 * v));
                float warp = .64f * Cos(9 * v + .45f * Sin(3 * u)) + .36f * Sin(17 * v + Cos(6 * u));
                // The recessed cells in the knitted shoulder foam are dark yarn,
                // not cut-outs. Stagger consecutive rows by half a cell.
                float cell = yarn == Yarn.Spacer
                    ? Pow(.5f + .5f * Cos(16 * u + 1.57f * Cos(6 * v)), 3) * Pow(Abs(Cos(6 * v)), 4)
                    : 0;
                shade[y * Side + x] = yarn switch
                {
                    Yarn.Twill => .095f * warp + .07f * Sin(6 * u + 7 * v),
                    Yarn.Knit or Yarn.Rib => .12f * slub + .055f * Cos(8 * u),
                    Yarn.Spacer => .05f * slub - .38f * cell,
                    Yarn.Felt => .14f * slub + .085f * lint,
                    Yarn.Ripstop or Yarn.Crepe or Yarn.Hide => .038f * slub,
                    _ => .062f * slub + .038f * warp
                };
                relief[y * Side + x] = yarn switch
                {
                    Yarn.Knit => .68f * Cos(16 * u + 1.1f * Sin(14 * v)) + .35f * Sin(28 * v + 1.4f * Cos(16 * u)) + .28f * lint,
                    Yarn.Twill => .61f * Sin(20 * u + 24 * v) + .34f * plain + .32f * lint,
                    Yarn.Ripstop => .22f * plain + .58f * (Pow(Abs(Cos(4 * u)), 20) + Pow(Abs(Cos(4 * v)), 20)) + .1f * lint,
                    Yarn.Hide => .26f * Cos(9 * u + Sin(15 * v + Sin(6 * u))) * Cos(11 * v) + .6f * lint,
                    Yarn.Crepe => .38f * lint,
                    Yarn.Rib => .84f * Cos(16 * u) + .22f * plain + .23f * lint,
                    // Four-millimetre lockstitch along a strip, over a twilled base.
                    Yarn.Thread => .29f * plain + .8f * Pow(Abs(Cos(8 * u)), 2) * Pow(Abs(Cos(4 * v)), 12)
                        + .17f * Sin(16 * u - 24 * v),
                    Yarn.Spacer => .38f * plain - .93f * cell + .16f * lint,
                    Yarn.Felt => .8f * lint + .17f * Cos(17 * v + Sin(13 * u)),
                    _ => .53f * plain + .25f * lint
                };
            }

        float H(int x, int y) => relief[((y + Side) % Side) * Side + (x + Side) % Side];
        var bytes = new byte[4 * relief.Length];
        float depth = yarn switch { Yarn.Knit or Yarn.Thread => .155f, Yarn.Felt => .10f, _ => .136f };
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                int i = (y * Side + x) * 4;
                float h = H(x, y);
                bytes[i] = Pack(.5f + depth * (H(x - 1, y) - H(x + 1, y)));
                bytes[i + 1] = Pack(.5f + depth * (H(x, y + 1) - H(x, y - 1)));
                float tone = shade[i / 4];
                bytes[i + 2] = Pack(rough - h * .09f + tone * .38f);
                bytes[i + 3] = Pack(.48f + h * .30f + tone);
            }
        return Mipmapped(bytes);
    }

    // A pressed line has a pinched trough, one fuller lip and taper at both ends.
    // Lay these out in millimetres on a torus. The material chooses their direction,
    // scale and intensity on the body. RG slopes, B soft recess, A wear at the crest.
    private static Image Creases()
    {
        const float step = 480f / Side;
        var height = new float[Side * Side];

        void Tuck(float cx, float cy, float angle, float halfLength, float width, float bow, float rise)
        {
            float cs = Cos(angle), sn = Sin(angle);
            int radius = (int)Ceiling((halfLength + Abs(bow) + width * 3) / step);
            int mx = (int)Round(cx / step), my = (int)Round(cy / step);
            for (int y = my - radius; y <= my + radius; y++)
                for (int x = mx - radius; x <= mx + radius; x++)
                {
                    float dx = x * step - cx, dy = y * step - cy;
                    float t = (dx * cs + dy * sn) / halfLength;
                    if (Abs(t) >= 1) continue;
                    float envelope = 1 - t * t;
                    float d = (dy * cs - dx * sn - bow * envelope) / (width * (.65f + .35f * envelope));
                    if (Abs(d) > 3) continue;
                    float lip = d - 1.12f;
                    float form = .73f * Exp(-1.6f * lip * lip) - Exp(-2.8f * d * d);
                    height[((y + Side) % Side) * Side + (x + Side) % Side] += rise * envelope * envelope * form;
                }
        }

        // Loose fans from either side and short broken pinch lines between them.
        Tuck(44, 61,  .32f, 128, 14, 13, 3.4f);
        Tuck(78, 44,  .09f, 101, 10,  7, 2.2f);
        Tuck(258, 59, -.48f, 123, 13, -9, 3.0f);
        Tuck(352, 92, -.13f, 157, 17, -12, 4.1f);
        Tuck(424, 120, -.31f, 81,  9, -2, 1.6f);
        Tuck(105, 177, -.41f, 148, 12, 17, 3.0f);
        Tuck(91, 186, -.21f, 89,  8, 10, 1.8f);
        Tuck(302, 206, .24f, 163, 18, 19, 4.0f);
        Tuck(262, 185, .41f, 113, 11, 13, 2.5f);
        Tuck(411, 268, .53f, 92,  9, -4, 1.7f);
        Tuck(8, 283, .13f, 132, 16, -10, 3.6f);
        Tuck(162, 313, -.17f, 170, 17, 16, 4.2f);
        Tuck(213, 361, -.38f, 103, 10,  5, 2.2f);
        Tuck(322, 389, -.6f, 136, 14,  9, 3.2f);
        Tuck(418, 420, -.25f, 155, 13, 22, 3.4f);
        Tuck(120, 439, .25f, 136, 17, -7, 3.5f);
        Tuck(76, 469, .44f, 98, 10, -5, 2.0f);

        float H(int x, int y) => height[((y + Side) % Side) * Side + (x + Side) % Side];
        var bytes = new byte[4 * height.Length];
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                int i = (y * Side + x) * 4;
                float h = H(x, y);
                bytes[i] = Pack(.5f + (H(x - 1, y) - H(x + 1, y)) / (4 * step));
                bytes[i + 1] = Pack(.5f + (H(x, y + 1) - H(x, y - 1)) / (4 * step));
                bytes[i + 2] = Pack(-h * .26f);
                bytes[i + 3] = Pack(h * .33f);
            }
        return Mipmapped(bytes);
    }

    private static Image Mipmapped(byte[] bytes)
    {
        var tile = Image.CreateFromData(Side, Side, false, Image.Format.Rgba8, bytes);
        tile.GenerateMipmaps();
        return tile;
    }
}
