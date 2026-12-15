using System.Runtime.CompilerServices;
using System.Text.Json;
using Everest.Core.Level;
using Everest.Physics;
using Xunit;

namespace Everest.Tests.Level;

/// <summary>The glacier's ground across the trail, as a body walks it (<see cref="FreeFooting"/>, free
/// movement, #338): today's `free-footing.test.ts`, and today's own numbers over the whole route
/// (<c>footing.json</c>, recorded by <c>godot/tools/footing-fixtures.ts</c>).</summary>
public class FreeFootingTests
{
    private static readonly Icefall Place = TodaysIcefall.Place;
    private static readonly FreeFooting Feet = new(Place.Trail, Place.Ground.Drawn, Place.Seracs, Place.Pitch.Pads);
    private static readonly Terrain Terrain = Place.Terrain;

    private static Point At(double along) => Terrain.Point(along);

    /// <summary>Whether a point of the world is inside a tower of ice, as its block stands.</summary>
    private static bool InATower(Spot spot) => Place.Seracs.Any(serac =>
    {
        var (dx, dz) = (spot.X - serac.X, spot.Z - serac.Z);
        var across = dx * Math.Cos(serac.Turn) - dz * Math.Sin(serac.Turn);
        var deep = dx * Math.Sin(serac.Turn) + dz * Math.Cos(serac.Turn);
        return Math.Abs(across) < serac.Width * 0.45 && Math.Abs(deep) < serac.Depth * 0.45;
    });

    [Fact]
    public void IsTodaysOwnGroundAcrossTheTrailOverTheWholeRoute()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Here(), "footing.json")));
        var samples = file.RootElement.GetProperty("samples");
        Assert.True(samples.GetArrayLength() >= 1500);
        foreach (var row in samples.EnumerateArray())
        {
            var (along, side, way) = (row[0].GetDouble(), row[1].GetDouble(), row[2].GetInt32());
            var what = $"{along} m along, {side} m aside, way {way}";
            var point = At(along);
            var spot = Feet.Spot(point, side);
            Recorded.Same(row[3][0], spot.X, $"{what}: x");
            Recorded.Same(row[3][1], spot.Y, $"{what}: y");
            Recorded.Same(row[3][2], spot.Z, $"{what}: z");
            Recorded.Same(row[4], Feet.Reach(point, side, way, 4), $"{what}: reach in 4 m");
            Recorded.Same(row[5], Feet.Reach(point, side, way, 12), $"{what}: reach in 12 m");
            Assert.True(row[6].GetBoolean() == Feet.ClearAlong(point, At(along + 0.6), side), $"{what}: clear up the route");
            Assert.True(row[7].GetBoolean() == Feet.ClearAlong(point, At(along - 0.6), side), $"{what}: clear down it");
        }
    }

    [Fact]
    public void IsThePhysicsOwnLineOnTheTrailToTheMillimetre()
    {
        foreach (var along in new[] { 0, 40, 250, 600, Terrain.Length - 1 })
        {
            var spot = Feet.Spot(At(along), 0);
            var line = Place.Trail.Place(At(along));
            Assert.Equal(line.X, spot.X, 6);
            Assert.Equal(line.Y, spot.Y, 3);
            Assert.Equal(line.Z, spot.Z, 6);
        }
    }

    [Fact]
    public void StandsAClimberOffTheTrailOnTheGlaciersOwnGroundThereAsItsDrawn()
    {
        var point = At(20);
        var side = Feet.Reach(point, 0, 1, 6);
        Assert.True(side > 3, $"{side}");
        var spot = Feet.Spot(point, side);
        Assert.Equal(Place.Ground.Drawn.HeightAt(spot.X, spot.Z), spot.Y, 6);
    }

    [Fact]
    public void StandsThemOnTheDrawnIceBesideAWallOfTheRouteNeverUnderIt()
    {
        // Beside the Block, where the corridor's rows are carried along the valley at its wall: the
        // shape's own height put the feet 2.5 m under the drawn ice, the eyes inside it.
        var point = At(32.75);
        var checkedSpots = 0;
        foreach (var way in new[] { 1, -1 })
        {
            var furthest = Feet.Reach(point, 0, way, 12);
            for (var side = 0.0; Math.Abs(side) <= Math.Abs(furthest); side += way * 0.1)
            {
                if (Math.Abs(side) < 2 * FreeFooting.OnLine)
                {
                    continue;
                }
                var spot = Feet.Spot(point, side);
                Assert.Equal(Place.Ground.Drawn.HeightAt(spot.X, spot.Z), spot.Y, 6);
                checkedSpots++;
            }
        }
        Assert.True(checkedSpots > 20, $"{checkedSpots}");
    }

    [Fact]
    public void TakesNoWalkAcrossIntoATowerNorUpOrDownAStepTooSteep()
    {
        var steps = 0;
        for (var along = 5.0; along < Terrain.Length; along += 61)
        {
            foreach (var way in new[] { 1, -1 })
            {
                var point = At(along);
                var side = 0.0;
                for (var step = 0; step < 40; step++)
                {
                    var before = Feet.Spot(point, side);
                    side = Feet.Reach(point, side, way, 0.2);
                    var after = Feet.Spot(point, side);
                    if (Math.Abs(side) <= FreeFooting.OnLine)
                    {
                        continue;
                    }
                    steps++;
                    var run = Math.Sqrt((after.X - before.X) * (after.X - before.X) + (after.Z - before.Z) * (after.Z - before.Z));
                    Assert.True(Math.Abs(after.Y - before.Y) <= FreeFooting.Steepest * run + 1e-9, $"{along} m along, {side} m aside");
                    Assert.False(InATower(after), $"{along} m along, {side} m aside");
                }
            }
        }
        Assert.True(steps > 150, $"{steps}");
    }

    [Fact]
    public void IsStoppedByATowerOfIceStandingBesideTheTrail()
    {
        var span = Terrain.Points[^1].X;
        var serac = Place.Seracs
            .Where(serac => serac.Height > 3 && -serac.Z > 50 && -serac.Z < span - 50)
            .OrderBy(serac => Math.Abs(serac.X - Place.Trail.Aside(-serac.Z)))
            .First();
        var along = Terrain.Nearest(new Point(-serac.Z, Place.Shape.HeightAt(serac.X, serac.Z))).Along;
        var point = At(along);
        var toward = serac.X > Place.Trail.Aside(point.X) ? 1 : -1;
        var reach = Math.Abs(serac.X - Place.Trail.Aside(point.X));
        Assert.True(Math.Abs(Feet.Reach(point, 0, toward, reach + 20)) < reach);
        // One whom a jump left inside it walks out of it.
        var inside = serac.X - Place.Trail.Aside(point.X);
        Assert.True(InATower(Feet.Spot(point, inside)));
        Assert.NotEqual(inside, Feet.Reach(point, inside, toward, 30));
    }

    [Fact]
    public void KeepsToTheCrevasseTheTrailWalksDownIntoAlongItsFloorNeverUpItsWalls()
    {
        // 225 m along, the trail is down in a crevasse across the route, its walls a metre or two up
        // and down the valley, the glacier's surface 20 m above: across the route is along it.
        var point = At(225);
        var right = Feet.Reach(point, 0, 1, 30);
        var left = Feet.Reach(point, 0, -1, 30);
        Assert.True(right < 10, $"{right}");
        Assert.True(left > -10, $"{left}");
        for (var side = left; side <= right; side += 0.25)
        {
            Assert.True(Feet.Spot(point, side).Y < point.Y + 1.5, $"{side}");
        }
    }

    [Fact]
    public void LooksNoFurtherThanItsHorizonNorPastTheValleysWalls()
    {
        Assert.True(Feet.Reach(At(20), 0, 1, 0.5) <= 0.5);
        Assert.True(Feet.Reach(At(20), SlopePhysics.Valley - 0.1, 1, 5) <= SlopePhysics.Valley);
    }

    [Fact]
    public void SaysAStepAlongTheRouteIsClearOnTheTrail() =>
        Assert.True(Feet.ClearAlong(At(100), At(100.6), 0));

    [Theory]
    [InlineData(20.0, 1)]
    [InlineData(20.0, -1)]
    [InlineData(225.0, 1)]
    public void AsThePhysicsGlacierItStopsTheWalkAcrossWhereThePlayersGameFindsTheWayBlocked(double along, int way)
    {
        // The game hands it to the physics (#338): every climber is stopped there, not the player's
        // game's walk alone.
        var icefall = new Everest.Tests.Climb.TestIcefall(alone: true);
        icefall.Physics.Glacier = Feet;
        icefall.Physics.Stand("player", along, false);
        var blocked = Feet.ReachOnStrides(At(along), 0, way, 30);
        Assert.True(Math.Abs(blocked) < 29, $"{blocked}");

        icefall.Expedition.Advance([new Everest.Simulation.Across("player", way, way * 30)]);
        for (var step = 0; step < 20 * 20; step++)
        {
            icefall.Expedition.Advance();
        }
        var player = icefall.Physics.Climber("player");

        Assert.Equal(blocked, player.Side, 9);
        Assert.Equal(20 * 20 + 1, icefall.Expedition.Step);
    }

    [Theory]
    [InlineData(10, 5)]
    [InlineData(130, 5)]
    [InlineData(200, 2)]
    public void AsThePhysicsGlacierItStopsAWalkAlongOffTheTrailWhereThePlayersGameFindsTheWayBlocked(double along, double side)
    {
        // Off the trail the glacier is the ground (#338): a walk along it stops where the way just
        // ahead isn't clear, as the player's game, looking as far, slides its push across there.
        var icefall = new Everest.Tests.Climb.TestIcefall(alone: true);
        icefall.Physics.Glacier = Feet;
        icefall.Physics.Stand("player", along, false);
        icefall.Expedition.Advance([new Everest.Simulation.Across("player", Math.Sign(side), side)]);
        for (var step = 0; step < 5 * 20; step++)
        {
            icefall.Expedition.Advance();
        }
        Assert.Equal(side, icefall.Physics.Climber("player").Side, 9);

        icefall.Expedition.Advance([new Everest.Simulation.Walk("player", Everest.Simulation.Direction.Right)]);
        for (var step = 0; step < 15 * 20; step++)
        {
            icefall.Expedition.Advance();
        }
        var player = icefall.Physics.Climber("player");
        var stopped = icefall.Physics.Along("player");
        Clear(along, stopped);
        icefall.Expedition.Advance();

        Assert.False(player.Falling);
        Assert.Equal(stopped, icefall.Physics.Along("player"));
        Assert.True(stopped > along + 1, $"{stopped}");
        Assert.False(Feet.ClearAlong(At(stopped), At(stopped + Slope.GlacierAhead), side));

        void Clear(double from, double to)
        {
            for (var at = from; at < to - 0.3; at += 0.05)
            {
                Assert.True(Feet.ClearAlong(At(at), At(at + Slope.GlacierAhead), side), $"{at} clear, on the way to {to}");
            }
        }
    }

    [Theory]
    [InlineData(130, 5)]
    [InlineData(200, 5)]
    [InlineData(300, -5)]
    public void KnockedDownOffTheTrailTheyFallOnTheGlaciersOwnGroundAndStandOnIt(double along, double side)
    {
        // Off the trail the fall goes on the glacier's ground as it's drawn (#338): never through it,
        // nor into a tower or a tent, and over, they stand on it where it left them.
        var icefall = new Everest.Tests.Climb.TestIcefall(alone: true);
        icefall.Physics.Glacier = Feet;
        icefall.Physics.Stand("player", along, false);
        icefall.Expedition.Advance([new Everest.Simulation.Across("player", Math.Sign(side), side)]);
        for (var step = 0; step < 10 * 20; step++)
        {
            icefall.Expedition.Advance();
        }
        Assert.Equal(side, icefall.Physics.Climber("player").Side, 9);

        icefall.Physics.Knock("player", icefall.Expedition.Step);
        var fell = false;
        for (var step = 0; step < 20 * 20; step++)
        {
            icefall.Expedition.Advance();
            var body = icefall.Physics.Climber("player");
            fell |= body.Falling;
            if (body.Falling)
            {
                var line = new Point(body.X, Terrain.Height(body.X));
                Assert.True(body.Y >= Feet.Spot(line, body.Side).Y - 0.25, $"in the ground at {body.X}, {body.Side}: {body.Y}");
                Assert.True(Feet.Free(Feet.Spot(line, body.Side)), $"in a tower at {body.X}, {body.Side}");
            }
        }
        var stood = icefall.Physics.Climber("player");

        Assert.True(fell);
        Assert.False(stood.Falling);
        Assert.False(stood.OnTrail && Math.Abs(stood.Side) < 0.01, $"{stood.Side}");
        Assert.True(Feet.Free(Feet.Spot(At(icefall.Physics.Along("player")), stood.Side)));
    }

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
