using Everest.Content;
using Everest.Core;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests;

public class WeatherSkyTests
{
    private static readonly KnowledgeBase Facts = new(KnowledgeFiles.All);

    private static WeatherSky Sky(HazardWeather weather) => WeatherSky.Of(weather, Facts);

    [Fact]
    public void AClearDayAndAWindyOneHaveNoDeckOnlyCirrus()
    {
        foreach (var weather in new[] { HazardWeather.Clear, HazardWeather.Wind })
        {
            var sky = Sky(weather);
            Assert.Equal(0, sky.Cover);
            Assert.Equal(0, sky.Lying);
            Assert.True(sky.Wisps > 0);
        }
        Assert.True(Sky(HazardWeather.Wind).Wisps > Sky(HazardWeather.Clear).Wisps);
    }

    [Fact]
    public void AClearDaysHazeIsTheOneGodotsPictureHasHad()
    {
        Assert.Equal(0.00018, Sky(HazardWeather.Clear).Extinction, 7);
    }

    [Fact]
    public void UnderCloudTheSunWarmsAndLightsAsMuchAsTheHazardsSay()
    {
        // hazards.sun-under-cloud: 0.3 of a clear day's sun, through the gaps and the thin cloud.
        var cloud = Sky(HazardWeather.Cloud);
        var share = 1 - cloud.Cover * (1 - cloud.SunThrough);
        Assert.Equal(Facts.Number("hazards.sun-under-cloud"), share, 9);
        Assert.InRange(cloud.Cover, 0.5, 0.95);
        Assert.True(cloud.Base > 500, "the cloud's base is on the summits, well over the glacier");
    }

    [Fact]
    public void SnowAndAStormLetNoSunThroughAndCloseInTheView()
    {
        foreach (var weather in new[] { HazardWeather.Snow, HazardWeather.Storm })
        {
            var sky = Sky(weather);
            Assert.Equal(1, sky.Cover);
            Assert.Equal(0, sky.SunThrough);
            Assert.True(sky.Lying > 0);
        }
        // weather.moderate-snow-visibility: 805 to 1,207 m; weather.blizzard-visibility: 100 and 402 m.
        Assert.Equal(1006, Sky(HazardWeather.Snow).Visibility, 0);
        Assert.Equal(251, Sky(HazardWeather.Storm).Visibility, 0);
        Assert.True(Sky(HazardWeather.Storm).Through < Sky(HazardWeather.Snow).Through);
        Assert.True(Sky(HazardWeather.Snow).Through < Sky(HazardWeather.Cloud).Through);
    }

    [Fact]
    public void TheSkyTurnsToTheNextWeatherEvenlyNotAtACut()
    {
        var clear = Sky(HazardWeather.Clear);
        var storm = Sky(HazardWeather.Storm);
        var half = clear.Toward(storm, 0.5);
        Assert.Equal(0.5, half.Cover, 9);
        Assert.Equal((clear.Base + storm.Base) / 2, half.Base, 9);
        // The haze thickens evenly: a metre of air takes away the two weathers' shares, mixed.
        Assert.Equal((clear.Extinction + storm.Extinction) / 2, half.Extinction, 9);
        Assert.Equal(HazardWeather.Clear, clear.Toward(storm, 0.4).Weather);
        Assert.Equal(HazardWeather.Storm, clear.Toward(storm, 0.6).Weather);
        Assert.Equal(storm, clear.Toward(storm, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => clear.Toward(storm, 1.2));
    }
}
