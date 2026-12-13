using Everest.Physics.Testing;
using Xunit;

namespace Everest.Physics.Tests;

public class FacesTests
{
    private static readonly Walking Walking = new(
        TestMountain.Settings.WalkingCost,
        TestMountain.Settings.Steepest,
        TestMountain.Settings.WalkingPower,
        TestMountain.Settings.FastestWalk);

    /// <summary>Flat to a crevasse from x = 20 to 23, 10 m deep, with a ledge a metre wide 2 m down
    /// its near wall; then a wall 4 m high at x = 30, its top bevelled at 53°, and flat above it.
    /// Along the ground: the near lip at 20, the ledge from 22 to 23, the foot from 31 to 33, the far
    /// lip at 43, the wall from 50 to 54, and its bevel to 54.625.</summary>
    private static readonly Terrain Ground = new(
    [
        new(0, 0),
        new(20, 0),
        new(20, -2),
        new(21, -2),
        new(21, -10),
        new(23, -10),
        new(23, 0),
        new(30, 0),
        new(30, 4),
        new(30.375, 4.5),
        new(40, 4.5),
    ]);

    /// <summary>The route's marks: a ladder across the crevasse and one up the wall.</summary>
    private static readonly double[] Marks = [20, 43, 50, 54];

    private readonly Faces _faces = new(Ground, Walking, Marks);

    [Fact]
    public void FindsEachStretchTooSteepToWalkItsFootAndItsTopWhereverAlongTheGroundTheyAre()
    {
        var down = _faces.At(21);
        var up = _faces.At(38);
        var wall = _faces.At(52);

        Assert.NotNull(down);
        Assert.NotNull(up);
        Assert.NotNull(wall);
        Assert.Equal((20.0, 22.0, 22.0, 20.0, -1), (down.From, down.To, down.Foot, down.Top, down.Up));
        Assert.Equal((33.0, 43.0, 33.0, 43.0, 1), (up.From, up.To, up.Foot, up.Top, up.Up));
        Assert.Equal((50.0, 54.0, 50.0, 54.0, 1), (wall.From, wall.To, wall.Foot, wall.Top, wall.Up));
        Assert.Null(_faces.At(10));
        // A bevel a climber walks isn't a face.
        Assert.Null(_faces.At(54.3));
    }

    [Fact]
    public void SaysWhereAlongTheGroundAFaceIsAHeightUp()
    {
        var up = _faces.At(38);
        var down = _faces.At(26);

        Assert.Equal(39, up?.AlongAt(-4));
        Assert.Equal(43, up?.AlongAt(5));
        Assert.Equal(25, down?.AlongAt(-4));
        Assert.Equal(31, down?.AlongAt(-20));
    }

    [Fact]
    public void FindsTheFaceAClimberStandsAtTheFootOfOrAtTheLipOf()
    {
        Assert.Same(_faces.At(52), _faces.Above(50.2, 0.3));
        Assert.Null(_faces.Above(49, 0.3));
        Assert.Same(_faces.At(38), _faces.Below(43.4, 0.5));
        Assert.Same(_faces.At(21), _faces.Below(19.8, 0.5));
    }

    [Fact]
    public void CallsALedgeAndACrevassesFootDeadEndsAndTheGroundTheRouteReachesOpen()
    {
        Assert.True(_faces.DeadEnd(22.5));
        Assert.True(_faces.DeadEnd(32));
        Assert.False(_faces.DeadEnd(10));
        Assert.False(_faces.DeadEnd(46));
        Assert.False(_faces.DeadEnd(54.3));
        // A face is nobody's ground to stand on, so no dead end either.
        Assert.False(_faces.DeadEnd(52));
    }
}
