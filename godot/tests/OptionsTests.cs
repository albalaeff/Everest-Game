using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class OptionsTests
{
    [Fact]
    public void WithNothingItWalksTheMorningInAWindowFilledScreen()
    {
        var options = Options.Parse([]);
        Assert.False(options.Benchmark);
        Assert.Equal(10, options.Hour, 9);
        Assert.True(options.Fullscreen);
        Assert.True(options.Views);
        Assert.Empty(options.Places);
    }

    [Fact]
    public void TheBenchmarkTakesItsPlacesTimesAndFolder()
    {
        var options = Options.Parse(["--benchmark", "--hour=6:45", "--places=slot, big-crevasse", "--settle=0.5", "--measure=3", "--frames=8", "--out=results/run", "--label=high", "--windowed", "--no-views"]);
        Assert.True(options.Benchmark);
        Assert.Equal(6.75, options.Hour, 9);
        Assert.Equal(["slot", "big-crevasse"], options.Places);
        Assert.Equal(0.5, options.Settle, 9);
        Assert.Equal(3, options.Measure, 9);
        Assert.Equal(8, options.Frames);
        Assert.Equal("results/run", options.Out);
        Assert.Equal("high", options.Label);
        Assert.False(options.Fullscreen);
        Assert.False(options.Views);
    }

    [Fact]
    public void TheScaleStaysWithinReason()
    {
        Assert.Equal(0.25, Options.Parse(["--scale=0.01"]).Scale, 9);
        Assert.Equal(2, Options.Parse(["--scale=9"]).Scale, 9);
        Assert.Equal(1, Options.Parse(["--frames=0"]).Frames);
    }

    [Fact]
    public void AnUnknownOptionIsRefused()
    {
        Assert.Throws<ArgumentException>(() => Options.Parse(["--fast"]));
    }
}
