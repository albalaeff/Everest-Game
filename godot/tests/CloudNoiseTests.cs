using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class CloudNoiseTests
{
    private static readonly CloudNoise Noise = new(128, 450);

    [Fact]
    public void TheSquareRepeatsWithoutASeam()
    {
        for (var channel = 0; channel < 4; channel++)
        {
            foreach (var (u, v) in new[] { (0.1, 0.2), (0.999, 0.5), (0.3, 0.0004) })
            {
                Assert.Equal(Noise.Sample(channel, u, v), Noise.Sample(channel, u + 1, v - 2), 9);
            }
            // Across the square's edge the noise goes on as smoothly as anywhere.
            var across = Math.Abs(Noise.Sample(channel, 0.999, 0.5) - Noise.Sample(channel, 1.001, 0.5));
            Assert.True(across < 0.1, $"channel {channel} jumps {across} at the edge");
        }
    }

    [Fact]
    public void TheSameSeedMakesTheSameCloud()
    {
        Assert.Equal(new CloudNoise(32, 7).Rgba8(), new CloudNoise(32, 7).Rgba8());
        Assert.NotEqual(new CloudNoise(32, 7).Rgba8(), new CloudNoise(32, 8).Rgba8());
        Assert.Equal(32 * 32 * 4, new CloudNoise(32, 7).Rgba8().Length);
    }

    [Theory]
    [InlineData(0.3)]
    [InlineData(0.5)]
    [InlineData(0.85)]
    public void ADeckCoversTheShareOfTheSkyItsAskedTo(double cover)
    {
        Assert.InRange(MeanDeck(cover), cover - 0.07, cover + 0.07);
    }

    [Fact]
    public void NoCoverIsAClearSkyAndAllOfItIsSolid()
    {
        for (var i = 0; i < 400; i++)
        {
            var (u, v) = (i * 0.0137, i * 0.0291);
            Assert.Equal(0, Noise.Deck(u, v, 0));
            Assert.Equal(1, Noise.Deck(u, v, 1), 9);
        }
    }

    private static double MeanDeck(double cover)
    {
        var sum = 0.0;
        const int Steps = 64;
        for (var y = 0; y < Steps; y++)
        {
            for (var x = 0; x < Steps; x++)
            {
                sum += Noise.Deck((x + 0.5) / Steps, (y + 0.5) / Steps, cover);
            }
        }
        return sum / (Steps * Steps);
    }
}
