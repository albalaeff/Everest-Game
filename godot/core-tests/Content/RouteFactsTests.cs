using Xunit;

namespace Everest.Content.Tests;

/// <summary>The South route's records, as <c>route-facts.test.ts</c> says.</summary>
public class RouteFactsTests
{
    /// <summary>The South route's points, from Lukla up (spec.md → Route and world).</summary>
    private static readonly IReadOnlyList<string> Points =
    [
        "lukla",
        "base-camp",
        "camp-1",
        "camp-2",
        "camp-3",
        "south-col",
        "balcony",
        "south-summit",
        "hillary-step",
        "summit",
    ];

    /// <summary>The sections of the spec's route table, in its order.</summary>
    private static readonly IReadOnlyList<string> Sections =
    [
        "trek",
        "base-camp",
        "icefall",
        "western-cwm",
        "lhotse-face",
        "south-col",
        "summit-push",
        "descent",
    ];

    private static readonly KnowledgeFile Route = ContentFiles.Read<KnowledgeFile>("facts/route.json");
    private static readonly KnowledgeBase Base = new([Route]);
    private static readonly HashSet<string> Ids = new(Route.Facts.Select(record => record.Id), StringComparer.Ordinal);

    [Fact]
    public void HasAnAltitudeForEveryPointRisingFromLuklaToTheSummit()
    {
        var altitudes = Points.Select(point => Base.Number($"route.{point}-altitude")).ToList();

        Assert.Equal(altitudes.OrderBy(altitude => altitude), altitudes);
        Assert.Equal(Points.Count, altitudes.Distinct().Count());
    }

    [Fact]
    public void PutsTheSummitAtItsSurveyedHeightWithinTheSourcesMetre()
    {
        Expect.Close(8849, Base.Number("route.summit-altitude"), 0);
    }

    [Fact]
    public void HasTheHazardsAndTheLessonsOfEverySectionOfTheSpec()
    {
        foreach (var section in Sections)
        {
            Assert.Contains($"route.{section}-hazards", Ids);
            Assert.Contains($"route.{section}-lessons", Ids);
        }
    }

    [Fact]
    public void HasTheHillaryStepAsItIsTodayAndAsItWasBefore2015()
    {
        Assert.Contains("route.hillary-step-today", Ids);
        Assert.True(Base.Number("route.hillary-step-before-2015") > 0);
    }
}
