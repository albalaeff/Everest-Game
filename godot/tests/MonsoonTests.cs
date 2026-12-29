using Everest.Core;
using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class MonsoonTests
{
    [Fact]
    public void FullPuddlesAreContinuousButDoNotEchoAcrossTheSquare()
    {
        var pools = new PuddleField(new CloudNoise(256, 738));
        int wet = 0, neighbour = 0, repeated = 0;
        // Sample a 32 m patch of the south approach. The old waves nearly
        // matched again at 5.58 m (three half-turns in X, one in Z phase).
        const int steps = 160;
        for (int i = 0; i < steps; i++)
            for (int j = 0; j < steps; j++)
            {
                float x = 603 + i * .2f, z = -360 + j * .2f;
                if (pools.Coverage(x, z, 1) < .5f) continue;
                wet++;
                if (pools.Coverage(x + .05f, z, 1) >= .5f) neighbour++;
                if (pools.Coverage(x + 5.58f, z, 1) >= .5f) repeated++;
            }
        Assert.InRange((double)wet / (steps * steps), .08, .38);
        Assert.InRange((double)neighbour / wet, .67, 1);
        Assert.InRange((double)repeated / wet, 0, .45);
    }

    [Fact]
    public void DryingExposesBanksBeforeDeepCentres()
    {
        var pools = new PuddleField(new CloudNoise(256, 738));
        int deep = 0, receded = 0;
        for (int i = 0; i < 80; i++)
            for (int j = 0; j < 80; j++)
            {
                float x = -480 + i * .2f, z = -70 + j * .2f;
                float full = pools.Coverage(x, z, 1);
                float half = pools.Coverage(x, z, .5f);
                Assert.InRange(full, 0f, 1f);
                Assert.InRange(half, 0f, full);
                Assert.Equal(0f, pools.Coverage(x, z, 0));
                Assert.Equal(full, pools.Coverage(x, z, 1));
                if (half > .9f) deep++;
                if (full > .9f && half < .1f) receded++;
            }
        Assert.True(deep > 0 && receded > 0, $"Deep {deep}, receded {receded}");
    }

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
