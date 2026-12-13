using Everest.Physics.Testing;
using Xunit;

namespace Everest.Physics.Tests;

public class TerrainTests
{
    private static readonly Terrain Slope = TestMountain.Slope.Terrain;
    private static readonly Terrain Crevasse = TestMountain.Crevasse.Terrain;

    [Fact]
    public void MeasuresItsGroundAlongItsSurface()
    {
        Expect.Close(40 + Math.Sqrt(50 * 50 + 42 * 42) + 30, Slope.Length, 12);
        Assert.Equal(20 + 30 + 3 + 30 + 27, Crevasse.Length);
    }

    [Fact]
    public void FindsThePointAtADistanceAlongItsGround()
    {
        Assert.Equal(new Point(10, 0), Slope.Point(10));
        Assert.Equal(new Point(20, -15), Crevasse.Point(35));
        Assert.Equal(new Point(21.5, -30), Crevasse.Point(51.5));
    }

    [Fact]
    public void GivesTheWayAheadInTheWalkingDirectionTheSegmentBehindACornersOwn()
    {
        Assert.Equal(new Point(0, -1), Crevasse.Ahead(20, 1));
        Assert.Equal(new Point(-1, 0), Crevasse.Ahead(20, -1));
        Assert.Equal(new Point(1, 0), Crevasse.Ahead(10, 1));
        Assert.Equal(new Point(-1, 0), Crevasse.Ahead(53, -1));
        Assert.Equal(new Point(0, 1), Crevasse.Ahead(53, 1));
    }

    [Fact]
    public void NamesTheCornerAheadWhereAStepStops()
    {
        Assert.Equal(20, Crevasse.CornerAhead(10, 1));
        Assert.Equal(50, Crevasse.CornerAhead(20, 1));
        Assert.Equal(0, Crevasse.CornerAhead(20, -1));
    }

    [Fact]
    public void KnowsTheHeightOfTheGroundAWallsTopOnTheWall()
    {
        Expect.Close(21, Slope.Height(65), 12);
        Assert.Equal(-30, Crevasse.Height(21));
        Assert.Equal(0, Crevasse.Height(20));
        Assert.Equal(0, Crevasse.Height(-5));
        Assert.Equal(42, Slope.Height(500));
    }

    [Fact]
    public void FindsTheNearestPointOfItsSurfaceAWallsFaceBesideIt()
    {
        var beside = Crevasse.Nearest(new Point(23.1, -12));

        Assert.Equal(23, beside.X);
        Assert.Equal(-12, beside.Y);
        Expect.Close(53 + 18, beside.Along, 12);
    }

    [Fact]
    public void MeasuresAGroundLaidOnALineAlongThatLineAndTurnsOnlyAtTheLinesCorners()
    {
        // A hump on 4 m of flat, measured along the flat under it.
        var laid = new Terrain([new(0, 0), new(1, 0.1), new(2, 0), new(4, 0)], new Measure([0, 1, 2, 4], [0, 4]));
        var up = laid.Ahead(0.5, 1);

        Assert.Equal(4, laid.Length);
        Assert.Equal([0.0, 1, 2, 4], laid.Alongs);
        Assert.Equal(new Point(0.5, 0.05), laid.Point(0.5));
        Assert.Equal(new Point(3, 0), laid.Point(3));
        Expect.Close(1 / Math.Sqrt(1.01), up.X, 12);
        Expect.Close(0.1 / Math.Sqrt(1.01), up.Y, 12);
        Expect.Close(0.05, laid.Height(1.5), 12);
        Expect.Close(1, laid.Nearest(new Point(1, 2)).Along, 12);
        Assert.Equal(4, laid.CornerAhead(0.5, 1));
        Assert.Equal(4, laid.CornerAhead(1, 1));
        Assert.Equal(0, laid.CornerAhead(3, -1));
    }

    [Fact]
    public void MeasuresALineOverItsSurfaceEveryPointACorner()
    {
        Assert.Equal([0.0, 20, 50, 53, 83, 110], Crevasse.Alongs);
        Assert.Equal(Crevasse.Alongs, Crevasse.Corners);
    }

    [Fact]
    public void RefusesAMeasureThatDoesntGoOnAlongTheGroundOrMissesAPoint()
    {
        Pair[] points = [new(0, 0), new(1, 0), new(2, 0)];

        Assert.Throws<ArgumentException>(() => new Terrain(points, new Measure([0, 1, 1], [0, 1])));
        Assert.Throws<ArgumentException>(() => new Terrain(points, new Measure([0, 2], [0, 2])));
    }

    [Fact]
    public void RefusesGroundThatGoesBackOnItselfOrStandsStill()
    {
        Assert.Throws<ArgumentException>(() => new Terrain([new(0, 0), new(10, 0), new(5, 3)]));
        Assert.Throws<ArgumentException>(() => new Terrain([new(0, 0), new(0, 0), new(5, 3)]));
        Assert.Throws<ArgumentException>(() => new Terrain([new(0, 0)]));
    }
}
