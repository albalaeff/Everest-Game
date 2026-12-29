using System.Numerics;
using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Crowds;

public class ClothTests
{
    private const float Tick = 1f / 60;

    [Fact]
    public void FreeEdgeFollowsTheFoldThenSwingsForwardAsTheWearerStops()
    {
        var panel = new Cloth();
        panel.Step(Tick, default, default, 0);
        for (int i = 0; i < 8; i++) panel.Step(Tick, Vector2.UnitY, default, 0);
        Assert.True(panel.Tip.Y < panel.Fold.Y && panel.Fold.Y < 0);
        for (int i = 0; i < 80; i++) panel.Step(Tick, Vector2.UnitY, default, 0);
        for (int i = 0; i < 8; i++) panel.Step(Tick, default, default, 0);
        Assert.True(panel.Tip.Y > .001f);
        for (int i = 0; i < 120; i++) panel.Step(Tick, default, default, 0);
        Assert.True(panel.Tip.Length() < .0001f);
    }

    [Fact]
    public void FoldAndTipRemainTetheredThroughAnAbruptReversal()
    {
        var panel = new Cloth();
        for (int i = 0; i < 100; i++)
        {
            panel.Step(i % 7 == 0 ? .096f : Tick, new(i % 2 == 0 ? 6 : -6, i % 3 - 1), new(1, 1), .5f);
            Assert.True(panel.Fold.Length() <= .01501f);
            Assert.True(Vector2.Distance(panel.Fold, panel.Tip) <= .02201f);
        }
    }

    [Fact]
    public void AReusedPoseOrALongPauseCannotCarryOverTheOldSwing()
    {
        var panel = new Cloth();
        for (int i = 0; i < 30; i++) panel.Step(Tick, default, Vector2.UnitX, 0);
        Assert.True(panel.Tip.X > .001f);
        panel.Step(.5f, new(25, 2), default, 0);
        Assert.Equal(Vector2.Zero, panel.Tip);
        Assert.Equal(Vector2.Zero, panel.Fold);
        panel = default;
        panel.Step(Tick, default, default, 0);
        Assert.Equal(Vector2.Zero, panel.Tip);
    }

    [Fact]
    public void RainWeighsDownTheWrapAndFrameRateDoesNotChangeItsRestingShape()
    {
        static Vector2 Blow(int hz, float rain)
        {
            var panel = new Cloth();
            for (int i = 0; i < hz * 2; i++) panel.Step(1f / hz, default, Vector2.UnitX, rain);
            return panel.Tip;
        }
        Vector2 dry = Blow(60, 0), wet = Blow(60, 1);
        Assert.True(wet.X > 0 && wet.X < dry.X);
        Assert.True(Vector2.Distance(dry, Blow(30, 0)) < .00015f);
        Assert.True(Vector2.Distance(dry, Blow(144, 0)) < .00015f);
    }
}
