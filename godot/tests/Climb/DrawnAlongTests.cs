using Everest.Agents;
using Everest.Core.Climb;
using Everest.Physics;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>How far along a climber is drawn (#451): straight over a ladder across a crevasse, where
/// the ground's nearest point stood still at one lip and then leapt to the other.</summary>
public class DrawnAlongTests
{
    private const string Player = "player";

    [Fact]
    public void OverALadderAcrossACrevasseItGoesSteadilyFromOneEndToTheOtherWhereTheGroundsLeaps()
    {
        var icefall = new TestIcefall(alone: true);
        var physics = icefall.Physics;
        var drawn = new DrawnAlong(physics, icefall.Mountain.Route.Layout.Ladders);
        var ladder = icefall.Mountain.Route.Layout.Ladders.First(one =>
        {
            var shape = physics.Ladder(one.Id);
            var (dx, dy) = (shape[1].X - shape[0].X, shape[1].Y - shape[0].Y);
            return Math.Abs(dy) < 0.2 * Math.Abs(dx) && one.To - one.From > 10;
        });
        var sherpa = icefall.Mountain.Scenario(1, training: false, alone: true).Npcs![0];
        // Pemba well out of the way, so the player crosses alone.
        physics.Stand(sherpa, ladder.To + 60, true);
        physics.Stand(Player, ladder.From - 1, true);
        var feet = new Footwork(physics, Player);

        var (drawnLeap, groundLeap) = (0.0, 0.0);
        var (last, lastGround) = (drawn.Of(Player), physics.Along(Player));
        var (onIt, off) = (false, false);
        for (var step = 0; step < 4000 && !off; step++)
        {
            icefall.Expedition.Advance(feet.Actions(RouteWay.Up));
            var (now, ground) = (drawn.Of(Player), physics.Along(Player));
            if (physics.Climber(Player).Ladder == ladder.Id)
            {
                onIt = true;
                Assert.InRange(now, ladder.From, ladder.To);
                Assert.True(now >= last - 1e-6, $"drawn back from {last} to {now} m");
                drawnLeap = Math.Max(drawnLeap, now - last);
                groundLeap = Math.Max(groundLeap, Math.Abs(ground - lastGround));
            }
            else if (onIt)
            {
                off = true;
            }
            else
            {
                Assert.Equal(ground, now);
            }
            (last, lastGround) = (now, ground);
        }

        Assert.True(off, $"never crossed the ladder {ladder.Id} from {ladder.From} to {ladder.To} m");
        Assert.True(groundLeap > 5, $"the ground's measure leapt only {groundLeap} m");
        Assert.True(drawnLeap < 2, $"drawn leapt {drawnLeap} m at a step over {ladder.To - ladder.From} m of ground");
        Assert.Equal(physics.Along(Player), drawn.Of(Player));
    }
}
