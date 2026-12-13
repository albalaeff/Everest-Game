using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The wind in the Icefall, as <c>wind.test.ts</c> says.</summary>
public class WindTests
{
    private const double Hour = 3600;

    /// <summary>The sun warms the ice from 06:00 to 14:00, and none of it comes through falling
    /// snow.</summary>
    private static readonly DayWarmth Warmth = new(new WarmthHours(From: 6, Peak: 14, Until: 20), new SunShares(Cloud: 0.3, Snow: 0));

    /// <summary>The Beaufort scale's names: a breeze from 6 km/h, fresh from 29, strong from 50, a
    /// gale from 62.</summary>
    private static readonly WindScale Scale = new(Breeze: 6, Fresh: 29, Strong: 50, Gale: 62);

    private static readonly WindNumbers Numbers = new(Still: 4, Thermal: 10, Snow: 25, Strong: 45, Storm: 60, Gust: 65, Scale);

    private static readonly Wind Meter = new(Numbers, Warmth);

    [Fact]
    public void ReadsTheStillOfTheNightAndTheThermalsAsTheDayWarms()
    {
        Assert.Equal(4, Meter.Steady(3 * Hour, HazardWeather.Clear));
        Assert.Equal(9, Meter.Steady(10 * Hour, HazardWeather.Clear));
        Assert.Equal(14, Meter.Steady(14 * Hour, HazardWeather.Clear));
        Assert.Equal(7, Meter.Steady(14 * Hour, HazardWeather.Cloud));
    }

    [Fact]
    public void ReadsAStormsWindAndAStrongWindWhateverTheHour()
    {
        Assert.Equal(25, Meter.Steady(3 * Hour, HazardWeather.Snow));
        Assert.Equal(25, Meter.Steady(14 * Hour, HazardWeather.Snow));
        Assert.Equal(45, Meter.Steady(3 * Hour, HazardWeather.Wind));
        Assert.Equal(55, Meter.Steady(14 * Hour, HazardWeather.Wind));
    }

    [Fact]
    public void BlowsAStormsGaleSnowInItTheSunsWarmthNoMoreThanThroughSnow()
    {
        Assert.Equal(60, Meter.Steady(3 * Hour, HazardWeather.Storm));
        Assert.Equal(60, Meter.Steady(14 * Hour, HazardWeather.Storm));
        Expect.Throws<ArgumentException>(() => new Wind(Numbers with { Storm = 40 }, Warmth));
    }

    [Fact]
    public void ReadsAGustOverWhateverBlows()
    {
        Assert.Equal(65, Meter.Gust(3 * Hour, HazardWeather.Clear));
        Assert.Equal(65, Meter.Gust(14 * Hour, HazardWeather.Wind));
    }

    [Fact]
    public void NamesAWindByTheBeaufortScale()
    {
        double[] speeds = [4, 6, 14, 29, 45, 50, 55, 62, 65];
        WindName[] names =
        [
            WindName.Calm,
            WindName.Breeze,
            WindName.Breeze,
            WindName.Fresh,
            WindName.Fresh,
            WindName.Strong,
            WindName.Strong,
            WindName.Gale,
            WindName.Gale,
        ];

        Assert.Equal(names, speeds.Select(Meter.Named));
    }

    [Fact]
    public void RefusesSpeedsThatDoNotRiseToAGustAndNamesThatDoNotRiseToAGale()
    {
        Expect.Throws<ArgumentException>(() => new Wind(Numbers with { Strong = 20 }, Warmth));
        Expect.Throws<ArgumentException>(() => new Wind(Numbers with { Scale = Scale with { Fresh = 60 } }, Warmth));
    }
}
