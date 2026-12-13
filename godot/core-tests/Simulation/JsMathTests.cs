using Everest.Simulation;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>JavaScript's numbers as today's game has them, so a seed plays the same in both (#399).</summary>
public class JsMathTests
{
    [Theory]
    [InlineData(2.5, 3)]
    [InlineData(-2.5, -2)]
    [InlineData(0.5, 1)]
    [InlineData(1.4999999999999998, 1)]
    [InlineData(0.49999999999999994, 0)]
    [InlineData(-1.5, -1)]
    [InlineData(-1.6, -2)]
    [InlineData(4503599627370495.5, 4503599627370496)]
    [InlineData(1e300, 1e300)]
    public void RoundsAHalfUpTowardInfinityAsMathRoundDoes(double x, double rounded)
    {
        Assert.Equal(rounded, JsMath.Round(x));
    }

    [Fact]
    public void RoundsANumberFromMinusAHalfUpToNoughtToMinusNought()
    {
        Assert.True(double.IsNegative(JsMath.Round(-0.3)));
        Assert.True(double.IsNegative(JsMath.Round(-0.5)));
        Assert.False(double.IsNegative(JsMath.Round(0.3)));
        Assert.True(double.IsNaN(JsMath.Round(double.NaN)));
    }

    [Fact]
    public void SignsAsMathSignDoes()
    {
        Assert.Equal(1, JsMath.Sign(3.5));
        Assert.Equal(-1, JsMath.Sign(-0.1));
        Assert.Equal(0, JsMath.Sign(0));
        Assert.True(double.IsNaN(JsMath.Sign(double.NaN)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4294967295, -1)]
    [InlineData(2147483648, -2147483648)]
    [InlineData(-1.9, -1)]
    [InlineData(1e10, 1410065408)]
    [InlineData(-4294967297, -1)]
    [InlineData(double.NaN, 0)]
    [InlineData(double.PositiveInfinity, 0)]
    public void TakesTheLowThirtyTwoBitsSignedAsBarZeroDoes(double x, int word)
    {
        Assert.Equal(word, JsMath.ToInt32(x));
    }
}
