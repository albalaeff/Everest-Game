using Everest.Core.Devices;
using Xunit;

namespace Everest.Tests.Devices;

public sealed class DeviceInterruptionTests
{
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
