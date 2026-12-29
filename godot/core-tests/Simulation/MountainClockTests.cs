using System.Text.Json;
using Everest.Simulation;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>What the clock's tests share: the test's own ratio, not the game's, which is the
/// knowledge base's <c>time.compression</c>.</summary>
internal static class Clocks
{
    public const double Compression = 10;
    public const double Hour = 3600;
    public static readonly ClockStart Start = new("2026-04-20", "04:00");

    public static MountainClock A(ClockStart? start = null, double compression = Compression)
    {
        var clock = new MountainClock(compression);
        clock.Load(MountainClock.StartState(start ?? Start));
        return clock;
    }

    public static void Tick(MountainClock clock, double steps)
    {
        for (var step = 0; step < steps; step += 1)
        {
            clock.Advance();
        }
    }

    /// <summary>Steps of play that <paramref name="seconds"/> of play take.</summary>
    public static double StepsOfPlay(double seconds) => seconds * SimulationClock.StepsPerSecond;

    public static Scenario Scenario(double seed, ClockStart? start = null) =>
        new(seed, [], new Dictionary<string, JsonElement> { [MountainClock.RuleName] = MountainClock.StartState(start ?? Start) });
}

public class MountainClockTests
{
    [Fact]
    public void StartsAtTheScenariosDateAndTimeWithNothingPlayedAndNothingSkipped()
    {
        var clock = Clocks.A();

        Assert.Equal(Clocks.Start, clock.Start);
        Assert.Equal(0, clock.Day);
        Assert.Equal(4 * Clocks.Hour, clock.TimeOfDay);
        Assert.Equal(0, clock.Elapsed);
    }

    [Fact]
    public void RunsAsManyTimesFasterThanPlayAsItIsToldAMountainHourInSixMinutesAtTen()
    {
        var clock = Clocks.A();

        Clocks.Tick(clock, SimulationClock.StepsPerSecond);
        Assert.Equal(Clocks.Compression, clock.Elapsed);

        Clocks.Tick(clock, Clocks.StepsOfPlay(6 * 60) - SimulationClock.StepsPerSecond);
        Assert.Equal(Clocks.Hour, clock.Elapsed);
        Assert.Equal(5 * Clocks.Hour, clock.TimeOfDay);
    }

    [Fact]
    public void IsRealTimeAtARatioOfOne()
    {
        var clock = Clocks.A(Clocks.Start, 1);

        Clocks.Tick(clock, Clocks.StepsOfPlay(90));

        Assert.Equal(90, clock.Elapsed);
    }

    [Fact]
    public void SaysHowMuchOfTheMountainsTimeAStepTakesForTheRulesThatRunByIt()
    {
        Assert.Equal(Clocks.Compression / SimulationClock.StepsPerSecond, Clocks.A().SecondsAStep);
        Assert.Equal(SimulationClock.StepSeconds, Clocks.A(Clocks.Start, 1).SecondsAStep);
    }

    [Fact]
    public void DoesNotDriftOverAWholeExpeditionItCountsStepsAndDoesNotAddUpFractions()
    {
        var tenHours = 10 * Clocks.Hour;
        var clock = new MountainClock(Clocks.Compression);

        clock.Load(JsonState.Parse($$"""{"date":"2026-04-20","time":"04:00","steps":{{Clocks.StepsOfPlay(tenHours)}},"skipped":0}"""));

        Assert.Equal(tenHours * Clocks.Compression, clock.Elapsed);
    }

    [Fact]
    public void GoesPastMidnightIntoTheNextDay()
    {
        var clock = Clocks.A(new ClockStart("2026-05-19", "22:00"));

        Clocks.Tick(clock, Clocks.StepsOfPlay(3 * Clocks.Hour / Clocks.Compression));

        Assert.Equal(1, clock.Day);
        Assert.Equal(1 * Clocks.Hour, clock.TimeOfDay);
        Assert.Equal("2026-05-19", clock.Start.Date);
    }

    [Fact]
    public void SkipsWhatCampSkipsANightOrARestDayAndGoesOnFromThere()
    {
        var clock = Clocks.A();

        Clocks.Tick(clock, Clocks.StepsOfPlay(60));
        clock.Skip(20 * Clocks.Hour);
        Clocks.Tick(clock, Clocks.StepsOfPlay(60));

        // Four in the morning, a minute of play at 10, 20 hours skipped and another minute: 00:20.
        Assert.Equal(20 * Clocks.Hour + 2 * 60 * Clocks.Compression, clock.Elapsed);
        Assert.Equal(1, clock.Day);
        Assert.Equal(2 * 60 * Clocks.Compression, clock.TimeOfDay);
    }

    [Fact]
    public void NeverRunsBack()
    {
        var clock = Clocks.A();

        Assert.Throws<ArgumentException>(() => clock.Skip(-1));
        Assert.Throws<ArgumentException>(() => new MountainClock(0));
        Assert.Throws<ArgumentException>(() => new MountainClock(-12));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    public void RefusesToRestoreNegativeClockProgress(int steps, double skipped)
    {
        var clock = Clocks.A();
        clock.Advance();
        clock.Skip(Clocks.Hour);
        var before = clock.Save();
        var invalid = JsonState.From(new { Date = "0001-01-01", Time = "00:00", Steps = steps, Skipped = skipped });

        Assert.Throws<ArgumentException>(() => clock.Load(invalid));
        Expect.SameJson(before, clock.Save());
    }

    [Theory]
    [InlineData("four")] // a time in words
    [InlineData("4:00")] // a time without its leading nought
    [InlineData("24:00")] // an hour past the day
    [InlineData("04:60")] // a minute past the hour
    [InlineData("04:00\n")] // a line's end after it
    [InlineData("٠٤:٠٠")] // digits of another script
    public void RefusesATimeThatIsNotOne(string time)
    {
        Assert.Throws<ArgumentException>(() => Clocks.A(new ClockStart("2026-04-20", time)));
    }

    [Theory]
    [InlineData("20 April 2026")]
    [InlineData("2026-04-20\n")]
    [InlineData("2026-4-20")]
    [InlineData("٢٠٢٦-٠٤-٢٠")]
    [InlineData("0000-01-01")]
    [InlineData("2026-02-29")]
    [InlineData("2026-04-31")]
    [InlineData("2100-02-29")]
    public void RefusesAStartDateThatIsNotOne(string date)
    {
        Assert.Throws<ArgumentException>(() => Clocks.A(new ClockStart(date, "04:00")));
    }

    [Theory]
    [InlineData("2000-02-29")]
    [InlineData("2028-02-29")]
    public void KeepsAValidLeapDay(string date)
    {
        var clock = Clocks.A(new ClockStart(date, "04:00"));

        Assert.Equal(date, clock.Start.Date);
    }

    [Fact]
    public void WritesATimeOfDayAsHhMmTheFormAStartTakesIntoTheNextDayToo()
    {
        Assert.Equal("03:00", MountainClock.Text(3 * Clocks.Hour));
        Assert.Equal("07:50", MountainClock.Text(7 * Clocks.Hour + 50 * 60 + 59));
        Assert.Equal("01:00", MountainClock.Text(25 * Clocks.Hour));
        Clocks.A(new ClockStart("2026-04-20", MountainClock.Text(3.5 * Clocks.Hour)));
    }
}

public class MountainClockAsARuleOfTheExpeditionTests
{
    private static ExpeditionSave Played(int steps, int? skipAt = null)
    {
        var clock = new MountainClock(Clocks.Compression);
        var expedition = Expedition.Start(Clocks.Scenario(1), [clock]);
        for (var step = 0; step < steps; step += 1)
        {
            if (step == skipAt)
            {
                clock.Skip(8 * Clocks.Hour);
            }
            expedition.Advance();
        }
        return expedition.Save();
    }

    [Fact]
    public void StartsFromTheScenariosStartStateWhichHasTheFormOfItsSave()
    {
        var start = Clocks.Scenario(1).Start[MountainClock.RuleName];

        Expect.SameJson(start, Played(0).Rules[MountainClock.RuleName]);
        Assert.Equal("""{"date":"2026-04-20","time":"04:00","steps":0,"skipped":0}""", start.GetRawText());
    }

    [Fact]
    public void KeepsTheMountainsTimeWithTheExpeditionsSteps()
    {
        var clock = new MountainClock(Clocks.Compression);
        var expedition = Expedition.Start(Clocks.Scenario(1), [clock]);

        for (var step = 0; step < Clocks.StepsOfPlay(30); step += 1)
        {
            expedition.Advance();
        }

        Assert.Equal(30, expedition.Seconds);
        Assert.Equal(30 * Clocks.Compression, clock.Elapsed);
    }

    [Fact]
    public void GoesOnFromASaveThroughJsonAsIfItHadNeverStoppedTheSkipsIncluded()
    {
        var whole = Played(3000, 1000);

        var halfway = JsonSerializer.Deserialize<ExpeditionSave>(JsonState.Text(Played(1500, 1000)), JsonState.Options)!;
        var clock = new MountainClock(Clocks.Compression);
        var resumed = Expedition.Resume(halfway, [clock]);
        for (var step = 0; step < 1500; step += 1)
        {
            resumed.Advance();
        }

        Expect.SameJson(whole, resumed.Save());
        Assert.Equal(8 * Clocks.Hour + 3000 * Clocks.Compression / SimulationClock.StepsPerSecond, clock.Elapsed);
    }

    [Fact]
    public void CountsWhatWasPlayedApartFromWhatCampSkipped()
    {
        var clock = new MountainClock(60);
        clock.Load(MountainClock.StartState(new ClockStart("2026-05-01", "21:00")));

        clock.Advance();
        clock.Skip(5 * 3600);
        clock.Advance();

        Assert.Equal(6, clock.Played);
        Assert.Equal(5 * 3600 + 6, clock.Elapsed);
    }
}
