using Everest.Core;
using Everest.Core.Climb;
using Everest.Core.God;
using Everest.Tests.Climb;
using Xunit;

namespace Everest.Tests.God;

/// <summary>The route as the god mode's sheet draws it (#485): its profile, its places, their names,
/// and the day's band's steps.</summary>
public class GodRouteTests
{
    private static GodRoute RouteOf(double seed = 7)
    {
        var icefall = new TestIcefall(seed, alone: true);
        var places = new GodPlaces(icefall.Mountain.Route, icefall.Rules.Physics.BareFaces, seed).All;
        return new GodRoute(icefall.Rules.Physics.Terrain, icefall.Mountain.Route.Layout.Altitude, places);
    }

    [Fact]
    public void ItsProfileRunsFromBaseCampsAltitudeToCampOnesAlongTheWholeGround()
    {
        var route = RouteOf();
        var altitude = new TestIcefall().Mountain.Route.Layout.Altitude;

        Assert.Equal(0, route.Profile[0].Along);
        Assert.Equal(route.Length, route.Profile[^1].Along, 6);
        Assert.Equal(altitude.Start, route.Profile[0].Altitude, 6);
        Assert.Equal(altitude.End, route.Profile[^1].Altitude, 6);
        Assert.True(route.Profile.Zip(route.Profile.Skip(1)).All(pair => pair.Second.Along >= pair.First.Along));
        Assert.Equal(route.Profile[0].Altitude, route.AltitudeAt(-5));
        Assert.Equal(route.Profile[^1].Altitude, route.AltitudeAt(route.Length + 5));
    }

    [Fact]
    public void ItsCrevassesDipBelowTheirLips()
    {
        var route = RouteOf();
        var ladder = route.Of(GodPlaceKind.Ladder).Single(place => place.Name == "big-crevasse");

        // The big crevasse's ladder spans 319.75 to 379.5 along the ground; the floor is well under the lips.
        Assert.True(route.AltitudeAt(350) < route.AltitudeAt(ladder.Along) - 10);
    }

    [Fact]
    public void ItsPlacesAreByKindThenAlongTheGround()
    {
        var route = RouteOf();

        Assert.Equal(GodPlaceKind.Camp, route.Kinds[0]);
        Assert.Equal(["base-camp", "camp-1"], route.Of(GodPlaceKind.Camp).Select(place => place.Name));
        foreach (var kind in route.Kinds)
        {
            var alongs = route.Of(kind).Select(place => place.Along).ToList();
            Assert.Equal(alongs.Order(), alongs);
        }
    }

    [Fact]
    public void ItOffersThePlaceAheadOfTheClimberOrTheLastWhenAllAreBehind()
    {
        var parts = RouteOf().Of(GodPlaceKind.Part);

        Assert.Equal("maze", parts[GodRoute.Ahead(parts, 160)].Name);
        Assert.Equal("maze", parts[GodRoute.Ahead(parts, parts[2].Along)].Name);
        Assert.Equal("western-cwm", parts[GodRoute.Ahead(parts, 660)].Name);
        Assert.Equal(-1, GodRoute.Ahead([], 10));
    }

    [Fact]
    public void ItFindsThePlaceNearestASpotWithinReach()
    {
        var parts = RouteOf().Of(GodPlaceKind.Part);

        Assert.Equal("football-field", parts[GodRoute.Nearest(parts, 386, 5)].Name);
        Assert.Equal(-1, GodRoute.Nearest(parts, 300, 5));
    }

    [Fact]
    public void AStepOfIceIsNamedAfterItsPartAndASecondInOnePartIsNumbered()
    {
        Assert.Equal(("place.popcorn", (int?)2), GodRoute.NameOf(new GodPlace("face:popcorn-2", GodPlaceKind.Face, "popcorn-2", 90)));
        Assert.Equal(("place.popcorn", (int?)null), GodRoute.NameOf(new GodPlace("face:popcorn", GodPlaceKind.Face, "popcorn", 80)));
        Assert.Equal(("place.camp-1", (int?)null), GodRoute.NameOf(new GodPlace("camp:camp-1", GodPlaceKind.Camp, "camp-1", 664)));
    }

    /// <summary>Every place the god mode goes to has its name in both languages, whatever training a
    /// seed stages.</summary>
    [Fact]
    public void EveryPlaceHasItsNameInBothLanguages()
    {
        var file = TextFile.Parse(Repository.Text("content/hud.json"));
        foreach (var seed in new double[] { 1, 7, 42, 393, 2026, 31337 })
        {
            foreach (var place in RouteOf(seed).Places)
            {
                var (key, _) = GodRoute.NameOf(place);
                foreach (var language in Language.All)
                {
                    Assert.True(file.In(language).Has(key), $"content/hud.json has no {key} in {language.Code}");
                }
            }
        }
        Assert.Equal(file.In(Language.English).Names.Order(), file.In(Language.Russian).Names.Order());
    }

    [Theory]
    [InlineData(10 + 1 / 60.0, 30, 10.5)]
    [InlineData(10.5, 30, 11)]
    [InlineData(10 + 1 / 60.0, -30, 10)]
    [InlineData(10, -30, 9.5)]
    [InlineData(0, -30, 23.5)]
    [InlineData(23.75, 30, 0)]
    public void TheDaysBandStepsOnTheHalfHour(double from, int minutes, double to)
    {
        Assert.Equal(to, GodRoute.Step(from, minutes), 9);
    }

    [Theory]
    [InlineData(0.5, 12)]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(0.26, 6.25)]
    [InlineData(-0.2, 0)]
    public void TheMouseOnTheDaysBandStandsOnAQuarterHour(double share, double hours)
    {
        Assert.Equal(hours, GodRoute.OnBand(share, 15), 9);
    }
}
