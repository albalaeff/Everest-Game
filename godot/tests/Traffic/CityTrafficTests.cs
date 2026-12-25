using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Traffic;
using Everest.Kathmandu;
using Xunit;

namespace Everest.Tests.Traffic;

/// <summary>What has to hold at any hour, checked over minutes of the whole city's traffic.</summary>
public abstract class CityTrafficTests(TrafficRun run)
{
    [Theory]
    [InlineData("touches")]
    [InlineData("into somebody")]
    [InlineData("into an animal")]
    [InlineData("into something")]
    [InlineData("an animal in something")]
    [InlineData("off the road")]
    [InlineData("a car in a lane")]
    [InlineData("in sight")]
    [InlineData("jumps")]
    [InlineData("one square for two")]
    [InlineData("against the police")]
    [InlineData("past his palm")]
    [InlineData("an arm out of joint")]
    [InlineData("not a number")]
    public void NeverHappens(string fault) => Assert.True(run.Count(fault) == 0, run.Tell(fault));

    [Fact]
    public void KeepsLeft() => Assert.InRange(run.WrongSide / (double)run.Samples, 0, .004);

    [Fact]
    public void NobodyIsStuckForGood()
    {
        Assert.InRange(run.LongestWait, 0, 240);
        // And the junctions go on letting people through.
        Assert.True(run.Entered > run.City.Vehicles.Count(v => v.Active) * run.Minutes, $"{run.Entered} went through junctions");
    }

    [Fact]
    public void LeftTurnsAreMadeOnTheMove() => Assert.True(run.LeftTurns > 20 && run.LeftOnTheMove > run.LeftTurns * .45, $"{run.LeftOnTheMove} of {run.LeftTurns}");

    /// <summary>What the player hears from one corner: often by day, seldom at night, and no driver leans on it.</summary>
    [Fact]
    public void HornsAreShortWordsNotAChorus()
    {
        float heard = run.Horns.Values.Sum() / run.Minutes;
        string all = $"{heard:F1} a minute from about {run.Near:F0} vehicles: {string.Join(", ", run.Horns)}";
        if (run.City.Vehicles.Count(v => v.Active) > 200) Assert.True(heard is > 4 and < 24 && heard < run.Near, all);
        else Assert.True(heard < 5, all);
    }
}

public sealed class MorningTraffic(Morning run) : CityTrafficTests(run), IClassFixture<Morning>
{
    [Fact]
    public void MovesInWavesAndQueues()
    {
        Assert.InRange(run.Speed / run.Samples, 2.8, 6);
        Assert.True(run.Standing.Values.Sum() > run.Samples * .12, "nobody waits in the rush");
    }

    [Fact]
    public void BikesGetToTheFrontOfTheQueue()
    {
        Assert.True(run.First > 100, $"{run.First} queues");
        Assert.True(run.BikesFirst / (double)run.First > run.BikesQueued / (double)run.Queued + .05, $"first {run.BikesFirst} of {run.First}, in the queue {run.BikesQueued} of {run.Queued}");
    }
}

public sealed class EveningTraffic(Evening run) : CityTrafficTests(run), IClassFixture<Evening>;

public sealed class NightTraffic(Night run) : CityTrafficTests(run), IClassFixture<Night>
{
    [Fact]
    public void NightIsQuiet()
    {
        Assert.InRange(run.City.Vehicles.Count(v => v.Active), 40, 130);
        Assert.DoesNotContain(run.City.Vehicles, v => v is { Active: true, Machine.Service: true } && System.Numerics.Vector2.Distance(v.Front, run.Viewer) > CityTraffic.Unseen);
    }
}
