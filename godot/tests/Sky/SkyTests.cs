using System.Text.Json;
using Everest.Core.Climbers;
using Everest.Core.Sky;
using Everest.Tests.Peaks;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Sky;

/// <summary>The real sky over Base Camp (#525), held to astropy's (tools/sky_reference.py,
/// sky.json) at moments of the climb's season.</summary>
public class SkyTests(ITestOutputHelper output)
{
    private static readonly JsonElement[] Moments = [.. JsonDocument.Parse(Repository.Text("godot/tests/Sky/sky.json")).RootElement.GetProperty("moments").EnumerateArray()];

    public static TheoryData<int> Each => new(Enumerable.Range(0, Moments.Length));

    private static (DateOnly Date, double Hour) When(JsonElement moment) =>
        (DateOnly.Parse(moment.GetProperty("date").GetString()!, System.Globalization.CultureInfo.InvariantCulture), moment.GetProperty("hour").GetDouble());

    /// <summary>How far apart two ways are, in degrees, given as altitude and azimuth.</summary>
    private static double Apart(double height, double bearing, V3 way)
    {
        var expected = SkyCompass.Toward(bearing) * Math.Cos(height * Math.PI / 180) + V3.Up * Math.Sin(height * Math.PI / 180);
        return expected.AngleTo(way) * 180 / Math.PI;
    }

    [Theory]
    [MemberData(nameof(Each))]
    public void TheEarthTurnsAsItDoes(int index)
    {
        var (date, hour) = When(Moments[index]);
        var gmst = Earth.SiderealTime(SkyClock.JulianDay(date, hour));
        Assert.Equal(Moments[index].GetProperty("gmst").GetDouble(), gmst, 0.002);
    }

    [Theory]
    [MemberData(nameof(Each))]
    public void TheStarsStandWhereTheyDo(int index)
    {
        var moment = Moments[index];
        var (date, hour) = When(moment);
        var sky = NightSky.At(date, hour);
        foreach (var star in moment.GetProperty("stars").EnumerateObject())
        {
            var way = Earth.Way(star.Value.GetProperty("ra").GetDouble(), star.Value.GetProperty("dec").GetDouble());
            var apart = Apart(star.Value.GetProperty("alt").GetDouble(), star.Value.GetProperty("az").GetDouble(), sky.Seen(way));
            output.WriteLine($"{date} {hour} {star.Name}: {apart * 3600:0} arcsec off");
            // Nutation and aberration left out: under a hundredth of a degree.
            Assert.True(apart < 0.012, $"{star.Name} is {apart:0.000} degrees off at {date} {hour}");
        }
    }

    [Theory]
    [MemberData(nameof(Each))]
    public void TheSunMoonAndPlanetsStandWhereTheyDo(int index)
    {
        var moment = Moments[index];
        var (date, hour) = When(moment);
        var sky = NightSky.At(date, hour);
        var bodies = moment.GetProperty("bodies");
        void Check(string name, V3 way, double within)
        {
            var body = bodies.GetProperty(name);
            var apart = Apart(body.GetProperty("alt").GetDouble(), body.GetProperty("az").GetDouble(), way);
            output.WriteLine($"{date} {hour} {name}: {apart * 60:0.00} arcmin off");
            Assert.True(apart < within, $"{name} is {apart:0.000} degrees off at {date} {hour}");
        }
        Check("sun", sky.Sun, 0.02);
        // The Moon to an eighth of its width.
        Check("moon", sky.Moon.Way, 0.07);
        foreach (var planet in sky.Planets)
        {
            Check(planet.Name, planet.Way, 0.035);
        }
        Assert.Equal(bodies.GetProperty("moon").GetProperty("lit").GetDouble(), sky.Moon.Lit, 0.01);
    }

    [Fact]
    public void TheMoonIsAHalfDegreeDiscAndAsBrightAsItIs()
    {
        // Full on the night of 1 May 2026, a thin crescent at the climb's start.
        var full = NightSky.At(new DateOnly(2026, 5, 1), 23.5).Moon;
        Assert.InRange(full.Lit, 0.98, 1);
        Assert.InRange(full.Magnitude, -12.9, -12.4);
        Assert.InRange(full.Radius * 2 * 180 / Math.PI, 0.49, 0.57);
        var start = NightSky.At(new DateOnly(2026, 4, 20), 3).Moon;
        Assert.InRange(start.Lit, 0.03, 0.15);
        // Below the horizon then: the climb sets off under the stars alone.
        Assert.True(start.Way.Y < 0);
    }

    [Fact]
    public void ThePlanetsAreAsBrightAsTheyAre()
    {
        var sky = NightSky.At(new DateOnly(2026, 4, 20), 12);
        var magnitudes = sky.Planets.ToDictionary(planet => planet.Name, planet => planet.Magnitude);
        output.WriteLine(string.Join(", ", magnitudes.Select(pair => $"{pair.Key} {pair.Value:0.00}")));
        // The almanac's, April 2026: Venus an evening star of −3.9, Jupiter −2.0 in Gemini, Mars
        // and Saturn faint in the dawn, Uranus at the naked eye's edge.
        Assert.InRange(magnitudes["venus"], -4.1, -3.7);
        Assert.InRange(magnitudes["jupiter"], -2.2, -1.8);
        Assert.InRange(magnitudes["mars"], 0.9, 1.4);
        Assert.InRange(magnitudes["saturn"], 0.6, 1.2);
        Assert.InRange(magnitudes["uranus"], 5.6, 6.0);
    }

    [Fact]
    public void ThePoleStarStandsOverTheRealNorthAtBaseCampsLatitude()
    {
        var polaris = Earth.Way(37.9883, 89.2640);
        foreach (var hour in new[] { 0.0, 6, 12, 18 })
        {
            var seen = NightSky.At(new DateOnly(2026, 4, 20), hour).Seen(polaris);
            Assert.InRange(SkyCompass.Height(seen), 27.2, 28.8);
            var bearing = SkyCompass.Bearing(seen);
            Assert.True(bearing < 1 || bearing > 359, $"the Pole Star at bearing {bearing:0.0} at {hour}");
        }
    }

    [Fact]
    public void TheWorldFacesAsThePeaksAreLaid()
    {
        // The real map's north, a kilometre of it, in the game's world: x across, −z up the valley.
        var (x0, u0) = Mountains.Fit.ToGame(0, 0);
        var (x1, u1) = Mountains.Fit.ToGame(0, 1000);
        var north = new V3(x1 - x0, 0, -(u1 - u0)).Normalized();
        var apart = north.AngleTo(SkyCompass.North) * 180 / Math.PI;
        output.WriteLine($"north {north}, {apart:0.000} degrees from the compass's");
        Assert.True(apart < 0.02, $"the peaks' north is {apart:0.000} degrees from the sky's");
        Assert.Equal(90, SkyCompass.Bearing(SkyCompass.East), 9);
        Assert.Equal(SkyCompass.UpValley, SkyCompass.Bearing(new V3(0, 0, -1)), 9);
    }
}
