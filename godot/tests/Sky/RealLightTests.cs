using System;
using Everest.Core;
using Everest.Core.Climbers;
using Everest.Core.Sky;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Sky;

/// <summary>The day's light by the real sun and the night's by the real Moon (#527).</summary>
public class RealLightTests(ITestOutputHelper output)
{
    private static readonly LightTable Table = LightTable.Parse(Repository.Text("godot/level/light.json"));

    private static readonly DateOnly Start = new(2026, 4, 20);

    private static V3 Way(double[] xyz) => new(xyz[0], xyz[1], xyz[2]);

    [Fact]
    public void TheSunRisesInTheEastNorthEastAndCrossesDueSouth()
    {
        // 05:45: the real sun just up, 77° from north, where the table's rose 46° further round.
        var dawn = RealLight.Of(Table, NightSky.At(Start, 5.75));
        var sun = Way(dawn.LightDirection);
        output.WriteLine($"05:45: the sun {SkyCompass.Height(sun):0.0}° up at {SkyCompass.Bearing(sun):0.0}°");
        Assert.InRange(SkyCompass.Bearing(sun), 72, 82);
        Assert.InRange(SkyCompass.Height(sun), 0, 5);
        Assert.Equal(sun, Way(dawn.Sun));

        var noon = RealLight.Of(Table, NightSky.At(Start, 11.95));
        var high = Way(noon.LightDirection);
        output.WriteLine($"11:57: the sun {SkyCompass.Height(high):0.0}° up at {SkyCompass.Bearing(high):0.0}°");
        Assert.InRange(SkyCompass.Bearing(high), 170, 190);
        Assert.InRange(SkyCompass.Height(high), 73, 74.5);
        // The day's colours are the table's full day's.
        Assert.Equal(Table.At(12).LightColor, noon.LightColor);
        Assert.Equal(Table.At(12).Exposure, noon.Exposure, 9);
    }

    [Fact]
    public void TheColoursAreTheTablesWhereItsSunIsAsHigh()
    {
        foreach (var hour in new[] { 5.2, 5.6, 6.3, 9.0, 15.0, 18.1, 18.6, 19.0 })
        {
            var view = NightSky.At(Start, hour);
            var light = RealLight.Of(Table, view);
            var height = SkyCompass.Height(view.Sun);
            var morning = view.Sun.Dot(SkyCompass.East) >= 0;
            var same = Table.At(RealLight.TableHour(Table, height, morning));
            Assert.Equal(height, RealLight.SunHeight(same), 3);
            Assert.Equal(same.Zenith, light.Zenith);
            Assert.Equal(same.Horizon, light.Horizon);
            Assert.Equal(same.Sky, light.Sky);
        }
    }

    [Fact]
    public void AMoonlessNightHasNoMoonlightAndTheEyesOpen()
    {
        // 03:00 on 20 April: the 3-day Moon set in the evening.
        var night = RealLight.Of(Table, NightSky.At(Start, 3));
        Assert.Equal(0, night.LightColor[0] + night.LightColor[1] + night.LightColor[2]);
        Assert.Equal(Table.At(3).Exposure * RealLight.DarkAdapted, night.Exposure, 9);
    }

    [Fact]
    public void TheFullMoonLightsTheNightFromWhereItIs()
    {
        // 23:30 on 1 May, the full Moon high in the south.
        var view = NightSky.At(new DateOnly(2026, 5, 1), 23.5);
        var night = RealLight.Of(Table, view);
        var moon = Way(night.LightDirection);
        output.WriteLine($"the full Moon {SkyCompass.Height(moon):0.0}° up at {SkyCompass.Bearing(moon):0.0}°, lit {view.Moon.Lit:0.00}, light {night.LightColor[2]:0.000}");
        Assert.True((moon - view.Moon.Way.Normalized()).Length < 1e-9);
        Assert.True(SkyCompass.Height(moon) > 30);
        Assert.InRange(night.LightColor[2] / Table.At(0).LightColor[2], 0.9, 1);
        Assert.InRange(night.Exposure / Table.At(0).Exposure, 1, 1.05);
    }

    [Fact]
    public void TheMoonGivesLessLightThinnerAndLower()
    {
        Assert.Equal(1, RealLight.MoonShare(RealLight.FullMoon, 60), 9);
        var quarter = RealLight.MoonShare(-10.0, 60);
        var crescent = RealLight.MoonShare(-6.5, 60);
        output.WriteLine($"a quarter Moon gives {quarter:0.00} of the full Moon's light, a 3-day crescent {crescent:0.000}");
        Assert.InRange(quarter, 0.2, 0.4);
        Assert.InRange(crescent, 0.02, 0.08);
        Assert.Equal(0, RealLight.MoonShare(RealLight.FullMoon, -1));
        Assert.True(RealLight.MoonShare(RealLight.FullMoon, 2) < RealLight.MoonShare(RealLight.FullMoon, 10));
    }
}
