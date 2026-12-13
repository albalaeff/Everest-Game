using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class ReadoutsTests
{
    [Theory]
    [InlineData(6.4, "06:24")]
    [InlineData(6.4166, "06:24")]
    [InlineData(23.999, "23:59")]
    [InlineData(24.5, "00:30")]
    [InlineData(-0.5, "23:30")]
    [InlineData(13, "13:00")]
    public void TheClockShowsTheMinuteItIs(double hour, string shown) => Assert.Equal(shown, Readouts.Clock(hour));

    [Fact]
    public void AnAltitudeIsWrittenToTheMetreAsEachLanguageWritesNumbers()
    {
        Assert.Equal("5,412", Readouts.Altitude(Language.English, 5411.6));
        Assert.Equal("5 412", Readouts.Altitude(Language.Russian, 5411.6).Replace(' ', ' '));
    }

    [Theory]
    [InlineData(2.17, 2, 10)]
    [InlineData(0.66, 0, 40)]
    [InlineData(0.999, 1, 0)]
    [InlineData(-1, 0, 0)]
    public void AWhileIsHoursAndMinutes(double hours, int whole, int minutes) => Assert.Equal((whole, minutes), Readouts.Span(hours));

    [Theory]
    [InlineData(0.844, 84)]
    [InlineData(1.2, 100)]
    [InlineData(-0.1, 0)]
    public void APercentIsWhole(double share, int percent) => Assert.Equal(percent, Readouts.Percent(share));
}
