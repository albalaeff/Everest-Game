using Everest.Core.Climb;
using Everest.Core.Level;
using Everest.Saves;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The way the player's body faces along the route, as the first-person sink reads it.</summary>
public class FirstPersonPlayerTests
{
    private const string Player = "player";

    private sealed class NoStore : IExpeditionStore
    {
        public ExpeditionSave? Load() => null;

        public void Store(ExpeditionSave save)
        {
        }
    }

    private sealed class OnTheIcefall
    {
        public OnTheIcefall()
        {
            Trail = new Trail(Icefall.Physics.Terrain.Points[^1].X);
            Player = new FirstPersonPlayer(Icefall.Physics, FirstPersonPlayerTests.Player, Trail, Look, new PlayerFooting(Icefall.Physics, FirstPersonPlayerTests.Player));
            Climb = new SoloClimb(Icefall.Expedition, Queue, new NoStore(), FirstPersonPlayerTests.Player);
        }

        public TestIcefall Icefall { get; } = new(alone: true);

        public Trail Trail { get; }

        public FirstPersonLook Look { get; } = new();

        public ActionQueue Queue { get; } = new();

        public SoloClimb Climb { get; }

        public FirstPersonPlayer Player { get; }
    }

    [Fact]
    public void FacesTheWayTheyLookAlongTheRouteWithSomeGiveForAGlanceSideways()
    {
        var on = new OnTheIcefall();
        on.Icefall.Physics.Stand(Player, 120, true);
        var up = on.Player.Heading;

        on.Look.Face(up + 1.2);
        on.Player.Update();
        var glance = on.Player.Way;
        on.Look.Face(up + Math.PI - 0.3);
        on.Player.Update();
        var back = on.Player.Way;
        on.Look.Face(up + Math.PI / 2 - 0.1);
        on.Player.Update();
        var sideways = on.Player.Way;
        on.Look.Face(up + 0.2);
        on.Player.Update();

        Assert.Equal(on.Player.Way, on.Player.LookWay);
        Assert.Equal(1, glance);
        Assert.Equal(-1, back);
        Assert.Equal(-1, sideways);
        Assert.Equal(1, on.Player.Way);
        Assert.Equal(on.Trail.Heading(on.Icefall.Physics.Climber(Player).X), up);
        Assert.Null(on.Player.Aim(null));
    }

    [Fact]
    public void ItsToolsAimWhereTheIceToolsSay()
    {
        var on = new OnTheIcefall();
        Hand? asked = Hand.Left;
        on.Player.Aiming = hand =>
        {
            asked = hand;
            return hand == Hand.Right ? new Aimed(ToolKind.IceAxe, 64, 12) : null;
        };
        Assert.Equal(new Aimed(ToolKind.IceAxe, 64, 12), on.Player.Aim(Hand.Right));
        Assert.Null(on.Player.Aim(null));
        Assert.Null(asked);
    }

    [Fact]
    public void FacesTheWayALadderAgainstAWallClimbsWhereverTheyLook()
    {
        var on = new OnTheIcefall();
        var physics = on.Icefall.Physics;
        var wall = physics.Ladders.First(id =>
        {
            var shape = physics.Ladder(id);
            return shape[1].Y - shape[0].Y > Math.Abs(shape[1].X - shape[0].X);
        });
        var foot = on.Icefall.Mountain.Route.Layout.Ladders.First(ladder => ladder.Id == wall).From;
        physics.Stand(Player, foot - 1, true);
        on.Look.Face(on.Trail.Heading(physics.Climber(Player).X));
        // W held, as the game sends it: the sink works it into a walk to the ladder and up it; and the
        // jumar slid up the rope with Space, which holds them back otherwise.
        var sink = new FirstPersonSink(on.Queue.Send, new RouteSteering(new PhysicsSlope(physics)), Player, on.Player);
        sink.Send(new Walk(Player, Direction.Up));
        sink.Send(new Jumar(Player, true));
        for (var frame = 0; frame < 200 && physics.Climber(Player).Ladder is null; frame++)
        {
            on.Player.Update();
            sink.Update();
            on.Climb.Advance(0.05);
        }
        Assert.Equal(wall, physics.Climber(Player).Ladder);

        on.Look.Face(on.Player.Heading + Math.PI);
        on.Player.Update();

        Assert.Equal(1, on.Player.Way);
        Assert.Equal(-1, on.Player.LookWay);
    }
}
