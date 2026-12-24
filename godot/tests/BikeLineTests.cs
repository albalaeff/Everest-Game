using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class BikeLineTests
{
    private const float Side = .36f;

    // A 4x4 left at the kerb, a metre into the bikes' lane.
    private static BikeLine.Thing Parked(float ahead, float right = -.9f) => new(ahead, right, 2.2f, 1.2f, true);

    // The cars' lane, to the right of the bikes'.
    private static BikeLine.Thing Car(float ahead) => new(ahead, 1.58f, 1.9f, 1.1f, false);

    [Fact]
    public void EmptyLaneIsRiddenStraight() => Assert.Equal(0f, BikeLine.Past([], .8f, 3.1f, 10, Side));

    [Fact]
    public void RidesRoundAParkedCarAndComesBackOnlyBehindIt()
    {
        var line = BikeLine.Past([Parked(18)], 0, 3.1f, 10, Side);
        Assert.InRange(line!.Value, .6f, .9f);
        Assert.Equal(line, BikeLine.Past([Parked(0)], line.Value, 3.1f, 10, Side));
        Assert.Equal(line, BikeLine.Past([Parked(-3.2f)], line.Value, 3.1f, 10, Side));
        Assert.Equal(0f, BikeLine.Past([Parked(-3.8f)], line.Value, 3.1f, 10, Side));
    }

    [Fact]
    public void WaitsForTheCarBesideIt()
    {
        Assert.Null(BikeLine.Past([Parked(6), Car(1)], 0, 3.1f, 0, Side));
        Assert.NotNull(BikeLine.Past([Parked(6), Car(-5)], 0, 3.1f, 0, Side));
    }

    [Fact]
    public void StaysOnItsOwnSideOfANarrowStreet() =>
        Assert.Null(BikeLine.Past([Parked(10, .4f)], 0, 1.2f, 6, Side));

    [Fact]
    public void FollowsWhatMoves() =>
        Assert.Equal(0f, BikeLine.Past([new(8, 0, .9f, .6f, false)], 0, 3.1f, 8, Side));
}
