using Everest.Core.Climbers;
using Everest.Core.Devices;
using Everest.Tests.Climbers;
using Xunit;

namespace Everest.Tests.Devices;

/// <summary>The gloved hand holding a device (#486, today's <c>GloveHand</c>): round its case, not
/// through it, its thumb on each cap it presses, and the forearm the watch is worn on.</summary>
public class DeviceHandTests
{
    private static readonly Lazy<HandScan> Scanned = new(() => HandScan.Read(Today.Bytes("hands/hand.glb")));

    public static TheoryData<string> Held => ["radio", "meter", "tracker"];

    private static DeviceModel Made(string kind) => kind switch
    {
        "radio" => new RadioModel(),
        "meter" => new MeterModel(),
        _ => new MessengerModel(),
    };

    [Theory]
    [MemberData(nameof(Held))]
    public void TheHandHoldsTheCaseWithoutGoingThroughIt(string kind)
    {
        var model = Made(kind);
        var hand = new DeviceHand(Scanned.Value, model);
        var grip = model.Grip!;
        var inside = 0;
        foreach (var at in Points(hand.Rest, hand.Place))
        {
            if (HandGrip.Distance(grip, at) < -0.003)
            {
                inside++;
            }
        }
        // A glove's few points may sink into the case where a finger's pad presses on it.
        Assert.True(inside < hand.Rest.Count / 100, $"{inside} of the glove's {hand.Rest.Count} points are deep in the {kind}");
        // And it holds it: some of the glove touches the case.
        Assert.Contains(Points(hand.Rest, hand.Place), at => Math.Abs(HandGrip.Distance(grip, at)) < 0.002);
    }

    [Theory]
    [MemberData(nameof(Held))]
    public void TheThumbGoesToEachCapItPresses(string kind)
    {
        var model = Made(kind);
        var hand = new DeviceHand(Scanned.Value, model);
        Assert.Equal(model.Thumbed, hand.Pressing.Keys);
        foreach (var (name, pressing) in hand.Pressing)
        {
            var face = model.Touch(name, DeviceModel.CapFace)!.Value;
            // Only the thumb and the ball of the thumb under it move, and some point of its glove is on
            // the cap's face.
            var moved = 0;
            var rest = hand.Rest[Geometry.Position];
            var now = pressing[Geometry.Position];
            for (var point = 0; point < pressing.Count; point++)
            {
                if (Math.Abs(rest[point, 0] - now[point, 0]) + Math.Abs(rest[point, 1] - now[point, 1]) + Math.Abs(rest[point, 2] - now[point, 2]) > 1e-6)
                {
                    moved++;
                }
            }
            Assert.InRange(moved, 1, pressing.Count / 2);
            var nearest = Points(pressing, hand.Place).Min(at => at.DistanceTo(face));
            Assert.True(nearest < 0.006, $"the thumb is {nearest * 1000:F1} mm off the {kind}'s {name}");
        }
    }

    [Fact]
    public void TheWatchesForearmHasItsHandWithoutAScanToo()
    {
        var depth = new WatchModel().Depth / 1000;
        var bare = DeviceHand.Wrist(null, depth);
        Assert.Null(bare.Glove);
        Assert.True(bare.Sleeve.Count > 0);
        var worn = DeviceHand.Wrist(Scanned.Value, depth);
        Assert.NotNull(worn.Glove);
        // The hand past the watch's 3 o'clock, under its face.
        var (min, max) = worn.Glove!.Clone().Apply(worn.GlovePlace).Bounds();
        Assert.True(min.X > 0 && max.X > 0.1 && max.Z < 0, $"the left hand is at {min}..{max}");
    }

    private static IEnumerable<V3> Points(Geometry glove, Affine place)
    {
        var position = glove[Geometry.Position];
        for (var point = 0; point < glove.Count; point++)
        {
            yield return place.Point(new V3(position[point, 0], position[point, 1], position[point, 2]));
        }
    }
}
