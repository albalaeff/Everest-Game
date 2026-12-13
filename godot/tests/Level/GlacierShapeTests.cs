using Everest.Content;
using Everest.Core.Level;
using Xunit;

namespace Everest.Tests.Level;

/// <summary>The glacier's shape round the Icefall's line, its towers and the ground's columns: today's
/// `glacier-shape.test.ts`, on the place the game builds.</summary>
public class GlacierShapeTests
{
    private static readonly Icefall Place = TodaysIcefall.Place;
    private static readonly GlacierShape Shape = Place.Shape;
    private static readonly IReadOnlyList<PartData> Parts = new Mountain(new KnowledgeBase(KnowledgeFiles.All)).Route.Parts;

    private static IEnumerable<Row> OnRoute =>
        Shape.Rows.Where(row => row.Along >= 0 && row.Along <= Place.Terrain.Length);

    /// <summary>Where a part of the route starts and ends, metres up the valley.</summary>
    private static (double From, double To) Stretch(string part)
    {
        var stretch = Parts.Single(each => each.Id == part);
        return (Place.Terrain.Point(stretch.From).X, Place.Terrain.Point(stretch.To).X);
    }

    [Fact]
    public void ItIsThePhysicsOwnGroundOnTheTrailToTheMillimetre()
    {
        Assert.True(OnRoute.Count() > 1000);
        foreach (var row in OnRoute)
        {
            var line = Place.Terrain.Point(row.Along);
            foreach (var side in new[] { 0, 0.6, -0.9 })
            {
                var ground = Shape.Across(row, side);
                Assert.Equal(line.Y, ground.Y, 5e-4);
                Assert.Equal(-line.X, ground.Z, 5e-4);
                Assert.Equal(Place.Trail.Aside(line.X) + side, ground.X, 5e-10);
            }
        }
    }

    [Fact]
    public void ItHasARowAtEveryCornerOfTheLineAndNoneFurtherApartThanItsStep()
    {
        var alongs = Shape.Rows.Select(row => row.Along).ToHashSet();
        foreach (var corner in Place.Terrain.Alongs)
        {
            Assert.Contains(corner, alongs);
        }
        var rows = OnRoute.ToList();
        for (var index = 1; index < rows.Count; index++)
        {
            Assert.True(rows[index].Along - rows[index - 1].Along <= GlacierShape.Step + 1e-9);
        }
    }

    [Fact]
    public void ItLetsGoOfTheLineByItsReachWhereTheGroundIsTheGlaciersOwn()
    {
        foreach (var row in Shape.Rows)
        {
            foreach (var side in new[] { -GlacierShape.Reach, GlacierShape.Reach })
            {
                var ground = Shape.Across(row, side);
                Assert.Equal(Shape.Floor(ground.X, ground.Z).Y, ground.Y, 5e-7);
            }
        }
    }

    [Fact]
    public void ItIsDeepInTheCrevassesTheTrailCrossesAndLevelWithTheGlacierAtTheCamp()
    {
        Assert.True(Shape.Rows.Max(row => Shape.Across(row, 0).Depth) > 8);
        var camp = Shape.Rows.First(row => row.Along == 0);
        Assert.True(Shape.Across(camp, 0).Depth < 0.05);
    }

    [Fact]
    public void ItCarriesACrevasseOnToEachSideOfTheTrailAndOnAcrossTheGlacier()
    {
        var row = Shape.Rows.Aggregate((deep, each) => each.Relief < deep.Relief ? each : deep);
        Assert.True(Shape.Across(row, 8).Depth > 4);
        Assert.True(Shape.Across(row, -8).Depth > 4);
        // It doesn't close where the trail's ground ends: it is one of the glacier's own breaks.
        Assert.True(Shape.Across(row, GlacierShape.Reach).Depth > 4);
    }

    [Fact]
    public void ItIsRubbleBelowCramponPointTheGlacierAboveItAndRockPastTheIcesEdge()
    {
        Assert.True(Shape.Rubble(5, 0) > 0.9);
        Assert.True(Shape.Rubble(5, 0) <= 1);
        Assert.Equal(0, Shape.Rubble(60, 0));
        foreach (var upValley in new double[] { 60, 140, 250 })
        {
            var edge = Shape.Valley.Axis(upValley) + Shape.Valley.Half(upValley);
            // The stones the ice carries along its edge, and the wall's own rock behind them.
            Assert.True(Shape.Rubble(upValley, edge + 3) > 0.5);
            Assert.True(Shape.Rubble(upValley, edge + 40) > 1.9);
        }
    }

    [Fact]
    public void ItIsBrokenFromWallToWallInTheIcefallNotOnlyBesideTheTrail()
    {
        double Open(string part, double from, double to)
        {
            var (first, last) = Stretch(part);
            var (all, cut) = (0, 0);
            for (var upValley = first + 8; upValley < last - 8; upValley += 1)
            {
                var middle = Shape.Valley.Axis(upValley);
                var half = Shape.Valley.Half(upValley);
                for (var share = from; share < to; share += 0.02)
                {
                    foreach (var x in new[] { middle + share * half, middle - share * half })
                    {
                        // The trail's own ground is the physics', its crevasses the line's.
                        if (Math.Abs(x - Place.Trail.Aside(upValley)) > GlacierShape.Reach)
                        {
                            all++;
                            cut += Shape.Open(x, -upValley, 0) ? 1 : 0;
                        }
                    }
                }
            }
            return (double)cut / all;
        }
        // By the middle and out by the walls alike, more of it open the steeper the ice falls.
        Assert.True(Open("maze", 0, 0.4) > 0.15);
        Assert.True(Open("maze", 0.5, 0.9) > 0.15);
        Assert.True(Open("upper-icefall", 0, 0.9) > Open("popcorn", 0, 0.9));
        // And the valley's sides are no glacier: nothing of them is a crevasse.
        Assert.False(Shape.Open(Shape.Valley.Axis(140) + Shape.Valley.Half(140) + 30, -140, 0));
    }

    [Fact]
    public void ItBreaksIntoSlabsThatStepDownTheValleyACrevasseBetweenEachTwo()
    {
        var (below, above) = Shape.SlabAt(Shape.Valley.Axis(140) + 30, -140);
        Assert.True(below >= 0);
        Assert.True(above >= 0);
        // The maze's slabs are a few metres to a few tens of metres long.
        Assert.InRange(below + above, 3, 40);
    }

    [Fact]
    public void ItRisesIntoTheValleysSidesPastTheIcesEdgeTheGroundTheFarWallsCarryOn()
    {
        foreach (var upValley in new double[] { -40, 60, 140, 250 })
        {
            foreach (var way in new[] { 1, -1 })
            {
                var edge = Shape.Valley.Axis(upValley) + way * Shape.Valley.Half(upValley);
                var onIce = Shape.Floor(edge - way * 40, -upValley).Y;
                Assert.True(Shape.Floor(edge + way * 60, -upValley).Y > onIce + 15);
            }
            // Where the ground's own meshes end, the valley's far sides start from the same height.
            foreach (var x in new[] { -GlacierShape.HalfWidth, GlacierShape.HalfWidth })
            {
                var aside = Shape.AsideOf(upValley) + x;
                Assert.Equal(Shape.Beyond(aside, -upValley), Shape.Floor(aside, -upValley).Y, 5e-2);
            }
        }
    }

    [Fact]
    public void ItIsTheSameGlacierEachTimeItsBuilt()
    {
        var again = Icefall.Build().Shape;
        for (var index = 0; index < Shape.Rows.Count; index += 97)
        {
            Assert.Equal(Shape.Across(Shape.Rows[index], 13.5), again.Across(again.Rows[index], 13.5));
        }
    }

    [Fact]
    public void TheTowersStandInTheirHundredsNoneOnTheMoraine()
    {
        Assert.True(Place.Seracs.Count > 300);
        var moraine = Place.Terrain.Point(20).X;
        Assert.All(Place.Seracs, serac => Assert.True(-serac.Z > moraine - 10));
    }

    [Fact]
    public void TheTowersStandOnTheIceNoneOnTheValleysSides()
    {
        Assert.All(Place.Seracs, serac => Assert.True(Shape.Valley.Outside(serac.X, -serac.Z) < 0));
    }

    [Fact]
    public void TheTowersStandInRowsAlongTheSlabsLowerEdges()
    {
        var tall = Place.Seracs.Where(serac => serac.Height > 8).ToList();
        Assert.True(tall.Count > 30);
        var atEdge = tall.Count(serac =>
        {
            var (below, above) = Shape.SlabAt(serac.X, serac.Z);
            return below < above;
        });
        Assert.True((double)atEdge / tall.Count > 0.6);
    }

    [Fact]
    public void TheTowersLeaveTheTrailClearAndTheCrevassesItCrossesOpen()
    {
        foreach (var serac in Place.Seracs)
        {
            var reach = Math.Abs(serac.X - Place.Trail.Aside(-serac.Z));
            Assert.True(reach > Math.Max(serac.Width, serac.Depth) * 0.6 + 2);
            Assert.False(Shape.Crevassed(serac.X, serac.Z, 0));
        }
    }

    [Fact]
    public void TheTowersAreSmallInThePopcornAndAsTallAsAHouseInTheMazeAndAboveIt()
    {
        double TallestIn(string part)
        {
            var (from, to) = Stretch(part);
            return Place.Seracs.Where(serac => -serac.Z > from + 5 && -serac.Z < to - 5).Max(serac => serac.Height);
        }
        Assert.True(TallestIn("popcorn") < 6);
        Assert.True(TallestIn("maze") > 10);
        Assert.True(TallestIn("upper-icefall") > 12);
    }

    [Fact]
    public void TheGroundsColumnsAreTheSameToTheLeftAsToTheRightTheTrailsMiddleAmongThem()
    {
        var sides = GlacierGround.Sides();
        Assert.Contains(0.0, sides);
        Assert.Equal(GlacierShape.Reach, sides[^1]);
        for (var index = 0; index < sides.Count; index++)
        {
            Assert.Equal(-sides[index], sides[sides.Count - 1 - index], 5e-13);
        }
    }

    [Fact]
    public void TheGroundsColumnsAreClosestTogetherAtTheTrailWhereTheClimberLooks()
    {
        var sides = GlacierGround.Sides();
        var middle = sides.ToList().IndexOf(0);
        Assert.True(sides[middle + 1] < 0.4);
        Assert.True(sides[^1] - sides[^2] > 1);
    }
}
