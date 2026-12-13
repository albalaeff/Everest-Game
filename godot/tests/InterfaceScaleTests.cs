using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class InterfaceScaleTests
{
    [Theory]
    [InlineData(1920, 1080, 1.0)]
    [InlineData(1366, 768, 0.7111)]
    [InlineData(2560, 1440, 1.3333)]
    [InlineData(3840, 2160, 2.0)]
    public void TheScreensGrowWithTheScreensHeight(double width, double height, double scale)
    {
        Assert.Equal(scale, InterfaceScale.Of(width, height), 4);
    }

    [Fact]
    public void AWideScreenDrawsThemAsTallAsAnyOther()
    {
        Assert.Equal(1.0, InterfaceScale.Of(2560, 1080), 4);
        Assert.Equal(1.3333, InterfaceScale.Of(3440, 1440), 4);
    }

    [Fact]
    public void ANarrowScreenDrawsThemSmallerToFitTheWords()
    {
        Assert.Equal(0.8889, InterfaceScale.Of(1280, 1024), 4);
        Assert.Equal(0.7111, InterfaceScale.Of(1024, 768), 4);
    }
}
