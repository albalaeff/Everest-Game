using Everest.Agents;
using Everest.Core.Climb;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The assisted body walking off the fixed rope across the glacier and back onto it (#338):
/// its careful footwork clips it wherever a rope is within reach, so without its cowstails off it
/// went no further than a cowstail's reach from the rope.</summary>
public class OffTheRopeTests
{
    private const string Player = "player";

    /// <summary>Along the route where a fixed rope runs: the player stands clipped to it.</summary>
    private const double Roped = 30;

    private sealed class ABody
    {
        public ABody()
        {
            Physics.Stand(Player, Roped, true);
            Footwork = new Footwork(Physics, Player);
            Rope = new OffTheRope(Physics, Player);
        }

        public TestIcefall Icefall { get; } = new(alone: true);

        public SlopePhysics Physics => Icefall.Physics;

        public Footwork Footwork { get; }

        public OffTheRope Rope { get; }

        public ClimberView View => Physics.Climber(Player);

        /// <summary>Plays <paramref name="seconds"/> of the body's footwork standing, with the walk
        /// across sent first, through the cowstails off the rope or the footwork's own.</summary>
        public void Play(double seconds, Across? across = null, bool offTheRope = true, Func<bool>? until = null, bool? pushing = null)
        {
            var first = across is null ? new List<GameAction>() : [across];
            var aside = pushing ?? across is { Share: not 0 };
            for (var step = 0; step < seconds * 20 && until?.Invoke() != true; step++)
            {
                var actions = Footwork.Actions(null);
                var body = offTheRope ? Rope.Step(actions, aside) : actions;
                Icefall.Expedition.Advance([.. first, .. body]);
                first = [];
            }
        }
    }

    [Fact]
    public void TheCarefulFootworkAloneKeepsThemWithinACowstailsReachOfTheRope()
    {
        var a = new ABody();
        Assert.NotNull(a.View.First);

        a.Play(6, new Across(Player, 1, 6), offTheRope: false);

        Assert.Equal(Slope.RopeSide + 0.8, a.View.Side, 6);
        Assert.Equal(HeldBack.Cowstail, a.View.HeldBack);
        Assert.NotNull(a.View.First);
    }

    [Fact]
    public void WalkedAwayFromTheRopeTheirCowstailsComeOffAndStayOffTillTheyStandBackWithinReach()
    {
        var a = new ABody();
        Assert.NotNull(a.View.First);
        Assert.NotNull(a.View.Second);

        // Held back at a cowstail's reach, they stand while their hands unclip, the walk stopped.
        a.Play(6, new Across(Player, 1, 6), until: () => a.Rope.Off);
        Assert.Equal(Slope.RopeSide + 0.8, a.View.Side, 6);
        Assert.True(a.Rope.Unclipping);
        a.Play(OffTheRope.Unclip, new Across(Player, 0, a.View.Side), until: () => !a.Rope.Unclipping);
        Assert.False(a.Rope.Unclipping);
        Assert.Null(a.View.First);
        a.Play(6, new Across(Player, 1, 6));

        Assert.True(a.Rope.Off);
        Assert.Null(a.View.First);
        Assert.Null(a.View.Second);
        Assert.Equal(6, a.View.Side, 6);

        // Walking back across the trail, nothing clips them on in passing.
        a.Play(6, new Across(Player, -1, -2));
        Assert.Equal(-2, a.View.Side, 6);
        Assert.Null(a.View.First);
        Assert.True(a.Rope.Off);

        // Back beside the rope, standing, the careful climber's clips.
        a.Play(2, new Across(Player, 1, Slope.RopeSide));
        a.Play(6);
        Assert.False(a.Rope.Off);
        Assert.NotNull(a.View.First);
        Assert.NotNull(a.View.Second);
    }

    [Fact]
    public void PushingOnAcrossTheTrailTheyClipNothingAgainWhileTheyStandToUnclip()
    {
        var a = new ABody();

        // To the left of the rope a cowstail's reach is still on the trail.
        a.Play(6, new Across(Player, -1, -6), until: () => a.Rope.Off);
        Assert.Equal(Slope.RopeSide - 0.8, a.View.Side, 6);
        Assert.True(a.View.OnTrail);
        a.Play(OffTheRope.Unclip, pushing: true, until: () => !a.Rope.Unclipping);
        a.Play(0.5, pushing: true);
        Assert.True(a.Rope.Off);
        Assert.Null(a.View.First);
        Assert.Null(a.View.Clipping);

        a.Play(6, new Across(Player, -1, -6));
        Assert.Equal(-6, a.View.Side, 6);
        Assert.Null(a.View.First);
    }
}
