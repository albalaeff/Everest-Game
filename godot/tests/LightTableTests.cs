using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class LightTableTests
{
    private static LightTable.Hour Hour(double time, double sunUp, double exposure) => new(
        time,
        Sun: [0, sunUp, -1],
        LightDirection: [0, 1, 0],
        LightColor: [exposure, exposure, exposure],
        Sky: [0, 0, 0],
        Bounce: [0, 0, 0],
        Zenith: [0, 0, 0],
        Horizon: [0, 0, 0],
        Fog: [0, 0, 0],
        FogDensity: 0,
        Exposure: exposure,
        Stars: 0,
        Disc: 1);

    private static readonly LightTable Table = new([Hour(0, -1, 2), Hour(12, 1, 1), Hour(24, -1, 2)]);

    [Fact]
    public void AnHourBetweenTwoIsMixedFromThem()
    {
        var morning = Table.At(6);
        Assert.Equal(1.5, morning.Exposure, 9);
        Assert.Equal(1.5, morning.LightColor[0], 9);
    }

    [Fact]
    public void TheSunStaysADirectionAsItMoves()
    {
        var sun = Table.At(6).Sun;
        Assert.Equal(1, Math.Sqrt(sun.Sum(value => value * value)), 9);
        Assert.Equal(0, sun[1], 9);
    }

    [Fact]
    public void TheClockGoesRoundEveryDay()
    {
        Assert.Equal(Table.At(6).Exposure, Table.At(30).Exposure, 9);
        Assert.Equal(Table.At(18).Exposure, Table.At(-6).Exposure, 9);
    }

    [Fact]
    public void TheClockIsReadInHoursAndMinutes()
    {
        Assert.Equal(10.5, LightTable.ParseTime("10:30"), 9);
        Assert.Equal(8.25, LightTable.ParseTime("8.25"), 9);
    }

    [Fact]
    public void ItIsReadFromTheExportedHours()
    {
        static string Row(double hour) => $$"""
            {"hour": {{hour}}, "sun": [0, 1, 0], "lightDir": [0, 1, 0], "lightColor": [1, 1, 1], "sky": [0.1, 0.1, 0.2],
             "bounce": [0, 0, 0], "zenith": [0, 0, 1], "horizon": [0, 1, 1], "fog": [0, 0, 0], "fogDensity": 0.0001,
             "exposure": {{1 + hour}}, "stars": 0, "disc": 1}
            """;
        var table = LightTable.Parse($$"""{"hours": [{{Row(0)}}, {{Row(1)}}]}""");
        Assert.Equal(1.5, table.At(0.5).Exposure, 9);
        Assert.Equal(1, table.At(0.5).Horizon[1], 9);
    }
}
