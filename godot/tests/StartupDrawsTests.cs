using Everest.Core;
using Xunit;
using Counts = Everest.Core.StartupDraws.Counts;

namespace Everest.Tests;

public class StartupDrawsTests
{
    [Fact]
    public void ReadsOutsideEachBracketAndReportsOnlyAfterCapture()
    {
        var events = new List<string>();
        var input = new Queue<Counts>([
            new(1, 2, 3, 4, 5), new(6, 8, 10, 12, 14),
            new(20, 30, 40, 50, 60), new(20, 31, 42, 53, 64)
        ]);
        var draws = new StartupDraws(events.Add, () =>
        {
            events.Add("read");
            return input.Dequeue();
        });
        draws.PostDraw(); // No matching pre.
        Assert.False(draws.HasPair);
        for (int i = 0; i < 10; i++)
        {
            draws.PreDraw();
            draws.PostDraw();
        }
        Assert.True(draws.HasPair);
        Assert.Empty(input);
        Assert.Equal([
            "read", "frame_pre_draw.1", "frame_post_draw.1", "read",
            "read", "frame_pre_draw.2", "frame_post_draw.2", "read"
        ], events);
        draws.Report();
        Assert.Equal(10, events.Count);
        Assert.Equal("pipeline.1 order=canvas,mesh,surface,draw,specialization pre=1,2,3,4,5 post=6,8,10,12,14 delta=5,6,7,8,9", events[8]);
        Assert.Equal("pipeline.2 order=canvas,mesh,surface,draw,specialization pre=20,30,40,50,60 post=20,31,42,53,64 delta=0,1,2,3,4", events[9]);
    }

    [Fact]
    public void DistinguishesZeroAndDecreasingCountersFromMissingSignals()
    {
        var log = new List<string>();
        var input = new Queue<Counts>([new(uint.MaxValue, 0, 0, 0, 0), default, default]);
        var draws = new StartupDraws(log.Add, input.Dequeue);
        draws.PreDraw();
        draws.PostDraw();
        draws.PreDraw();
        draws.Report();
        Assert.EndsWith("pre=4294967295,0,0,0,0 post=0,0,0,0,0 delta=-4294967295,0,0,0,0", log[3]);
        Assert.EndsWith("pre=0,0,0,0,0 post=unavailable delta=unavailable", log[4]);
    }

    [Fact]
    public void MarkerOnlyWindowsKeepTheirOwnNumberingWithoutCounterRows()
    {
        var log = new List<string>();
        for (int i = 0; i < 2; i++)
        {
            var draws = new StartupDraws(log.Add, null);
            draws.PreDraw();
            draws.PostDraw();
            draws.Report();
        }
        Assert.Equal(["frame_pre_draw.1", "frame_post_draw.1", "frame_pre_draw.1", "frame_post_draw.1"], log);
    }
}
