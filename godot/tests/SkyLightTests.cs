using Everest.Content;
using Everest.Core;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests;

public class SkyLightTests
{
    private static readonly KnowledgeBase Facts = new(KnowledgeFiles.All);
    private static readonly LightTable Table = LightTable.Parse(Repository.Text("godot/level/light.json"));

    private static SkyLight Light(double hour, HazardWeather weather) => SkyLight.Of(Table.At(hour), WeatherSky.Of(weather, Facts));

    /// <summary>The light a surface facing up gets, sun and sky.</summary>
    private static double Lit(double hour, HazardWeather weather)
    {
        var light = Light(hour, weather);
        var up = Math.Max(Table.At(hour).LightDirection[1], 0);
        return (light.Sun * (up / Math.PI) + light.Sky).Luminance;
    }

    [Fact]
    public void AClearDayIsTheLightTablesOwn()
    {
        foreach (var hour in new[] { 3.0, 6.75, 12, 18.5 })
        {
            var table = Table.At(hour);
            var light = Light(hour, HazardWeather.Clear);
            Assert.Equal(1, light.SunShare);
            Assert.Equal(Radiance.Of(table.LightColor), light.Sun);
            Assert.Equal(Radiance.Of(table.Sky), light.Sky);
            AssertClose(Radiance.Of(table.Bounce), light.Bounce);
            Assert.Equal(Radiance.Of(table.Fog), light.Haze);
            Assert.Equal(table.Exposure, light.Exposure, 9);
            Assert.Equal(1, light.Saturation);
        }
    }

    [Fact]
    public void AStormHidesTheSunAndGreysTheSky()
    {
        var storm = Light(12, HazardWeather.Storm);
        Assert.Equal(0, storm.SunShare);
        Assert.Equal(Radiance.Black, storm.Sun);
        // Grey: next to no colour left in the sky's light, a touch bluer than the sun's white.
        Assert.InRange(storm.Sky.B / storm.Sky.R, 1, 1.15);
        Assert.True(Chroma(storm.Sky) < 0.15 * storm.Sky.Luminance, $"the storm's sky {storm.Sky} is grey");
        AssertClose(storm.Deck, storm.Sky);
    }

    [Fact]
    public void TheDuskierTheWeatherTheLessLightButTheSnowKeepsAGreyDayBright()
    {
        var clear = Lit(12, HazardWeather.Clear);
        var cloud = Lit(12, HazardWeather.Cloud);
        var snow = Lit(12, HazardWeather.Snow);
        var storm = Lit(12, HazardWeather.Storm);
        Assert.True(clear > cloud && cloud > snow && snow > storm, $"clear {clear}, cloud {cloud}, snow {snow}, storm {storm}");
        // The snow and the cloud's base light each other: a storm over snow is a good deal brighter
        // than the light its cloud lets down alone, yet well under a clear day's.
        var through = WeatherSky.Of(HazardWeather.Storm, Facts).Through;
        Assert.InRange(storm / clear, through * 1.5, 0.35);
        Assert.InRange(cloud / clear, 0.5, 1);
    }

    [Fact]
    public void TheEyeOpensToADullDayButNotAtNight()
    {
        var noon = Table.At(12).Exposure;
        var storm = Light(12, HazardWeather.Storm).Exposure;
        Assert.InRange(storm / noon, 1.5, 2.4);
        Assert.True(Light(12, HazardWeather.Snow).Exposure < storm);
        Assert.Equal(Table.At(23).Exposure, Light(23, HazardWeather.Storm).Exposure, 9);
    }

    [Fact]
    public void AtNightTheCloudHidesTheMoon()
    {
        var night = Light(23, HazardWeather.Snow);
        Assert.Equal(0, night.SunShare);
        Assert.True(night.Sky.Luminance < Radiance.Of(Table.At(23).Sky).Luminance + Radiance.Of(Table.At(23).LightColor).Luminance);
    }

    [Fact]
    public void InTheCloudTheFarPeaksFadeIntoGrey()
    {
        var storm = Light(12, HazardWeather.Storm);
        AssertClose(storm.Deck, storm.Haze);
        Assert.True(storm.Extinction > 50 * Light(12, HazardWeather.Clear).Extinction);
        Assert.True(Light(12, HazardWeather.Cloud).Saturation < 1);
    }

    private static double Chroma(Radiance colour) => colour.Brightest - Math.Min(colour.R, Math.Min(colour.G, colour.B));

    private static void AssertClose(Radiance expected, Radiance actual)
    {
        Assert.Equal(expected.R, actual.R, 9);
        Assert.Equal(expected.G, actual.G, 9);
        Assert.Equal(expected.B, actual.B, 9);
    }
}
