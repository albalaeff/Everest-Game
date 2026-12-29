using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class ExpeditionHandlingTests
{
    private const float Tick = 1f / 60;

    [Fact]
    public void ParkingKeepsFullLockAndRoadSpeedLeavesRoomToMeterATurn()
    {
        static float Hold(float speed, int ticks)
        {
            float angle = 0;
            for (int i = 0; i < ticks; i++)
                angle = ExpeditionHandling.Steer(angle, 1, speed, Tick);
            return angle;
        }

        Assert.Equal(.586f, Hold(0, 60), 5);
        Assert.Equal(.586f / (1 + .0078f * 4), Hold(2, 60), 5);
        Assert.True(Hold(6, 60) > Hold(14, 60));
        Assert.True(Hold(14, 60) > Hold(22, 60));
        float full = Hold(22, 60);
        Assert.InRange(full, .05f, .07f);
        Assert.Equal(full / 2, Hold(22, 5), 5);
        Assert.Equal(full, Hold(22, 10), 5);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void ReversingUnwindsPromptlyAndReleaseReturnsToCentre(int hz)
    {
        float dt = 1f / hz;
        float left = 0, right = 0;
        for (int i = 0; i < hz / 6; i++)
        {
            left = ExpeditionHandling.Steer(left, 1, 14, dt);
            right = ExpeditionHandling.Steer(right, -1, 14, dt);
        }
        Assert.Equal(left, -right);
        Assert.InRange(left, .14f, .15f);
        float back = ExpeditionHandling.Steer(left, -1, 14, dt);
        Assert.True(left - back > ExpeditionHandling.Steer(0, 1, 14, dt));
        for (int i = 0; i < hz / 5; i++)
            back = ExpeditionHandling.Steer(back, 0, 14, dt);
        Assert.Equal(0f, back);
    }

    [Fact]
    public void OnlyTheLightlyLoadedRearServiceBrakeYieldsToCornering()
    {
        const float load = 1500, grip = .94f;
        float request = ExpeditionHandling.ServiceBrake(true, load, grip, .1f);
        Assert.Equal(load * grip, request * 4800, 2);
        Assert.Equal(.71f, ExpeditionHandling.ServiceBrake(true, 4500, grip, -.1f));
        Assert.Equal(1f, ExpeditionHandling.ServiceBrake(false, load, grip, .1f));
        var stock = Tyre.Forces(load, 14, 1, 0, .71f, grip);
        var turn = Tyre.Forces(load, 14, 1, 0, request, grip);
        Assert.True(turn.Along < 0 && turn.Across < stock.Across);
        Assert.InRange(Math.Sqrt(turn.Along * turn.Along + turn.Across * turn.Across), 1409.99, 1410.01);
        Assert.Equal(Tyre.Forces(load, 14, 0, 0, .71f, grip).Along,
            Tyre.Forces(load, 14, 0, 0, request, grip).Along, 5);
    }

    [Fact]
    public void UnevenStraightStopsKeepStockBiasAndSmallCorrectionsBlendIt()
    {
        const float grip = .57f;
        const float load = 800;
        Assert.Equal(.71f, ExpeditionHandling.ServiceBrake(true, load, grip, 0));
        float full = ExpeditionHandling.ServiceBrake(true, load, grip, .06f);
        float part = ExpeditionHandling.ServiceBrake(true, load, grip, -.03f);
        Assert.Equal((full + .71f) / 2, part, 5);
        Assert.True(Tyre.Forces(load, -6, 0, 0, part, grip).Along > 0);
        Assert.Equal(0f, ExpeditionHandling.ServiceBrake(true, 0, grip, .08f));
    }

    [Fact]
    public void HandbrakeBreakawayNeedsLowGripForwardMotionAndSteering()
    {
        const float loose = ExpeditionHandling.OffRoadGrip;
        Assert.Equal(.94f, ExpeditionHandling.RearGrip(.94f, 14, .2f));
        Assert.Equal(loose, ExpeditionHandling.RearGrip(loose, 14, 0));
        Assert.Equal(loose, ExpeditionHandling.RearGrip(loose, -6, .2f));
        Assert.Equal(loose, ExpeditionHandling.RearGrip(loose, 3, .2f));
        float slide = ExpeditionHandling.RearGrip(loose, 14, .2f);
        Assert.Equal(slide, ExpeditionHandling.RearGrip(loose, 14, -.2f));
        Assert.InRange(slide, .49f, .50f);
        float entering = ExpeditionHandling.RearGrip(loose, 5, .08f);
        Assert.True(slide < entering && entering < loose);
    }

    [Theory]
    [InlineData(2f)]
    [InlineData(8f)]
    [InlineData(14f)]
    [InlineData(22f)]
    public void CrossingCentreUsesTheRemainingTimeAtTheNewTurnRate(float speed)
    {
        // Same correction, sampled as a single tick or split exactly at neutral.
        foreach (int hz in new[] { 30, 60, 120 })
        foreach (int direction in new[] { -1, 1 })
        {
            float dt = 1f / hz;
            float start = direction * .4f;
            float halfUnwind = start - ExpeditionHandling.Steer(start, 0, speed, dt / 2);
            float across = ExpeditionHandling.Steer(halfUnwind, -direction, speed, dt);
            float fromCentre = ExpeditionHandling.Steer(0, -direction, speed, dt / 2);
            Assert.Equal(fromCentre, across, 5);
            Assert.Equal(0f, ExpeditionHandling.Steer(halfUnwind, 0, speed, dt));
        }
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void LooseRearTyresBuildBreakawayIndependentlyAndReleaseImmediately(int hz)
    {
        float dt = 1f / hz;
        const float dry = ExpeditionHandling.OffRoadGrip, wet = dry - .20f;
        var left = new ExpeditionHandling.RearSlip();
        var right = new ExpeditionHandling.RearSlip();
        float first = left.Apply(wet, true, 14, .2f, dt);
        Assert.Equal(wet * (1 - .13f * 6 * dt), first, 5);
        for (int i = 1; i < hz / 6; i++) left.Apply(wet, true, 14, .2f, dt);
        Assert.Equal(wet * .87f, left.Apply(wet, true, 14, .2f, dt), 5);
        Assert.Equal(first, right.Apply(wet, true, 14, -.2f, dt));

        // Same numerical grip on a paved contact must never imply loose ground.
        Assert.Equal(dry, left.Apply(dry, false, 14, .2f, dt));
        Assert.Equal(first, left.Apply(wet, true, 14, .2f, dt));
        Assert.Equal(wet, left.Apply(wet, true, -6, .2f, dt));
        Assert.Equal(first, left.Apply(wet, true, 14, .2f, dt));
        Assert.Equal(wet, left.Apply(wet, true, 14, 0, dt));
        Assert.Equal(first, left.Apply(wet, true, 14, .2f, dt));
        Assert.Equal(wet, left.Apply(wet, false, 14, .2f, dt));
    }
}
