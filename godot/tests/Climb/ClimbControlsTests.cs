using Everest.Core.Camps;
using Everest.Core.Climb;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The keys turned into the game's actions: today's `player-input.test.ts` and
/// `steering.test.ts` for the keyboard, and the controls' table.</summary>
public class ClimbControlsTests
{
    private const string Player = "player";

    private sealed class Heard
    {
        public Heard()
        {
            Icefall.Physics.Stand(Player, 20, true);
            Controls = new ClimbControls(Player, () => Icefall.Physics.Climber(Player), Actions.Add);
        }

        public TestIcefall Icefall { get; } = new(alone: true);

        public List<GameAction> Actions { get; } = [];

        public ClimbControls Controls { get; }
    }

    [Fact]
    public void SteersInEightWaysAndSendsAWalkOnlyWhenItChanges()
    {
        var heard = new Heard();
        heard.Controls.Steer(0, 1, false, false);
        heard.Controls.Steer(0, 1, false, false);
        heard.Controls.Steer(1, 1, false, false);
        heard.Controls.Steer(-1, -1, false, false);
        heard.Controls.Steer(1, 0, false, false);
        heard.Controls.Steer(0, 0, false, false);

        Assert.Equal(
            [
                new Walk(Player, Direction.Up),
                new Walk(Player, Direction.UpRight),
                new Walk(Player, Direction.DownLeft),
                new Walk(Player, Direction.Right),
                new Walk(Player, Direction.Stop),
            ],
            heard.Actions);
    }

    [Fact]
    public void HurriesWithShiftRestStepsWithCAndKeepsTheSteadyPaceWithBothOrNeitherThePaceFirst()
    {
        var heard = new Heard();
        heard.Controls.Steer(0, 1, true, false);
        heard.Controls.Steer(0, 1, true, true);
        heard.Controls.Steer(0, 1, false, true);
        heard.Controls.Steer(0, 1, false, false);

        Assert.Equal(
            [
                new Pace(Player, Gait.Faster),
                new Walk(Player, Direction.Up),
                new Pace(Player, Gait.Steady),
                new Pace(Player, Gait.RestStep),
                new Pace(Player, Gait.Steady),
            ],
            heard.Actions);
    }

    [Fact]
    public void ClipsACowstailThatsOffTheRopeAndUnclipsOneThatsOn()
    {
        var heard = new Heard();
        var view = heard.Icefall.Physics.Climber(Player);
        Assert.NotNull(view.First);

        heard.Controls.Press(ClimbKey.ClipFirst);
        heard.Icefall.Physics.Stand(Player, 20, false);
        heard.Controls.Press(ClimbKey.ClipSecond);

        Assert.Equal([new Unclip(Player, Cowstail.First), new Clip(Player, Cowstail.Second)], heard.Actions);
    }

    [Fact]
    public void HoldsTheJumarAndTheHaulWhileTheirKeysAreDownAndLetsGoOnce()
    {
        var heard = new Heard();
        heard.Controls.Press(ClimbKey.Jumar);
        heard.Controls.Press(ClimbKey.Jumar);
        heard.Controls.Press(ClimbKey.Haul);
        heard.Controls.Release(ClimbKey.Jumar);
        heard.Controls.Release(ClimbKey.Jumar);
        heard.Controls.Release(ClimbKey.CheckSelf);

        Assert.Equal(
            [new Jumar(Player, true), new Haul(Player, true), new Jumar(Player, false)],
            heard.Actions);
    }

    [Fact]
    public void ChecksTheBodyAndTurnsTheOxygenUpAndDownAtEachPress()
    {
        var heard = new Heard();
        heard.Controls.Press(ClimbKey.CheckSelf);
        heard.Controls.Press(ClimbKey.CheckSelf);
        heard.Controls.Press(ClimbKey.OxygenUp);
        heard.Controls.Press(ClimbKey.OxygenDown);

        Assert.Equal(
            [
                new CheckSelf(Player),
                new CheckSelf(Player),
                new Oxygen(Player, FlowChange.Up),
                new Oxygen(Player, FlowChange.Down),
            ],
            heard.Actions);
    }

    [Fact]
    public void GoesInAtATentsDoorAndOutOfTheTentTheyreInWithTheTentsKey()
    {
        var heard = new Heard();
        heard.Controls.Press(ClimbKey.Tent);
        heard.Icefall.Physics.Shelter(Player, true);
        heard.Controls.Press(ClimbKey.Tent);
        heard.Controls.Release(ClimbKey.Tent);

        Assert.Equal([new TentDoorway(Player, Going.In), new TentDoorway(Player, Going.Out)], heard.Actions);
    }

    [Theory]
    [InlineData(Passage.GoingIn, true, Passage.Inside, Going.Out)]
    [InlineData(Passage.ComingOut, false, Passage.Outside, Going.In)]
    public void ASecondTentPressWaitsForThePassageToFinish(
        Passage moving, bool sheltered, Passage finished, Going next)
    {
        var heard = new Heard();
        heard.Icefall.Physics.Shelter(Player, sheltered);

        heard.Controls.Press(ClimbKey.Tent, moving);
        heard.Controls.Press(ClimbKey.CheckSelf, moving);

        Assert.Equal([new CheckSelf(Player)], heard.Actions);

        heard.Controls.Press(ClimbKey.Tent, finished);

        Assert.Equal([new CheckSelf(Player), new TentDoorway(Player, next)], heard.Actions);
    }

    [Fact]
    public void SwingsTheToolOfTheMouseButtonsHandForTheSinkToAim()
    {
        var heard = new Heard();
        heard.Controls.Swing(Hand.Right);

        var swing = Assert.IsType<Tool>(Assert.Single(heard.Actions));
        Assert.Equal(Hand.Right, swing.Hand);
    }

    [Fact]
    public void LetsEverythingGoAndStopsWhenTheGameLosesTheKeys()
    {
        var heard = new Heard();
        heard.Controls.Steer(0, 1, true, false);
        heard.Controls.Press(ClimbKey.Haul);
        heard.Actions.Clear();

        heard.Controls.LetGo();

        Assert.Equal(
            [new Haul(Player, false), new Pace(Player, Gait.Steady), new Walk(Player, Direction.Stop)],
            heard.Actions);
    }
}
