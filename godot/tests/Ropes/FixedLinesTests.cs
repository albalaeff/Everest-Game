using System.Text.Json;
using Everest.Content;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Level;
using Everest.Core.Ropes;
using Everest.Physics;
using Everest.Simulation;
using Xunit;
using static Everest.Tests.Ropes.Recorded;

namespace Everest.Tests.Ropes;

/// <summary>A ropes' world that keeps each rope's line as laid and its points before it settled,
/// as the fixtures tool's does.</summary>
internal sealed class Recording : RopeWorld
{
    public List<IReadOnlyList<V3>> Laid { get; } = [];

    public List<float[]> Before { get; } = [];

    public List<SoftRope> Made { get; } = [];

    public override SoftRope Rope(RopeMake make, bool tied = false)
    {
        var rope = base.Rope(make, tied);
        Laid.Add(make.Laid);
        Made.Add(rope);
        return rope;
    }

    public override void Rest(double seconds)
    {
        foreach (var rope in Made)
        {
            Before.Add((float[])rope.Points.Clone());
        }
        base.Rest(seconds);
    }
}

/// <summary>The tests' own slopes, as the fixtures tool makes them: a flat one and a face.</summary>
internal sealed class StubSlope(string id, IReadOnlyList<Pair> ground, IReadOnlyList<Point> chain, double length, Func<Point, double> along, Func<double, Point> at) : ILinedSlope
{
    public IReadOnlyList<string> Ropes { get; } = [id];

    public IReadOnlyList<Point> Rope(string rope) => chain;

    public IReadOnlyList<Stretch> Ice { get; } = [];

    public double Along(Point point) => along(point);

    public Point At(double distance) => at(distance);

    public double RopeLength(string rope) => length;

    public IReadOnlyList<Pair> Ground => ground;

    public static StubSlope Flat(double slack) => new(
        "flat",
        [new Pair(-5, 0), new Pair(30, 0)],
        [.. Enumerable.Range(0, 11).Select(index => new Point(2 + index, 0))],
        10 + slack,
        point => point.X,
        along => new Point(along, 0));

    public static StubSlope Face(double slack, IReadOnlyList<Pair> ground) => new(
        "face",
        ground,
        [new(1, 0), new(2.5, 0), new(4, 0), new(4, 1.5), new(4, 3), new(5.5, 3), new(7, 3)],
        9 + slack,
        point => point.X < 4 ? point.X : 4 + Math.Min(point.Y, 3) + (point.X - 4),
        along => along < 4 ? new Point(along, 0) : along < 7 ? new Point(4, along - 4) : new Point(along - 3, 3));
}

/// <summary>The Icefall as the fixtures tool sets off on it: seed 1, no training.</summary>
internal static class IcefallPhysics
{
    public static SlopePhysics Physics()
    {
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var rules = mountain.Rules();
        Expedition.Start(mountain.Scenario(1, training: false), rules.All);
        return rules.Physics;
    }
}

/// <summary>The fixed lines laid, settled, pulled about and drawn as today's game does it, on the
/// tests' own slopes and on every line of the Icefall.</summary>
public class FixedLinesTests
{
    /// <summary>Each line as laid and settled the same as today's, every point the same 32-bit
    /// number.</summary>
    private static void SameLines(JsonElement expected, Recording world, FixedLines fixedLines, ILinedSlope slope)
    {
        var lines = expected.EnumerateArray().ToList();
        Assert.Equal(slope.Ropes.Count, lines.Count);
        foreach (var (line, id) in lines.Zip(slope.Ropes))
        {
            Assert.Equal(line.GetProperty("id").GetString(), id);
            var rope = fixedLines.Rope(id)!;
            var made = world.Made.IndexOf(rope);
            Assert.Equal(line.GetProperty("count").GetInt32(), rope.Count);
            Near(line.GetProperty("length").GetDouble(), rope.Length, 1e-12, $"{id} length");
            Assert.Equal(line.GetProperty("spacing").GetDouble(), rope.Spacing);
            if (line.TryGetProperty("laid", out var laidLine))
            {
                var laid = laidLine.EnumerateArray().Select(V).ToList();
                Assert.Equal(laid.Count, world.Laid[made].Count);
                for (var at = 0; at < laid.Count; at += 1)
                {
                    Near(laid[at], world.Laid[made][at], 1e-12, $"{id} laid {at}");
                }
            }
            else
            {
                // Past the first few lines today's file keeps a laid line by its sums alone.
                var sums = line.GetProperty("laidSums");
                Assert.Equal(sums[0].GetInt32(), world.Laid[made].Count);
                var total = world.Laid[made].Aggregate(V3.Zero, (sum, at) => sum + at);
                Near(new V3(sums[1].GetDouble(), sums[2].GetDouble(), sums[3].GetDouble()), total, 1e-9 * world.Laid[made].Count, $"{id} laid");
            }
            Assert.Equal(0, Differing(line.GetProperty("before"), world.Before[made]));
            Assert.Equal(0, Differing(line.GetProperty("settled"), rope.Points));
            Near(V(line.GetProperty("from")), fixedLines.Anchor(id, 0)!.Value, 1e-12, $"{id} from");
            Near(V(line.GetProperty("to")), fixedLines.Anchor(id, 1)!.Value, 1e-12, $"{id} to");
            Assert.Equal(line.GetProperty("upper").GetInt32(), fixedLines.Upper(id));
        }
    }

    [Theory]
    [InlineData(0, "flat")]
    [InlineData(1, "face")]
    public void Lies_on_the_tests_slopes_as_today(int which, string name)
    {
        var recorded = Json.GetProperty("slopes")[which];
        Assert.Equal(name, recorded.GetProperty("name").GetString());
        var slope = which == 0 ? StubSlope.Flat(0.8) : StubSlope.Face(0.9, Line(recorded.GetProperty("ground")));
        var world = new Recording();
        var lines = new FixedLines(slope, new Trail(40), world);
        SameLines(recorded.GetProperty("lines"), world, lines, slope);
        var id = slope.Ropes[0];
        foreach (var query in recorded.GetProperty("queries").EnumerateArray())
        {
            var xy = Doubles(query.GetProperty("point"));
            var point = new Point(xy[0], xy[1]);
            var along = lines.Along(id, point, null);
            Near(query.GetProperty("along").GetDouble(), along, 1e-9, $"{name} along at {point}");
            Near(query.GetProperty("near").GetDouble(), lines.Along(id, new Point(xy[0] + 0.1, xy[1]), along), 1e-9, $"{name} near at {point}");
            var param = lines.Param(id, point);
            Near(query.GetProperty("param").GetDouble(), param, 1e-12, $"{name} param at {point}");
            Near(V(query.GetProperty("reference")), lines.Reference(id, param), 1e-12, $"{name} reference at {point}");
        }
        foreach (var drawn in recorded.GetProperty("drawn").EnumerateArray())
        {
            lines.Draw(V(drawn.GetProperty("eye")));
            Assert.Equal(drawn.GetProperty("triangles").GetInt32(), lines.Triangles);
        }
    }

    [Fact]
    public void Lies_up_the_Icefall_and_moves_as_today()
    {
        var recorded = Json.GetProperty("icefall");
        var physics = IcefallPhysics.Physics();
        var slope = new RouteSlope(physics);
        // The physics the same as today's: its ground, its ropes and its ice.
        Assert.Equal(recorded.GetProperty("span").GetDouble(), physics.Terrain.Points[^1].X);
        Assert.Equal(Line(recorded.GetProperty("ground")), physics.Terrain.Points);
        var ropes = recorded.GetProperty("ropes").EnumerateArray().ToList();
        Assert.Equal(ropes.Select(rope => rope.GetProperty("id").GetString()), slope.Ropes);
        foreach (var rope in ropes)
        {
            var id = rope.GetProperty("id").GetString()!;
            Assert.Equal(Line(rope.GetProperty("chain")).Select(pair => new Point(pair.X, pair.Y)), physics.Rope(id));
            Assert.Equal(rope.GetProperty("length").GetDouble(), physics.RopeLength(id));
        }
        Assert.Equal(recorded.GetProperty("ice").EnumerateArray().Select(ice => new Stretch(ice.GetProperty("from").GetDouble(), ice.GetProperty("to").GetDouble())), physics.Ice);
        var trail = new Trail(physics.Terrain.Points[^1].X);
        var world = new Recording();
        var lines = new FixedLines(slope, trail, world);
        SameLines(recorded.GetProperty("lines"), world, lines, slope);
        // Where devices ride the lines, and back.
        foreach (var query in Json.GetProperty("icefallQueries").EnumerateArray())
        {
            var id = query.GetProperty("id").GetString()!;
            var xy = Doubles(query.GetProperty("point"));
            var point = new Point(xy[0], xy[1]);
            var along = lines.Along(id, point, null);
            Near(query.GetProperty("along").GetDouble(), along, 1e-9, $"{id} along at {point}");
            Near(query.GetProperty("near").GetDouble(), lines.Along(id, new Point(xy[0] + 0.05, xy[1] + 0.02), along), 1e-9, $"{id} near at {point}");
            var param = lines.Param(id, point);
            Near(query.GetProperty("param").GetDouble(), param, 1e-12, $"{id} param at {point}");
            Near(V(query.GetProperty("reference")), lines.Reference(id, param), 1e-12, $"{id} reference at {point}");
        }
        // A climb's worth of frames: a hand pulling each of six lines about and letting go, the
        // wind gusting, the lines near the player live.
        var wind = new V3(0.45, 0, -0.9);
        var frames = Json.GetProperty("frames").EnumerateArray().ToList();
        var frameCount = 0;
        var smoothed = new List<V3>();
        var next = 0;
        foreach (var id in slope.Ropes.Take(6))
        {
            var rope = lines.Rope(id)!;
            var player = lines.Anchor(id, 0)!.Value;
            var param = rope.Length * 0.4;
            var start = rope.Point(param);
            for (var frame = 0; frame < 75; frame += 1)
            {
                var t = frame / 40.0;
                var seconds = 1.0 / 60 + 0.004 * JsTrig.Sin(frameCount * 0.7);
                var gust = 0.35 + 0.3 * JsTrig.Sin(frameCount * 0.05);
                lines.Live(player);
                if (frame < 40)
                {
                    rope.Hold(param, new V3(0.6 * JsTrig.Sin(3 * t), 0.5 * t, 0.4 * JsTrig.Sin(5 * t)) + start);
                }
                world.Step(seconds, wind, gust);
                frameCount += 1;
            }
            lines.Draw(player);
            var expected = frames[next];
            next += 1;
            Assert.Equal(expected.GetProperty("id").GetString(), id);
            Assert.Equal(expected.GetProperty("live").EnumerateArray().Select(other => other.GetString()), slope.Ropes.Where(other => lines.Rope(other)!.Live));
            Assert.Equal(expected.GetProperty("asleep").EnumerateArray().Select(other => other.GetString()), slope.Ropes.Where(other => lines.Rope(other)!.Asleep));
            var differing = Differing(expected.GetProperty("points"), rope.Points);
            Assert.True(differing == 0, $"{id}: {differing} differ, worst {Worst(expected.GetProperty("points"), rope.Points):G3} m");
            Assert.Equal(expected.GetProperty("mends").GetInt32(), rope.Mends);
            // The smooth line is worked out in 64 bits, and today's written to nine digits.
            var count = RopeStrand.Smoothed(rope.Points, rope.Count, 3, smoothed, rope.BentAt);
            NineDigits(expected.GetProperty("smoothed"), [.. smoothed.Take(count).SelectMany(point => new[] { point.X, point.Y, point.Z })], $"{id} smoothed");
            var thinned = new List<V3>();
            var made = RopeStrand.Thinned(rope.Points, rope.Count, 2, thinned);
            Assert.Equal(0, Differing(expected.GetProperty("thinned"), Floats(thinned, made)));
            Assert.Equal(expected.GetProperty("triangles").GetInt32(), lines.Triangles);
        }
        Assert.Equal(frames.Count, next);
        // Far from every line: they lie as they were, drawn coarsely or not at all.
        lines.Live(new V3(500, 0, 500));
        world.Step(1.0 / 60, wind, 0.2);
        lines.Draw(new V3(0, 6000, 0));
        Assert.Equal(Json.GetProperty("farTriangles").GetInt32(), lines.Triangles);
    }

    private static float[] Floats(List<V3> points, int count) =>
        [.. points.Take(count).SelectMany(point => new[] { (float)point.X, (float)point.Y, (float)point.Z })];
}
