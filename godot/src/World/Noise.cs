using Godot;

namespace Everest.World;

/// <summary>A tiling noise in four channels, each its own, for patterns wider than any texture:
/// where drifts lie, old snow and new, clear ice and white, ribs down the valley's faces.</summary>
public static class Noise
{
    public static ImageTexture Make(int size = 256, int seed = 393)
    {
        var channels = new Image[4];
        for (var channel = 0; channel < 4; channel++)
        {
            var noise = new FastNoiseLite
            {
                Seed = seed + channel * 17,
                NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
                Frequency = 0.012f + 0.004f * channel,
                FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
                FractalOctaves = 5,
            };
            channels[channel] = noise.GetSeamlessImage(size, size, false, false, 0.1f, true);
        }
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                image.SetPixel(x, y, new Color(channels[0].GetPixel(x, y).R, channels[1].GetPixel(x, y).R, channels[2].GetPixel(x, y).R, channels[3].GetPixel(x, y).R));
            }
        }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
