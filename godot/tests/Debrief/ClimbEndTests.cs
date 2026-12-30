using Everest.Core.Debrief;
using Xunit;

namespace Everest.Tests.Debrief;

public class ClimbEndTests
{
    private const double Camp = 659.5;

    [Fact]
    public void ItSaysTheArrivalOnceAsTheClimberComesIntoTheCampAndAgainEachTimeItIsReached()
    {
        var end = new ClimbEnd(Camp);

        Assert.Null(end.Frame(0.1, false, false, 600, false));
        Assert.Null(end.Frame(0.1, false, false, 660, false));
        Assert.Null(end.Frame(2.4, false, false, 662, false));
        Assert.Equal(Ending.Arrived, end.Frame(0.21, false, false, 662, false));
        Assert.Equal(Ending.Arrived, end.Frame(0.1, false, false, 662, false));
        end.Presented();
        Assert.Null(end.Frame(0.1, false, false, 662, false));
        Assert.Null(end.Frame(0.1, false, false, 650, false));
        Assert.Null(end.Frame(0.1, false, false, 660, false));
        Assert.Equal(Ending.Arrived, end.Frame(2.61, false, false, 660, false));
    }

    [Fact]
    public void TheFrameThatFirstShowsTheCampBannerDoesNotSpendItsReadingTime()
    {
        var end = new ClimbEnd(Camp);
        Assert.Null(end.Frame(0.1, false, false, 659, false));

        Assert.Null(end.Frame(3.2, false, false, 660, false));
        Assert.Null(end.Frame(2.5, false, false, 660, false));
        Assert.Equal(Ending.Arrived, end.Frame(0.11, false, false, 660, false));
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(2.6)]
    public void LeavingCampCancelsAnUnshownArrivalAndReentryRestartsTheDelay(double waiting)
    {
        var end = new ClimbEnd(Camp);

        Assert.Null(end.Frame(0.1, false, false, 659, false));
        Assert.Null(end.Frame(0.1, false, false, 660, false));
        end.Frame(waiting, false, false, 660, false);

        Assert.Null(end.Frame(2.6, false, false, 659, false));
        Assert.Null(end.Frame(0.1, false, false, 660, false));
        Assert.Null(end.Frame(2.4, false, false, 660, false));
        Assert.Equal(Ending.Arrived, end.Frame(0.21, false, false, 660, false));
    }

    [Fact]
    public void AClimbResumedInTheCampSaysNothingOfTheArrivalItHad()
    {
        var end = new ClimbEnd(Camp);

        Assert.Null(end.Frame(0.1, false, false, 664, false));
        Assert.Null(end.Frame(0.1, false, false, 665, false));
    }

    [Fact]
    public void ItSaysADeathOnceTheBodyHasComeToRestOrAfterThreeSecondsAtTheMost()
    {
        var resting = new ClimbEnd(Camp);
        var falling = new ClimbEnd(Camp);

        Assert.Equal(Ending.Died, resting.Frame(0.1, true, false, 300, false));
        resting.Presented();
        Assert.Null(resting.Frame(0.1, true, false, 300, false));
        for (var frame = 0; frame < 29; frame++)
        {
            Assert.Null(falling.Frame(0.1, true, true, 300, false));
        }
        Assert.Equal(Ending.Died, falling.Frame(0.11, true, true, 300, false));
    }

    [Fact]
    public void ItSaysAnEvacuationOnceAndAClimbResumedDeadHasItsDebriefAgain()
    {
        var carried = new ClimbEnd(Camp);
        var resumed = new ClimbEnd(Camp);

        Assert.Equal(Ending.Evacuated, carried.Frame(0.1, false, false, 4, true));
        carried.Presented();
        Assert.Null(carried.Frame(0.1, false, false, 4, true));
        Assert.Equal(Ending.Died, resumed.Frame(0.1, true, false, 120, false));
    }

    [Fact]
    public void ADeathDuringTheCampBannerDoesNotPresentAnArrival()
    {
        var end = new ClimbEnd(Camp);
        Assert.Null(end.Frame(0.1, false, false, 600, false));

        var crossed = end.Frame(0.1, false, false, 660, false);
        var falling = end.Frame(2.6, true, true, 660, false);
        var settled = end.Frame(0.1, true, false, 660, false);

        Assert.Equal(Ending.Died, settled);
        Assert.Null(crossed);
        Assert.Null(falling);
    }

    [Fact]
    public void AnEvacuationReplacesAnUnshownArrivalAndCanWaitForTheScreen()
    {
        var end = new ClimbEnd(Camp);
        Assert.Null(end.Frame(0.1, false, false, 600, false));
        end.Frame(0.1, false, false, 660, false);
        var arrival = end.Frame(2.6, false, false, 660, false);

        Assert.Equal(Ending.Evacuated, end.Frame(0.1, false, false, 4, true));
        Assert.Equal(Ending.Evacuated, end.Frame(0.1, false, false, 4, true));
        end.Presented();
        Assert.Null(end.Frame(0.1, false, false, 4, true));
        Assert.Equal(Ending.Arrived, arrival);
    }

    [Fact]
    public void ANewClimbStartsWithNothingSaid()
    {
        var end = new ClimbEnd(Camp);
        Assert.Equal(Ending.Died, end.Frame(0.1, true, false, 120, false));

        end.Reset();

        Assert.Null(end.Frame(0.1, false, false, 2.5, false));
        Assert.Equal(Ending.Died, end.Frame(0.1, true, false, 30, false));
    }
}
