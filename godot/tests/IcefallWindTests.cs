using System;
using System.Linq;
using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class IcefallWindTests
{
    private static readonly IcefallWind Wind = new(KnowledgeTests.Facts());

    [Fact]
    public void ItBlowsAsTodaysWindDoesByTheHourAndTheWeather()
    {
        // weather.icefall-wind-*: a still night, the thermal's 12 km/h on top by the warmest hour of
        // a clear day (14 h), under cloud 0.3 of it, while snow falls none.
        Assert.Equal(4, Wind.Steady(2, WeatherKind.Clear), 6);
        Assert.Equal(16, Wind.Steady(14, WeatherKind.Clear), 6);
        Assert.Equal(10, Wind.Steady(10, WeatherKind.Clear), 6);
        Assert.Equal(7.6, Wind.Steady(14, WeatherKind.Cloud), 6);
        Assert.Equal(20, Wind.Steady(14, WeatherKind.Snow), 6);
        Assert.Equal(51, Wind.Steady(10, WeatherKind.Wind), 6);
        Assert.Equal(60, Wind.Steady(23, WeatherKind.Storm), 6);
    }

    [Fact]
    public void ItGustsRoundTheSteadyWindNeverPastAGale()
    {
        foreach (var weather in Enum.GetValues<WeatherKind>())
        {
            var speeds = Enumerable.Range(0, 600).Select(second => Wind.At(14, weather, second * 0.5)).ToArray();
            var steady = Wind.Steady(14, weather);
            Assert.All(speeds, speed => Assert.InRange(speed, 0, Math.Max(70, steady)));
            Assert.True(speeds.Max() > steady * 1.15, $"{weather} never gusts");
            Assert.True(speeds.Min() < steady * 0.9, $"{weather} never lulls");
            Assert.InRange(speeds.Average(), steady * 0.85, steady * 1.15);
        }
    }

    [Fact]
    public void ItBlowsUpTheIcefallByDayAndInTheJetStreamAndDownItOnAStillNight()
    {
        // The valley rises towards −z: the day's wind and the westerlies blow that way.
        Assert.True(Wind.Towards(14, WeatherKind.Clear, 0).Z < -0.9);
        Assert.True(Wind.Towards(3, WeatherKind.Storm, 0).Z < -0.9);
        Assert.True(Wind.Towards(3, WeatherKind.Wind, 0).Z < -0.9);
        Assert.True(Wind.Towards(3, WeatherKind.Clear, 0).Z > 0.9);
        // As the sun warms the ice in the morning the wind turns through a cross wind.
        var morning = Wind.Towards(7.3, WeatherKind.Clear, 0);
        Assert.True(Math.Abs(morning.X) > 0.7, $"the morning's wind blows {morning}");
    }

    [Fact]
    public void ItsWayWandersWithTheGustsButStaysAUnitVector()
    {
        var ways = Enumerable.Range(0, 200).Select(second => Wind.Towards(14, WeatherKind.Storm, second)).ToArray();
        Assert.All(ways, way => Assert.Equal(1, Math.Sqrt(way.X * way.X + way.Z * way.Z), 6));
        var spread = ways.Max(way => way.X) - ways.Min(way => way.X);
        Assert.InRange(spread, 0.2, 0.8);
    }

    [Fact]
    public void ItLiftsFreshSnowSoonerThanTheSunsCrust()
    {
        // Li and Pomeroy 1997: dry snow goes from 4 to 11 m/s at 10 m, wet from 7 to 14; the meter's
        // wind is two thirds of the wind 10 m up.
        Assert.Equal(0, Wind.Lift(Wind.Steady(14, WeatherKind.Clear), WeatherKind.Clear));
        Assert.True(Wind.Lift(20, WeatherKind.Snow) > 0.5);
        Assert.Equal(1, Wind.Lift(60, WeatherKind.Storm));
        Assert.Equal(1, Wind.Lift(45, WeatherKind.Wind));
        Assert.Equal(0, Wind.Lift(14, WeatherKind.Wind));
        // A gale's gust picks up even the crust.
        Assert.True(Wind.Lift(45, WeatherKind.Clear) > 0);
    }

    [Fact]
    public void TheDriftRidesHigherTheHarderItBlows()
    {
        Assert.Equal(0, Wind.DriftHeight(16, WeatherKind.Clear));
        var snow = Wind.DriftHeight(20, WeatherKind.Snow);
        var wind = Wind.DriftHeight(51, WeatherKind.Wind);
        var storm = Wind.DriftHeight(60, WeatherKind.Storm);
        Assert.InRange(snow, 0.05, 0.8);
        Assert.True(wind > snow && storm > wind);
        // A storm's blowing snow goes over the eyes (weather.blowing-snow-height).
        Assert.True(storm > 1.8);
    }

    [Fact]
    public void ItDrivesTheSnowHarderTheMoreItPassesTheThreshold()
    {
        Assert.Equal(0, Wind.Strength(14, WeatherKind.Wind));
        Assert.Equal(1, Wind.Strength(60, WeatherKind.Storm));
        var snow = Wind.Strength(20, WeatherKind.Snow);
        Assert.InRange(snow, 0.2, 0.6);
        Assert.True(Wind.Strength(51, WeatherKind.Wind) > snow);
    }

    [Fact]
    public void TheSummitsStreamPlumesInTheJetStreamAndLessOnACalmerDay()
    {
        // weather.jet-stream-wind's middle, and weather.safe-summit-wind's.
        Assert.Equal(80.5, Wind.OverTheSummits(WeatherKind.Wind));
        Assert.Equal(80.5, Wind.OverTheSummits(WeatherKind.Storm));
        Assert.Equal(52, Wind.OverTheSummits(WeatherKind.Clear));
        Assert.Equal(1, Wind.Plumes(WeatherKind.Wind));
        Assert.InRange(Wind.Plumes(WeatherKind.Clear), 0.35, 0.5);
        Assert.Equal(0, Wind.Plumes(WeatherKind.Snow));
    }
}
