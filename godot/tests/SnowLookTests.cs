using System;
using Everest.Content;
using Everest.Core;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests;

public class SnowLookTests
{
    private static readonly KnowledgeBase Facts = new(KnowledgeFiles.All);

    [Fact]
    public void TheAirIsColdestAtSunriseAndWarmestAtMidday()
    {
        var air = new IcefallAir(Facts);
        // weather.icefall-air-clear: −10 to 2 °C at Base Camp's station, coldest at 6, warmest at 13.
        Assert.Equal(-10, air.At(6, HazardWeather.Clear), 6);
        Assert.Equal(2, air.At(13, HazardWeather.Clear), 6);
        Assert.InRange(air.At(22, HazardWeather.Clear), -9, -6);
        Assert.True(air.At(6, HazardWeather.Storm) < air.At(6, HazardWeather.Clear));
    }

    [Fact]
    public void SnowFallsInSnowAndStormsAndAFewFlakesFromCloud()
    {
        Assert.Equal(0, Look(HazardWeather.Clear, 12).Falling);
        Assert.Equal(0, Look(HazardWeather.Wind, 12).Falling);
        Assert.InRange(Look(HazardWeather.Cloud, 12).Falling, 0.05, 0.3);
        Assert.Equal(1, Look(HazardWeather.Snow, 15).Falling);
        Assert.Equal(1, Look(HazardWeather.Storm, 15).Falling);
    }

    [Fact]
    public void TheSpringsSnowIsGraupelAndAStormsIsFlakes()
    {
        // weather.premonsoon-graupel: an afternoon's snow comes as pellets, 1 to 5 mm, falling 0.8
        // to 2.4 m/s; a storm's as flakes, slower.
        var snow = Look(HazardWeather.Snow, 15);
        Assert.Equal((1.0, 5.0), (snow.Size.Min * 1000, snow.Size.Max * 1000));
        Assert.Equal((0.8, 2.4), snow.Fall);
        var storm = Look(HazardWeather.Storm, 15);
        Assert.True(storm.Fall.Max < snow.Fall.Max);
        Assert.True(storm.Size.Max > snow.Size.Max);
    }

    [Fact]
    public void IceCrystalsGlitterOnlyInTheCalmColdOfAClearMorning()
    {
        // Diamond dust falls from a clear sky in calm air under about −10 °C (WMO).
        Assert.True(Look(HazardWeather.Clear, 6).Crystals > 0.3);
        Assert.Equal(0, Look(HazardWeather.Clear, 13).Crystals);
        Assert.Equal(0, Look(HazardWeather.Cloud, 6).Crystals);
        Assert.Equal(0, Look(HazardWeather.Wind, 6).Crystals);
        Assert.Equal(0, Look(HazardWeather.Storm, 6).Crystals);
    }

    [Fact]
    public void TheCrystalsAreATenthOfAMillimetreAndHangInTheAir()
    {
        var look = Look(HazardWeather.Clear, 6);
        Assert.Equal(0.0001, look.CrystalSize, 9);
        Assert.Equal((0.07, 0.11), look.CrystalFall);
        Assert.True(look.CrystalFall.Max < look.Fall.Min / 5);
    }

    [Fact]
    public void ALookTurnsToTheNextOverAFewSecondsNotAtACut()
    {
        var from = Look(HazardWeather.Clear, 15);
        var to = Look(HazardWeather.Storm, 15);
        var half = from.Toward(to, 0.5);
        Assert.Equal(0.5, half.Falling, 6);
        Assert.Equal(to.Fall, from.Toward(to, 0.6).Fall);
        Assert.Equal(from.Fall, from.Toward(to, 0.4).Fall);
        Assert.Equal(to.Falling, from.Toward(to, 1).Falling);
        Assert.Throws<ArgumentOutOfRangeException>(() => from.Toward(to, 1.5));
    }

    private static SnowLook Look(HazardWeather weather, double hour)
    {
        var wind = new IcefallWind(Facts);
        return SnowLook.Of(weather, hour, new IcefallAir(Facts), wind, Facts);
    }
}
