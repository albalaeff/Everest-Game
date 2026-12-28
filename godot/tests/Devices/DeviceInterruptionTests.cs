using Everest.Core.Devices;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Devices;

public sealed class DeviceInterruptionTests
{
    [Theory]
    [InlineData(false, 0.0)]
    [InlineData(false, 0.2)]
    [InlineData(true, 0.0)]
    [InlineData(true, 0.2)]
    public void TakingTheMeterAwayCancelsItsPressedPowerCap(bool swap, double awaySeconds)
    {
        const HandDevice meter = HandDevice.Wind;
        var caps = new CapPresses(new Dictionary<string, double> { ["power"] = MeterScreens.OffSeconds });
        var down = new HashSet<string> { "power" };
        var released = new HashSet<string>();
        var held = new HandView(meter, null, DeviceHold.Pace.Out, null);
        var shown = DeviceHold.Shown(held, DeviceHold.Pace);
        Assert.Equal([("power", CapPress.Down)], caps.Step(down, 0.2, DeviceHold.CanPress(meter, held.Device, shown)));

        var moving = new HandView(swap ? HandDevice.Tracker : null, meter, awaySeconds, null);
        var goingAway = DeviceHold.Shown(moving, DeviceHold.Pace);
        Assert.Empty(caps.Step(released, 0.01, DeviceHold.CanPress(meter, moving.Device, goingAway)));
        Assert.Null(caps.Holding);

        Assert.Equal([("power", CapPress.Down)], caps.Step(down, 0.2, DeviceHold.CanPress(meter, held.Device, shown)));
        Assert.Equal([("power", CapPress.Up)], caps.Step(released, 0.1, DeviceHold.CanPress(meter, held.Device, shown)));
    }

    [Fact]
    public void AnInterruptedSosNeedsAFreshFullHold()
    {
        var caps = new CapPresses(new Dictionary<string, double> { ["sos"] = 3 });
        var down = new HashSet<string> { "sos" };
        var released = new HashSet<string>();
        Assert.Equal([("sos", CapPress.Down)], caps.Step(down, 2.9));

        caps.Cancel();

        Assert.Null(caps.Holding);
        Assert.Empty(caps.Step(released, 0.1));
        Assert.Equal([("sos", CapPress.Down)], caps.Step(down, 0.2));
        Assert.Empty(caps.Step(down, 2.7));
        Assert.Equal([("sos", CapPress.Long)], caps.Step(down, 0.2));
        Assert.Empty(caps.Step(released, 0.1));
    }

    [Fact]
    public void InterruptingTheMeterPowerPressDoesNotTriggerItsShortAction()
    {
        var caps = new CapPresses(new Dictionary<string, double> { ["power"] = MeterScreens.OffSeconds });
        var down = new HashSet<string> { "power" };
        var released = new HashSet<string>();
        Assert.Equal([("power", CapPress.Down)], caps.Step(down, 0.2));

        caps.Cancel();

        Assert.Empty(caps.Step(released, 0.1));
        Assert.Equal([("power", CapPress.Down)], caps.Step(down, 0.2));
        Assert.Equal([("power", CapPress.Up)], caps.Step(released, 0.1));
    }
}
