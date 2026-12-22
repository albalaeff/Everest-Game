using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class OptionsTests
{
    [Fact]
    public void WithNothingTheClimbGoesOnAsItWasInAWindowFilledScreen()
    {
        var options = Options.Parse([]);
        Assert.False(options.Benchmark);
        Assert.Null(options.Hour);
        Assert.Null(options.Along);
        Assert.True(options.Assisted);
        Assert.False(Options.Parse(["--manual"]).Assisted);
        Assert.True(options.Fullscreen);
        Assert.True(options.Views);
        Assert.Empty(options.Places);
    }

    [Fact]
    public void TheClimbThroughTakesWhereItStopsItsRowsPicturesAndClock()
    {
        var plain = Options.Parse([]);
        Assert.False(plain.ClimbThrough);
        Assert.Null(plain.To);
        Assert.Equal(25, plain.Segment, 9);
        Assert.Equal(30, plain.Pictures, 9);
        Assert.Equal(1, plain.TimeScale, 9);

        var options = Options.Parse(["--climb-through", "--to=120", "--segment=10", "--pictures=0", "--minutes=5", "--time-scale=8", "--quality=low", "--label=low"]);
        Assert.True(options.ClimbThrough);
        Assert.Equal(120, options.To!.Value, 9);
        Assert.Equal(10, options.Segment, 9);
        Assert.Equal(0, options.Pictures, 9);
        Assert.Equal(5, options.Minutes, 9);
        Assert.Equal(8, options.TimeScale, 9);
        Assert.Equal(0.75, options.Scale, 9);
        Assert.Equal(1, Options.Parse(["--segment=0"]).Segment, 9);
        Assert.Equal(100, Options.Parse(["--time-scale=1000"]).TimeScale, 9);
    }

    [Theory]
    [InlineData("--hour=NaN")]
    [InlineData("--hour=Infinity")]
    [InlineData("--hour=1e307")]
    [InlineData("--scale=NaN")]
    [InlineData("--far=-Infinity")]
    [InlineData("--lod=1e999")]
    [InlineData("--shadow-distance=NaN")]
    [InlineData("--shadow-filter=Infinity")]
    [InlineData("--shadow-size=NaN")]
    public void InvalidClockAndGraphicsValuesCannotReachTheScene(string option)
    {
        Assert.Throws<FormatException>(() => Options.Parse(["--benchmark", option]));
    }

    [Theory]
    [InlineData("--climb-through", "--minutes=NaN")]
    [InlineData("--climb-through", "--minutes=Infinity")]
    [InlineData("--climb-through", "--minutes=1e307")]
    [InlineData("--climb-through", "--time-scale=NaN")]
    [InlineData("--benchmark", "--settle=-Infinity")]
    [InlineData("--benchmark", "--measure=1e999")]
    [InlineData("--benchmark", "--warmup=NaN")]
    public void InvalidTimingCannotDisableAnUnattendedRunsStoppingConditions(string mode, string option)
    {
        Assert.Throws<FormatException>(() => Options.Parse([mode, option]));
    }

    [Fact]
    public void FiniteTimingStillAcceptsScientificNotationAndKeepsTheMinimumTimeout()
    {
        Assert.Equal(0.25, Options.Parse(["--climb-through", "--minutes=2.5e-1"]).Minutes);
        Assert.Equal(0.1, Options.Parse(["--climb-through", "--minutes=-1"]).Minutes);
    }

    [Fact]
    public void TheBenchmarkTakesItsPlacesTimesAndFolder()
    {
        var options = Options.Parse(["--benchmark", "--hour=6:45", "--places=slot, big-crevasse", "--settle=0.5", "--measure=3", "--frames=8", "--out=results/run", "--label=high", "--windowed", "--no-views"]);
        Assert.True(options.Benchmark);
        Assert.Equal(6.75, options.Hour!.Value, 9);
        Assert.Equal(["slot", "big-crevasse"], options.Places);
        Assert.Equal(0.5, options.Settle, 9);
        Assert.Equal(1.0, options.Warmup, 9);
        Assert.Equal(0, Options.Parse(["--benchmark", "--warmup=0"]).Warmup, 9);
        Assert.Equal(0, Options.Parse(["--benchmark", "--warmup=-3"]).Warmup, 9);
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
    public void WithNothingThePictureIsDrawnAtItsBestAtTheScreensOwnSize()
    {
        var graphics = Options.Parse([]).Graphics;
        Assert.Equal(1, graphics.Scale, 9);
        Assert.Equal(4, graphics.ShadowSplits);
        Assert.Equal(160, graphics.ShadowDistance, 9);
        Assert.Equal(4096, graphics.ShadowSize);
        Assert.Equal(2, graphics.ShadowFilter);
        Assert.Equal(4, graphics.Msaa);
        Assert.True(graphics.Glow);
        Assert.False(graphics.Fxaa);
        Assert.False(graphics.Smaa);
        Assert.Equal(16, graphics.Aniso);
        Assert.Equal(1, graphics.Lod, 9);
        Assert.Equal(0, graphics.Far, 9);
        Assert.True(graphics.Prepass);
        Assert.False(graphics.NearFirst);
        Assert.False(graphics.FlatGround);
        Assert.Equal("", graphics.Differences(new Graphics()));
    }

    [Fact]
    public void ThePlayersOwnPictureIsChangedOnlyByWhatTheCommandLineGives()
    {
        var low = GraphicsChoices.Quality("low");
        Assert.Equal(low, Options.Parse([], low).Graphics);
        Assert.Equal(low with { Msaa = 0 }, Options.Parse(["--msaa=0", "--hour=7"], low).Graphics);
        Assert.Equal(0.75, Options.Parse([], low).Scale, 9);
    }

    [Fact]
    public void AQualityOnTheCommandLineSetsItsRowsAndLaterOptionsChangeThem()
    {
        Assert.Equal(GraphicsChoices.Quality("low"), Options.Parse(["--quality=low"]).Graphics);
        Assert.Equal(GraphicsChoices.Quality("medium"), Options.Parse(["--shadows=0", "--quality=medium"]).Graphics);
        var graphics = Options.Parse(["--prepass=0", "--no-glow", "--quality=low", "--scale=0.5"]).Graphics;
        Assert.False(graphics.Prepass);
        Assert.False(graphics.Glow);
        Assert.Equal(0.5, graphics.Scale, 9);
        Assert.Equal(2048, graphics.ShadowSize);
        Assert.Throws<ArgumentException>(() => Options.Parse(["--quality=ultra"]));
    }

    [Fact]
    public void SwitchesTakeAValueToo()
    {
        Assert.True(Options.Parse(["--smaa"]).Graphics.Smaa);
        Assert.False(Options.Parse(["--smaa", "--smaa=0"]).Graphics.Smaa);
        Assert.True(Options.Parse(["--fxaa=1"]).Graphics.Fxaa);
        Assert.False(Options.Parse(["--glow=off"]).Graphics.Glow);
        Assert.True(Options.Parse(["--no-glow", "--glow"]).Graphics.Glow);
    }

    [Fact]
    public void ThePicturesSettingsComeFromTheCommandLine()
    {
        var graphics = Options.Parse(["--scale=0.8", "--shadows=2", "--shadow-distance=90", "--shadow-size=2048", "--shadow-filter=1", "--msaa=0", "--fxaa", "--no-glow", "--lod=4", "--far=40", "--flat-ground"]).Graphics;
        Assert.Equal(0.8, graphics.Scale, 9);
        Assert.Equal(2, graphics.ShadowSplits);
        Assert.Equal(90, graphics.ShadowDistance, 9);
        Assert.Equal(2048, graphics.ShadowSize);
        Assert.Equal(1, graphics.ShadowFilter);
        Assert.Equal(0, graphics.Msaa);
        Assert.True(graphics.Fxaa);
        Assert.False(graphics.Glow);
        Assert.Equal(4, graphics.Lod, 9);
        Assert.Equal(40, graphics.Far, 9);
        Assert.True(graphics.FlatGround);
        Assert.Equal("scale=0.8 shadows=2 shadow-distance=90 shadow-size=2048 shadow-filter=1 msaa=0 fxaa no-glow lod=4 far=40 flat-ground", graphics.Differences(new Graphics()));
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
    public void ASmallerShadowMapGetsMoreDepthBiasSoTheSnowDoesntStripe()
    {
        Assert.Equal(0.03, new Graphics().ShadowBias, 9);
        Assert.Equal(0.06, Options.Parse(["--shadow-size=2048"]).Graphics.ShadowBias, 9);
        Assert.Equal(0.12, Options.Parse(["--shadow-size=1024"]).Graphics.ShadowBias, 9);
    }

    [Fact]
    public void TheGroundsDepthCanBeDrawnFirst()
    {
        Assert.True(Options.Parse(["--prepass"]).Graphics.Prepass);
        Assert.True(Options.Parse(["--prepass=1"]).Graphics.Prepass);
        Assert.False(Options.Parse(["--prepass", "--prepass=0"]).Graphics.Prepass);
        Assert.Equal("prepass=0", Options.Parse(["--prepass=0"]).Graphics.Differences(new Graphics()));
        Assert.Equal("prepass", new Graphics().Differences(new Graphics { Prepass = false }));
    }

    [Fact]
    public void TheGroundCanBeDrawnNearestFirst()
    {
        Assert.True(Options.Parse(["--near-first"]).Graphics.NearFirst);
        Assert.False(Options.Parse(["--near-first", "--near-first=off"]).Graphics.NearFirst);
        Assert.Equal("near-first", Options.Parse(["--near-first", "--prepass"]).Graphics.Differences(new Graphics()));
    }

    [Fact]
    public void TheSlantSamplesComeFromTheCommandLine()
    {
        Assert.Equal(4, Options.Parse(["--aniso=4"]).Graphics.Aniso);
        Assert.Equal(0, Options.Parse(["--aniso=off"]).Graphics.Aniso);
        Assert.Equal("aniso=2", Options.Parse(["--aniso=2"]).Graphics.Differences(new Graphics()));
        Assert.Equal(16, Options.Parse(["--aniso=16"]).Graphics.Aniso);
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
