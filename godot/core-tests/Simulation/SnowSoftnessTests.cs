using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>How soft the snow is (#357), as <c>snow-softness.test.ts</c> says.</summary>
public class SnowSoftnessTests
{
    /// <summary>The ice warms from 06:00, warmest at 14:00, cold again from 20:00; half the sun gets
    /// through cloud, and none through falling snow.</summary>
    private static readonly DayWarmth Warmth = new(new WarmthHours(From: 6, Peak: 14, Until: 20), new SunShares(Cloud: 0.5, Snow: 0));

    /// <summary>How soft the snow is at <paramref name="time"/>, the sky turned
    /// <paramref name="share"/> of the way from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private static double Softness(string time, HazardWeather from, HazardWeather? to = null, double share = 1)
    {
        var clock = new MountainClock(72);
        clock.Load(MountainClock.StartState(new ClockStart("2026-04-20", time)));
        return new SnowSoftness(Warmth, clock, new Turning(new SkyTurn(from, to ?? from, share))).Now;
    }

    [Fact]
    public void IsFrozenHardInTheNightAndSoftensWithTheDaysWarmthToItsSoftest()
    {
        Assert.Equal(0, Softness("03:00", HazardWeather.Clear));
        Expect.Close(0.5, Softness("10:00", HazardWeather.Clear), 12);
        Assert.Equal(1, Softness("14:00", HazardWeather.Clear));
        Assert.Equal(0, Softness("21:00", HazardWeather.Clear));
    }

    [Fact]
    public void SoftensLessUnderCloudAsLessOfTheSunsWarmthGetsThrough()
    {
        Expect.Close(0.5, Softness("14:00", HazardWeather.Cloud), 12);
        Assert.Equal(1, Softness("14:00", HazardWeather.Wind));
    }

    [Fact]
    public void IsAtItsSoftestWhileSnowFallsInTheNightToo()
    {
        Assert.Equal(1, Softness("03:00", HazardWeather.Snow));
        Assert.Equal(1, Softness("03:00", HazardWeather.Storm));
    }

    [Fact]
    public void GoesFromOneWeathersToTheNextAsTheSkyTurns()
    {
        Expect.Close(0.5, Softness("03:00", HazardWeather.Clear, HazardWeather.Snow, 0.5), 12);
        Expect.Close(0.25 * 0.75 + 0.5 * 0.25, Softness("10:00", HazardWeather.Cloud, HazardWeather.Clear, 0.25), 12);
    }

    /// <summary>A sky that stays turned as a test sets it.</summary>
    private sealed record Turning(SkyTurn Turn) : ITurningSky;
}
