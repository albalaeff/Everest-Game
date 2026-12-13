using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class FrameStatsTests
{
    [Fact]
    public void ReadsTheMedianAndTheWorstFrame()
    {
        var stats = new FrameStats([10, 12, 11, 30, 9]);
        Assert.Equal(5, stats.Count);
        Assert.Equal(11, stats.Median);
        Assert.Equal(30, stats.Worst);
    }

    [Fact]
    public void CountsTheFramesOverTheBudgetAndLate()
    {
        var stats = new FrameStats([12.9, 13.1, 16.0, 16.8, 40]);
        Assert.Equal(4, stats.OverBudget);
        Assert.Equal(2, stats.Late);
    }

    [Fact]
    public void ReadsAPercentileBetweenTheNearestFrames()
    {
        Assert.Equal(15, FrameStats.Percentile([10, 20], 0.5));
        Assert.Equal(0, FrameStats.Percentile([], 0.5));
    }

    [Fact]
    public void NoFramesGiveNothing()
    {
        var stats = new FrameStats([]);
        Assert.Equal(0, stats.Count);
        Assert.Equal(0, stats.Worst);
    }
}
