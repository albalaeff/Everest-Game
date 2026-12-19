using Everest.Core;
using Everest.Core.Climb;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The climb through's player where the body alone can't go on (#400's gate).</summary>
public class StuckWatchTests
{
    [Fact]
    public void GoesOnWhileTheClimberGetsOnHoweverSlowly()
    {
        var watch = new StuckWatch(Options.Parse(["--climb-through"]));
        for (var second = 0; second < 600; second++)
        {
            Assert.Equal(StuckMove.Go, watch.Frame(1, second / (StuckWatch.HaulAfter - 1)));
        }
    }

    [Fact]
    public void HoldsFForAWhileWhereTheClimberStandsAndThenGivesTheWayUp()
    {
        var watch = new StuckWatch(Options.Parse(["--climb-through"]));
        Assert.Equal(StuckMove.Go, watch.Frame(0.5, 100));
        var moves = new List<(double Second, StuckMove Move)>();
        for (var second = 1; second <= StuckWatch.SkipAfter; second++)
        {
            moves.Add((second, watch.Frame(1, 100.5)));
        }

        Assert.All(moves.Where(move => move.Second < StuckWatch.HaulAfter), move => Assert.Equal(StuckMove.Go, move.Move));
        Assert.All(moves.Where(move => move.Second >= StuckWatch.HaulAfter && move.Second < StuckWatch.HaulAfter + StuckWatch.HaulFor), move => Assert.Equal(StuckMove.Haul, move.Move));
        Assert.All(moves.Where(move => move.Second >= StuckWatch.HaulAfter + StuckWatch.HaulFor && move.Second < StuckWatch.SkipAfter), move => Assert.Equal(StuckMove.Go, move.Move));
        Assert.Equal(StuckMove.Stop, moves[^1].Move);
        Assert.Equal(0, watch.Skips);
        Assert.Equal(("stalled", false), watch.Result(complete: false, timed: true, headless: false));
    }

    [Fact]
    public void ARealMetreAfterHaulingResetsTheWatchAndCanStillCount()
    {
        var watch = new StuckWatch(Options.Parse(["--climb-through", "--seed=451"]));
        watch.Frame(0, 124.8);
        Assert.Equal(StuckMove.Haul, watch.Frame(StuckWatch.HaulAfter, 124.8));
        Assert.Equal(StuckMove.Go, watch.Frame(1, 125.8));
        Assert.Equal(StuckMove.Haul, watch.Frame(StuckWatch.HaulAfter, 125.8));
        Assert.Equal(StuckMove.Go, watch.Frame(1, 126.8));
        Assert.Equal(("complete", true), watch.Result(complete: true, timed: true, headless: false));
        Assert.Equal(("complete", false), watch.Result(complete: true, timed: false, headless: false));
    }

    [Fact]
    public void EvenACompleteHeadlessRunWithMeasuredFramesIsIneligible()
    {
        var watch = new StuckWatch(Options.Parse(["--climb-through"]));
        Assert.Equal(("complete", false), watch.Result(complete: true, timed: true, headless: true));
    }

    [Fact]
    public void AFailedDiagnosticJumpDoesNotLoopAtTheSameLadder()
    {
        var watch = new StuckWatch(Options.Parse(["--climb-through", "--allow-skip"]));
        watch.Frame(0, 84.2);
        Assert.Equal(StuckMove.Skip, watch.Frame(StuckWatch.SkipAfter, 84.2));
        Assert.Equal(StuckMove.Go, watch.Frame(1, 92.2));
        Assert.Equal(StuckMove.Skip, watch.Frame(StuckWatch.SkipAfter, 92.2));
        Assert.Equal(StuckMove.Stop, watch.Frame(StuckWatch.SkipAfter, 92.5));
        Assert.Equal(2, watch.Skips);
        Assert.Equal(("assisted", false), watch.Result(complete: false, timed: true, headless: false));
    }

    [Fact]
    public void ReachingTheTargetAfterASkipCanNeverPass()
    {
        var watch = new StuckWatch(Options.Parse(["--climb-through", "--allow-skip"]));
        watch.Frame(0, 124.8);
        Assert.Equal(StuckMove.Skip, watch.Frame(StuckWatch.SkipAfter, 124.8));
        Assert.Equal(StuckMove.Go, watch.Frame(1, 132.8));
        Assert.Equal(1, watch.Skips);
        Assert.Equal(("assisted", false), watch.Result(complete: true, timed: true, headless: false));
    }

    [Theory]
    [InlineData("--allow-skip", "assisted")]
    [InlineData("--along=124.8", "assisted")]
    [InlineData("--to=130", "complete")]
    [InlineData("--time-scale=8", "complete")]
    [InlineData("--time-scale=0.5", "complete")]
    [InlineData("--hour=7", "complete")]
    public void DiagnosticRunsCannotCountEvenWithoutASkip(string option, string outcome)
    {
        var watch = new StuckWatch(Options.Parse(["--climb-through", option]));
        Assert.Equal((outcome, false), watch.Result(complete: true, timed: true, headless: false));
    }

    [Fact]
    public void AFallBackDoesntCountAsGettingOn()
    {
        var watch = new StuckWatch(Options.Parse(["--climb-through"]));
        watch.Frame(0, 200);
        for (var second = 1; second < StuckWatch.HaulAfter; second++)
        {
            watch.Frame(1, 190 + second * 0.15);
        }
        Assert.Equal(StuckMove.Haul, watch.Frame(1, 199.5));
    }
}
