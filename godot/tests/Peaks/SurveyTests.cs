using Everest.Core.Peaks;
using Xunit;

namespace Everest.Tests.Peaks;

public class SurveyTests
{
    /// <summary>A point of the map from its latitude and longitude, as the cutting tool lays the map:
    /// metres east and north of 28.0 N, 86.86 E.</summary>
    private static (double East, double North) At(double latitude, double longitude)
    {
        const double earth = 6371008.8;
        var north = (latitude - 28.0) * Math.PI / 180 * earth;
        var east = (longitude - 86.86) * Math.PI / 180 * earth * Math.Cos(28.0 * Math.PI / 180);
        return (east, north);
    }

    [Theory]
    // The summits' own heights, less what a 30 m model shaves off a summit's point.
    [InlineData(27.9881, 86.9250, 8848, 200)] // Everest
    [InlineData(27.9617, 86.9333, 8516, 200)] // Lhotse
    [InlineData(27.9670, 86.8866, 7861, 200)] // Nuptse
    [InlineData(28.0154, 86.8279, 7161, 200)] // Pumori
    [InlineData(28.0940, 86.6610, 8188, 250)] // Cho Oyu, in the far grid
    [InlineData(27.8613, 86.8614, 6812, 250)] // Ama Dablam
    public void ItStandsTheSummitsAtTheirHeights(double latitude, double longitude, double summit, double shaved)
    {
        var (east, north) = At(latitude, longitude);
        // The highest point within a couple of hundred metres of where the summit is named.
        var highest = Enumerable.Range(-8, 17).SelectMany(i => Enumerable.Range(-8, 17).Select(j => (i, j)))
            .Max(step => Mountains.Survey.Height(east + step.i * 25, north + step.j * 25));
        Assert.InRange(highest, summit - shaved, summit + 30);
    }

    [Fact]
    public void ItsGlacierClimbsFromBaseCampUpTheIcefallAndTheCwm()
    {
        var survey = Mountains.Survey;
        var places = survey.Places;
        Assert.True(places["base-camp"] < places["icefall-foot"] && places["icefall-foot"] < places["lip"] && places["lip"] < places["camp-1"]);
        Assert.InRange(survey.Line(places["base-camp"]).Height, 5300, 5400);
        Assert.InRange(survey.Line(places["lip"]).Height, 5940, 6020);
        Assert.InRange(survey.Line(places["camp-1"]).Height, 6020, 6100);
        // The Icefall itself is about a kilometre and a half of it, climbing some 600 m.
        Assert.InRange(places["lip"] - places["icefall-foot"], 1200, 1700);
        // Its line runs south-east up the Icefall and east up the Cwm.
        var icefall = survey.Line((places["icefall-foot"] + places["lip"]) / 2);
        Assert.InRange(Math.Atan2(icefall.UpEast, icefall.UpNorth) * 180 / Math.PI, 125, 165);
        var cwm = survey.Line(places["camp-1"] + 1500);
        Assert.InRange(Math.Atan2(cwm.UpEast, cwm.UpNorth) * 180 / Math.PI, 90, 125);
        // The ice is a few hundred metres wide to each side of the line.
        Assert.InRange(icefall.Left, 200, 600);
        Assert.InRange(icefall.Right, 150, 700);
    }

    [Fact]
    public void ItReadsTheNearGridIntoTheFarOneWithoutAStep()
    {
        var survey = Mountains.Survey;
        // Just inside and just outside each edge of the fine grid round the route the heights are
        // the same: the fine grid gives way to the coarse one before its edge.
        var edges = new List<(double East, double North, double OutEast, double OutNorth)>();
        for (var along = -7900.0; along <= 5900; along += 250)
        {
            edges.Add((-6000, along, -1, 0));
            edges.Add((10000, along, 1, 0));
        }
        for (var along = -5900.0; along <= 9900; along += 250)
        {
            edges.Add((along, -8000, 0, -1));
            edges.Add((along, 6000, 0, 1));
        }
        foreach (var (east, north, outEast, outNorth) in edges)
        {
            double At(double metres) => survey.Height(east + outEast * metres, north + outNorth * metres);
            // The metre across the edge climbs no more than the metres to each side of it do, on the
            // steepest faces too.
            var across = Math.Abs(At(0.5) - At(-0.5));
            var beside = Math.Max(Math.Abs(At(-0.5) - At(-1.5)), Math.Abs(At(1.5) - At(0.5)));
            Assert.True(across < beside * 1.5 + 0.2, $"a step of {across:0.0} m at {east} east, {north} north, beside slopes of {beside:0.0} m a metre");
        }
    }
}
