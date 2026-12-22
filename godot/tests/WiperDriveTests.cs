using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class WiperDriveTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void ReachesFullStrokeAndParksOnExit(int hz)
    {
        var motor = new WiperDrive();
        float dt = 1f / hz;
        motor.Step(dt, false, 1);
        motor.Step(dt, true, 0);
        Assert.Equal(0f, motor.Phase);
        float highest = 0, last = WiperDrive.RestAngle;
        for (int i = 0; i < hz * 2; i++)
        {
            motor.Step(dt, i < hz / 3, 1);
            highest = Math.Max(highest, motor.Angle);
            Assert.InRange(Math.Abs(motor.Angle - last), 0, 4.7f * dt);
            last = motor.Angle;
        }
        Assert.Equal(WiperDrive.RestAngle, motor.Angle);
        Assert.InRange(highest, WiperDrive.RestAngle + WiperDrive.Throw - .006f, 1.434f);
        Assert.True(motor.SincePark > 1);
    }

    [Fact]
    public void LightRainDelaysTheNextSweepAndDryGlassDoesNotRestart()
    {
        var motor = new WiperDrive();
        for (int i = 0; i < 120; i++) motor.Step(1f / 60, true, .2f);
        Assert.Equal(0f, motor.Phase);
        for (int i = 0; i < 70; i++) motor.Step(1f / 60, true, .2f);
        Assert.True(motor.Phase > 0);
        for (int i = 0; i < 360; i++) motor.Step(1f / 60, true, 0);
        Assert.Equal(0f, motor.Phase);
    }
}
