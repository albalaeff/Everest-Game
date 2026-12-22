using Everest.Content;
using Everest.Core;
using Everest.Core.Camps;
using Everest.Core.Sound;
using Everest.Simulation;
using SeededRandom = Everest.Core.Sound.SeededRandom;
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
    public void ThePlayerClimbingTheBlockDoesNotRingTheNextLadderWhilePembaHoldsTheLine()
    {
        var heard = new FakeListener();
        var ears = new WalkEars(Icefall, heard, 7);
        // Pemba at the top of the block. Seven metres ahead of the player is the first crevasse.
        foreach (var player in new[] { 33.85, 34.5, 35.5, 36.5 })
        {
            ears.Hear(1.0 / 30, player, 3, Eyes(player), Right(player), [], new(Icefall.DistanceAt(36), null, 0));
        }

        var demo = Walk(33.85, 36.5, 3).Steps;
        Assert.Equal(5, demo.Count(step => !step.Own && step.Footing == Footing.Rung));
        Assert.Equal(demo.Count(step => step.Own && step.Footing == Footing.Rung),
            heard.Steps.Count(step => step.Own && step.Footing == Footing.Rung));
        Assert.DoesNotContain(heard.Steps, step => !step.Own);
    }

    [Theory]
    [InlineData("block", 33, 36, 10)]
    [InlineData("first-crevasse", 39.5, 64.5, 5)]
    [InlineData("popcorn-crevasse", 92.5, 124.625, 8)]
    public void ThePlayerCanWaitThroughPembasWholeCrossing(string ladder, double start, double end, int count)
    {
        var heard = new FakeListener();
        var ears = new WalkEars(Icefall, heard, 7);
        var from = Icefall.DistanceAt(start);
        var to = Icefall.DistanceAt(end);
        var player = from - 3;
        void Frame(double distance, string? support) =>
            ears.Hear(1.0 / 30, player, 3, Eyes(player), Right(player), [], new(distance, support, 0.9));

        Frame(from, null);
        for (var distance = from + 0.07; distance < to; distance += 0.07)
        {
            Frame(distance, ladder);
            Frame(distance, ladder);
        }
        Frame(to, null);
        Frame(to + 0.4, null);

        Assert.Equal(count, heard.Steps.Count);
        Assert.All(heard.Steps, step =>
        {
            Assert.Equal((Footing.Rung, false, 0.9, 0.0), (step.Footing, step.Own, step.Pace, step.Sink));
            Assert.InRange(step.Distance, 1, 8);
        });
    }

    [Fact]
    public void ResumingOnALadderAndTurningOnAMarkDoNotReplayTheLanding()
    {
        var heard = new FakeListener();
        var ears = new WalkEars(Icefall, heard, 7);
        void Frame(double distance) =>
            ears.Hear(1.0 / 30, 38, 3, Eyes(38), Right(38), [], new(distance, "first-crevasse", 1));

        var mark = 75 * WalkEars.AcrossStride;
        Frame(mark - 0.1);
        Frame(mark);
        Frame(mark);
        Frame(mark - 0.1);
        var step = Assert.Single(heard.Steps);
        Frame(mark - 2 * WalkEars.AcrossStride);
        Assert.Equal(3, heard.Steps.Count);
        Frame(mark);
        Assert.Equal(5, heard.Steps.Count);
        Assert.Equal(step, heard.Steps[^1]);
        Assert.Equal(heard.Steps[1], heard.Steps[3]);
    }

    [Fact]
    public void NoRungsForMissingSupportAJumpOrTheFirstFrameBack()
    {
        var heard = new FakeListener();
        var ears = new WalkEars(Icefall, heard, 7);
        void Frame(PembaFooting? pemba) => ears.Hear(1.0 / 30, 38, 3, Eyes(38), Right(38), [], pemba);

        Frame(new(40.8, "first-crevasse", 1));
        Frame(null);
        Frame(new(41.8, "first-crevasse", 1));
        Frame(new(42.4, null, 0));
        Frame(new(73, "popcorn-crevasse", 1));
        Assert.Empty(heard.Steps);
    }

    [Fact]
    public void HearsTheFrontPointsKickedIntoTheIceUpAStepWithNoLadder()
    {
        var kicks = Walk(63, 69).Steps.Where(step => step.Own && step.Footing == Footing.Face).ToList();

        // 4.7 m of the popcorn's step of ice, a kick every 0.22 m.
        Assert.InRange(kicks.Count, 19, 23);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    public void PembaKicksInBothDirectionsWhileThePlayerWaits(int hz)
    {
        var live = new FakeListener();
        var climb = new WalkEars(Icefall, live, 7);
        // Four kicks up the Popcorn face, a pause on the last mark and four back down.
        foreach (var mark in new[] { 299, 303, 303, 299 })
        {
            climb.Hear(1.0 / hz, 58, 10, Eyes(58), Right(58), [],
                new PembaFooting(mark * WalkEars.IceStride, null, 0.8, OnIce: true));
        }

        Assert.Equal(8, live.Steps.Count);
        Assert.All(live.Steps, step => Assert.Equal((Footing.Face, false, 0.8), (step.Footing, step.Own, step.Pace)));
        Assert.Equal(live.Steps[0], live.Steps[6]);
    }

    [Fact]
    public void PembasOwnPaceSetsHisSnowStepEvenWhenThePlayerWaits()
    {
        var heard = new FakeListener();
        var climb = new WalkEars(Icefall, heard, 7);
        var boot = new Footfalls.Footfall(0, 0, 0, 0, false, 24);
        var snow = new SnowContact(boot, false, Footing.Snow, 0.02, 0.25);
        climb.Hear(1.0 / 60, 19, 10, Eyes(19), Right(19), [snow], new(24, null, 0.85));
        Assert.Equal(0.85, Assert.Single(heard.Steps).Pace);
    }

    [Fact]
    public void ThePlayersProgressCannotKickForAStationaryOrUnsupportedPemba()
    {
        var live = new FakeListener();
        var climb = new WalkEars(Icefall, live, 7);
        void Hear(double player, PembaFooting? pemba) =>
            climb.Hear(1.0 / 60, player, 10, Eyes(player), Right(player), [], pemba);
        // The isolated walk's seven-metre lead would be crossing the ice here.
        var waiting = new PembaFooting(65.8, null, 0, OnIce: true);
        Hear(58.8, waiting);
        Hear(59.6, waiting);
        Hear(59.8, new PembaFooting(66.2, null, 0));
        Hear(59.8, null);
        Hear(59.8, waiting);
        Assert.Empty(live.Steps);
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
    public void TheWindFollowsTheTurningSkyAndAComingGustSoundsOnce()
    {
        var knowledge = new KnowledgeBase(KnowledgeFiles.All);
        var wind = new IcefallWind(knowledge);
        var gale = knowledge.Number("weather.icefall-gust");
        AirHeard At(double share) => AirHeard.Outside(wind, new SkyTurn(HazardWeather.Clear, HazardWeather.Storm, share), 14, 0, gale, true);
        var clear = At(0);
        var storm = At(1);
        Assert.True(storm.Wind > clear.Wind);
        Assert.Equal((clear.Wind + storm.Wind) / 2, At(0.5).Wind, 9);
        Assert.True(storm.Warmth < clear.Warmth);
        var player = new FakePlayer();
        var blowing = new WindSound(player, SeededRandom.FromSeed(404));
        blowing.Blow(0, storm);
        blowing.Blow(0, storm);
        Assert.Equal([TakeKind.Gust], player.Kinds);
        Assert.True(player.Loops[LoopKind.Storm].Gain > 0);
        Assert.True(player.Loops[LoopKind.Whistle].Gain > 0);
    }

    [Fact]
    public void TheNearestTentOnEitherTeamPansWithTheCameraAndFallsSilentFarAway()
    {
        var site = new CampSite(
            [new TentStand("base-camp", 0, new(-4, 0, 0), 0, true)], null,
            [new FarStand(new(3, 0, 0), 0, 0, false, false)], (_, _) => 0);
        var eye = new Spot(0, 0.8, 0);
        var right = new Spot(1, 0, 0);
        Assert.Equal(new TentHeard(3, 1), CampSounds.Nearest(site, eye, right));
        Assert.Equal(new TentHeard(3, -1), CampSounds.Nearest(site, eye, new(-1, 0, 0)));
        Assert.Equal(new TentHeard(2, -1), CampSounds.Nearest(site, new(-2, 0.8, 0), right));
        Assert.Null(CampSounds.Nearest(site, new(0, 0.8, 60), right));
    }

    [Fact]
    public void TheWalkPassesOnTentAndBodyStateAndStopsBreathsWhenAsleepOrDead()
    {
        var heard = new FakeListener();
        var ears = new WalkEars(Icefall, heard, 7);
        var camp = new AirHeard(0.7, 0, 1, true, null, 0.3, false);
        var body = new BreathState(5500, Tiredness.Exhausted, true, true, false);
        void Listen(AirHeard air, BreathState state)
        {
            for (var frame = 0; frame < 60; frame++)
                ears.Hear(1.0 / 60, 10, 10, Eyes(10), Right(10), air: air, body: state);
        }
        Listen(camp, body);
        Assert.Equal(camp, heard.Airs[^1].Air);
        var breath = Assert.Single(heard.Breaths);
        Assert.True(breath.Masked && breath.Hard > 0.9);
        Listen(camp with { Asleep = true, Stove = false }, body);
        Listen(camp, body with { Dead = true });
        Assert.Single(heard.Breaths);
    }

    [Fact]
    public void ReadsTheAltimeterAsThePhysicsDoes()
    {
        Assert.Equal(WalkEars.BaseCampAltitude, WalkEars.Altitude(Icefall.At(0)), 6);
        // The route's line runs to Camp 1 (#451).
        Assert.Equal(WalkEars.CampOneAltitude, WalkEars.Altitude(Icefall.At(Icefall.Length)), 6);
    }
}
