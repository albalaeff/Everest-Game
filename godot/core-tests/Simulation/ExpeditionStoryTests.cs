using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>Two friends on the slope, one of them careless.</summary>
public class ExpeditionStoryTests
{
    private const double FrameSeconds = 1.0 / 60;
    /// <summary>The test's own ratio of mountain time to play, not the game's (<c>time.compression</c>).</summary>
    private const double Compression = 10;

    [Fact]
    public void MovesInRealTimePunishesTheMissedClipAndReplaysTheSameInTheDebrief()
    {
        // The game's loop: each frame turns real time into steps, and sends what was pressed.
        var scenario = TestSlope.Scenario(2026, ["anna", "boris"])
            .With(MountainClock.RuleName, MountainClock.StartState(new ClockStart("2026-04-20", "04:00")));
        var slope = new TestSlope();
        var clock = new MountainClock(Compression);
        var expedition = Expedition.Start(scenario, [clock, slope]);
        var pacer = new StepPacer(100);
        IReadOnlyList<GameAction> pressed =
        [
            new Clip("anna", Cowstail.First),
            new Walk("anna", Direction.Up),
            new Walk("boris", Direction.Up),
        ];

        while (!slope.EveryoneDone)
        {
            var due = pacer.Due(FrameSeconds);
            for (var done = 0; done < due; done += 1)
            {
                expedition.Advance(pressed);
                pressed = [];
            }
        }

        // Anna stayed on the rope: her slips cost nothing, and she reached the top.
        Assert.NotEmpty(slope.Climber("anna").Slips);
        Assert.False(slope.Climber("anna").Fallen);
        Assert.Equal(100, slope.Climber("anna").Metres);

        // Boris skipped the clip, and his first slip was his last.
        Assert.True(slope.Climber("boris").Fallen);
        Assert.Single(slope.Climber("boris").Slips);

        // It took as long as the walk: 100 metres at a metre a second, in real time.
        Assert.True(expedition.Seconds >= 100);
        Assert.True(expedition.Step >= 100 * SimulationClock.StepsPerSecond);

        // On the mountain, ten times as long went by, from the scenario's four in the morning.
        Assert.Equal(expedition.Seconds * Compression, clock.Elapsed);
        Assert.Equal(4 * 3600 + clock.Elapsed, clock.TimeOfDay);

        // The debrief plays it again from the save, with no screen, and sees the same climb.
        var save = expedition.Save();
        var again = new TestSlope();
        var debrief = Expedition.Start(save.Scenario, [new MountainClock(Compression), again]);
        new HeadlessRunner(debrief, new ActionLog(save.Actions)).Play(save.Step);
        Expect.SameJson(slope.Climber("boris"), again.Climber("boris"));
        Expect.SameJson(save, debrief.Save());

        // The next expedition has a new seed: the same keys pressed, and another climb.
        var next = new TestSlope();
        var nextExpedition = Expedition.Start(TestSlope.Scenario(2027, ["anna", "boris"]), [next]);
        new HeadlessRunner(nextExpedition, new ActionLog(save.Actions)).Play(save.Step);
        Assert.NotEqual(slope.Climber("anna").Slips, next.Climber("anna").Slips);
    }
}
