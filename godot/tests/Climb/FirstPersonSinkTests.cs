using Everest.Core.Climb;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The player's pushes in first person: today's `first-person-sink.test.ts`.</summary>
public class FirstPersonSinkTests
{
    /// <summary>A steering that says what it's set to, for a push up the route, and the opposite for
    /// one down it.</summary>
    private sealed class SetSteering : ISteering
    {
        public Direction Ahead { get; set; } = Direction.Right;

        public Direction Back { get; set; } = Direction.Left;

        public Direction Way(string climber, bool forward, int lookWay) => forward == lookWay > 0 ? Ahead : Back;
    }

    /// <summary>A footing that says what it's set to: whether the way along is clear, and how far the
    /// way across is to the right and to the left.</summary>
    private sealed class SetFooting : IFooting
    {
        public bool OnLine { get; set; }

        public bool OffTrail { get; set; }

        public bool Clear { get; set; } = true;

        public double Right { get; set; } = 4;

        public double Left { get; set; } = -4;

        public bool ClearAlong(int way) => Clear;

        public double Reach(int way) => way > 0 ? Right : Left;
    }

    /// <summary>A view whose look is set, the route heading up the valley, where a yaw of 0 looks.</summary>
    private sealed class SetView : IFirstPersonView
    {
        public int Way => 1;

        public double LookYaw { get; set; }

        public double Heading => 0;

        public SetFooting Set { get; } = new();

        public IFooting Footing => Set;

        public Aimed? Aimed { get; set; } = new Aimed(ToolKind.IceAxe, 12.3, 5.5);

        public List<Hand?> AimedWith { get; } = [];

        public Aimed? Aim(Hand? hand)
        {
            AimedWith.Add(hand);
            return Aimed;
        }
    }

    private sealed class Rig
    {
        public Rig()
        {
            First = new FirstPersonSink(Heard.Add, Steering, "player", View);
        }

        public List<GameAction> Heard { get; } = [];

        public SetSteering Steering { get; } = new();

        public SetView View { get; } = new();

        public SetFooting Footing => View.Set;

        public FirstPersonSink First { get; }

        public List<Direction> Walks => [.. Heard.OfType<Walk>().Select(walk => walk.Direction)];

        public List<(double Share, double To)> Acrosses => [.. Heard.OfType<Across>().Select(across => (across.Share, across.To))];
    }

    private static Walk Push(Direction direction) => new("player", direction);

    [Fact]
    public void WalksForwardOnAPushUpBackOnAPushDownAndStopsWhenItsLetGo()
    {
        var rig = new Rig();
        rig.First.Send(Push(Direction.Up));
        rig.First.Send(Push(Direction.Stop));
        rig.First.Send(Push(Direction.Down));
        rig.First.Send(Push(Direction.Stop));
        Assert.Equal([Direction.Right, Direction.Stop, Direction.Left, Direction.Stop], rig.Walks);
    }

    [Fact]
    public void SendsTheWalkAgainWhenTheGroundUnderAHeldPushChanges()
    {
        var rig = new Rig();
        rig.First.Send(Push(Direction.Up));
        rig.First.Update();
        rig.First.Update();
        rig.Steering.Ahead = Direction.UpRight;
        rig.First.Update();
        rig.First.Update();
        Assert.Equal([Direction.Right, Direction.UpRight], rig.Walks);
    }

    [Fact]
    public void WalksAcrossOnAPushToASideAsFarAsTheWayIsClearAndNowhereAlong()
    {
        var rig = new Rig();
        rig.First.Send(Push(Direction.Right));
        rig.First.Update();
        rig.First.Update();
        rig.First.Send(Push(Direction.Left));
        rig.First.Update();
        rig.First.Send(Push(Direction.Stop));
        rig.First.Update();
        Assert.Equal([(1.0, 4.0), (-1.0, -4.0), (0.0, 0.0)], rig.Acrosses);
        Assert.Empty(rig.Walks);
    }

    [Fact]
    public void WalksWhereTheyLookLookingAsideAPushForwardWalksAcrossTheTrail()
    {
        var rig = new Rig();
        rig.View.LookYaw = -Math.PI / 2;
        rig.First.Send(Push(Direction.Up));
        rig.First.Update();
        Assert.Empty(rig.Walks);
        Assert.Equal([(1.0, 4.0)], rig.Acrosses);
    }

    [Fact]
    public void WalksAlongAndAcrossAtOnceOnTheWayTheyLookWhenTheyLookBetween()
    {
        var rig = new Rig();
        rig.View.LookYaw = -Math.PI / 6;
        rig.First.Send(Push(Direction.Up));
        rig.First.Update();
        Assert.Equal([Direction.Right], rig.Walks);
        // The share of the walk across is the sine of the way's angle with the route.
        Assert.Equal([(0.5, 4.0)], rig.Acrosses);
    }

    [Fact]
    public void WalksAlongTheRouteAloneLookingAHairOffItAndSendsATurnOfTheLookInSteps()
    {
        var rig = new Rig();
        rig.View.LookYaw = -0.05;
        rig.First.Send(Push(Direction.Up));
        rig.View.LookYaw = -Math.PI / 6;
        rig.First.Update();
        rig.View.LookYaw = -Math.PI / 6 - 0.01;
        rig.First.Update();
        rig.View.LookYaw = -Math.PI / 4;
        rig.First.Update();
        Assert.Equal([Direction.Right], rig.Walks);
        Assert.Equal([(0.5, 4.0), (11.0 / 16, 4.0)], rig.Acrosses);
    }

    [Fact]
    public void SendsTheWalkAcrossAgainOnceTheWayIsClearFurtherAndAtOnceWhereItsNearer()
    {
        var rig = new Rig();
        rig.First.Send(Push(Direction.Right));
        rig.Footing.Right = 4.5;
        rig.First.Update();
        rig.Footing.Right = 5.25;
        rig.First.Update();
        rig.Footing.Right = 5.125;
        rig.First.Update();
        Assert.Equal([(1.0, 4.0), (1.0, 5.25), (1.0, 5.125)], rig.Acrosses);
    }

    [Fact]
    public void StopsAlongTheRouteWhereSomethingsInTheWayAndSlidesAlongItAcross()
    {
        var rig = new Rig();
        rig.Footing.Clear = false;
        rig.View.LookYaw = -Math.PI / 4;
        rig.First.Send(Push(Direction.Up));
        rig.First.Update();
        Assert.Empty(rig.Walks);
        Assert.Equal([(11.0 / 16, 4.0)], rig.Acrosses);
    }

    [Fact]
    public void OffTheTrailLeavesTheRoutesWallsAndLaddersToIt()
    {
        var rig = new Rig();
        rig.Footing.OffTrail = true;
        rig.Steering.Ahead = Direction.UpRight;
        rig.First.Send(Push(Direction.Up));
        rig.First.Update();
        Assert.Empty(rig.Walks);
        rig.Footing.OffTrail = false;
        rig.First.Update();
        Assert.Equal([Direction.UpRight], rig.Walks);
    }

    [Fact]
    public void OnALadderOrTheRopeWalksUpItForwardAndDownItBackAndNeverAcross()
    {
        var rig = new Rig();
        rig.Footing.OnLine = true;
        rig.View.LookYaw = -1;
        rig.First.Send(Push(Direction.UpRight));
        rig.First.Send(Push(Direction.Down));
        rig.First.Send(Push(Direction.Right));
        Assert.Equal([Direction.Right, Direction.Left, Direction.Stop], rig.Walks);
        Assert.Empty(rig.Acrosses);
    }

    [Fact]
    public void DoesNothingOnTheOldPicturesTurnToFaceTheViewer()
    {
        var rig = new Rig();
        rig.First.Send(new Turn("player", Toward.Viewer));
        rig.First.Update();
        Assert.Empty(rig.Heard);
    }

    [Fact]
    public void PutsAToolWhereTheClimberLooksWhereverTheClickFell()
    {
        var rig = new Rig();
        rig.First.Send(new Tool("player", ToolKind.Crampons, -40, 900));
        Assert.Equal([new Tool("player", ToolKind.IceAxe, 12.3, 5.5)], rig.Heard);
    }

    [Fact]
    public void SwingsItWithTheHandTheMousesButtonNamedAimedForThatHand()
    {
        var rig = new Rig();
        rig.First.Send(new Tool("player", ToolKind.IceAxe, -40, 900, Hand.Right));
        rig.First.Send(new Tool("player", ToolKind.Crampons, 1, 2));
        Assert.Equal([new Tool("player", ToolKind.IceAxe, 12.3, 5.5, Hand.Right), new Tool("player", ToolKind.IceAxe, 12.3, 5.5)], rig.Heard);
        Assert.Equal([Hand.Right, null], rig.View.AimedWith);
    }

    [Fact]
    public void SwingsNothingWhileTheClimberLooksAtNothingInReach()
    {
        var rig = new Rig();
        rig.View.Aimed = null;
        rig.First.Send(new Tool("player", ToolKind.IceAxe, 1, 2, Hand.Left));
        Assert.Empty(rig.Heard);
    }

    [Fact]
    public void PassesEverythingElseOnAsItIs()
    {
        var rig = new Rig();
        var clip = new Clip("player", Cowstail.First);
        var others = new Walk("pemba", Direction.Up);
        rig.First.Send(clip);
        rig.First.Send(others);
        Assert.Equal([clip, others], rig.Heard);
    }
}
