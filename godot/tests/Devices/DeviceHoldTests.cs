using Everest.Core.Climbers;
using Everest.Core.Devices;
using Everest.Simulation;
using Everest.Tests.Climbers;
using Xunit;

namespace Everest.Tests.Devices;

/// <summary>A device coming out and going back (#486, today's <c>DeviceHold</c>), where it is on its
/// way, and the hand that holds it.</summary>
public class DeviceHoldTests
{
    private static readonly HoldPace Pace = DeviceHold.Pace;

    [Fact]
    public void EmptyHandsShowNothing()
    {
        Assert.Null(DeviceHold.Shown(new HandView(null, null, 5, null), Pace));
    }

    [Fact]
    public void ADeviceComesOutOverItsPace()
    {
        var half = DeviceHold.Shown(new HandView(HandDevice.Wind, null, Pace.Out / 2, null), Pace)!.Value;
        Assert.Equal(HandDevice.Wind, half.Kind);
        Assert.Equal(0.5, half.Out, 9);
        Assert.Equal(1, DeviceHold.Shown(new HandView(HandDevice.Wind, null, 9, null), Pace)!.Value.Out);
    }

    [Fact]
    public void ChangedForAnotherTheFirstGoesBackBeforeTheNextComesOut()
    {
        var going = DeviceHold.Shown(new HandView(HandDevice.Tracker, HandDevice.Radio, Pace.Away / 4, null), Pace)!.Value;
        Assert.Equal(HandDevice.Radio, going.Kind);
        Assert.Equal(0.75, going.Out, 9);
        var coming = DeviceHold.Shown(new HandView(HandDevice.Tracker, HandDevice.Radio, Pace.Away + Pace.Out / 2, null), Pace)!.Value;
        Assert.Equal(HandDevice.Tracker, coming.Kind);
        Assert.Equal(0.5, coming.Out, 9);
        // Put away: the last goes back, then nothing.
        Assert.Equal(HandDevice.Gps, DeviceHold.Shown(new HandView(null, HandDevice.Gps, 0.1, null), Pace)!.Value.Kind);
        Assert.Null(DeviceHold.Shown(new HandView(null, HandDevice.Gps, Pace.Away, null), Pace));
    }

    [Fact]
    public void TheRadioIsTalkedIntoForAWhileAfterAPhrase()
    {
        Assert.True(DeviceHold.Shown(new HandView(HandDevice.Radio, null, 5, 0.5), Pace)!.Value.Talking);
        Assert.False(DeviceHold.Shown(new HandView(HandDevice.Radio, null, 5, Pace.Talk + 0.1), Pace)!.Value.Talking);
        Assert.False(DeviceHold.Shown(new HandView(HandDevice.Wind, null, 5, 0.5), Pace)!.Value.Talking);
    }

    [Theory]
    [InlineData(HandDevice.Radio)]
    [InlineData(HandDevice.Gps)]
    [InlineData(HandDevice.Wind)]
    [InlineData(HandDevice.Tracker)]
    public void HeldUpItsFaceIsTurnedToTheEyesBelowAndAheadOfThem(HandDevice kind)
    {
        var eyes = new V3(3, 1.7, -2);
        foreach (var (yaw, pitch) in new[] { (0.0, 0.0), (1.2, -0.4), (-2.5, 0.3) })
        {
            var held = DeviceHolding.Pose(kind, eyes, yaw, pitch, 1);
            var looking = Quat.FromEuler(pitch, yaw, 0, EulerOrder.Yxz);
            var ahead = new V3(0, 0, -1).Rotated(looking);
            var off = held.At - eyes;
            // A forearm's length ahead, below the line of sight.
            Assert.InRange(off.Dot(ahead), 0.2, 0.35);
            Assert.True(off.Dot(V3.Up.Rotated(looking)) < 0, $"{kind} is held above the eyes");
            // Its face, its own +z, towards the eyes.
            var face = new V3(0, 0, 1).Rotated(held.Turn);
            Assert.True(face.Dot(-off.Normalized()) > 0.85, $"{kind}'s face looks away from the eyes ({yaw}, {pitch})");
        }
    }

    [Fact]
    public void ItStartsWhereItsCarriedAndRisesOnItsWay()
    {
        var eyes = new V3(0, 1.7, 0);
        var carried = DeviceHolding.Pose(HandDevice.Radio, eyes, 0, 0.8, 0);
        // On the chest, below the eyes whatever they look at: the chest doesn't tip with them.
        Today.Near(new V3(0, 1.34, -0.17), carried.At, 1e-9, "the radio on its harness");
        var halfway = DeviceHolding.Pose(HandDevice.Radio, eyes, 0, 0, 0.5);
        var straight = carried.At.Lerp(DeviceHolding.Pose(HandDevice.Radio, eyes, 0, 0, 1).At, 0.5);
        Assert.True(halfway.At.Y > straight.Y + 0.05);
    }

    [Fact]
    public void TheRadioGoesToTheMouthToBeTalkedInto()
    {
        var eyes = new V3(0, 1.7, 0);
        var read = DeviceHolding.Pose(HandDevice.Radio, eyes, 0, 0, 1);
        var talked = DeviceHolding.Pose(HandDevice.Radio, eyes, 0, 0, 1, talking: 1);
        Assert.True(talked.At.DistanceTo(eyes) < read.At.DistanceTo(eyes) - 0.1);
        Assert.True(talked.At.Y < read.At.Y);
        // The meter has no mouth to go to.
        Assert.Equal(DeviceHolding.Pose(HandDevice.Wind, eyes, 0, 0, 1).At, DeviceHolding.Pose(HandDevice.Wind, eyes, 0, 0, 1, talking: 1).At);
    }

    [Fact]
    public void EasedItStartsAndEndsStill()
    {
        Assert.Equal(0, DeviceHolding.Eased(0));
        Assert.Equal(0.5, DeviceHolding.Eased(0.5), 12);
        Assert.Equal(1, DeviceHolding.Eased(1));
        Assert.True(DeviceHolding.Eased(0.05) < 0.002);
    }
}
