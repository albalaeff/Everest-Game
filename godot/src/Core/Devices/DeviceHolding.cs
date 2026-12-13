using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>Where a device is from the eyes, in metres (x to the right, y up, z back, so ahead is
/// −z), and how it's turned there.</summary>
public readonly record struct DevicePlace(V3 At, Quat Turn);

/// <summary>
/// Where the device in hand is (#486, today's <c>HeldDevices</c>' places, #326): taken out from where
/// it's carried, the radio from the chest harness, the weather meter from the chest pocket, the
/// tracker from the pack's left shoulder strap, the watch on the left wrist, and held up in front of
/// the eyes to be read, the radio brought to the mouth to be talked into; put back the same way.
/// Where it's carried is in the frame of the head turned about the vertical but not tipped (the
/// chest doesn't tip with the eyes); where it's held, in the eyes' own frame.
/// </summary>
public static class DeviceHolding
{
    /// <summary>How far it rises on its way, in metres.</summary>
    public const double Arc = 0.07;

    private sealed record Places(DevicePlace Carried, DevicePlace Held, DevicePlace? Talked = null);

    private static readonly Dictionary<HandDevice, Places> All = new()
    {
        [HandDevice.Radio] = new(Place(new V3(0, -0.36, -0.17), new V3(0, Math.PI, 0)),
            Facing(new V3(0.048, -0.05, -0.31), new V3(-0.14, 0, -0.05)),
            Facing(new V3(0.035, -0.135, -0.16), new V3(-0.25, 0.1, -0.1))),
        [HandDevice.Gps] = new(Place(new V3(-0.25, -0.64, -0.05), new V3(0, -Math.PI / 2, -Math.PI / 2)),
            Facing(new V3(-0.02, -0.07, -0.25), new V3(-0.2, 0.05, 0.3))),
        [HandDevice.Wind] = new(Place(new V3(0.09, -0.36, -0.1), new V3(0, Math.PI, 0)),
            Facing(new V3(0.042, -0.045, -0.285), new V3(-0.12, 0, -0.06))),
        [HandDevice.Tracker] = new(Place(new V3(-0.13, -0.25, -0.12), new V3(0.2, Math.PI, 0)),
            Facing(new V3(0.04, -0.042, -0.255), new V3(-0.12, 0, -0.06))),
    };

    /// <summary>Where the device <paramref name="kind"/> is in the world: the eyes at
    /// <paramref name="eyes"/> looking <paramref name="yaw"/> about the vertical and
    /// <paramref name="pitch"/> up from the level; <paramref name="share"/> of the way between where
    /// it's carried and where it's held (already eased), rising a little as it comes;
    /// <paramref name="talking"/> of the way to the mouth; held <paramref name="raised"/> metres higher.</summary>
    public static DevicePlace Pose(HandDevice kind, V3 eyes, double yaw, double pitch, double share, double talking = 0, double raised = 0)
    {
        var places = All[kind];
        var turned = Quat.FromAxisAngle(V3.Up, yaw);
        var looking = Quat.FromEuler(pitch, yaw, 0, EulerOrder.Yxz);
        var carried = places.Carried.At.Rotated(turned) + eyes;
        var heldAt = places.Held.At + new V3(0, raised, 0);
        var heldTurn = places.Held.Turn;
        if (places.Talked is { } talked && talking > 0)
        {
            heldAt = heldAt.Lerp(talked.At, talking);
            heldTurn = heldTurn.Slerp(talked.Turn, talking);
        }
        heldAt = heldAt.Rotated(looking) + eyes;
        heldTurn = looking * heldTurn;
        var at = carried.Lerp(heldAt, share) + V3.Up.Rotated(looking) * (Arc * Math.Sin(Math.PI * share));
        return new DevicePlace(at, (turned * places.Carried.Turn).Slerp(heldTurn, share));
    }

    /// <summary>How far out it is, eased as today's <c>smootherstep</c> eases it.</summary>
    public static double Eased(double share)
    {
        var x = Math.Clamp(share, 0, 1);
        return x * x * x * (x * (x * 6 - 15) + 10);
    }

    /// <summary>A place turned by <paramref name="turn"/>, in radians about x, y and z.</summary>
    private static DevicePlace Place(V3 at, V3 turn) => new(at, Quat.FromEuler(turn.X, turn.Y, turn.Z));

    /// <summary>A place in the eyes' frame, the device's face turned to the eyes, its top up, then
    /// tipped by <paramref name="tilt"/>, in radians about its own x, y and z: its top away a little,
    /// as one holds a thing to read it.</summary>
    private static DevicePlace Facing(V3 at, V3 tilt)
    {
        // As three.js's lookAt from the eyes to the point: its z back towards the eyes.
        var z = (-at).Normalized();
        var x = V3.Up.Cross(z).Normalized();
        var y = z.Cross(x);
        var look = Quat.FromRotation(Affine.Basis(x, y, z));
        return new DevicePlace(at, look * Quat.FromEuler(tilt.X, tilt.Y, tilt.Z));
    }
}
