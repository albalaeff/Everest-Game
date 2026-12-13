using System.Text.Json;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Level;
using Everest.Core.Ropes;
using Everest.Physics;
using Everest.Tests.Ropes;
using Xunit;
using static Everest.Tests.Kit.KitRecorded;

namespace Everest.Tests.Kit;

/// <summary>The Icefall's ladders and anchors as today's game lays them: each ladder's frame, bars,
/// rungs and mesh, a broken one's swing, and the anchors' knots, hardware and what's shown from
/// where.</summary>
public class RouteKitTests
{
    private static readonly Lazy<(SlopePhysics Physics, RouteSlope Slope, Trail Trail, FixedLines Lines)> Laid = new(() =>
    {
        var physics = IcefallPhysics.Physics();
        var slope = new RouteSlope(physics);
        var trail = new Trail(physics.Terrain.Points[^1].X);
        return (physics, slope, trail, new FixedLines(slope, trail, new RopeWorld()));
    });

    [Fact]
    public void The_ladders_are_laid_as_today()
    {
        var (_, slope, trail, lines) = Laid.Value;
        var kit = new RouteKit(slope, trail, lines);
        var recorded = Json.GetProperty("ladders").EnumerateArray().ToList();
        Assert.Equal(recorded.Select(ladder => ladder.GetProperty("id").GetString()), kit.Ladders.Select(ladder => ladder.Id));
        foreach (var (expected, ladder) in recorded.Zip(kit.Ladders))
        {
            var id = ladder.Id;
            SameMatrix(expected.GetProperty("laid"), ladder.Laid, $"{id} laid");
            Close(V(expected.GetProperty("ends")[0]), ladder.Start, $"{id} start");
            Close(V(expected.GetProperty("ends")[1]), ladder.End, $"{id} end");
            Close(V(expected.GetProperty("right")), ladder.Right, $"{id} right");
            Close(V(expected.GetProperty("middle")), ladder.Middle, $"{id} middle");
            Assert.Equal(expected.GetProperty("length").GetDouble(), ladder.Length, 12);
            Assert.Equal(expected.GetProperty("since").GetDouble(), ladder.Since);
            Assert.Equal(expected.GetProperty("raised").GetDouble(), ladder.Raised);
            var bars = expected.GetProperty("bars").EnumerateArray().ToList();
            Assert.Equal(bars.Count, ladder.Bars.Count);
            foreach (var (bar, at) in bars.Select((bar, at) => (bar, at)))
            {
                Close(new V3(bar[0].GetDouble(), bar[1].GetDouble(), bar[2].GetDouble()), ladder.Bars[at].From, $"{id} bar {at}");
                Close(new V3(bar[3].GetDouble(), bar[4].GetDouble(), bar[5].GetDouble()), ladder.Bars[at].To, $"{id} bar {at}");
                Assert.Equal(bar[6].GetDouble(), ladder.Bars[at].Radius);
            }
            Same(expected.GetProperty("geometry"), ladder.Geometry, id);
            var from = new Point(expected.GetProperty("from")[0].GetDouble(), expected.GetProperty("from")[1].GetDouble());
            var to = new Point(expected.GetProperty("to")[0].GetDouble(), expected.GetProperty("to")[1].GetDouble());
            foreach (var rungs in expected.GetProperty("rungs").EnumerateArray())
            {
                var (lowest, highest, up) = kit.Rungs(from, to, new Point(rungs[0].GetDouble(), rungs[1].GetDouble()));
                Assert.Equal(rungs[2].GetDouble(), lowest, 12);
                Assert.Equal(rungs[3].GetDouble(), highest, 12);
                Assert.Equal(rungs[4].GetDouble(), up, 12);
            }
            foreach (var on in expected.GetProperty("onLadder").EnumerateArray())
            {
                Close(new V3(on[1].GetDouble(), on[2].GetDouble(), on[3].GetDouble()), kit.OnLadder(from, to, on[0].GetDouble()), $"{id} up {on[0]}");
            }
        }
        foreach (var near in Json.GetProperty("nearBars").EnumerateArray())
        {
            Assert.Equal(near.GetProperty("bars").GetInt32(), kit.Bars(V(near.GetProperty("near")), 1.5, []).Count);
        }
    }

    [Fact]
    public void A_broken_ladder_swings_down_as_today()
    {
        var (_, slope, trail, lines) = Laid.Value;
        var staged = new Staged(slope, Json.GetProperty("brokenId").GetString()!);
        var kit = new RouteKit(staged, trail, lines);
        var swinging = kit.Ladders.Single(ladder => ladder.Id == staged.Broken);
        var recorded = Json.GetProperty("swing").EnumerateArray().ToDictionary(frame => frame.GetProperty("frame").GetInt32());
        var player = new V3(0, 0, 500);
        for (var frame = 0; frame < 300; frame += 1)
        {
            staged.Condition = frame < 10 ? LadderCondition.Whole : frame < 20 ? LadderCondition.Creaking : LadderCondition.Broken;
            staged.Torn = frame < 20 ? null : frame < 200 ? LadderEnd.Finish : LadderEnd.Start;
            staged.Raised = frame < 120 ? 0 : Math.Min((frame - 120) / 100.0, 1);
            var seconds = 1.0 / 60 + 0.002 * JsTrig.Sin(frame);
            var changed = kit.Update(player, seconds);
            if (!recorded.TryGetValue(frame, out var expected))
            {
                // Today's frames are kept every tenth, and whenever a ladder broke or was laid back.
                Assert.False(changed, $"frame {frame} changed here, not today");
                continue;
            }
            Assert.Equal(expected.GetProperty("seconds").GetDouble(), seconds);
            Assert.Equal(expected.GetProperty("changed").GetBoolean(), changed);
            Assert.Equal(expected.GetProperty("since").GetDouble(), swinging.Since, 12);
            Assert.Equal(expected.GetProperty("shownRaised").GetDouble(), swinging.Raised, 12);
            SameMatrix(expected.GetProperty("matrix"), swinging.Matrix, $"frame {frame}");
        }
    }

    [Fact]
    public void A_broken_ladder_hangs_as_today()
    {
        var broken = new BrokenLadder(4.3);
        foreach (var row in Json.GetProperty("hanging").EnumerateArray())
        {
            var (round, sway) = broken.Hanging(row[0].GetDouble(), row[1].GetDouble(), row[2].GetDouble());
            Assert.Equal(row[3].GetDouble(), round, 15);
            Assert.Equal(row[4].GetDouble(), sway, 15);
        }
    }

    [Fact]
    public void The_anchors_are_where_today_s_are()
    {
        var anchors = Laid.Value.Lines.Anchors;
        var recorded = Json.GetProperty("anchors");
        var knots = recorded.GetProperty("knots").EnumerateArray().ToList();
        Assert.Equal(knots.Select(knot => knot[0].GetString()).Order(StringComparer.Ordinal), anchors.Knots.Keys.Order(StringComparer.Ordinal));
        foreach (var knot in knots)
        {
            Close(new V3(knot[1].GetDouble(), knot[2].GetDouble(), knot[3].GetDouble()), anchors.Knots[knot[0].GetString()!], knot[0].GetString()!);
        }
        var stretches = recorded.GetProperty("stretches").EnumerateArray().ToList();
        Assert.Equal(stretches.Count, anchors.Stretches.Count);
        foreach (var (expected, stretch) in stretches.Zip(anchors.Stretches))
        {
            Close(V(expected.GetProperty("centre")), stretch.Centre, "centre");
            Assert.Equal(expected.GetProperty("radius").GetDouble(), stretch.Radius, 9);
            Same(expected.GetProperty("hardware"), stretch.Hardware, "hardware", 1e-6);
            var knotsMade = expected.GetProperty("knots");
            if (knotsMade.ValueKind == JsonValueKind.Null)
            {
                Assert.Null(stretch.Knots);
            }
            else
            {
                Same(knotsMade, stretch.Knots!, "knots", 1e-6);
            }
        }
        foreach (var shown in recorded.GetProperty("shown").EnumerateArray())
        {
            anchors.Show(V(shown.GetProperty("eye")));
            Assert.Equal(shown.GetProperty("triangles").GetInt32(), anchors.Triangles);
        }
    }

    /// <summary>A three.js matrix's sixteen numbers, column by column, the same as an affine's.</summary>
    private static void SameMatrix(JsonElement expected, Affine actual, string what)
    {
        double[] here =
        [
            actual.Ax.X, actual.Ax.Y, actual.Ax.Z, 0, actual.Ay.X, actual.Ay.Y, actual.Ay.Z, 0,
            actual.Az.X, actual.Az.Y, actual.Az.Z, 0, actual.Origin.X, actual.Origin.Y, actual.Origin.Z, 1,
        ];
        var today = expected.EnumerateArray().Select(value => value.GetDouble()).ToArray();
        Assert.Equal(16, today.Length);
        for (var at = 0; at < 16; at += 1)
        {
            Assert.True(Math.Abs(today[at] - here[at]) <= 1e-9 * Math.Max(1, Math.Abs(today[at])), $"{what} [{at}]: today {today[at]:R}, here {here[at]:R}");
        }
    }

    private static void Close(V3 expected, V3 actual, string what) =>
        Assert.True(expected.DistanceTo(actual) <= 1e-9 * Math.Max(1, expected.Length), $"{what}: today {expected}, here {actual}");

    /// <summary>The Icefall's ladders with one staged to break: it creaks, breaks, hangs from one end
    /// then the other, and is hauled back up, as the test says.</summary>
    private sealed class Staged(IKitLadders physics, string broken) : IKitLadders
    {
        public string Broken { get; } = broken;

        public LadderCondition Condition { get; set; } = Everest.Physics.LadderCondition.Whole;

        public LadderEnd? Torn { get; set; }

        public double Raised { get; set; }

        public IReadOnlyList<string> Ladders => physics.Ladders;

        public IReadOnlyList<Point> Ladder(string id) => physics.Ladder(id);

        public LadderCondition LadderCondition(string id) => id == Broken ? Condition : physics.LadderCondition(id);

        public LadderEnd? LadderTorn(string id) => id == Broken ? Torn : physics.LadderTorn(id);

        public double LadderRaised(string id) => id == Broken ? Raised : physics.LadderRaised(id);
    }
}
