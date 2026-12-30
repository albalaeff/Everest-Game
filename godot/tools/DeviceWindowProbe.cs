using System.Collections.Generic;
using System.Reflection;
using Everest.Climbing;
using Everest.Core.Devices;
using Everest.Devices;
using Everest.Simulation;
using Godot;

namespace Everest;

public partial class DeviceWindowProbe : Node
{
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly FieldInfo Faces = typeof(HeldDevices).GetField("_faces", InstanceFields)!;
    private static readonly FieldInfo Meter = typeof(MeterFace).GetField("_meter", InstanceFields)!;
    private static readonly FieldInfo Presses = typeof(DeviceFace).GetField("_presses", InstanceFields)!;

    private static DeviceFace Face(Node devices)
        => ((Dictionary<HandDevice, DeviceFace>)Faces.GetValue(devices)!)[HandDevice.Wind];

    public bool MeterOn(Node devices) => ((MeterScreens)Meter.GetValue(Face(devices))!).On;

    public bool HoldingPower(Node devices)
        => Presses.GetValue(Face(devices)) is CapPresses presses && presses.Holding?.Cap == "power";

    public string Selected(Node node)
    {
        var climb = (Climb)node;
        return climb.Rules.Devices.Hand(climb.Player).Device?.ToString() ?? "None";
    }

    public bool MeterReady(Node node)
    {
        var climb = (Climb)node;
        var hand = climb.Rules.Devices.Hand(climb.Player);
        return DeviceHold.CanPress(HandDevice.Wind, hand.Device, DeviceHold.Shown(hand, DeviceHold.Pace));
    }

    public double Outgoing(Node node)
    {
        var climb = (Climb)node;
        var hand = climb.Rules.Devices.Hand(climb.Player);
        return hand.Device != HandDevice.Wind &&
            DeviceHold.Shown(hand, DeviceHold.Pace) is { Kind: HandDevice.Wind } previous ? previous.Out : 0;
    }
}
