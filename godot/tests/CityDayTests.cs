using Everest.Core.Kathmandu;
using Everest.Core.Swayambhu;
using Xunit;

namespace Everest.Tests;

public class CityDayTests
{
    [Fact]
    public void WeatherAndTimeSkipsFollowTheStreetClock()
    {
        var day = new CityDay();
        Assert.Equal(7.5, day.LocalHour);
        day.Monsoon = true;
        day.Advance(3.5f);
        Assert.Equal(.5f, day.Rain);
        day.Monsoon = false;
        day.Advance(1.75f);
        Assert.InRange(day.Rain, .15f, .16f);
        day.Advance(1.75f);
        Assert.Equal(0f, day.Rain);
        double hour = day.LocalHour;
        day.SkipHours(3);
        Assert.Equal(hour + 3, day.LocalHour, 8);
        Assert.False(day.Rush);
        day.SkipHours(15);
        Assert.Equal(1, day.Day);
        Assert.Equal(hour - 6, day.LocalHour, 8);
        Assert.Equal(0f, day.Daylight);
    }

    [Fact]
    public void TheClockKeepsFractionalSecondsAndRollsOverAtMidnight()
    {
        var day = new CityDay();
        Assert.Equal(450, day.Minute);
        Assert.Equal(1f, day.Daylight);
        day.Advance(4.75f);
        Assert.Equal(450, day.Minute);
        day.Advance(.25f);
        Assert.Equal(451, day.Minute);
        day.Advance((1440 - 451) * 5);
        Assert.Equal(1440, day.TotalMinutes);
        Assert.Equal(1, day.Day);
        Assert.Equal(0, day.Minute);
        Assert.Equal(0f, day.Daylight);
        Assert.False(day.Rush);
        Assert.True(day.Activity(true) < new CityDay().Activity(true));
    }

    [Fact]
    public void DaylightRisesAndFadesWithTheWinterSun()
    {
        var day = new CityDay(1);
        for (int minute = 0; minute < 1440; minute += 5, day.Advance(5 * 5))
        {
            float sun = HillPlan.SunHigh(day.LocalHour), light = day.Daylight;
            if (sun > 6) Assert.Equal(1f, light);
            if (sun < -8.5f) Assert.Equal(0f, light);
            // By the end of civil twilight, with the sun 6 degrees down, the lamps are lit.
            Assert.InRange(light, sun > 0 ? .5f : 0, sun < -6 ? .2f : 1);
        }
    }

    [Fact]
    public void TheFirstShowerClearsMorningHazeAndThinsFootTraffic()
    {
        var day = new CityDay();
        Assert.True(day.Rush);
        var haze = day.Haze;
        var crowd = day.Activity(false);
        day.Advance(6 * 5);
        Assert.Equal(0f, day.Rain);
        day.Advance(9 * 5);
        Assert.InRange(day.Rain, .01f, .99f);
        day.Advance(5 * 5);
        Assert.Equal(1f, day.Rain);
        Assert.True(day.Haze < haze);
        Assert.True(day.Activity(false) < crowd);
        day.Advance(25 * 5);
        Assert.Equal(0f, day.Rain);
        day.Advance(45 * 5);
        Assert.False(day.Rush);
    }

    [Fact]
    public void ScenariosRepeatIndependentlyOfFrameSize()
    {
        var city = new CityDay();
        string[] events = ["", "Dashain", "Tihar", "Holi", "Indra Jatra", "", ""];
        for (int d = 0; d < events.Length; d++)
        {
            var start = new CityDay(d);
            Assert.Equal(events[d], city.Festival);
            Assert.Equal(d == 5, city.Bandh);
            Assert.Equal(start.TotalMinutes, city.TotalMinutes);
            Assert.Equal(start.Activity(true), city.Activity(true));
            Assert.Equal(start.Activity(false), city.Activity(false));
            city.Advance(1440 * 5);
        }
        var bandh = new CityDay(5);
        Assert.False(bandh.Rush);
        Assert.True(bandh.Activity(true) < city.Activity(true));
        bandh.Advance(390 * 5);
        Assert.False(bandh.Bandh);
    }

    [Fact]
    public void ABlackoutEndsAndEachDistrictStaysWithinItsPool()
    {
        var day = new CityDay();
        bool lostPower = false;
        for (int m = 0; m < 1440; m++)
        {
            lostPower |= day.Outage;
            Assert.InRange(day.Activity(true), 0f, 1f);
            Assert.InRange(day.Activity(false), 0f, 1f);
            day.Advance(5);
        }
        Assert.True(lostPower);
        Assert.False(day.Outage);
    }

    [Fact]
    public void OnlyAffordableSalesAndRealDeliveriesMoveStockAndPrice()
    {
        var day = new CityDay();
        int stock = day.Stock, price = day.Price;
        Assert.False(day.Buy(price - 1));
        Assert.Equal(stock, day.Stock);
        Assert.True(day.Buy(price));
        Assert.True(day.Price > price);
        Assert.Equal(stock - 1, day.Stock);
        Assert.True(day.Deliver());
        Assert.Equal(price, day.Price);
        for (int i = 0; i < stock; i++) Assert.True(day.Buy(day.Price));
        Assert.False(day.Buy(int.MaxValue));
        Assert.Equal(0, day.Stock);
        Assert.Equal(stock, new CityDay().Stock);
    }

    [Fact]
    public void StallAndWholesalerEachHaveAFiniteSupply()
    {
        var day = new CityDay();
        for (int i = day.Stock; i < 12; i++) Assert.True(day.Deliver());
        Assert.False(day.Deliver());
        for (int i = 0; i < 20; i++)
        {
            Assert.True(day.Buy(day.Price));
            Assert.True(day.Deliver());
        }
        Assert.True(day.Buy(day.Price));
        Assert.False(day.Deliver());
        day.Advance(30 * 5);
        Assert.True(day.Deliver());
    }
}
