using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

public class StepPacerTests
{
    private const int CatchUp = 100;

    private static int StepsOver(double seconds, int framesPerSecond)
    {
        var pacer = new StepPacer(CatchUp);
        var steps = 0;
        for (var frame = 0; frame < seconds * framesPerSecond; frame += 1)
        {
            steps += pacer.Due(1.0 / framesPerSecond);
        }
        return steps;
    }

    [Fact]
    public void GivesNoStepBeforeAStepsTimeHasGoneBy()
    {
        Assert.Equal(0, new StepPacer(CatchUp).Due(0.01));
    }

    [Fact]
    public void Gives20StepsARealSecondWhateverTheFrameRate()
    {
        foreach (var framesPerSecond in new[] { 15, 30, 60, 144 })
        {
            Assert.InRange(StepsOver(60, framesPerSecond), 1199, 1201);
        }
    }

    [Fact]
    public void CatchesUpAfterASlowFrameWithSeveralStepsAtOnce()
    {
        Assert.Equal(4, new StepPacer(CatchUp).Due(0.2));
    }

    [Fact]
    public void DropsWhatItCannotCatchUpSoAGameBackFromAStallDoesNotFreeze()
    {
        var pacer = new StepPacer(CatchUp);

        Assert.Equal(CatchUp, pacer.Due(3600));
        Assert.Equal(0, pacer.Due(0));
    }

    [Fact]
    public void TakesAClockThatRanBackAsNoTime()
    {
        var pacer = new StepPacer(CatchUp);

        pacer.Due(0.025);

        Assert.Equal(0, pacer.Due(-0.2));
        Expect.Close(0.5, pacer.Progress);
    }

    [Fact]
    public void SaysHowFarTheNextStepHasComeForDrawingBetweenTwoSteps()
    {
        var pacer = new StepPacer(CatchUp);

        pacer.Due(0.025);
        Expect.Close(0.5, pacer.Progress);

        pacer.Due(0.0125);
        Expect.Close(0.75, pacer.Progress);

        pacer.Due(0.0125);
        Assert.True(pacer.Progress < 1);
    }

    [Fact]
    public void GivesASlowPcAndAFastOneTheSameExpedition()
    {
        const int steps = 400;
        ExpeditionSave Played(int framesPerSecond)
        {
            var expedition = Expedition.Start(TestSlope.Scenario(3, ["anna", "boris"]), [new TestSlope()]);
            var pacer = new StepPacer(CatchUp);
            while (expedition.Step < steps)
            {
                var due = pacer.Due(1.0 / framesPerSecond);
                for (var done = 0; done < due && expedition.Step < steps; done += 1)
                {
                    expedition.Advance(expedition.Step == 0 ? [new Walk("anna", Direction.Up), new Walk("boris", Direction.Up)] : []);
                }
            }
            return expedition.Save();
        }

        Expect.SameJson(Played(15), Played(60));
    }
}
