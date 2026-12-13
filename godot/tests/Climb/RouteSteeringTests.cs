using Everest.Core.Climb;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>Forward and back, as the walk the physics knows: today's `route-steering.test.ts`.</summary>
public class RouteSteeringTests
{
    /// <summary>A small slope for the steering: flat ground to a wall 4 m high with a ladder up it, a
    /// flat top, a crevasse 3 m wide with a ladder across it, and a drop of 3 m with a ladder down it.</summary>
    private sealed class SmallSlope : ISteeredSlope
    {
        public Terrain Terrain { get; } = new([
            new(0, 0), new(10, 0), new(10, 4), new(20, 4), new(20, -6),
            new(23, -6), new(23, 4), new(30, 4), new(30, 1), new(40, 1),
        ]);

        public IReadOnlyList<string> Ladders { get; } = ["wall", "crevasse", "drop"];

        public double At { get; set; }

        public string? On { get; set; }

        public bool Falling { get; set; }

        public bool Hanging { get; set; }

        public bool OnIce { get; set; }

        public SteeredClimber Climber(string id) => new(On, Falling, Hanging, OnIce);

        public double Along(string id) => At;

        public IReadOnlyList<Point> Ladder(string id) => id switch
        {
            "wall" => [new(10, 0), new(10, 4)],
            "crevasse" => [new(20, 4), new(23, 4)],
            "drop" => [new(30, 4), new(30, 1)],
            _ => [],
        };
    }

    [Fact]
    public void WalksAlongTheRouteOnTheGroundTheWayTheClimberLooks()
    {
        var slope = new SmallSlope { At = 4 };
        var steering = new RouteSteering(slope);
        Assert.Equal(Direction.Right, steering.Way("player", true, 1));
        Assert.Equal(Direction.Left, steering.Way("player", false, 1));
        Assert.Equal(Direction.Left, steering.Way("player", true, -1));
        Assert.Equal(Direction.Right, steering.Way("player", false, -1));
    }

    [Fact]
    public void GoesUpALadderThatStandsAgainstAWallFromItsFootAndOnIt()
    {
        var slope = new SmallSlope { At = 9.7 };
        var steering = new RouteSteering(slope);
        Assert.Equal(Direction.UpRight, steering.Way("player", true, 1));
        slope.At = 10;
        slope.On = "wall";
        Assert.Equal(Direction.UpRight, steering.Way("player", true, 1));
        Assert.Equal(Direction.DownLeft, steering.Way("player", false, 1));
    }

    [Fact]
    public void ComesBackDownThatLadderFromTheTopLookingDownTheRoute()
    {
        var steering = new RouteSteering(new SmallSlope { At = 14.2 });
        Assert.Equal(Direction.DownLeft, steering.Way("player", true, -1));
    }

    [Fact]
    public void WalksStraightOntoALadderLaidAcrossACrevasseNotDownTheCrevassesWall()
    {
        var slope = new SmallSlope { At = 23.8 };
        var steering = new RouteSteering(slope);
        Assert.Equal(Direction.Right, steering.Way("player", true, 1));
        slope.On = "crevasse";
        Assert.Equal(Direction.Right, steering.Way("player", true, 1));
        Assert.Equal(Direction.Left, steering.Way("player", false, 1));
    }

    [Fact]
    public void GoesDownALadderThatStandsInADropGoingOnUpTheRoute()
    {
        var steering = new RouteSteering(new SmallSlope { At = 53.7 });
        Assert.Equal(Direction.DownRight, steering.Way("player", true, 1));
    }

    [Fact]
    public void ClimbsAFaceOfIceOnTheToolsUpToItsLipTheFlatTopJustAheadAndBackDownIt()
    {
        // The wall from 10 to 14 m along, 5 cm under its lip: the flat top is all that's ahead.
        var slope = new SmallSlope { OnIce = true, At = 13.95 };
        var steering = new RouteSteering(slope);
        Assert.Equal(Direction.UpRight, steering.Way("player", true, 1));
        Assert.Equal(Direction.DownLeft, steering.Way("player", false, 1));
        // Once over the lip, on their feet, on along the top.
        slope.OnIce = false;
        slope.At = 14;
        Assert.Equal(Direction.Right, steering.Way("player", true, 1));
    }

    [Fact]
    public void ClimbsDownAFaceOfIceOnTheToolsToItsFootTheFlatFloorJustAhead()
    {
        // The crevasse's near wall, from 24 m along down to 34, 5 cm above its floor.
        var slope = new SmallSlope { OnIce = true, At = 33.95 };
        var steering = new RouteSteering(slope);
        Assert.Equal(Direction.DownRight, steering.Way("player", true, 1));
        Assert.Equal(Direction.UpLeft, steering.Way("player", false, 1));
    }

    [Fact]
    public void ClimbsTheRopeHangingOnItAndLetsDown()
    {
        var steering = new RouteSteering(new SmallSlope { Hanging = true });
        Assert.Equal(Direction.Up, steering.Way("player", true, 1));
        Assert.Equal(Direction.Down, steering.Way("player", false, 1));
    }

    [Fact]
    public void KnowsEveryLadderOfTheIcefallByItsEnds()
    {
        var physics = new TestIcefall().Physics;
        var steering = new RouteSteering(new PhysicsSlope(physics));
        // Set off, at Base Camp, on the moraine: the way on is flat.
        Assert.Equal(Direction.Right, steering.Way("player", true, 1));
        Assert.True(physics.Ladders.Count > 10);
    }

    [Fact]
    public void ClimbsThePopcornsWallOfIceOnTheToolsOverItsLipNotAlongTheTop()
    {
        var physics = new TestIcefall().Physics;
        var wall = physics.Face(86) ?? throw new InvalidOperationException("No face of ice 86 m along the Icefall");
        var steering = new RouteSteering(new StoppedUnderTheLip(physics, wall.Top - 0.01));
        Assert.Equal(Direction.UpRight, steering.Way("player", true, 1));
    }

    /// <summary>A climber on their tools a centimetre under a face's lip, as one stopped there (the
    /// report of the bug), on the Icefall's own ground and ladders.</summary>
    private sealed class StoppedUnderTheLip(SlopePhysics physics, double along) : ISteeredSlope
    {
        public SteeredClimber Climber(string id) => new(null, false, false, true);

        public double Along(string id) => along;

        public IReadOnlyList<Point> Ladder(string id) => physics.Ladder(id);

        public IReadOnlyList<string> Ladders => physics.Ladders;

        public Terrain Terrain => physics.Terrain;
    }
}
