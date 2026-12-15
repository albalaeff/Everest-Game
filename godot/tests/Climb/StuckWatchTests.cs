using Everest.Core.Climb;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The climb through's player where the body alone can't go on (#400's gate).</summary>
public class StuckWatchTests
{
    [Fact]
    public void GoesOnWhileTheClimberGetsOnHoweverSlowly()
    {
        var watch = new StuckWatch();
        for (var second = 0; second < 600; second++)
        {
            Assert.Equal(StuckMove.Go, watch.Frame(1, second / (StuckWatch.HaulAfter - 1)));
        }
    }

    [Fact]
    public void HoldsFForAWhileWhereTheClimberStandsAndThenGivesTheWayUp()
    {
        var watch = new StuckWatch();
        Assert.Equal(StuckMove.Go, watch.Frame(0.5, 100));
        var moves = new List<(double Second, StuckMove Move)>();
        for (var second = 1; second <= StuckWatch.SkipAfter; second++)
        {
            moves.Add((second, watch.Frame(1, 100.5)));
        }

        Assert.All(moves.Where(move => move.Second < StuckWatch.HaulAfter), move => Assert.Equal(StuckMove.Go, move.Move));
        Assert.All(moves.Where(move => move.Second >= StuckWatch.HaulAfter && move.Second < StuckWatch.HaulAfter + StuckWatch.HaulFor), move => Assert.Equal(StuckMove.Haul, move.Move));
        Assert.All(moves.Where(move => move.Second >= StuckWatch.HaulAfter + StuckWatch.HaulFor && move.Second < StuckWatch.SkipAfter), move => Assert.Equal(StuckMove.Go, move.Move));
        Assert.Equal(StuckMove.Skip, moves[^1].Move);
        // Put further along, it's getting on again.
        Assert.Equal(StuckMove.Go, watch.Frame(1, 110));
    }

    [Fact]
    public void AFallBackDoesntCountAsGettingOn()
    {
        var watch = new StuckWatch();
        watch.Frame(0, 200);
        for (var second = 1; second < StuckWatch.HaulAfter; second++)
        {
            watch.Frame(1, 190 + second * 0.15);
        }
        Assert.Equal(StuckMove.Haul, watch.Frame(1, 199.5));
    }
}
