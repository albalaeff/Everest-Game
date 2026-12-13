using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>
/// Two on one ladder (#256): the Icefall Doctors ask for one climber on a ladder at a time
/// (technique.one-on-a-ladder), and in May 2018 a ladder whose end lay too near the lip slid into a
/// crevasse as a second Sherpa stepped onto it, taking both (technique.ladder-slid-in). A ladder
/// across a crevasse may slide off its lip as a climber steps onto it with someone already on it:
/// it creaks, the end they stepped on from tears free, and it falls as a staged one does (#209),
/// the ropes holding whoever is clipped.
/// </summary>
public class TwoOnOneLadderTests
{
    /// <summary>Plays up to <paramref name="most"/> steps until <paramref name="done"/> says so:
    /// whether it did.</summary>
    private static bool Until(Climb climb, Func<bool> done, int most)
    {
        for (var step = 0; step < most && !done(); step += 1)
        {
            climb.Play(1);
        }
        return done();
    }

    /// <summary>Nobody slips, and a ladder across a crevasse always slides off its lip as a second
    /// climber steps onto it, creaking a second before it falls.</summary>
    private static readonly SlopeSettings Shared = TestMountain.Calm with
    {
        LadderBreak = new LadderBreakSettings(Creak: 1, Reset: 600, Overload: 1),
    };

    /// <summary>Flat to a crevasse 8 m wide and 30 m deep, from x = 20 to 28, and flat beyond: its
    /// near lip is 20 m along the ground, its far one 88.</summary>
    private static readonly Pair[] Wide = [new(0, 0), new(20, 0), new(20, -30), new(28, -30), new(28, 0), new(60, 0)];

    private static readonly LadderLayout Ladder = new("long", 20, 88);

    /// <summary>A rope fixed along it, from 4 m before it to 4 m past it, a metre slack.</summary>
    private static readonly RopeLayout AlongIt = new("fixed", 16, 92, 17);

    /// <summary>The wide crevasse with its ladder, the rope along it, and these climbers.</summary>
    private static SlopeLayout OverTheCrevasse(IReadOnlyList<ClimberLayout> climbers) =>
        new(Wide, new SectionAltitude(TestMountain.Foot, TestMountain.Foot), [AlongIt], [Ladder], climbers);

    /// <summary>Anna at the near lip and Boris 2 m behind her, both clipped to the rope along the
    /// ladder; Anna walks onto it, and Boris after her once she's two seconds out on it.</summary>
    private static Climb Together(SlopeSettings settings)
    {
        var climb = new Climb(settings, OverTheCrevasse([new ClimberLayout("anna", 20), new ClimberLayout("boris", 18)]));
        climb.Play(1, [Clip("anna", Cowstail.Second), Clip("boris", Cowstail.Second), Walk("anna", Direction.Right)]);
        climb.Play(1, [Clip("anna", Cowstail.First), Clip("boris", Cowstail.First), Jumar("anna", true), Jumar("boris", true)]);
        climb.Play(Steps(2), [Walk("boris", Direction.Right)]);
        return climb;
    }

    [Fact]
    public void SlidesOffItsLipAsASecondClimberStepsOntoItTheEndHeSteppedOnFromTornFreeAndTheRopeHoldsBoth()
    {
        var climb = Together(Shared);
        var on = Until(climb, () => climb.Physics.Climber("boris").Ladder == "long", Steps(4));
        climb.Play(1);
        var creaking = climb.Physics.LadderCondition("long");
        climb.Play(Steps(1.2));
        var fell = climb.Physics.LadderCondition("long");
        climb.Play(Steps(3));

        Assert.True(on);
        Assert.Equal(LadderCondition.Creaking, creaking);
        Assert.Equal(LadderCondition.Broken, fell);
        Assert.Equal(LadderEnd.Start, climb.Physics.LadderTorn("long"));
        foreach (var id in new[] { "anna", "boris" })
        {
            var climber = climb.Physics.Climber(id);
            Assert.True(climber.Falling);
            Assert.True(climber.Hanging);
            Assert.False(climber.Dead);
        }
        // Out to the lip and on their feet, her fall says how the ladder went.
        climb.Play(1, [Walk("anna", Direction.Up)]);
        Until(climb, () => !climb.Physics.Climber("anna").Falling, Steps(120));
        var last = climb.Physics.Climber("anna").Falls[^1];
        Assert.True(last.Held);
        Assert.True(last.Broke);
        Assert.True(last.TwoOn);
    }

    [Fact]
    public void NeverSlidesUnderOneClimberAloneNorUpAWallWithTwoOnIt()
    {
        var alone = new Climb(Shared, OverTheCrevasse([new ClimberLayout("anna", 20)]));
        alone.Play(1, [Clip("anna", Cowstail.Second), Walk("anna", Direction.Right)]);
        alone.Play(Steps(20));

        var wall = new Climb(
            Shared,
            TestMountain.Wall.Layout(
                [new ClimberLayout("anna", 20), new ClimberLayout("boris", 20)],
                [],
                [new LadderLayout("wall", 20, 30)]));
        wall.Play(1, [Walk("anna", Direction.Up)]);
        wall.Play(Steps(1), [Walk("boris", Direction.Up)]);
        var both = Until(
            wall,
            () => wall.Physics.Climber("anna").Ladder == "wall" && wall.Physics.Climber("boris").Ladder == "wall",
            Steps(10));
        wall.Play(Steps(3));

        Assert.Equal(LadderCondition.Whole, alone.Physics.LadderCondition("long"));
        Assert.True(alone.Physics.Along("anna") >= 88);
        Assert.True(both);
        Assert.Equal(LadderCondition.Whole, wall.Physics.LadderCondition("wall"));
    }

    [Fact]
    public void HoldsTwoWhoStepOntoItWithNoChanceOfSlidingAsTheTestMountainHasIt()
    {
        var climb = Together(TestMountain.Calm);
        climb.Play(Steps(20));

        Assert.Equal(LadderCondition.Whole, climb.Physics.LadderCondition("long"));
        Assert.Empty(climb.Physics.Climber("anna").Falls);
    }

    [Fact]
    public void GoesOnFromASaveWhileItCreaksAsIfItHadNeverStopped()
    {
        var climb = Together(Shared);
        Until(climb, () => climb.Physics.LadderCondition("long") == LadderCondition.Creaking, Steps(5));
        var resumed = new Climb(Shared, climb.ThroughJson());
        foreach (var run in new[] { climb, resumed })
        {
            run.Play(Steps(4));
        }

        Assert.Equal(LadderCondition.Broken, resumed.Physics.LadderCondition("long"));
        Expect.SameJson(climb.Physics.Climber("boris"), resumed.Physics.Climber("boris"));
    }
}
