using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>
/// The kit (#196): a crampon not checked before setting off comes loose on the first ladder once
/// the climber has been on the move long enough, and makes every step likelier to slip until they
/// kneel on the ground and refit it with the crampons tool; a checked one never does.
/// </summary>
public class ACramponNotCheckedBeforeSettingOffTests
{
    /// <summary>The crampons tool, at the climber's feet: what refits a loose one.</summary>
    private static GameAction Crampons(string climber) => Swing(climber, 0, 0, ToolKind.Crampons);

    /// <summary>Flat to a crevasse 8 m wide from x = 20, its ladder from 20 m along to 88, and flat
    /// beyond; a climber 15 m back from it, with this <paramref name="kit"/>.</summary>
    private static SlopeLayout ToTheLadder(Kit kit) =>
        new(
            [new(0, 0), new(20, 0), new(20, -30), new(28, -30), new(28, 0), new(60, 0)],
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
            [],
            [new LadderLayout("long", 20, 88)],
            [new ClimberLayout("anna", 5, Kit: kit)]);

    private static readonly Kit Unchecked = new(Crampons: false, Lamp: true, Water: true);
    private static readonly Kit Checked = new(Crampons: true, Lamp: true, Water: true);

    /// <summary>Nothing slips but a ladder's rungs, at <paramref name="chance"/> a metre.</summary>
    private static SlopeSettings Rungs(double chance) => TestMountain.Calm with { LadderSlipChance = [new(0, chance)] };

    [Fact]
    public void ComesLooseOnTheFirstLadderAfterTheClimberHasBeenOnTheMoveAndNeverIfChecked()
    {
        var loose = new Climb(TestMountain.Calm, ToTheLadder(Unchecked));
        var tight = new Climb(TestMountain.Calm, ToTheLadder(Checked));
        loose.Play(Steps(16), [Walk("anna", Direction.Right)]);
        tight.Play(Steps(16), [Walk("anna", Direction.Right)]);

        // 15 m at 1 m/s to the ladder, then onto it.
        Assert.Equal("long", loose.Physics.Climber("anna").Ladder);
        Assert.True(loose.Physics.Climber("anna").CramponLoose);
        Assert.Equal("long", tight.Physics.Climber("anna").Ladder);
        Assert.False(tight.Physics.Climber("anna").CramponLoose);
    }

    [Fact]
    public void LeavesTheClimberLessSureFootedEachStepOnTheLadderIsLikelierToSlip()
    {
        var loose = new Climb(Rungs(0.01), ToTheLadder(Unchecked));
        var tight = new Climb(Rungs(0.01), ToTheLadder(Checked));
        loose.Play(Steps(16), [Walk("anna", Direction.Right)]);
        tight.Play(Steps(16), [Walk("anna", Direction.Right)]);

        Expect.Close(0.01, tight.Physics.Climber("anna").SlipChance, 9);
        Expect.Close(0.01 / 0.3, loose.Physics.Climber("anna").SlipChance, 9);
    }

    [Fact]
    public void WritesAFallOnItIntoTheClimbersRecordForTheDebriefToTraceBack()
    {
        var loose = new Climb(Rungs(0.3), ToTheLadder(Unchecked));
        var tight = new Climb(Rungs(0.3), ToTheLadder(Checked));
        loose.Play(Steps(60), [Walk("anna", Direction.Right)]);
        tight.Play(Steps(60), [Walk("anna", Direction.Right)]);

        var fall = loose.Physics.Climber("anna").Falls[0];
        Assert.True(fall.LooseCrampon);
        Assert.False(fall.Held);
        Assert.All(tight.Physics.Climber("anna").Falls, it => Assert.NotEqual(true, it.LooseCrampon));
    }

    [Fact]
    public void RefitsWithTheCramponsToolOnTheGroundTheClimberKneelingAWhileAndNotOnALadder()
    {
        var climb = new Climb(TestMountain.Calm, ToTheLadder(Unchecked));
        climb.Play(Steps(16), [Walk("anna", Direction.Right)]);
        climb.Play(1, [Crampons("anna")]);
        var onTheLadder = climb.Physics.Climber("anna");
        climb.Play(Steps(2), [Walk("anna", Direction.Left)]);
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        climb.Play(1, [Crampons("anna"), Walk("anna", Direction.Right)]);
        var kneeling = climb.Physics.Climber("anna");
        climb.Play(Steps(0.5));
        var stillKneeling = climb.Physics.Climber("anna");
        climb.Play(Steps(1));

        Assert.True(onTheLadder.CramponLoose);
        Assert.False(onTheLadder.Refitting);
        Assert.True(kneeling.Refitting);
        Assert.Null(kneeling.Ladder);
        Assert.Equal(kneeling.X, stillKneeling.X);
        var anna = climb.Physics.Climber("anna");
        Assert.False(anna.CramponLoose);
        Assert.False(anna.Refitting);
    }
}
