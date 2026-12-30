using System.Numerics;
using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests.Crowds;

public class TravellerClothTests
{
    private const float Dt = 1f / 60;

    [Fact]
    public void AStopReleasesTheHemAndItComesToRest()
    {
        var panel = new TravellerCloth();
        panel.Step(Dt, default, default, default, 0);
        for (int i = 0; i < 12; i++) panel.Step(Dt, Vector2.UnitY * 4, default, default, 0);
        Assert.True(panel.Edge.Y < panel.Fold.Y && panel.Fold.Y < 0);
        for (int i = 0; i < 60; i++) panel.Step(Dt, Vector2.UnitY * 4, default, default, 0);
        for (int i = 0; i < 12; i++) panel.Step(Dt, default, default, default, 0);
        Assert.True(panel.Edge.Y > .0005f);
        for (int i = 0; i < 120; i++) panel.Step(Dt, default, default, default, 0);
        Assert.True(panel.Edge.Length() < .00001f && panel.Fold.Length() < .00001f);
    }

    [Fact]
    public void TurningInPlacePullsOppositeSidesInDifferentDirections()
    {
        var left = new TravellerCloth();
        var right = new TravellerCloth();
        for (int i = 0; i <= 6; i++)
        {
            var side = Vector2.Transform(new(.16f, 0), Matrix3x2.CreateRotation(i * .06f));
            left.Step(Dt, default, -side, default, 0);
            right.Step(Dt, default, side, default, 0);
        }
        Assert.True(left.Edge.Y > .0005f);
        Assert.Equal(-left.Edge, right.Edge);
    }

    [Fact]
    public void AGripChangeAndAFrameHitchCannotThrowClothOffTheBody()
    {
        var panel = new TravellerCloth();
        for (int i = 0; i < 96; i++)
        {
            float x = i % 4 < 2 ? 1 : -1;
            panel.Step(i % 9 == 0 ? .1f : Dt, new(x * 6, -2), new(x * .3f, .2f), new(-7, 2), .4f);
            Assert.InRange(panel.Edge.Length(), 0, .0111f);
            Assert.InRange(panel.Fold.Length(), 0, .0046f);
        }
        panel.Step(.6f, new(15, 3), default, default, 0);
        Assert.Equal(Vector2.Zero, panel.Edge);
        Assert.Equal(Vector2.Zero, panel.Fold);
        panel.Step(Dt, default, new(.7f, 0), default, 0);
        Assert.Equal(Vector2.Zero, panel.Edge);
    }

    [Fact]
    public void WindAndWetWeightRespectTheCutAtDifferentSamplingRates()
    {
        static float Drift(int hz, float wet, bool sleeve)
        {
            var panel = new TravellerCloth();
            for (int i = 0; i < 2 * hz; i++)
                panel.Step(1f / hz, default, default, new(2, 0), wet, sleeve);
            return panel.Edge.X;
        }
        float dry = Drift(60, 0, false);
        Assert.InRange(Drift(60, 1, false), .0001f, dry * .9f);
        Assert.InRange(Drift(60, 0, true), .0001f, dry * .8f);
        Assert.InRange(MathF.Abs(dry - Drift(30, 0, false)), 0, .0001f);
        Assert.InRange(MathF.Abs(dry - Drift(144, 0, false)), 0, .0001f);
    }
}
