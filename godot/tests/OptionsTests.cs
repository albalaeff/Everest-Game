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

    [Fact]
    public void WithNothingThePictureIsDrawnAsTheFirstLaptopRunDrewIt()
    {
        var graphics = Options.Parse([]).Graphics;
        Assert.Equal(4, graphics.ShadowSplits);
        Assert.Equal(160, graphics.ShadowDistance, 9);
        Assert.Equal(4096, graphics.ShadowSize);
        Assert.Equal(2, graphics.ShadowFilter);
        Assert.Equal(2, graphics.Msaa);
        Assert.True(graphics.Glow);
        Assert.False(graphics.Fxaa);
        Assert.False(graphics.Smaa);
        Assert.Equal(8, graphics.Aniso);
        Assert.Equal(1, graphics.Lod, 9);
        Assert.Equal(0, graphics.Far, 9);
        Assert.False(graphics.Prepass);
        Assert.False(graphics.NearFirst);
        Assert.False(graphics.FlatGround);
        Assert.Equal("", graphics.Differences(new Graphics()));
    }

    [Fact]
    public void ThePicturesSettingsComeFromTheCommandLine()
    {
        var graphics = Options.Parse(["--shadows=2", "--shadow-distance=90", "--shadow-size=2048", "--shadow-filter=1", "--msaa=0", "--fxaa", "--no-glow", "--lod=4", "--far=45", "--flat-ground"]).Graphics;
        Assert.Equal(2, graphics.ShadowSplits);
        Assert.Equal(90, graphics.ShadowDistance, 9);
        Assert.Equal(2048, graphics.ShadowSize);
        Assert.Equal(1, graphics.ShadowFilter);
        Assert.Equal(0, graphics.Msaa);
        Assert.True(graphics.Fxaa);
        Assert.False(graphics.Glow);
        Assert.Equal(4, graphics.Lod, 9);
        Assert.Equal(45, graphics.Far, 9);
        Assert.True(graphics.FlatGround);
        Assert.Equal("shadows=2 shadow-distance=90 shadow-size=2048 shadow-filter=1 msaa=0 fxaa no-glow lod=4 far=45 flat-ground", graphics.Differences(new Graphics()));
    }

    [Fact]
    public void ThePicturesSettingsStayWithinWhatTheEngineTakes()
    {
        Assert.Equal(0, Options.Parse(["--shadows=off"]).Graphics.ShadowSplits);
        Assert.Throws<ArgumentException>(() => Options.Parse(["--shadows=3"]));
        Assert.Throws<ArgumentException>(() => Options.Parse(["--msaa=3"]));
        Assert.Equal(2048, Options.Parse(["--shadow-size=3000"]).Graphics.ShadowSize);
        Assert.Equal(8192, Options.Parse(["--shadow-size=100000"]).Graphics.ShadowSize);
        Assert.Equal(1024, Options.Parse(["--shadow-size=10"]).Graphics.ShadowSize);
        Assert.Equal(5, Options.Parse(["--shadow-filter=9"]).Graphics.ShadowFilter);
        Assert.Equal(10, Options.Parse(["--shadow-distance=1"]).Graphics.ShadowDistance, 9);
    }

    [Fact]
    public void TheGroundsDepthCanBeDrawnFirst()
    {
        Assert.True(Options.Parse(["--prepass"]).Graphics.Prepass);
        Assert.True(Options.Parse(["--prepass=1"]).Graphics.Prepass);
        Assert.False(Options.Parse(["--prepass", "--prepass=0"]).Graphics.Prepass);
        Assert.Equal("prepass", Options.Parse(["--prepass"]).Graphics.Differences(new Graphics()));
        Assert.Equal("prepass=0", new Graphics().Differences(new Graphics { Prepass = true }));
    }

    [Fact]
    public void TheGroundCanBeDrawnNearestFirst()
    {
        Assert.True(Options.Parse(["--near-first"]).Graphics.NearFirst);
        Assert.False(Options.Parse(["--near-first", "--near-first=off"]).Graphics.NearFirst);
        Assert.Equal("prepass near-first", Options.Parse(["--near-first", "--prepass"]).Graphics.Differences(new Graphics()));
    }

    [Fact]
    public void TheSlantSamplesComeFromTheCommandLine()
    {
        Assert.Equal(4, Options.Parse(["--aniso=4"]).Graphics.Aniso);
        Assert.Equal(0, Options.Parse(["--aniso=off"]).Graphics.Aniso);
        Assert.Equal("aniso=2", Options.Parse(["--aniso=2"]).Graphics.Differences(new Graphics()));
        Assert.Throws<ArgumentException>(() => Options.Parse(["--aniso=3"]));
    }

    [Fact]
    public void EdgesCanBeSmoothedBySmaa()
    {
        var graphics = Options.Parse(["--msaa=0", "--smaa"]).Graphics;
        Assert.True(graphics.Smaa);
        Assert.Equal("msaa=0 smaa", graphics.Differences(new Graphics()));
    }
}
