using System;
using Godot;

namespace Everest.World;

/// <summary>
/// The ice's relief, baked once at the start, as today's game bakes its own (TextureBaker.ICE): a
/// tiling texture of slopes for the ground's shader to tilt the ice by, on top of the scanned
/// ice's fine grain, so the faces show their shape from far off and break the sun's glare up. In
/// red and green the scallops the sun and the wind melt into a face, cups with rims between them
/// (read 3.2 m across, about 40 cm a cup); in blue and alpha the swells of a face between its
/// cracks (read 23 m across). Each is stored as 0.5 less the slope, so the shader adds it to the
/// normal as it is.
/// </summary>
public static class Relief
{
    public static ImageTexture Make(int size = 512, int seed = 393)
    {
        var cups = new FastNoiseLite
        {
            Seed = seed,
            NoiseType = FastNoiseLite.NoiseTypeEnum.Cellular,
            CellularDistanceFunction = FastNoiseLite.CellularDistanceFunctionEnum.Euclidean,
            CellularReturnType = FastNoiseLite.CellularReturnTypeEnum.Distance,
            Frequency = 8f / size,
            DomainWarpEnabled = true,
            DomainWarpAmplitude = size / 40f,
            DomainWarpFrequency = 3f / size,
        };
        var swells = new FastNoiseLite
        {
            Seed = seed + 7,
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            Frequency = 3f / size,
            FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
            FractalOctaves = 4,
        };
        var cupImage = cups.GetSeamlessImage(size, size, false, false, 0.1f, true);
        var swellImage = swells.GetSeamlessImage(size, size, false, false, 0.1f, true);
        var cupHeight = new float[size * size];
        var swellHeight = new float[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                // A cup is lowest at its middle and rises to sharp rims where it meets the next.
                var d = cupImage.GetPixel(x, y).R;
                cupHeight[y * size + x] = d * d;
                swellHeight[y * size + x] = swellImage.GetPixel(x, y).R;
            }
        }
        var (cupX, cupY) = Slopes(cupHeight, size);
        var (swellX, swellY) = Slopes(swellHeight, size);
        float cupScale = Percentile(cupX, cupY, 0.99f), swellScale = Percentile(swellX, swellY, 0.99f);
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var at = y * size + x;
                image.SetPixel(x, y, new Color(
                    Stored(cupX[at], cupScale),
                    Stored(cupY[at], cupScale),
                    Stored(swellX[at], swellScale),
                    Stored(swellY[at], swellScale)));
            }
        }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>One repeating snow tile for the whole level. Store the negative gradient and
    /// height together so light on the slopes and cool shading in the hollows agree.</summary>
    public static ImageTexture Snow()
    {
        const int size = 256;
        using var field = new FastNoiseLite
        {
            Seed = 542,
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            Frequency = 5f / size,
            FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
            FractalOctaves = 2,
            FractalGain = 0.3f,
        };
        using var noise = field.GetSeamlessImage(size, size, false, false, 0.25f, true);
        var height = new float[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                // Ease the crests and troughs before taking the slopes.
                var h = noise.GetPixel(x, y).R;
                height[y * size + x] = h * h * (3 - 2 * h);
            }
        }
        var (dx, dy) = Slopes(height, size);
        var scale = Percentile(dx, dy, 0.99f);
        using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var i = y * size + x;
                image.SetPixel(x, y, new Color(Stored(dx[i], scale), Stored(dy[i], scale), height[i]));
            }
        }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>A slope as stored: 0.5 less it, the steepest one in a hundred at 0.45 from 0.5.</summary>
    private static float Stored(float slope, float steep) => 0.5f - 0.45f * Math.Clamp(slope / steep, -1f, 1f);

    /// <summary>The slopes across and down a tiling height map, wrapping round its edges.</summary>
    private static (float[] X, float[] Y) Slopes(float[] height, int size)
    {
        var across = new float[size * size];
        var down = new float[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                int left = (x + size - 1) % size, right = (x + 1) % size, up = (y + size - 1) % size, below = (y + 1) % size;
                across[y * size + x] = (height[y * size + right] - height[y * size + left]) * 0.5f;
                down[y * size + x] = (height[below * size + x] - height[up * size + x]) * 0.5f;
            }
        }
        return (across, down);
    }

    private static float Percentile(float[] a, float[] b, float share)
    {
        var all = new float[a.Length + b.Length];
        for (var i = 0; i < a.Length; i++)
        {
            all[i] = Math.Abs(a[i]);
            all[a.Length + i] = Math.Abs(b[i]);
        }
        Array.Sort(all);
        return Math.Max(all[(int)(share * (all.Length - 1))], 1e-6f);
    }
}
