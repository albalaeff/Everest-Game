using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class HourJumpTests
{
    [Theory]
    [InlineData(11, 18)]
    [InlineData(18, 11)]
    [InlineData(12, 12.5)]
    [InlineData(22, 6.75)]
    public void AMoveToAnotherHourIsAJump(double from, double to) => Assert.True(HourJump.Between(from, to));

    [Theory]
    [InlineData(12, 12)]
    [InlineData(12, 12.0001)]
    [InlineData(17.99, 18)]
    [InlineData(23.999, 0.001)]
    [InlineData(0.001, 23.999)]
    public void TheClockRunningIsNot(double from, double to) => Assert.False(HourJump.Between(from, to));

    [Fact]
    public void TheGodModesFastestFrameIsNot()
    {
        // At 20 times real time a frame of a tenth of a second is two of the mountain's seconds.
        Assert.False(HourJump.Between(12, 12 + 2.0 / 3600));
    }
}
