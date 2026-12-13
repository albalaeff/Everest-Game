using Everest.Agents;
using Everest.Core.Climb;
using Everest.Saves;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The expedition alone, paced by the game's clock: today's `solo-game.test.ts`, on the
/// Icefall itself rather than a flat test slope.</summary>
public class SoloClimbTests
{
    private const double Frame = 1.0 / 60;
    private const string Player = "player";

    /// <summary>The saves as a test sees them: each as it came.</summary>
    private sealed class MemoryStore : IExpeditionStore
    {
        public List<ExpeditionSave> Stored { get; } = [];

        public ExpeditionSave? Load() => Stored.Count == 0 ? null : Stored[^1];

        public void Store(ExpeditionSave save) => Stored.Add(save);
    }

    private sealed class AClimb
    {
        public AClimb()
        {
            Climb = new SoloClimb(Icefall.Expedition, Queue, Store, Player);
        }

        public TestIcefall Icefall { get; } = new(alone: true);

        public ActionQueue Queue { get; } = new();

        public MemoryStore Store { get; } = new();

        public SoloClimb Climb { get; }

        public Expedition Expedition => Icefall.Expedition;
    }

    [Fact]
    public void TurnsASecondOfFramesIntoTwentySteps()
    {
        var a = new AClimb();
        for (var frame = 0; frame < 60; frame++)
        {
            a.Climb.Advance(Frame);
        }
        Assert.Equal(20, a.Expedition.Step);
    }

    [Fact]
    public void SendsWhatThePlayerDidWithTheNextStepTheClimberWalks()
    {
        var a = new AClimb();
        var from = a.Icefall.Physics.Along(Player);
        a.Queue.Send(new Walk(Player, Direction.Right));
        for (var frame = 0; frame < 60; frame++)
        {
            a.Climb.Advance(Frame);
        }
        Assert.True(a.Icefall.Physics.Along(Player) > from + 0.3, $"walked from {from} to {a.Icefall.Physics.Along(Player)}");
        Assert.Empty(a.Queue.Take());
    }

    [Fact]
    public void KeepsRealTimeOnAPcThatDrawsFewFramesFourASecondTakeTwentyStepsASecond()
    {
        var a = new AClimb();
        for (var frame = 0; frame < 40; frame++)
        {
            a.Climb.Advance(0.25);
        }
        Assert.Equal(200, a.Expedition.Step);
    }

    [Fact]
    public void SaysHowManyStepsAFrameTookAndHowFarTheNextOneHasComeForThePicture()
    {
        var a = new AClimb();
        Assert.Equal(1, a.Climb.Advance(0.07));
        Assert.Equal(0.4, a.Climb.Progress, 9);
        Assert.Equal(0, a.Climb.Advance(0.01));
        Assert.Equal(0.6, a.Climb.Progress, 9);
        Assert.Equal(3, a.Climb.Advance(0.12));
        Assert.Equal(0, a.Climb.Progress, 9);
    }

    [Fact]
    public void CountsAFrameForASecondAtMostAGameBackFromAStallGoesOnWhereItPaused()
    {
        var a = new AClimb();
        a.Climb.Advance(60);
        Assert.Equal(20, a.Expedition.Step);
    }

    [Fact]
    public void SavesTheExpeditionEveryTenSecondsOfPlayAsItStandsThen()
    {
        var a = new AClimb();
        var walk = new Walk(Player, Direction.Right);
        a.Queue.Send(walk);
        for (var second = 0; second < 25; second++)
        {
            a.Climb.Advance(1);
        }
        Assert.Equal([200, 400], a.Store.Stored.Select(save => save.Step));
        var first = Assert.Single(a.Store.Stored[0].Actions);
        Assert.Equal(0, first.Step);
        Assert.Equal([.. new LetGo(Player).Actions(), walk], first.Actions);
    }

    [Fact]
    public void GoesOnWithTheClimberHoldingNothingAClimbSavedMidStrideDoesntWalkOnAlone()
    {
        var a = new AClimb();
        a.Queue.Send(new Walk(Player, Direction.Right));
        a.Climb.Advance(1);
        var there = a.Icefall.Physics.Along(Player);
        var again = new TestIcefall(alone: true);

        var resumed = SoloClimb.Resume(a.Expedition.Save(), again.Rules.All) ?? throw new InvalidOperationException("The climb didn't go on");
        new SoloClimb(resumed, new ActionQueue(), new MemoryStore(), Player).Advance(1);

        Assert.Equal(Direction.Stop, again.Physics.Climber(Player).Walking);
        Assert.Equal(there, again.Physics.Along(Player), 1);
    }

    [Fact]
    public void GoesOnWithTheClimbSavedTheClimberIsWhereTheyWere()
    {
        var a = new AClimb();
        a.Queue.Send(new Walk(Player, Direction.Right));
        a.Climb.Advance(1);
        var again = new TestIcefall(alone: true);

        var resumed = SoloClimb.Resume(a.Expedition.Save(), again.Rules.All);

        Assert.Equal(20, resumed?.Step);
        Assert.Equal(a.Icefall.Physics.Along(Player), again.Physics.Along(Player), 9);
    }

    [Fact]
    public void HasNothingToGoOnWithWhenThereIsNoClimbANewOneStarts()
    {
        Assert.Null(SoloClimb.Resume(null, new TestIcefall(alone: true).Rules.All));
    }

    [Fact]
    public void HasNothingToGoOnWithFromASaveThisBuildCantLoadAsOneFromBeforeARuleChanged()
    {
        var a = new AClimb();
        var broken = a.Expedition.Save() with
        {
            Rules = a.Expedition.Save().Rules.ToDictionary(rule => rule.Key, rule => System.Text.Json.JsonDocument.Parse("{}").RootElement),
        };
        Assert.Null(SoloClimb.Resume(broken, new TestIcefall(alone: true).Rules.All));
    }

    [Fact]
    public void SavesAtOnceWhenAskedAndCountsTheTenSecondsFromThere()
    {
        var a = new AClimb();
        for (var second = 0; second < 7; second++)
        {
            a.Climb.Advance(1);
        }
        a.Climb.Save();
        for (var second = 0; second < 9; second++)
        {
            a.Climb.Advance(1);
        }
        Assert.Equal([140], a.Store.Stored.Select(save => save.Step));
    }

    [Fact]
    public void SaysHowManyStepsItHasPlayedForTheGodModeToStageWhatComesOnTheNext()
    {
        var a = new AClimb();
        a.Climb.Advance(1);
        a.Climb.Advance(0.5);
        Assert.Equal(30, a.Climb.Step);
    }

    [Fact]
    public void ClimbsForThePlayerEachStepWhenAssistedOverTheFirstFaceOfIceOnTheTools()
    {
        var a = new AClimb();
        var feet = new Footwork(a.Icefall.Physics, Player);
        var face = a.Icefall.Physics.BareFaces[0];
        var asked = 0;
        a.Climb.Assist = () =>
        {
            asked++;
            return feet.Actions(RouteWay.Up);
        };
        var onIce = false;
        for (var second = 0; second < 240 && a.Icefall.Physics.Along(Player) < face.Top + 2; second++)
        {
            for (var frame = 0; frame < 60; frame++)
            {
                a.Climb.Advance(Frame);
                onIce |= a.Icefall.Physics.Climber(Player).OnIce;
            }
        }

        Assert.Equal(a.Expedition.Step, asked);
        Assert.True(onIce);
        Assert.True(a.Icefall.Physics.Along(Player) > face.Top + 2, $"stopped at {a.Icefall.Physics.Along(Player)}, the face {face.Foot}–{face.Top}");
        Assert.False(a.Icefall.Physics.Climber(Player).Dead);
    }

    [Fact]
    public void RunsAsManyTimesFasterAsTheGodModeSaysAFrameTakingThatManySecondsStepsAtMost()
    {
        var a = new AClimb();
        a.Climb.Faster(5);
        for (var frame = 0; frame < 4; frame++)
        {
            a.Climb.Advance(0.25);
        }
        var inASecond = a.Expedition.Step;
        a.Climb.Advance(60);
        var inALongFrame = a.Expedition.Step - inASecond;
        a.Climb.Faster(1);
        a.Climb.Advance(1);

        Assert.Equal(100, inASecond);
        Assert.Equal(100, inALongFrame);
        Assert.Equal(20, a.Expedition.Step - inASecond - inALongFrame);
        Assert.Throws<ArgumentOutOfRangeException>(() => a.Climb.Faster(0));
    }
}
