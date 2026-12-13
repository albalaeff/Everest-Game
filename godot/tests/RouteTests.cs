using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class RouteTests
{
    // Four metres flat up the valley, then three metres straight up a ladder on a wall.
    private static readonly Route Line = new([
        new(0, 0, 0, 0, 0, null),
        new(4, 0, 0, -4, 0, null),
        new(7, 0, 3, -4, 0, "wall"),
    ]);

    [Fact]
    public void ItIsAsLongAsTheWayTheFeetGo()
    {
        Assert.Equal(7, Line.Length, 9);
    }

    [Fact]
    public void APointBetweenTwoLiesBetweenThem()
    {
        var point = Line.At(2);
        Assert.Equal(-2, point.Z, 9);
        Assert.Equal(2, point.Along, 9);
        Assert.Null(point.Ladder);
        Assert.Equal("wall", Line.At(6).Ladder);
    }

    [Fact]
    public void ItIsHeldAtItsEnds()
    {
        Assert.Equal(0, Line.At(-5).Z, 9);
        Assert.Equal(3, Line.At(50).Y, 9);
    }

    [Fact]
    public void APlaceAlongTheRouteIsFoundOnTheLine()
    {
        Assert.Equal(5, Line.DistanceAt(5), 9);
        Assert.Equal(0, Line.DistanceAt(-1), 9);
        Assert.Equal(7, Line.DistanceAt(99), 9);
    }

    [Fact]
    public void ALadderUpAWallIsStraightUpAndTheFlatIsLevel()
    {
        Assert.Equal(0, Line.Steepness(2), 9);
        Assert.Equal(1, Line.Steepness(5.5), 9);
    }

    [Fact]
    public void TheTrailTurnsTheShortWayRound()
    {
        var turning = new Route([
            new(0, 0, 0, 0, 3.1, null),
            new(1, 0, 0, -1, -3.1, null),
        ]);
        // From just short of half a turn left to just short of half a turn right is a small turn
        // across the back, not nearly a whole turn back the other way.
        Assert.Equal(Math.PI, Math.Abs(turning.At(0.5).Heading), 6);
    }

    [Fact]
    public void ItIsReadFromTheExportedLine()
    {
        var route = Route.Parse("""{"points": [[0, 1, 2, 3, 0.5, null], [1, 1, 2, 2, 0.5, "block"]]}""");
        Assert.Equal(2, route.Points.Count);
        Assert.Equal("block", route.Points[1].Ladder);
        Assert.Equal(1, route.Length, 9);
    }

    [Fact]
    public void ALineNeedsTwoPoints()
    {
        Assert.Throws<ArgumentException>(() => new Route([new(0, 0, 0, 0, 0, null)]));
    }
}
