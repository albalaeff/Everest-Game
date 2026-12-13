using Everest.Core.Climbers;
using Everest.Core.Devices;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Devices;

/// <summary>The four devices in 3D (#486): their shapes closed and turned out, their caps where
/// today's are, and the shapes they're made of.</summary>
public class DeviceModelTests
{
    public static TheoryData<string> Kinds => ["radio", "watch", "meter", "tracker"];

    private static DeviceModel Made(string kind) => kind switch
    {
        "radio" => new RadioModel(),
        "watch" => new WatchModel(),
        "meter" => new MeterModel(),
        _ => new MessengerModel(),
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryTriangleFacesTheWayItsPointsDo(string kind)
    {
        var model = Made(kind);
        Facing(model.Fixed, $"{kind}'s case");
        Facing(model.Pane, $"{kind}'s glass");
        foreach (var (name, cap) in model.Caps)
        {
            Facing(cap.Shape, $"{kind}'s {name}");
        }
        if (model is MeterModel meter)
        {
            Facing(meter.Vanes, "the meter's vanes");
        }
    }

    [Fact]
    public void EachHasTheCapsTodaysHas()
    {
        Assert.Equal(["ptt"], new RadioModel().Caps.Keys);
        Assert.Equal(["light", "up", "down", "start", "back"], new WatchModel().Caps.Keys);
        Assert.Equal(["left", "power", "right"], new MeterModel().Caps.Keys);
        Assert.Equal(["up", "down", "ok", "back", "sos"], new MessengerModel().Caps.Keys);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ACapGoesIntoTheCaseAndIsTouchedFromOutside(string kind)
    {
        var model = Made(kind);
        foreach (var (name, cap) in model.Caps)
        {
            // In as far as today's cap goes, a few tenths of a millimetre.
            Assert.InRange(cap.Push.Length, 0.0004, 0.001);
            var touch = model.Touch(name)!.Value;
            // The finger presses it from where it stands out of the case: further from the case's
            // middle than the cap is.
            Assert.True(touch.Length > cap.Rest.Length, $"{kind}'s {name} is pressed from inside");
            Assert.Equal(DeviceModel.TouchOut, touch.DistanceTo(cap.Rest), 9);
        }
        Assert.Null(model.Touch("none"));
    }

    [Fact]
    public void TheWatchesGlassIsRoundAndTheOthersAreNot()
    {
        Assert.True(new WatchModel().RoundScreen);
        Assert.False(new RadioModel().RoundScreen);
        Assert.Equal(HandDevice.Gps, new WatchModel().Kind);
        Assert.Null(new WatchModel().Grip);
        Assert.Equal(["ok", "back", "sos"], new MessengerModel().Thumbed);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ItsSizeIsTodaysDrawingsToTheMillimetre(string kind)
    {
        var model = Made(kind);
        var (min, max) = model.Fixed.Bounds();
        var size = max - min;
        // The case across and up, from today's drawings (the radio's antenna, the watch's strap and
        // the tracker's antenna housing reach beyond their cases).
        var (width, height) = kind switch
        {
            "radio" => (0.055, 0.195),
            "watch" => (0.047, 0.064),
            "meter" => (0.042, 0.122),
            _ => (0.052, 0.099),
        };
        Assert.InRange(size.X, width - 0.0015, width + 0.004);
        Assert.InRange(size.Y, height - 0.006, height + 0.006);
    }

    [Fact]
    public void ARoundedBoxIsOnItsOwnSurfaceEverywhere()
    {
        var box = DeviceShapes.RoundedBox(0.05, 0.1, 0.03, 0.006);
        var shape = new CaseShape(0.05, 0.1, 0.03, 0.006);
        var position = box[Geometry.Position];
        var normal = box[Geometry.Normal];
        for (var point = 0; point < box.Count; point++)
        {
            var at = new V3(position[point, 0], position[point, 1], position[point, 2]);
            Assert.InRange(HandGrip.Distance(shape, at), -1e-6, 1e-6);
            var way = new V3(normal[point, 0], normal[point, 1], normal[point, 2]);
            Assert.True(way.Dot(HandGrip.Outward(shape, at)) > 0.99, $"point {point}'s normal");
        }
        Facing(box, "a rounded box");
    }

    [Fact]
    public void TheMetersCaseHasItsHoleThroughIt()
    {
        var meter = new MeterModel();
        var position = meter.Fixed[Geometry.Position];
        // Nothing of the case across the hole's middle, where the wind goes through, but its axle's bar.
        for (var point = 0; point < meter.Fixed.Count; point++)
        {
            var off = new V3(position[point, 0] - meter.Hub.X, position[point, 1] - meter.Hub.Y, 0);
            if (off.Length < 0.012)
            {
                Assert.True(Math.Abs(off.Y) < 0.001, $"point {point} is in the hole");
            }
        }
    }

    /// <summary>Each triangle's front, its corners anticlockwise, the way its corners' normals face.</summary>
    private static void Facing(Geometry geometry, string what)
    {
        var position = geometry[Geometry.Position];
        var normal = geometry[Geometry.Normal];
        var index = geometry.Index!;
        V3 At(int point) => new(position[point, 0], position[point, 1], position[point, 2]);
        V3 Way(int point) => new(normal[point, 0], normal[point, 1], normal[point, 2]);
        var wrong = 0;
        for (var corner = 0; corner < index.Length; corner += 3)
        {
            var (a, b, c) = (index[corner], index[corner + 1], index[corner + 2]);
            var front = (At(b) - At(a)).Cross(At(c) - At(a));
            if (front.Length < 1e-12)
            {
                continue;
            }
            if (front.Dot(Way(a) + Way(b) + Way(c)) <= 0)
            {
                wrong++;
            }
        }
        Assert.True(wrong == 0, $"{what}: {wrong} of {index.Length / 3} triangles face in");
    }
}
