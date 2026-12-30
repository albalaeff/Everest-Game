using System;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>How long a device takes to come out and to go back, and how long a climber talks into
/// the radio after a phrase, in seconds.</summary>
public readonly record struct HoldPace(double Out, double Away, double Talk);

/// <summary>What the picture shows of the hand: the device, how far out it is, 0 to 1, and whether
/// it's talked into.</summary>
public readonly record struct InHand(HandDevice Kind, double Out, bool Talking);

/// <summary>
/// A device on its way out of where it's carried, in the hand, and on its way back (#486, today's
/// <c>DeviceHold</c>, #271), from the hand as the core's <c>Devices</c> rule has it: what's in it,
/// what was, and for how long. It comes out over <see cref="HoldPace.Out"/> seconds and goes back
/// over <see cref="HoldPace.Away"/>; changed for another, the first goes back before the next comes
/// out. A climber talks into the radio for <see cref="HoldPace.Talk"/> seconds after a phrase. It
/// keeps nothing, so a replay shows the same.
/// </summary>
public static class DeviceHold
{
    /// <summary>The 3D hand's pace, which takes a mitt off first (today's <c>HeldDevices.PACE</c>).</summary>
    public static readonly HoldPace Pace = new(1.15, 0.9, 1.6);

    private const double AllOut = 0.999;

    /// <summary>Whether this device accepts input in the hand.</summary>
    public static bool CanPress(HandDevice kind, HandDevice? selected, InHand? shown)
        => selected == kind && shown is { Out: >= AllOut } held && held.Kind == kind;

    /// <summary>What the picture shows of <paramref name="hand"/>, or nothing with empty hands.</summary>
    public static InHand? Shown(HandView hand, HoldPace pace)
    {
        if (hand.Was is { } was && hand.Seconds < pace.Away)
        {
            return new InHand(was, 1 - hand.Seconds / pace.Away, false);
        }
        if (hand.Device is not { } device)
        {
            return null;
        }
        var since = hand.Was is null ? hand.Seconds : hand.Seconds - pace.Away;
        var talking = device == HandDevice.Radio && hand.Spoke is { } spoke && spoke < pace.Talk;
        return new InHand(device, Math.Min(1, since / pace.Out), talking);
    }
}
