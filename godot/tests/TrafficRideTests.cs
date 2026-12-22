using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class TrafficRideTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void LeftBendLoadsRightSideAndInnerFrontTurnsMore(int hz)
    {
        const float radius = 8, speed = 4;
        float dt = 1f / hz;
        var ride = new TrafficRide();
        var inside = new TrafficRide.Wheel(-.9f, true);
        var outside = new TrafficRide.Wheel(.9f, true);
        var rear = new TrafficRide.Wheel(-.9f, false);
        float turn = speed * dt / radius;
        for (int i = 0; i < hz; i++)
        {
            ride.Step(speed, turn, dt);
            inside.Step((radius - .9f) * turn, -2.78f * turn, speed * dt, turn, dt);
            outside.Step((radius + .9f) * turn, -2.78f * turn, speed * dt, turn, dt);
            rear.Step((radius - .9f) * turn, 0, speed * dt, turn, dt);
        }
        Assert.InRange(ride.Roll, -.012f, -.004f);
        Assert.Equal(MathF.Atan2(2.78f, radius - .9f), inside.Steer, 4);
        Assert.Equal(MathF.Atan2(2.78f, radius + .9f), outside.Steer, 4);
        Assert.Equal(0f, rear.Steer);
        float angle = inside.Steer;
        float spin = inside.Spin;
        inside.Step(0, 0, 0, 0, dt);
        Assert.Equal(angle, inside.Steer);
        Assert.Equal(spin, inside.Spin);
        inside.Step(-.07f, .02f, -.08f, -.01f, dt);
        Assert.True(inside.Steer > 0);
        Assert.True(inside.Spin < spin);
    }

    [Fact]
    public void EachHubKeepsItsOwnPhaseThroughALapAndExcludesSidewaysScrub()
    {
        var left = new TrafficRide.Wheel(-.9f, false);
        var right = new TrafficRide.Wheel(.9f, false);
        const float dt = 1f / 60;
        for (int i = 0; i < 13; i++)
        {
            left.Step(.18f, .03f, .19f, .012f, dt);
            right.Step(.20f, .03f, .19f, .012f, dt);
        }
        Assert.Equal(2.34f / .38f, left.Spin, 4);
        Assert.Equal(2.60f / .38f - MathF.Tau, right.Spin, 4);
        float residual = right.Spin;
        right.Step(-.20f, 0, -.19f, -.012f, dt);
        Assert.Equal(residual - .20f / .38f, right.Spin, 4);
    }

    [Fact]
    public void IndicatorsBlinkFromFirstLockAndCancelWhenTheWheelStraightens()
    {
        var ride = new TrafficRide();
        const float dt = 1f / 60;
        ride.Indicate(.08f, dt);
        Assert.Equal(0f, ride.TurnSignal);
        ride.Indicate(.18f, dt);
        Assert.Equal(-1f, ride.TurnSignal);
        for (int i = 0; i < 24; i++) ride.Indicate(.09f, dt);
        Assert.Equal(0f, ride.TurnSignal);
        for (int i = 0; i < 24; i++) ride.Indicate(.09f, dt);
        Assert.Equal(-1f, ride.TurnSignal);
        ride.Indicate(-.24f, dt);
        Assert.Equal(1f, ride.TurnSignal);
        ride.Indicate(.02f, dt);
        Assert.Equal(0f, ride.TurnSignal);
    }

    [Fact]
    public void BrakeDiveSettlesAtRestAndHardTurnsStayWithinArchClearance()
    {
        var ride = new TrafficRide();
        const float dt = 1f / 60;
        for (int i = 1; i <= 60; i++) ride.Step(2.4f * i * dt, -.08f, dt);
        Assert.False(ride.Braking);
        Assert.True(ride.Pitch > 0);
        for (int i = 17; i >= 0; i--) ride.Step(8 * i * dt, -.08f, dt);
        Assert.True(ride.Braking);
        Assert.True(ride.Pitch < 0);
        Assert.True(ride.Roll > 0);
        Assert.True(MathF.Abs(ride.Pitch) * 1.39f + ride.Roll * .9f < .025f);
        for (int i = 0; i < 120; i++) ride.Step(0, 0, dt);
        Assert.False(ride.Braking);
        Assert.Equal(0f, ride.Pitch, 5);
        Assert.Equal(0f, ride.Roll, 5);
    }
}
