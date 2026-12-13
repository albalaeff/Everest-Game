using Everest.Physics.Testing;
using Xunit;

namespace Everest.Physics.Tests;

/// <summary>A rescue line, held to today's numbers to the last digit (<see cref="Recorded"/>).</summary>
public class RescueLineTests
{
    [Fact]
    public void RunsDownTheGroundsCornersAndIsBuiltAShareAtATimeAsTodaysIs()
    {
        var snow = new Snow(TestMountain.Crevasse.Terrain, TestMountain.Snow);
        // From the snow before the crevasse down its near wall to its floor.
        var line = new RescueLine("line", 15, 52, "pemba");
        var trace = new List<object> { line.View(snow) };
        foreach (var share in (double[])[0.3, 0.3, 0.3, 0.1, 0.2])
        {
            trace.Add(new { Built = line.Build(share), line.Ready, line.Progress, Save = line.Save() });
        }
        trace.Add(line.View(snow));
        // From up the far wall down it, half built.
        var back = new RescueLine("back", 80, 60, "you", 0.5);
        trace.Add(back.View(snow));
        trace.Add(back.Down);
        trace.Add(((double[])[10, 60, 70, 80, 90]).Select(back.Holds).ToArray());
        trace.Add(RescueLine.Load(back.Save()).Save());

        Assert.Equal("a130ad80", Recorded.Digest(trace));
        Assert.True(line.Ready);
        Assert.Equal([new Point(15, 0.23337808533106), new Point(20, 0), new Point(20, -30), new Point(22, -30)], line.Shape(snow));
        Assert.Equal(-1, back.Down);
        Assert.Equal([new Point(23, -3), new Point(23, -23)], back.Shape(snow));
        Assert.Equal(0.5, back.Progress);
    }
}
