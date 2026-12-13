using Everest.Core.Level;
using Xunit;

namespace Everest.Tests.Level;

/// <summary>The noise the ground is shaped by gives today's numbers, seed for seed.</summary>
public class FieldNoiseTests
{
    [Fact]
    public void ItGivesTodaysCornersLumpsFractalsRidgesAndCells()
    {
        foreach (var sample in Recorded.Json.GetProperty("noise").EnumerateArray())
        {
            var noise = new FieldNoise(sample[0].GetDouble());
            var (x, z) = (sample[1].GetDouble(), sample[2].GetDouble());
            var layer = sample[3].GetDouble();
            var octaves = sample[4].GetInt32();
            var size = sample[5].GetDouble();
            var what = $"seed {sample[0]} at ({x}, {z}) layer {layer}";
            Recorded.Same(sample[6], noise.Corner(Math.Floor(x), Math.Floor(z), layer), $"{what}: corner");
            Recorded.Same(sample[7], noise.At(x / 7, z / 7, layer), $"{what}: lumps");
            Recorded.Same(sample[8], noise.Fractal(x / 26, z / 26, octaves, layer), $"{what}: fractal");
            Recorded.Same(sample[9], noise.Ridged(x / 9, z / 9, octaves, layer), $"{what}: ridged");
            var cell = noise.Cell(x, z, size, layer);
            var today = sample[10];
            Recorded.Same(today[0], cell.Nearest, $"{what}: the nearest cell");
            Recorded.Same(today[1], cell.Next, $"{what}: the next");
            Recorded.Same(today[2], cell.Id, $"{what}: the cell's number");
            Recorded.Same(today[3], cell.TowardX, $"{what}: the way to its centre across");
            Recorded.Same(today[4], cell.TowardZ, $"{what}: and along");
        }
    }

    [Fact]
    public void ItEasesFromNoughtToOneEitherWay()
    {
        foreach (var sample in Recorded.Json.GetProperty("smooth").EnumerateArray())
        {
            Recorded.Same(
                sample[3],
                FieldNoise.Smooth(sample[0].GetDouble(), sample[1].GetDouble(), sample[2].GetDouble()),
                $"smooth {sample}");
        }
    }

    [Fact]
    public void ItsCornersRunFromNoughtToOneAndRepeat()
    {
        var noise = new FieldNoise(311);
        for (var x = -40; x < 40; x += 3)
        {
            for (var z = -40; z < 40; z += 7)
            {
                var corner = noise.Corner(x, z, 5);
                Assert.InRange(corner, 0, 1);
                Assert.Equal(corner, noise.Corner(x, z, 5));
                Assert.NotEqual(corner, noise.Corner(x, z, 6));
            }
        }
    }
}
