using Everest.Core;
using Everest.Core.Sound;
using Xunit;

namespace Everest.Tests.Sound;

public class BreathingTests
{
    [Fact]
    public void BreathesFasterOnTheMoveHigherUpAndMoreTiredNeverFasterThanAGasp()
    {
        var rest = Breathing.Period(5364, Tiredness.Fresh, false);
        var walking = Breathing.Period(5364, Tiredness.Fresh, true);

        Assert.Equal(4 * (1 - 0.12 * 0.364), rest, 9);
        Assert.Equal(rest * 0.6, walking, 9);
        Assert.True(Breathing.Period(7000, Tiredness.Fresh, true) < walking);
        Assert.True(Breathing.Period(5364, Tiredness.Exhausted, true) < walking);
        Assert.Equal(Breathing.FastestSeconds, Breathing.Period(8848, Tiredness.Exhausted, true));
    }

    [Fact]
    public void BreathesOutAtTheMiddleOfEachBreathAndInAtItsEnd()
    {
        var breathing = new Breathing();
        var heard = new List<BreathHeard>();
        for (var frame = 0; frame < 60 * 10; frame++)
        {
            heard.AddRange(breathing.Breathe(1.0 / 60, 5364, Tiredness.Fresh, true, false));
        }

        // A breath every 2.3 s walking at Base Camp: four in ten seconds, each out before in.
        Assert.Equal(8, heard.Count);
        for (var index = 0; index < heard.Count; index++)
        {
            Assert.Equal(index % 2 == 0, heard[index].Out);
        }
        Assert.All(heard, breath => Assert.Equal((4 - Breathing.Period(5364, Tiredness.Fresh, true)) / 2.8, breath.Hard, 9));
    }
}

public class ClearDayTests
{
    [Fact]
    public void WarmsTheIceFromSixWarmestAtTwoAndOverByEight()
    {
        Assert.Equal(0, ClearDay.Warmth(4));
        Assert.Equal(0.5, ClearDay.Warmth(10), 9);
        Assert.Equal(1, ClearDay.Warmth(14), 9);
        Assert.Equal(0.5, ClearDay.Warmth(17), 9);
        Assert.Equal(0, ClearDay.Warmth(21));
    }

    [Fact]
    public void SinksABootIntoTheTrailFromACentimetreFrozenToFiveAtItsSoftest()
    {
        Assert.Equal(0.01, ClearDay.TrailSink(0), 9);
        Assert.Equal(0.03, ClearDay.TrailSink(ClearDay.Softness(10)), 9);
        Assert.Equal(0.05, ClearDay.TrailSink(1), 9);
    }

    [Fact]
    public void GustsGentlyRoundAClearDaysBreeze()
    {
        var gusts = Enumerable.Range(0, 600).Select(second => ClearDay.Gust(second * 0.5)).ToList();
        Assert.All(gusts, gust => Assert.InRange(gust, 0.04, 0.2));
        Assert.True(gusts.Max() - gusts.Min() > 0.1);
    }
}

public class WalkEarsTests
{
    private static readonly Route Icefall = Route.Parse(File.ReadAllText(Path.Combine(Here.Folder(), "..", "..", "level", "route.json")));

    /// <summary>Walks the player from <paramref name="from"/> to <paramref name="to"/> metres along
    /// the line at the test's pace, 60 frames a second, at <paramref name="hour"/>, the eyes over
    /// the line looking along it: what they heard.</summary>
    private static FakeListener Walk(double from, double to, double hour = 10, double pace = 1.1)
    {
        var heard = new FakeListener();
        var ears = new WalkEars(Icefall, heard, 7);
        var seconds = 1.0 / 60;
        var distance = from;
        ears.Hear(seconds, distance, hour, Eyes(distance), Right(distance));
        while (Math.Abs(to - distance) > 1e-9)
        {
            distance += Math.Clamp(to - distance, -pace * seconds, pace * seconds);
            ears.Hear(seconds, distance, hour, Eyes(distance), Right(distance));
        }
        return heard;
    }

    private static Spot Eyes(double distance)
    {
        var at = Icefall.At(distance);
        return new Spot(at.X, at.Y + 1.62, at.Z);
    }

    private static Spot Right(double distance)
    {
        var heading = Icefall.At(distance).Heading;
        return new Spot(Math.Cos(heading), 0, -Math.Sin(heading));
    }

    [Fact]
    public void HearsThePlayersBootsUnderThemEitherSideOnTheMoraineStones()
    {
        var steps = Walk(2, 12).Steps.Where(step => step.Own).ToList();

        // A step every 0.62 m, where the test presses its prints.
        Assert.InRange(steps.Count, 15, 17);
        Assert.All(steps, step => Assert.Equal(Footing.Rock, step.Footing));
        Assert.All(steps, step => Assert.Equal(0, step.Sink));
        for (var index = 1; index < steps.Count; index++)
        {
            Assert.Equal(-steps[index - 1].Pan, steps[index].Pan);
            Assert.Equal(WalkEars.OwnFeet, Math.Abs(steps[index].Pan));
        }
        Assert.All(steps.Skip(2), step => Assert.True(step.Pace > 0.9));
    }

    [Fact]
    public void HearsPembasBootsAheadOnTheLine()
    {
        // Over the moraine, the line nearly straight: Pemba's boots 7 m ahead of the player's eyes.
        var pemba = Walk(2, 12).Steps.Where(step => !step.Own).ToList();

        Assert.InRange(pemba.Count, 14, 16);
        Assert.All(pemba, step => Assert.InRange(step.Distance, 6.5, 7.5));
        Assert.All(pemba, step => Assert.InRange(step.Pan, -0.2, 0.2));
    }

    [Fact]
    public void HearsTheSnowAsSoftAsTheHourHasIt()
    {
        var night = Walk(22, 30, hour: 4).Steps.Where(step => step.Own).ToList();
        var noon = Walk(22, 30, hour: 14).Steps.Where(step => step.Own).ToList();

        Assert.All(night, step => Assert.Equal((Footing.Snow, 0.0, 0.01), (step.Footing, step.Softness, Math.Round(step.Sink, 9))));
        Assert.All(noon, step => Assert.Equal((Footing.Snow, 1.0, 0.05), (step.Footing, step.Softness, Math.Round(step.Sink, 9))));
    }

    [Fact]
    public void HearsTheRungsUpAWallOneAtATimeAndAcrossACrevasseEveryOther()
    {
        // The short wall's ladder, 2.75 m up; the first crevasse's, 3 m across.
        var up = Walk(34, 37.2).Steps.Where(step => step.Own && step.Footing == Footing.Rung).ToList();
        var across = Walk(40.4, 43.6).Steps.Where(step => step.Own && step.Footing == Footing.Rung).ToList();

        Assert.InRange(up.Count, 9, 11);
        Assert.InRange(across.Count, 5, 6);
    }

    [Fact]
    public void HearsTheFrontPointsKickedIntoTheIceUpAStepWithNoLadder()
    {
        var kicks = Walk(63, 69).Steps.Where(step => step.Own && step.Footing == Footing.Face).ToList();

        // 4.7 m of the popcorn's step of ice, a kick every 0.22 m.
        Assert.InRange(kicks.Count, 19, 23);
    }

    [Fact]
    public void HearsTheCramponsOnTheRoutesBareIce()
    {
        var steps = Walk(52, 60).Steps.Where(step => step.Own).ToList();

        Assert.All(steps, step => Assert.Equal(Footing.Ice, step.Footing));
    }

    [Fact]
    public void HearsNoStepsStandingStillOrForAJumpAndStepsWalkingBack()
    {
        var heard = new FakeListener();
        var ears = new WalkEars(Icefall, heard, 7);
        for (var frame = 0; frame < 120; frame++)
        {
            ears.Hear(1.0 / 60, 10, 10, Eyes(10), Right(10));
        }
        ears.Hear(1.0 / 60, 60, 10, Eyes(60), Right(60));
        Assert.Empty(heard.Steps);

        var back = Walk(30, 25).Steps.Where(step => step.Own).ToList();
        Assert.InRange(back.Count, 7, 9);
    }

    [Fact]
    public void BreathesFasterWalkingThanStanding()
    {
        var walking = Walk(20, 42).Breaths.Count;
        var heard = new FakeListener();
        var ears = new WalkEars(Icefall, heard, 7);
        for (var frame = 0; frame < 20 * 60; frame++)
        {
            ears.Hear(1.0 / 60, 20, 10, Eyes(20), Right(20));
        }

        Assert.True(walking > heard.Breaths.Count * 1.4);
    }

    [Fact]
    public void HearsTheAirOfAClearDayEachFrame()
    {
        var airs = Walk(10, 11, hour: 17).Airs;

        Assert.Equal(56, airs.Count);
        Assert.All(airs, air => Assert.Equal(0.5, air.Air.Warmth, 9));
        Assert.All(airs, air => Assert.Equal((0.0, 0.0, false, false), (air.Air.Blowing, air.Air.Inside, air.Air.Stove, air.Air.Asleep)));
        Assert.Equal(ClearDay.Gust(56 / 60.0), airs[^1].Air.Wind, 9);
    }

    [Fact]
    public void ReadsTheAltimeterAsThePhysicsDoes()
    {
        Assert.Equal(WalkEars.BaseCampAltitude, WalkEars.Altitude(Icefall.At(0)), 6);
        // The route's line runs to Camp 1 (#451).
        Assert.Equal(WalkEars.CampOneAltitude, WalkEars.Altitude(Icefall.At(Icefall.Length)), 6);
    }
}
