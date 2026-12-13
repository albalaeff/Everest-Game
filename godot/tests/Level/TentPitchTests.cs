using Everest.Content;
using Everest.Core.Camps;
using Everest.Core.Level;
using Xunit;

namespace Everest.Tests.Level;

/// <summary>The camps' tents in 3D (#314): today's `tent-pitch.test.ts`, on the place the game builds.</summary>
public class TentPitchTests
{
    private static readonly Icefall Place = TodaysIcefall.Place;
    private static readonly TentPitch Pitch = Place.Pitch;
    private static readonly TentSizes Sizes = new Mountain(new KnowledgeBase(KnowledgeFiles.All)).Tents.Sizes;
    private static readonly TentForm Form = new(Sizes);

    /// <summary>How far a point of the world is to the side of the trail's middle, level with it.</summary>
    private static double OffTrail(double x, double z) => Math.Abs(x - Place.Trail.Aside(-z));

    [Fact]
    public void ItStandsEachTentOfTheRoutesAtItsDoorTwoAtBaseCampAndTwoAtCamp1()
    {
        Assert.Equal(
            [("base-camp", 3.625), ("base-camp", 8.25), ("camp-1", 660.375), ("camp-1", 665.0)],
            Pitch.Tents.Select(tent => (tent.Camp, tent.Door)));
        foreach (var tent in Pitch.Tents)
        {
            var door = Place.Terrain.Point(tent.Door);
            Assert.Equal(-door.X, tent.Trail.Z, 5e-7);
            Assert.Equal(door.Y, tent.At.Y, 5e-7);
        }
        Assert.Equal([true, true, false, false], Pitch.Tents.Select(tent => tent.Rubble));
    }

    [Fact]
    public void ItPutsEachBesideTheTrailItsDoorAStepPastTheTroddenTrailsEdgeAndFacingIt()
    {
        foreach (var tent in Pitch.Tents)
        {
            var out_ = V8.Hypot(tent.At.X - tent.Trail.X, tent.At.Z - tent.Trail.Z);
            Assert.Equal(TentPitch.TrailHalf + TentPitch.Off, out_, 5e-7);
            // In through the door is away from the trail.
            var (intoX, intoZ) = TentPitch.Inward(tent.Heading);
            Assert.True(OffTrail(tent.At.X + intoX * Form.Span, tent.At.Z + intoZ * Form.Span) > out_ + Form.Span - 0.05);
        }
    }

    [Fact]
    public void ItLevelsTheGroundUnderEachTentToItsFloorAndLeavesTheTrailItsOwnLine()
    {
        foreach (var tent in Pitch.Tents)
        {
            var (intoX, intoZ) = TentPitch.Inward(tent.Heading);
            foreach (var along in new[] { 0.1, Form.Span / 2, Form.Span - 0.1 })
            {
                foreach (var across in new[] { -Form.Width / 2, 0, Form.Width / 2 })
                {
                    var x = tent.At.X + intoX * along + intoZ * across;
                    var z = tent.At.Z + intoZ * along - intoX * across;
                    Assert.Equal(tent.At.Y, Place.Shape.HeightAt(x, z), 5e-3);
                }
            }
        }
        foreach (var row in Place.Shape.Rows.Where(row => row.Along is >= 0 and <= 12))
        {
            Assert.Equal(Place.Terrain.Point(row.Along).Y, Place.Shape.Across(row, 0).Y, 5e-4);
            Assert.Equal(Place.Terrain.Point(row.Along).Y, Place.Shape.Across(row, -1.1).Y, 5e-3);
        }
    }

    [Fact]
    public void ItStandsBaseCampsBigDomeDownTheValleyFromItsTentsClearOfThemAndTheTrail()
    {
        var dome = Assert.IsType<Everest.Core.Level.Stood>(Pitch.Dome, exactMatch: false);
        Assert.True(OffTrail(dome.At.X, dome.At.Z) > TentPitch.TrailHalf + Sizes.Dome.Width / 2);
        Assert.True(-dome.At.Z < -Pitch.Tents[0].At.Z - 2);
    }

    [Fact]
    public void ItHasOtherExpeditionsTentsRoundBothCampsClearOfTheTrailTheCrevassesAndEachOther()
    {
        var base_ = Pitch.Far.Where(tent => -tent.At.Z < 100).ToList();
        var high = Pitch.Far.Where(tent => -tent.At.Z > 100).ToList();
        Assert.True(base_.Count >= 15);
        Assert.True(high.Count >= 4);
        Assert.Contains(base_, tent => tent.Big);
        for (var index = 0; index < Pitch.Far.Count; index++)
        {
            var tent = Pitch.Far[index];
            Assert.True(OffTrail(tent.At.X, tent.At.Z) > 5);
            Assert.False(Place.Shape.Crevassed(tent.At.X, tent.At.Z, 1));
            foreach (var other in Pitch.Far.Skip(index + 1))
            {
                Assert.True(V8.Hypot(other.At.X - tent.At.X, other.At.Z - tent.At.Z) > 1.5);
            }
        }
    }

    [Fact]
    public void ItIsTheSameCampEveryTimeSeededByTheLevel()
    {
        Assert.Equal(Pitch.Far, Icefall.Build().Pitch.Far);
    }
}
