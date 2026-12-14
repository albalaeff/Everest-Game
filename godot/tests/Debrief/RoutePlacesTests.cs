using Everest.Content;
using Everest.Core.Debrief;
using Xunit;

namespace Everest.Tests.Debrief;

public class RoutePlacesTests
{
    /// <summary>The Icefall's places as content/route/icefall.json has them.</summary>
    private static readonly RoutePlaces Icefall = Of(new Section(new KnowledgeBase(KnowledgeFiles.All)));

    private static RoutePlaces Of(Section section) => new(
        section.Parts.Select(part => new RoutePlace(part.Id, false, part.From, part.To)),
        section.Camps.Select(camp => new RoutePlace(camp.Id, true, camp.From, camp.To)));

    [Fact]
    public void ItHasTheIcefallsPartsAndCampsInOrder()
    {
        Assert.Equal(["moraine", "popcorn", "maze", "football-field", "upper-icefall", "western-cwm"], Icefall.Parts.Select(part => part.Id));
        Assert.Equal(["base-camp", "camp-1"], Icefall.Camps.Select(camp => camp.Id));
        Assert.Equal("camp-1", Icefall.Destination.Id);
        Assert.Equal((0, 669.5), (Icefall.Start, Icefall.End));
    }

    [Theory]
    [InlineData(2.5, "base-camp")]
    [InlineData(14, "base-camp")]
    [InlineData(20, "popcorn")]
    [InlineData(300, "maze")]
    [InlineData(400, "football-field")]
    [InlineData(514, "upper-icefall")]
    [InlineData(600, "western-cwm")]
    [InlineData(660, "camp-1")]
    public void ItNamesThePlaceAClimberIsAtTheMoraineAsBaseCamps(double along, string place)
    {
        Assert.Equal(place, Icefall.At(along).Id);
    }

    [Fact]
    public void ItNamesWhereAClimbStartsThenEachPlaceReachedForTheFirstTime()
    {
        var watch = new PlaceWatch(Icefall);

        Assert.Equal("base-camp", watch.Frame(2.5)?.Id);
        Assert.Null(watch.Frame(14));
        Assert.Equal("popcorn", watch.Frame(20.5)?.Id);
        Assert.Null(watch.Frame(100));
        Assert.Null(watch.Frame(10));
        Assert.Null(watch.Frame(100));
        Assert.Equal("maze", watch.Frame(170)?.Id);
        Assert.Equal("camp-1", watch.Frame(660)?.Id);
        Assert.Equal("football-field", watch.Frame(400)?.Id);
    }

    [Fact]
    public void AClimbResumedNamesWhereItIsButNotThePlacesBehindIt()
    {
        var watch = new PlaceWatch(Icefall);

        Assert.Equal("football-field", watch.Frame(400)?.Id);
        Assert.Null(watch.Frame(300));
        Assert.Null(watch.Frame(5));
        Assert.Equal("upper-icefall", watch.Frame(411)?.Id);

        watch.Reset();
        Assert.Equal("base-camp", watch.Frame(2.5)?.Id);
    }

    [Fact]
    public void ItSaysHowMuchOfTheRouteIsBehind()
    {
        Assert.Equal(0, Icefall.Share(0));
        Assert.Equal(1, Icefall.Share(669.5));
        Assert.Equal(0.5, Icefall.Share(334.75), 9);
    }
}
