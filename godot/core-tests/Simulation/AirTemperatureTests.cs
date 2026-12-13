using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The air's temperature, as <c>air-temperature.test.ts</c> says.</summary>
public class AirTemperatureTests
{
    private const double Hour = 3600;
    private const double StationAltitude = 5000;

    /// <summary>A clear day from −10 °C at 06:00 to 2 °C at 13:00 at a station at 5,000 m, 6 °C
    /// colder for every kilometre higher.</summary>
    private static readonly AirTemperature Air = new(new AirNumbers(
        Days: new Dictionary<HazardWeather, AirDay>
        {
            [HazardWeather.Clear] = new(Min: -10, Max: 2),
            [HazardWeather.Cloud] = new(Min: -7, Max: -2),
            [HazardWeather.Snow] = new(Min: -6, Max: -3),
            [HazardWeather.Wind] = new(Min: -13, Max: -6),
            [HazardWeather.Storm] = new(Min: -15, Max: -9),
        },
        Coldest: 6,
        Warmest: 13,
        Lapse: 6,
        Station: StationAltitude));

    private static double At(double hour, HazardWeather weather = HazardWeather.Clear) => Air.At(hour * Hour, weather, StationAltitude);

    [Fact]
    public void IsColdestAtSunriseAndWarmestAtMiddayAndTheNextDaysTheSame()
    {
        Assert.Equal(-10, At(6));
        Assert.Equal(2, At(13));
        Expect.Close(At(24), At(0), 9);
        Assert.Equal(2, Air.Station(13 * Hour, HazardWeather.Clear));
    }

    [Fact]
    public void WarmsFastInTheMorningsSunAndCoolsFastThroughTheLateAfternoonThenSlowlyThroughTheNight()
    {
        // Halfway from sunrise to midday it's three quarters of the way up; halfway through the
        // night it has lost three quarters of the day's warmth.
        Expect.Close(-1, At(9.5), 9);
        Expect.Close(-7, At(21.5), 9);
        Assert.True(At(8) - At(6) > At(13) - At(11));
        Assert.True(At(13) - At(17) > At(2) - At(6));
        Assert.True(At(3) > -10);
        Assert.True(At(3) < -9.5);
    }

    [Fact]
    public void HasEachWeathersDayCloudAndSnowKeepItNearFreezingAStrongWindBringsColderAir()
    {
        Assert.Equal(new double[] { -7, -2 }, new[] { At(6, HazardWeather.Cloud), At(13, HazardWeather.Cloud) });
        Assert.Equal(new double[] { -6, -3 }, new[] { At(6, HazardWeather.Snow), At(13, HazardWeather.Snow) });
        Assert.Equal(new double[] { -13, -6 }, new[] { At(6, HazardWeather.Wind), At(13, HazardWeather.Wind) });
    }

    [Fact]
    public void IsColderTheHigherItIsByTheLapseRate()
    {
        Expect.Close(-4, Air.At(13 * Hour, HazardWeather.Clear, 6000), 9);
        Expect.Close(-13, Air.At(6 * Hour, HazardWeather.Clear, 5500), 9);
    }

    [Fact]
    public void RefusesADayThatIsWarmestBeforeItIsColdestOrColderAtItsWarmest()
    {
        var days = new Dictionary<HazardWeather, AirDay>
        {
            [HazardWeather.Clear] = new(Min: -10, Max: 2),
            [HazardWeather.Cloud] = new(Min: -7, Max: -2),
            [HazardWeather.Snow] = new(Min: -6, Max: -3),
            [HazardWeather.Wind] = new(Min: -13, Max: -6),
            [HazardWeather.Storm] = new(Min: -15, Max: -9),
        };
        var backwards = new Dictionary<HazardWeather, AirDay>(days) { [HazardWeather.Wind] = new(Min: -6, Max: -13) };

        Expect.Throws<ArgumentException>(() => new AirTemperature(new AirNumbers(days, Coldest: 13, Warmest: 6, Lapse: 6, Station: 5000)));
        Expect.Throws<ArgumentException>(() => new AirTemperature(new AirNumbers(backwards, Coldest: 6, Warmest: 13, Lapse: 6, Station: 5000)));
    }
}
