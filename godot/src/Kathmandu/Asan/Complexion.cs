using Godot;
using System;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>One tile for the cast, in millimetres. R and G encode pore slopes,
/// B the local roughness and A a sparse scatter of pigmentation. The material
/// chooses its own origin, exposure and age-dependent response per face.</summary>
internal static class Complexion
{
    private static ImageTexture? _tile;

    internal static ImageTexture Pores()
    {
        if (_tile is { } tile && GodotObject.IsInstanceValid(tile)) return tile;
        const int side = 256;
        var depth = new float[side * side];
        var spots = new float[depth.Length];
        var rough = new float[depth.Length];
        var random = new System.Random(821);
        static int Index(int x, int y) => (y & (side - 1)) * side + (x & (side - 1));
        void Dabs(float[] target, int count, float small, float span)
        {
            for (int i = 0; i < count; i++)
            {
                float x = random.NextSingle() * side, y = random.NextSingle() * side;
                float r = small + span * random.NextSingle(), power = .4f + .6f * random.NextSingle();
                int box = (int)Ceiling(r * 1.5f);
                for (int a = (int)x - box; a <= (int)x + box; a++)
                    for (int b = (int)y - box; b <= (int)y + box; b++)
                    {
                        float u = (a - x) / r, v = (b - y) / (r * 1.14f);
                        float q = Max(0, 1 - u * u - v * v);
                        target[Index(a, b)] += power * q * q;
                    }
            }
        }
        Dabs(depth, 2450, 1.1f, 1.85f);
        Dabs(spots, 29, 2, 8);
        Dabs(rough, 312, 6, 19);
        var pixels = new byte[depth.Length * 4];
        static byte Pack(float v) => (byte)Math.Clamp((int)(v * 255 + .5f), 0, 255);
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                int i = Index(x, y);
                pixels[4 * i] = Pack(.5f + .34f * (depth[Index(x + 1, y)] - depth[Index(x - 1, y)]));
                pixels[4 * i + 1] = Pack(.5f + .34f * (depth[Index(x, y + 1)] - depth[Index(x, y - 1)]));
                pixels[4 * i + 2] = Pack(.3f + .19f * rough[i] + .27f * depth[i]);
                pixels[4 * i + 3] = Pack(spots[i]);
            }
        using var map = Image.CreateFromData(side, side, false, Image.Format.Rgba8, pixels);
        map.GenerateMipmaps();
        return _tile = ImageTexture.CreateFromImage(map);
    }
}
