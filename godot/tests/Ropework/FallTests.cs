using System.Runtime.CompilerServices;
using System.Text.Json;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Level;
using Everest.Core.Ropes;
using Everest.Core.Ropework;
using Everest.Physics;
using Everest.Tests.Ropes;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Ropework;

/// <summary>
/// A falling body as today's game has it (#375, #455): its shape measured off the skeleton, each fall
/// of today's tests replayed frame by frame (<c>falls.json</c>, recorded by
/// <c>godot/tools/fall-fixtures.ts</c>), and the Icefall's ground as a falling body meets it.
/// </summary>
public class FallTests(ITestOutputHelper output)
{
    private static readonly Lazy<JsonElement> File = new(() =>
        JsonDocument.Parse(System.IO.File.ReadAllText(Path.Combine(Here(), "falls.json"))).RootElement);

    private static readonly Lazy<SlopePhysics> Icefall = new(IcefallPhysics.Physics);

    private static JsonElement Json => File.Value;

    [Fact]
    public void TheBodysShapeIsTodays()
    {
        var shape = FallingBody.Measured;
        var recorded = Json.GetProperty("shape");
        var links = recorded.GetProperty("links");
        Assert.Equal(links.GetArrayLength(), shape.Links.Length);
        var worst = 0.0;
        for (var index = 0; index < shape.Links.Length; index++)
        {
            var row = links[index];
            Assert.Equal(row[0].GetInt32(), shape.Links[index].A);
            Assert.Equal(row[1].GetInt32(), shape.Links[index].B);
            worst = Math.Max(worst, Math.Abs(row[2].GetDouble() - shape.Links[index].Length));
        }
        var limits = recorded.GetProperty("limits");
        Assert.Equal(limits.GetArrayLength(), shape.Limits.Length);
        for (var index = 0; index < shape.Limits.Length; index++)
        {
            var row = limits[index];
            Assert.Equal(row[0].GetInt32(), shape.Limits[index].A);
            Assert.Equal(row[1].GetInt32(), shape.Limits[index].B);
            worst = Math.Max(worst, Math.Abs(row[2].GetDouble() - shape.Limits[index].Least));
            worst = Math.Max(worst, Math.Abs(row[3].GetDouble() - shape.Limits[index].Most));
        }
        var poses = recorded.GetProperty("poses");
        for (var effort = 0; effort < 3; effort++)
        {
            Assert.Equal(poses[effort].GetArrayLength(), shape.Poses[effort].Length);
            for (var index = 0; index < shape.Poses[effort].Length; index++)
            {
                worst = Math.Max(worst, Math.Abs(poses[effort][index].GetDouble() - shape.Poses[effort][index]));
            }
        }
        output.WriteLine($"shape off today's by {worst:e2}");
        Assert.True(worst < 1e-12, $"The shape is off today's by {worst}");
    }

    [Fact]
    public void TheIcefallsGroundIsTodays()
    {
        var physics = Icefall.Value;
        var terrain = new FallTerrain(physics.Terrain, new Trail(physics.Terrain.Points[^1].X));
        var worst = 0.0;
        foreach (var row in Json.GetProperty("probes").EnumerateArray())
        {
            var at = new V3(row[0].GetDouble(), row[1].GetDouble(), row[2].GetDouble());
            terrain.Around(at);
            var depth = terrain.Depth(at, out var outward);
            worst = Math.Max(worst, Math.Abs(depth - row[3].GetDouble()));
            worst = Math.Max(worst, Today.Apart(outward, new V3(row[4].GetDouble(), row[5].GetDouble(), row[6].GetDouble())));
            worst = Math.Max(worst, Math.Abs(terrain.Grip(at, outward) - row[7].GetDouble()));
        }
        output.WriteLine($"ground off today's by {worst:e2}");
        Assert.True(worst < 1e-9, $"The ground is off today's by {worst}");
    }

    /// <summary>Each fall the same as today's, frame by frame, to the fixtures' ten figures: every
    /// point of the body, whether it rests and lies, how hard it hit, and the skeleton posed from it
    /// (its root's turn the same turn, whichever sign its quaternion takes).</summary>
    [Theory]
    [InlineData("tumble")]
    [InlineData("rest")]
    [InlineData("ladder")]
    [InlineData("rungs")]
    [InlineData("caught")]
    [InlineData("head-down")]
    [InlineData("slide")]
    [InlineData("leash")]
    [InlineData("crevasse")]
    public void TheFallIsTodays(string name)
    {
        var recorded = Json.GetProperty("falls").EnumerateArray().First(fall => fall.GetProperty("name").GetString() == name);
        var fall = Fall.Of(recorded, Icefall);
        var body = new FallingBody();
        body.Start(fall.Points, fall.Start);
        var rows = recorded.GetProperty("rows");
        var row = 0;
        var frames = rows[rows.GetArrayLength() - 1][0].GetInt32() + 1;
        var worst = 0.0;
        for (var frame = 0; frame < frames; frame++)
        {
            fall.Around?.Invoke(body.Middle());
            body.Step(fall.Frame(Today.SecondsOf(frame)));
            if (rows[row][0].GetInt32() != frame)
            {
                continue;
            }
            var today = rows[row];
            row++;
            Assert.Equal(today[1].GetInt32() == 1, body.AtRest);
            Assert.Equal(today[2].GetInt32() == 1, body.Lying);
            Assert.True(Math.Abs(body.Impact - today[3].GetDouble()) < 1e-6, $"{name} hit {body.Impact} at frame {frame}, today's {today[3]}");
            for (var index = 0; index < FallingBody.Points.Length; index++)
            {
                var point = new V3(today[4 + 3 * index].GetDouble(), today[5 + 3 * index].GetDouble(), today[6 + 3 * index].GetDouble());
                worst = Math.Max(worst, Today.Apart(body.Point(index), point) / Math.Max(1, point.Length));
            }
            var place = Placed(body.Place());
            // The same turn, as q or −q.
            var flip = place[3] * today[4 + 54 + 3].GetDouble() + place[4] * today[4 + 54 + 4].GetDouble()
                + place[5] * today[4 + 54 + 5].GetDouble() + place[6] * today[4 + 54 + 6].GetDouble() < 0 ? -1 : 1;
            for (var index = 0; index < place.Length; index++)
            {
                var value = index is >= 3 and <= 6 ? flip * place[index] : place[index];
                var expected = today[4 + 54 + index].GetDouble();
                worst = Math.Max(worst, Math.Abs(value - expected) / Math.Max(1, Math.Abs(expected)));
            }
        }
        output.WriteLine($"{name}: off today's by {worst:e2} over {frames} frames");
        Assert.True(worst < 1e-8, $"{name} is off today's by {worst}");
    }

    /// <summary>Today's <c>FallTies</c> test: a device put somewhere else at once pulls the body after
    /// it, not throws it there; one off its rope and back on it elsewhere is tied there; and a fall
    /// that begins with the rope out of the cowstail's reach is tied to where it reaches towards it.</summary>
    [Fact]
    public void ABodyIsPulledAfterADevicePutSomewhereElseAtOnceNotThrownThere()
    {
        var ties = new FallTies();
        var device = new FallAnchor(new V3(0, 2, 0), 0.6);
        Assert.Equal(2, ties.Follow([device, null], 1.0 / 60)[0].At.Y);
        device = device with { At = new V3(0, -1, 0) };
        var moved = ties.Follow([device, null], 1.0 / 60)[0].At.Y;
        Assert.Equal(FallTies.Speed / 60, 2 - moved, 6);
        for (var frame = 0; frame < 60; frame++)
        {
            ties.Follow([device, null], 1.0 / 60);
        }
        Assert.Equal(-1, ties.Follow([device, null], 1.0 / 60)[0].At.Y, 6);
        Assert.Empty(ties.Follow([null, null], 1.0 / 60));
        device = device with { At = new V3(5, 0, 0) };
        Assert.Equal(5, ties.Follow([null, device], 1.0 / 60)[0].At.X);
        ties.Loose(new V3(5, 2, 0));
        Assert.True(ties.Follow([null, device], 1.0 / 60)[0].At.DistanceTo(new V3(5, 1.4, 0)) < 1e-9);
    }

    /// <summary>A knee bends only forward however the body tumbles (today's test, on the port alone).</summary>
    [Fact]
    public void AKneeBendsOnlyForwardHoweverItTumbles()
    {
        var body = new FallingBody();
        body.Start(Standing(4), new FallStart(V3.Zero, new V3(2, 0, -2), new V3(-1, 0, 2)));
        var frame = new FallFrame(1.0 / 60, new FlatGround(0), [], [], null, FallEffort.Limp, 0);
        var worst = 0.0;
        for (var step = 0; step < 180; step++)
        {
            body.Step(frame);
            var across = (body.Point(FallingBody.At.Hips.Right) - body.Point(FallingBody.At.Hips.Left)).Normalized();
            for (var side = 0; side < 2; side++)
            {
                var hip = body.Point(FallingBody.At.Hips[side]);
                var knee = body.Point(FallingBody.At.Knees[side]);
                var ankle = body.Point(FallingBody.At.Ankles[side]);
                var plane = (ankle - hip).Cross(across);
                if (plane.Length >= 0.05)
                {
                    worst = Math.Max(worst, (knee - hip).Dot(plane.Normalized()));
                }
            }
        }
        Assert.True(worst < 0.035, $"A knee went back {worst} m");
    }

    /// <summary>Caught by its cowstail, it hangs under the anchor, still, its weight below the belay
    /// loop (today's test, on the port alone).</summary>
    [Fact]
    public void ItIsCaughtByItsCowstailAndHangsUnderTheAnchor()
    {
        var body = new FallingBody();
        var anchor = new FallAnchor(new V3(0.4, 2, 0), 0.6);
        body.Start(Standing(0.9), new FallStart(V3.Zero, new V3(0, 0, -1), V3.Zero));
        var frame = new FallFrame(1.0 / 60, new FlatGround(-20), [], [anchor], null, FallEffort.Hang, 0.7);
        for (var step = 0; step < 300; step++)
        {
            body.Step(frame);
        }
        var belay = body.Point(FallingBody.At.Belay);
        Assert.InRange(belay.DistanceTo(anchor.At), 0.55, 0.63);
        Assert.True(Math.Sqrt(Math.Pow(belay.X - anchor.At.X, 2) + Math.Pow(belay.Z - anchor.At.Z, 2)) < 0.15);
        Assert.True(body.Middle().Y < belay.Y);
        Assert.True(body.Speed < 0.2);
    }

    /// <summary>The kick goes by how the physics has the climber, as today's game's did: across a
    /// ladder longer than it's steep, up one steeper, on the ice, down, hanging; not by the route the
    /// figure's drawn on.</summary>
    [Fact]
    public void AFallsKickGoesByHowThePhysicsHasTheClimber()
    {
        var view = Icefall.Value.Climber(Icefall.Value.Climbers[0]);
        Assert.Equal(GaitMode.Ground, ClimberFall.ModeOf(view, null));
        Assert.Equal(GaitMode.Across, ClimberFall.ModeOf(view with { Ladder = "l" }, [new Point(0, 0), new Point(4, 0.5)]));
        Assert.Equal(GaitMode.Upright, ClimberFall.ModeOf(view with { Ladder = "l" }, [new Point(0, 0), new Point(0.5, 4)]));
        Assert.Equal(GaitMode.Ice, ClimberFall.ModeOf(view with { OnIce = true }, null));
        Assert.Equal(GaitMode.Upright, ClimberFall.ModeOf(view with { OnIce = true, Lowering = true }, null));
        Assert.Equal(GaitMode.Hanging, ClimberFall.ModeOf(view with { Falling = true, Ladder = "l" }, [new Point(0, 0), new Point(4, 0)]));
        Assert.Equal(GaitMode.Down, ClimberFall.ModeOf(view with { Dead = true, Falling = true }, null));
    }

    /// <summary>Off a crevasse's ladder, a figure drawn half a metre astray of the physics (the route
    /// lags it there) falls from where the physics has its feet, kicked off the ladder's side, not
    /// from where it's drawn.</summary>
    [Fact]
    public void AFigureDrawnAstrayFallsFromWhereThePhysicsHasItsFeet()
    {
        var view = Icefall.Value.Climber(Icefall.Value.Climbers[0]);
        var figure = new FigurePose();
        figure.Place(0, 0, 0, Math.PI);
        figure.Pose(ClimberRig.RestStance);
        var point = FallingBody.Points[FallingBody.At.Belay];
        var standing = figure.OnBone(point.Bone, point.At.X, point.At.Y, point.At.Z);
        var fall = new ClimberFall();
        var spot = new V3(0, 0, 0.6);
        fall.Stood(spot, ClimberFall.ModeOf(view with { Ladder = "l" }, [new Point(0, 0), new Point(4, 0)]));
        var scene = new FallScene(view with { Falling = true }, "player", 1.0 / 60, spot, [], (_, _) => [], new FlatGround(-20));
        fall.Fall(scene, figure);
        var body = fall.Body;
        var belay = body.Point(FallingBody.At.Belay);
        Assert.True(belay.DistanceTo(standing + spot) < 0.05, $"The belay fell from {belay}, not {standing + spot}");
        // Kicked off the ladder's side: its feet across, along x, not ahead of it along the ladder.
        for (var step = 0; step < 10; step++)
        {
            fall.Fall(scene, figure);
        }
        var feet = (body.Point(FallingBody.At.Ankles.Left) + body.Point(FallingBody.At.Ankles.Right)) * 0.5;
        Assert.True(Math.Abs(feet.X) > 0.15, $"The feet went {feet.X} m aside");
        Assert.True(Math.Abs(feet.Z - 0.6) < Math.Abs(feet.X), $"The feet went {feet.Z - 0.6} m along");
    }

    /// <summary>The body's points as the skeleton stands at rest, its soles so high.</summary>
    private static V3[] Standing(double feet)
    {
        var rig = ClimberRig.Rest();
        return Array.ConvertAll(FallingBody.Points, point => rig.From(point.Bone, point.At.X, point.At.Y, point.At.Z) + new V3(0, feet, 0));
    }

    /// <summary>The skeleton posed from the body as the fixtures write it.</summary>
    private static double[] Placed(FallPose pose)
    {
        var turn = Quat.FromRotation(pose.Root);
        var (stance, look) = (pose.Stance, pose.Look);
        var knees = stance.Knees ?? default;
        static IEnumerable<double> Of(V3 v) => [v.X, v.Y, v.Z];
        return
        [
            .. Of(pose.Root.Origin),
            turn.X, turn.Y, turn.Z, turn.W,
            stance.Lean, stance.Twist,
            .. Of(stance.Ankles.Left), .. Of(stance.Ankles.Right),
            stance.Toes.Left, stance.Toes.Right,
            .. Of(stance.Wrists.Left.At), .. Of(stance.Wrists.Left.Elbow ?? V3.Zero),
            .. Of(stance.Wrists.Right.At), .. Of(stance.Wrists.Right.Elbow ?? V3.Zero),
            .. Of(knees.Left), .. Of(knees.Right),
            look.Pitch, look.Roll,
        ];
    }

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

/// <summary>A fall as the fixtures write it: where the body starts and how, what it falls on and
/// against, what holds it, how hard it tries.</summary>
internal sealed record Fall(
    V3[] Points,
    FallStart Start,
    IFallGround Ground,
    KitBar[] Bars,
    FallAnchor[] Anchors,
    FallLeash? Leash,
    FallEffort Effort,
    double Strength,
    double Grip,
    Action<V3>? Around)
{
    public FallFrame Frame(double seconds) => new(seconds, Ground, Bars, Anchors, Leash, Effort, Strength, Grip);

    public static Fall Of(JsonElement recorded, Lazy<SlopePhysics> icefall)
    {
        static V3 V(JsonElement e, int from = 0) => new(e[from].GetDouble(), e[from + 1].GetDouble(), e[from + 2].GetDouble());
        var start = recorded.GetProperty("start");
        var groundJson = recorded.GetProperty("ground");
        Action<V3>? around = null;
        IFallGround ground;
        switch (groundJson.GetProperty("kind").GetString())
        {
            case "flat":
                ground = new FlatGround(groundJson.GetProperty("height").GetDouble(), groundJson.GetProperty("grip").GetDouble());
                break;
            case "tilted":
                ground = new TiltedGround(groundJson.GetProperty("angle").GetDouble(), groundJson.GetProperty("grip").GetDouble());
                break;
            default:
                var physics = icefall.Value;
                var terrain = new FallTerrain(physics.Terrain, new Trail(physics.Terrain.Points[^1].X));
                ground = terrain;
                around = terrain.Around;
                break;
        }
        var leash = recorded.GetProperty("leash");
        return new Fall(
            [.. recorded.GetProperty("points").EnumerateArray().Select(p => V(p))],
            new FallStart(V(start[0]), V(start[1]), V(start[2])),
            ground,
            [.. recorded.GetProperty("bars").EnumerateArray().Select(b => new KitBar(V(b), V(b, 3), b[6].GetDouble()))],
            [.. recorded.GetProperty("anchors").EnumerateArray().Select(a => new FallAnchor(V(a), a[3].GetDouble()))],
            leash.ValueKind == JsonValueKind.Null ? null : new FallLeash(V(leash), leash[3].GetDouble()),
            Enum.Parse<FallEffort>(recorded.GetProperty("effort").GetString()!, ignoreCase: true),
            recorded.GetProperty("strength").GetDouble(),
            recorded.GetProperty("grip").GetDouble(),
            around);
    }
}

/// <summary>Level ground so high, gripping as it says.</summary>
internal sealed class FlatGround(double height, double grip = 0.35) : IFallGround
{
    public double Depth(V3 at, out V3 outward)
    {
        outward = new V3(0, 1, 0);
        return at.Y - height;
    }

    public double Grip(V3 at, V3 outward) => grip;
}

/// <summary>Ground that falls away so far from level towards +z, through the origin.</summary>
internal sealed class TiltedGround(double angle, double grip) : IFallGround
{
    private readonly V3 _normal = new(0, JsTrig.Cos(angle), JsTrig.Sin(angle));

    public double Depth(V3 at, out V3 outward)
    {
        outward = _normal;
        return at.Dot(_normal);
    }

    public double Grip(V3 at, V3 outward) => grip;
}
