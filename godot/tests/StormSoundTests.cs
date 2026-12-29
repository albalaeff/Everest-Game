using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class StormSoundTests
{
    [Theory]
    [InlineData(30, 1372)]
    [InlineData(60, 3087)]
    [InlineData(120, 1715)]
    public void OneRollTravelsFromTheFlashEvenIfTheStormHasPassed(int hz, int metres)
    {
        var echo = new Thunder();
        float dt = 1f / hz;
        Assert.False(echo.Advance(dt, .02f, metres));
        int rolls = 0;
        for (int i = 1; i <= hz * 14; i++)
        {
            if (!echo.Advance(dt, i < hz * .65f ? .5f : 0, 0)) continue;
            rolls++;
            Assert.Equal((float)metres, echo.Distance);
            Assert.InRange(i / (float)hz, metres / 343f - .001f, metres / 343f + dt + .001f);
        }
        Assert.Equal(1, rolls);
        Assert.False(echo.Advance(dt, 1, 1372));
        Assert.True(echo.Advance(4, 0, 0));
    }

    [Fact]
    public void LandingNeedsRealDescentAndFiresOnceAtSupport()
    {
        var landing = new StreetLanding();
        const float dt = 1 / 60f;
        for (int i = 0; i < 9; i++) Assert.False(landing.Advance(dt, .02f, false));
        for (int i = 0; i < 8; i++) Assert.False(landing.Advance(dt, -.028f, false));
        Assert.True(landing.Advance(dt, -.012f, true));
        Assert.False(landing.Advance(dt, 0, true));
        Assert.False(landing.Advance(dt, -.025f, false));
        Assert.False(landing.Advance(dt, -.008f, true));
        Assert.False(landing.Advance(dt, -6f, false));
        Assert.False(landing.Advance(dt, 0, true));
    }
}
