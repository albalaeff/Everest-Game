using Everest.Core;
using Xunit;

namespace Everest.Tests;

/// <summary>The climb through's frames by where they were drawn (#400's gate).</summary>
public class ClimbThroughLogTests
{
    [Fact]
    public void GathersTheFramesInRowsOfSoManyMetresAlongNearestBaseCampFirst()
    {
        var log = new ClimbThroughLog(25, 60);
        log.Add(30, 0, 16.7, 9, 1, "04:00");
        log.Add(10, 1, 16.6, 8, 1, "03:50");
        log.Add(26, 2, 16.7, 10, 1, "04:01");
        // Back down below a row's start: its frames go to the row they were drawn in.
        log.Add(24.9, 3, 16.6, 8, 1, "03:59");

        Assert.Equal([0.0, 25.0], log.Rows.Select(row => row.From));
        Assert.Equal([25.0, 50.0], log.Rows.Select(row => row.To));
        Assert.Equal([2, 2], log.Rows.Select(row => row.Frames.Count));
        Assert.Equal("03:50", log.Rows[0].Hour);
        Assert.Equal("04:00", log.Rows[1].Hour);
        Assert.Equal(9.5, log.Rows[1].Gpu.Median, 9);
        Assert.Equal(4, log.Whole.Frames.Count);
        Assert.Equal(0, log.Whole.From);
        Assert.Equal(50, log.Whole.To);
    }

    [Fact]
    public void WholeUsesTheBoundsOfTheSampledSegments()
    {
        var log = new ClimbThroughLog(25, 60);
        Assert.Equal(0, log.Whole.From);
        Assert.Equal(0, log.Whole.To);
        Assert.Equal(0, log.Whole.Frames.Count);

        log.Add(110, 0, 16, 9, 1, "04:00");
        log.Add(35, 1, 16, 9, 1, "03:50");

        var whole = log.Whole;
        Assert.Equal(25, whole.From);
        Assert.Equal(125, whole.To);
        Assert.Equal(2, whole.Frames.Count);
    }

    [Fact]
    public void CountsAFrameLongerThanARefreshAndAHalfAsDroppedAndReadsTheFramesASecond()
    {
        var log = new ClimbThroughLog(25, 60);
        for (var i = 0; i < 58; i++)
        {
            log.Add(5, i, 1000.0 / 60, 9, 1, "");
        }
        log.Add(5, 58, 24.9, 9, 1, "");
        log.Add(5, 59, 33.3, 9, 1, "");

        var row = log.Rows.Single();
        Assert.Equal(1, row.Dropped);
        Assert.Equal(1.0 / 60, row.DroppedShare, 9);
        Assert.Equal(60 / ((58 * 1000.0 / 60 + 24.9 + 33.3) / 1000), row.Fps, 9);
        Assert.Equal(1000.0 / 60, log.Period, 9);
    }

    [Fact]
    public void KeepsTheWorstHitchesWithWhereAndWhenTheyCame()
    {
        var log = new ClimbThroughLog(25, 60);
        log.Add(5, 1, 49, 9, 1, "");
        for (var i = 0; i < ClimbThroughLog.Hitches + 5; i++)
        {
            log.Add(i, i, 51 + i, 9, 1, "");
        }

        Assert.Equal(ClimbThroughLog.Hitches, log.Worst.Count);
        Assert.Equal(new ClimbThroughLog.Hitch(24, 24, 75), log.Worst[0]);
        Assert.Equal(56, log.Worst[^1].Milliseconds);
    }

    [Fact]
    public void LeavesAnUnknownGraphicsCardTimeOut()
    {
        var log = new ClimbThroughLog(25, 0);
        log.Add(5, 0, 16, 0, 1, "");
        log.Add(5, 0, 16, 0, 1, "");

        Assert.Equal(0, log.Rows[0].Gpu.Count);
        Assert.Equal(1000.0 / 60, log.Period, 9);
    }
}
