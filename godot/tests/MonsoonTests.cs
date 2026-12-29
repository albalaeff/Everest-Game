using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class MonsoonTests
{
    [Fact]
    public void MorningShowerHasAFrontAndADryingTail()
    {
        var day = new CityDay();
        Assert.Equal(CityWeather.Clear, day.Weather);
        Assert.Equal(0f, day.Wetness);
        float humidity = day.Humidity;
        day.Advance(40);
        Assert.Equal(CityWeather.BrokenCloud, day.Weather);
        Assert.True(day.CloudCover > .1f && day.Humidity > humidity);
        Assert.Equal(0f, day.Rain);
        day.Advance(25);
        Assert.Equal(CityWeather.LightRain, day.Weather);
        day.Advance(35);
        Assert.Equal(CityWeather.HeavyRain, day.Weather);
        Assert.True(day.Wetness > .9f && day.Puddles > .7f);
        day.Advance(125);
        Assert.Equal(0f, day.Rain);
        Assert.Equal(CityWeather.Drying, day.Weather);
        Assert.True(day.Puddles > day.Wetness && day.Wetness > 0);
        day.SkipHours(3);
        Assert.Equal(CityWeather.Clear, day.Weather);
        Assert.Equal(0f, day.Puddles);
    }

    [Fact]
    public void ReversingTheFrontKeepsTheWaterAndNeverFeedsItIntoGrip()
    {
        var day = new CityDay(1) { Monsoon = true };
        day.Advance(7);
        Assert.Equal(1f, day.CloudCover);
        Assert.True(day.Wetness > .8f && day.Puddles > 0);
        day.Monsoon = false;
        day.Advance(7);
        Assert.Equal(0f, day.Rain);
        float wet = day.Wetness, water = day.Puddles;
        Assert.True(wet > .5f && water > 0);
        day.Monsoon = true;
        day.Advance(1 / 60f);
        Assert.InRange(Math.Abs(day.Wetness - wet), 0f, .01f);
        Assert.InRange(Math.Abs(day.Puddles - water), 0f, .01f);
    }

    [Fact]
    public void GustsAndLightningFollowTheCityClockAcrossFrameRates()
    {
        var fine = new CityDay(1) { Monsoon = true };
        var coarse = new CityDay(1) { Monsoon = true };
        int flashes = 0;
        for (int i = 0; i < 960; i++)
        {
            float last = fine.Flash;
            coarse.Advance(.125f);
            for (int j = 0; j < 8; j++) fine.Advance(.015625f);
            Assert.Equal(fine.WindX, coarse.WindX, 4);
            Assert.Equal(fine.WindZ, coarse.WindZ, 4);
            Assert.Equal(fine.Flash, coarse.Flash, 4);
            Assert.InRange(Math.Abs(fine.Wetness - coarse.Wetness), 0f, .012f);
            Assert.InRange(Math.Abs(fine.Puddles - coarse.Puddles), 0f, .012f);
            Assert.InRange(fine.Humidity, 0f, 1f);
            Assert.InRange(fine.Flash, 0f, 1f);
            if (last == 0 && fine.Flash > 0)
            {
                Assert.True(fine.Rain > .7f);
                Assert.InRange(fine.ThunderDistance, 500f, 6000f);
                flashes++;
            }
        }
        Assert.InRange(flashes, 2, 5);
    }
}
