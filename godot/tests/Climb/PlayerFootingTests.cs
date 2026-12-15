using Everest.Core.Climb;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The player's footing (#338): today's `free-footing.test.ts` → "the player's footing", on
/// the Icefall's own physics.</summary>
public class PlayerFootingTests
{
    private const string Player = "player";

    /// <summary>A glacier whose ground goes as far as it's told, and is clear or not.</summary>
    private sealed class Ground(double reach, bool clear) : IFreeFooting
    {
        public List<(Point From, Point To, double Side)> Asked { get; } = [];

        public bool ClearAlong(Point from, Point to, double side)
        {
            Asked.Add((from, to, side));
            return clear;
        }

        public double Reach(Point at, double side, int way, double horizon) => side + way * Math.Min(reach, horizon);

        public Everest.Core.Level.Spot Spot(Point at, double side) => new(side, at.Y, -at.X);
    }

    [Fact]
    public void StandsWhereThePhysicsHasThemAcrossTheGlacierAndWalksAcrossItNowhereTillTheLevelIsBuilt()
    {
        var icefall = new TestIcefall(alone: true);
        icefall.Physics.Stand(Player, 20, false);
        var footing = new PlayerFooting(icefall.Physics, Player);

        Assert.Equal(0, footing.Side);
        Assert.False(footing.OffTrail);
        Assert.False(footing.OnLine);
        Assert.Equal(0, footing.Reach(1));
        Assert.True(footing.ClearAlong(1));

        var ground = new Ground(3, false);
        footing.Ready(ground);

        Assert.Equal(3, footing.Reach(1));
        Assert.Equal(-3, footing.Reach(-1));
        // On the trail the route's line is the ground: only off it does the glacier stop a walk along.
        Assert.True(footing.ClearAlong(1));
        Assert.Empty(ground.Asked);

        icefall.Expedition.Advance([new Across(Player, 1, 3)]);
        for (var step = 0; step < 5 * 20; step++)
        {
            icefall.Expedition.Advance();
        }

        Assert.Equal(3, footing.Side, 9);
        Assert.True(footing.OffTrail);
        Assert.False(footing.ClearAlong(1));
        var (from, to, side) = Assert.Single(ground.Asked);
        Assert.Equal(icefall.Physics.Terrain.Point(20), from);
        Assert.Equal(icefall.Physics.Terrain.Point(20.6), to);
        Assert.Equal(3, side, 9);
    }

    [Fact]
    public void IsHeldOnTheRoutesLineOffItsFeet()
    {
        var icefall = new TestIcefall(alone: true);
        icefall.Physics.Stand(Player, 66, true);
        var footing = new PlayerFooting(icefall.Physics, Player);

        icefall.Physics.Upset(Player, icefall.Expedition.Step);

        Assert.True(footing.OnLine);
    }
}
