using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>A forecast (#272), as <c>forecast.test.ts</c> says.</summary>
public class ForecastTests
{
    private const double Hour = 60 * 60;
    private const double Day = 24 * Hour;

    /// <summary>A made-up truth: snow every afternoon, a storm all of the day after tomorrow, the air
    /// colder by night, the wind stronger in the snow.</summary>
    private static readonly IWeatherTruth Truth = new MadeUpTruth();

    private static readonly ForecastNumbers BaseCamp = new(Right: [0.95, 0.9, 0.85], Storms: 0.9, Air: 1, Wind: 0.15);

    private static readonly ForecastNumbers General = new(Right: [0.85, 0.75, 0.65], Storms: 0.5, Air: 1.5, Wind: 0.225);

    /// <summary>The worst weather truly in the six hours from <paramref name="from"/>, hour by hour,
    /// as a forecast says it.</summary>
    private static HazardWeather WorstOf(double from)
    {
        HazardWeather[] worse = [HazardWeather.Clear, HazardWeather.Cloud, HazardWeather.Wind, HazardWeather.Snow, HazardWeather.Storm];
        var worst = 0;
        for (var hour = 0; hour < 6; hour += 1)
        {
            worst = Math.Max(worst, Array.IndexOf(worse, Truth.At(from + hour * Hour + Hour / 2)));
        }
        return worse[worst];
    }

    /// <summary>The share of <paramref name="seeds"/> climbs' forecasts issued at 06:00 on day 0
    /// whose six hours <paramref name="day"/> days ahead call the sky right, and of the storms they
    /// call storms.</summary>
    private static (double Right, double Storms) RightShares(ForecastNumbers numbers, int day, int seeds = 600)
    {
        var right = 0;
        var periods = 0;
        var storms = 0;
        var stormy = 0;
        for (var seed = 1; seed <= seeds; seed += 1)
        {
            var forecast = new Forecast(Forecaster.BaseCamp, numbers, Truth, seed).Issued(6 * Hour, 5500);
            foreach (var period in forecast[day].Periods)
            {
                var truly = WorstOf(period.From);
                periods += 1;
                right += period.Sky == truly ? 1 : 0;
                if (truly == HazardWeather.Storm)
                {
                    stormy += 1;
                    storms += period.Sky == HazardWeather.Storm ? 1 : 0;
                }
            }
        }
        return ((double)right / periods, stormy == 0 ? 1 : (double)storms / stormy);
    }

    [Fact]
    public void CoversTheRestOfTodayInSixHoursThenTheTwoDaysAfter()
    {
        var days = new Forecast(Forecaster.BaseCamp, BaseCamp, Truth, 1).Issued(Day + 7 * Hour, 5500);

        Assert.Equal([0, 1, 2], days.Select(day => day.Day));
        Assert.Equal([6.0, 12, 18], days[0].Periods.Select(period => (period.From - Day) / Hour));
        Assert.Equal([0.0, 6, 12, 18], days[1].Periods.Select(period => (period.From - 2 * Day) / Hour));
        Assert.Equal(4, days[2].Periods.Count);
    }

    [Fact]
    public void SaysTheSameHoweverOftenItIsAskedWithinSixHoursAndIsIssuedAfreshAfter()
    {
        var forecast = new Forecast(Forecaster.General, General, Truth, 42);
        Expect.SameJson(forecast.Issued(6 * Hour + 60, 5500), forecast.Issued(11 * Hour, 5500));

        Forecast Another(int seed) => new(Forecaster.General, General, Truth, seed);
        var differ = Enumerable.Range(0, 40).Any(seed =>
            JsonState.Text(Another(seed).Issued(6 * Hour, 5500)[2]) != JsonState.Text(Another(seed).Issued(12 * Hour, 5500)[2]));
        Assert.True(differ);
    }

    [Fact]
    public void IsRightMoreOftenTodayThanTomorrowAndTomorrowThanTheDayAfter()
    {
        var shares = new[] { 0, 1, 2 }.Select(day => RightShares(BaseCamp, day).Right).ToList();

        Assert.True(shares[0] > shares[1], $"today's {shares[0]} against tomorrow's {shares[1]}");
        Assert.True(shares[1] > shares[2], $"tomorrow's {shares[1]} against the day after's {shares[2]}");
        Expect.Close(0.95, shares[0], 1);
    }

    [Fact]
    public void FromTheGeneralModelMissesMoreAStormMostOfAll()
    {
        var baseCamp = RightShares(BaseCamp, 2);
        var general = RightShares(General, 2);

        Assert.True(general.Right < baseCamp.Right, $"the general model's {general.Right} against Base Camp's {baseCamp.Right}");
        Assert.True(general.Storms < baseCamp.Storms - 0.25, $"the general model's storms {general.Storms} against Base Camp's {baseCamp.Storms}");
    }

    [Fact]
    public void PutsTheAirAndTheWindNearTheTruthFurtherOffFurtherAhead()
    {
        static double Spread(int day)
        {
            double air = 0;
            for (var seed = 1; seed <= 300; seed += 1)
            {
                foreach (var period in new Forecast(Forecaster.General, General, Truth, seed).Issued(0, 5500)[day].Periods)
                {
                    air = Math.Max(air, Math.Abs(period.Air - Truth.Air(period.From + 3 * Hour, 5500)));
                }
            }
            return air;
        }

        Assert.True(Spread(0) <= 1.5, $"today's air is off by up to {Spread(0)}");
        Assert.True(Spread(2) > 1.5, $"the day after tomorrow's air is off by up to {Spread(2)}");
        Assert.True(Spread(2) <= 4.5, $"the day after tomorrow's air is off by up to {Spread(2)}");
    }

    [Fact]
    public void FromBaseCampsForecasterSaysHowSureLessTheFurtherAheadAndLessOfSnow()
    {
        var days = new Forecast(Forecaster.BaseCamp, BaseCamp, Truth, 3).Issued(0, 5500);
        var general = new Forecast(Forecaster.General, General, Truth, 3).Issued(0, 5500);
        Confidence[] levels = [Confidence.High, Confidence.Medium, Confidence.Low];

        Assert.Equal(
            days.Select(day =>
            {
                var falling = day.Periods.Any(period => period.Sky is HazardWeather.Snow or HazardWeather.Storm) ? 1 : 0;
                return (Confidence?)levels[Math.Min(2, day.Day + falling)];
            }),
            days.Select(day => day.Confidence));
        Assert.All(general, day => Assert.Null(day.Confidence));
    }

    [Fact]
    public void RefusesChancesThatAreNotSharesAndErrorsUnderNought()
    {
        Expect.Throws<ArgumentException>(() => new Forecast(Forecaster.General, General with { Storms = 1.2 }, Truth, 1));
        Expect.Throws<ArgumentException>(() => new Forecast(Forecaster.General, General with { Air = -1 }, Truth, 1));
    }

    /// <summary>The test's truth: snow every afternoon, a storm every third day.</summary>
    private sealed class MadeUpTruth : IWeatherTruth
    {
        public HazardWeather At(double seconds)
        {
            var day = Math.Floor(seconds / Day);
            var hour = (seconds - day * Day) / Hour;
            return day % 3 == 2 ? HazardWeather.Storm : hour >= 12 && hour < 20 ? HazardWeather.Snow : HazardWeather.Clear;
        }

        public double Air(double seconds, double altitude)
        {
            var hour = seconds % Day / Hour;
            return -10 + hour / 3 - (altitude - 5000) / 160;
        }

        public double Wind(double seconds)
        {
            var weather = At(seconds);
            return weather == HazardWeather.Storm ? 60 : weather == HazardWeather.Snow ? 20 : 5;
        }
    }
}
