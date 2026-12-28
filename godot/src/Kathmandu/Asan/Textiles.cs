using Godot;
using System;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Tileable 64 mm swatches. RG tangent normals, B roughness and A thread brightness.
/// One texture array for the entire crowd. The skinned actors can also use individual swatches.</summary>
internal static class Textiles
{
    private const int Side = 128;
    private enum Yarn { Poplin, Knit, Twill, Ripstop, Hide, Crepe, Rib, Thread, Felt }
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
            _ => Yarn.Poplin
        };
        if (Single[(int)kind] is { } map && GodotObject.IsInstanceValid(map)) return map;
        using var tile = Tile(kind);
        return Single[(int)kind] = ImageTexture.CreateFromImage(tile);
    }

    internal static Texture2DArray Loom()
    {
        using var tiles = new Godot.Collections.Array<Image>();
        foreach (var kind in Enum.GetValues<Yarn>()) tiles.Add(Tile(kind));
        var loom = new Texture2DArray();
        var status = loom.CreateFromImages(tiles);
        foreach (var image in tiles) image.Dispose();
        if (status != Error.Ok) throw new InvalidOperationException($"Weave maps: {status}");
        return loom;
    }

    private static Image Tile(Yarn yarn)
    {
        var relief = new float[Side * Side];
        var random = new Random(191 + (int)yarn);
        float rough = yarn switch
        {
            Yarn.Ripstop => .47f, Yarn.Hide => .54f, Yarn.Knit or Yarn.Felt => .92f,
            Yarn.Twill => .77f, Yarn.Crepe => .85f, _ => .81f
        };
        // Integer repeat counts keep both the yarn and the central differences periodic.
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                float u = Tau * x / Side, v = Tau * y / Side;
                float lint = random.NextSingle() - .5f;
                float plain = .46f * (Cos(32 * u) + Cos(32 * v)) + .38f * Cos(16 * u) * Cos(16 * v);
                relief[y * Side + x] = yarn switch
                {
                    Yarn.Knit => .68f * Cos(16 * u + 1.1f * Sin(14 * v)) + .35f * Sin(28 * v + 1.4f * Cos(16 * u)) + .28f * lint,
                    Yarn.Twill => .61f * Sin(20 * u + 24 * v) + .34f * plain + .32f * lint,
                    Yarn.Ripstop => .23f * plain + .4f * (Pow(Abs(Cos(4 * u)), 20) + Pow(Abs(Cos(4 * v)), 20)) + .1f * lint,
                    Yarn.Hide => .26f * Cos(9 * u + Sin(15 * v + Sin(6 * u))) * Cos(11 * v) + .6f * lint,
                    Yarn.Crepe => .38f * lint,
                    Yarn.Rib => .84f * Cos(16 * u) + .22f * plain + .23f * lint,
                    Yarn.Thread => .35f * plain + .72f * Pow(Abs(Cos(8 * u)), 4) * Pow(Abs(Cos(4 * v)), 18),
                    Yarn.Felt => .8f * lint + .17f * Cos(17 * v + Sin(13 * u)),
                    _ => .53f * plain + .25f * lint
                };
            }

        float H(int x, int y) => relief[((y + Side) % Side) * Side + (x + Side) % Side];
        var bytes = new byte[4 * relief.Length];
        static byte Pack(float f) => (byte)Math.Clamp((int)(f * 255 + .5f), 0, 255);
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                int i = (y * Side + x) * 4;
                float h = H(x, y);
                bytes[i] = Pack(.5f + .115f * (H(x - 1, y) - H(x + 1, y)));
                bytes[i + 1] = Pack(.5f + .115f * (H(x, y + 1) - H(x, y - 1)));
                bytes[i + 2] = Pack(rough - h * .085f);
                bytes[i + 3] = Pack(.5f + h * .24f);
            }
        var tile = Image.CreateFromData(Side, Side, false, Image.Format.Rgba8, bytes);
        tile.GenerateMipmaps();
        return tile;
    }
}
