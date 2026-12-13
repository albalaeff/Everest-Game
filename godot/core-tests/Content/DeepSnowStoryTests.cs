using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>What <c>deep-snow.story.test.ts</c>'s stories share: the player alone with Pemba on the
/// Icefall, at an hour and in a weather.</summary>
internal static class DeepSnow
{
    /// <summary>On the snow of the approach to the first ladder, past the moraine's stones.</summary>
    public const double Approach = 22;

    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    /// <summary>The player alone with Pemba on the Icefall, set off at <paramref name="time"/> in a
    /// weather held all day, standing on the approach's snow, <paramref name="side"/> metres to the right
    /// of the trail's middle.</summary>
    public static (ExpeditionRules Rules, Expedition Expedition) Standing(string time, ClimbWeather weather, double side = 0)
    {
        var mountain = new Mountain(Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(1, null, null, false, null, true, weather);
        var date = scenario.Start[MountainClock.RuleName].GetProperty("date").GetString() ?? "";
        var start = scenario.With(MountainClock.RuleName, MountainClock.StartState(new ClockStart(date, time)));
        var expedition = Expedition.Start(start, rules.All);
        rules.Physics.Stand(Section.Player, Approach, false);
        if (side != 0)
        {
            expedition.Advance([new Across(Section.Player, 1, side)]);
            for (var step = 1; step < 4 * side * SimulationClock.StepsPerSecond; step += 1)
            {
                expedition.Advance();
            }
        }
        return (rules, expedition);
    }

    /// <summary>How far up the ground the player walks in a second of play, <paramref name="side"/>
    /// metres off the trail's middle, at <paramref name="time"/> in <paramref name="weather"/>.</summary>
    public static double Walked(string time, ClimbWeather weather, double side)
    {
        var (rules, expedition) = Standing(time, weather, side);
        var from = rules.Physics.Along(Section.Player);
        expedition.Advance([new Walk(Section.Player, Direction.Right)]);
        for (var step = 1; step < SimulationClock.StepsPerSecond; step += 1)
        {
            expedition.Advance();
        }
        return rules.Physics.Along(Section.Player) - from;
    }
}

/// <summary>
/// Deep snow on the Icefall (#357), as <c>deep-snow.story.test.ts</c> says: the Icefall is climbed in
/// the night, when the snow is frozen hard, and by the afternoon the sun has softened it, as it has the
/// seracs; new snow falling is soft at once. Down the trail's packed middle the walk keeps its pace, the
/// route's hours are fitted to it; off the trail a boot sinks deeper, and the softer the snow the slower
/// the walk.
/// </summary>
public class DeepSnowOnTheIcefallTests
{
    [Fact]
    public void IsFrozenHardAtTheHourTheClimbsSetOffSoftByTheAfternoonAndInFallingSnow()
    {
        static double Softness(string time, ClimbWeather weather) =>
            DeepSnow.Standing(time, weather).Rules.Physics.Snowpack.Softness;

        Assert.Equal(0, Softness("03:00", ClimbWeather.Clear));
        Assert.Equal(1, Softness("14:00", ClimbWeather.Clear));
        Assert.True(Softness("14:00", ClimbWeather.Cloud) > 0);
        Assert.True(Softness("14:00", ClimbWeather.Cloud) < 1);
        Assert.Equal(1, Softness("03:00", ClimbWeather.Snow));
    }

    [Fact]
    public void TakesABootInDeeperOffTheTrailThanOnItAndDeeperInTheAfternoon()
    {
        static double Sink(string time, double side) =>
            DeepSnow.Standing(time, ClimbWeather.Clear).Rules.Physics.Snowpack.Sink(DeepSnow.Approach, side);

        Expect.Close(0.01, Sink("03:00", 0), 6);
        Expect.Close(0.03, Sink("03:00", 3), 6);
        Expect.Close(0.05, Sink("14:00", 0), 6);
        Expect.Close(0.2, Sink("14:00", 3), 6);
        Assert.Equal(0, DeepSnow.Standing("14:00", ClimbWeather.Clear).Rules.Physics.Snowpack.Sink(10, 3));
    }

    [Fact]
    public void WalksAQuarterSlowerOffTheTrailInTheAfternoonsSoftSnowAndHardlySlowerAtNight()
    {
        var trail = DeepSnow.Walked("03:00", ClimbWeather.Clear, 0);
        var afternoon = DeepSnow.Walked("14:00", ClimbWeather.Clear, 3) / trail;
        var night = DeepSnow.Walked("03:00", ClimbWeather.Clear, 3) / trail;

        // The trail's own pace is the same at either hour.
        Assert.Equal(trail, DeepSnow.Walked("14:00", ClimbWeather.Clear, 0));
        Assert.True(afternoon > 0.72);
        Assert.True(afternoon < 0.8);
        Assert.True(night > 0.92);
        Assert.True(night < 0.97);
    }
}
