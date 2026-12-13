using Everest.Core;
using Everest.Core.Level;
using Xunit;

namespace Everest.Tests;

public class FootfallsTests
{
    private static Route Line(string? ladder = null)
    {
        var points = new List<Route.Point>();
        for (var at = 0; at <= 40; at++)
        {
            points.Add(new Route.Point(at, 0, 0, -at, 0, at is >= 10 and <= 20 ? ladder : null));
        }
        return new Route(points);
    }

    [Fact]
    public void FeetTakeTurnsEitherSideOfTheLine()
    {
        var steps = Footfalls.Walk(Line(), 0, 5, Footfalls.Gait.Player).ToList();
        Assert.Equal(9, steps.Count);
        for (var at = 1; at < steps.Count; at++)
        {
            Assert.NotEqual(steps[at - 1].Left, steps[at].Left);
        }
        Assert.All(steps, step => Assert.Equal(step.Left, step.X < 0));
    }

    [Fact]
    public void NoPrintIsLeftOnALadder()
    {
        var steps = Footfalls.Walk(Line("bridge"), 0, 40, Footfalls.Gait.Pemba).ToList();
        Assert.DoesNotContain(steps, step => step.Distance is > 10.5 and < 19.5);
        Assert.Contains(steps, step => step.Distance > 20);
    }

    [Fact]
    public void AWalkerLeavesTheSamePrintsWhereverTheyStarted()
    {
        var whole = Footfalls.Walk(Line(), 0, 30, Footfalls.Gait.Player).Where(step => step.Distance >= 12).ToList();
        var late = Footfalls.Walk(Line(), 12, 30, Footfalls.Gait.Player).ToList();
        Assert.Equal(whole, late);
    }

    [Fact]
    public void TheTrenchIsTroddenDownTheTrailsMiddle()
    {
        var map = new PrintMap(new Trail(281), 0, 45);
        Footfalls.Tread(map, Line(), 6, 3);
        Assert.True(map.DepthAt(0, 30) > 0.01);
        Assert.Equal(0, map.DepthAt(1.5, 30));
    }
}
