using System.Text.Json;
using Everest.Core.Climbers;
using Everest.Core.Ropes;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Ropes;

public class SoftRopeTests
{
    /// <summary>A scene of today's (<c>ropes.json</c>): its rope made as it was, on its ground, and
    /// each op done to it as it was; after each recorded op, how the rope lay, and what it said of
    /// its points, here and there.</summary>
    private int Replay(JsonElement scene)
    {
        var made = scene.GetProperty("make");
        var held = made.GetProperty("held");
        var rope = new SoftRope(new RopeMake(
            [.. made.GetProperty("laid").EnumerateArray().Select(Recorded.V)],
            made.GetProperty("length").GetDouble(),
            made.GetProperty("spacing").GetDouble(),
            made.GetProperty("kilos").GetDouble(),
            made.GetProperty("radius").GetDouble(),
            made.GetProperty("bend").GetDouble(),
            made.GetProperty("damping").GetDouble(),
            held[0].GetBoolean(),
            held[1].GetBoolean(),
            made.GetProperty("touches").GetBoolean()));
        Assert.Equal(scene.GetProperty("count").GetInt32(), rope.Count);
        Assert.Equal(scene.GetProperty("spacing").GetDouble(), rope.Spacing);
        var ground = scene.GetProperty("ground").ValueKind == JsonValueKind.Null ? null : new RopeGround(Recorded.Line(scene.GetProperty("ground")));
        var records = scene.GetProperty("records").EnumerateArray().ToList();
        var next = 0;
        var worst = 0;
        var index = 0;
        var bends = new List<V3>();
        foreach (var op in scene.GetProperty("ops").EnumerateArray())
        {
            var holds = new List<V3>();
            if (op.GetProperty("op").GetString() == "rest")
            {
                rope.Rest(op.GetProperty("seconds").GetDouble(), op.GetProperty("each").GetDouble(), op.GetProperty("kept").GetDouble(), ground);
            }
            else
            {
                if (op.TryGetProperty("live", out var live))
                {
                    rope.Live = live.GetBoolean();
                }
                if (op.TryGetProperty("ends", out var ends))
                {
                    for (var which = 0; which < 2; which += 1)
                    {
                        if (ends[which].ValueKind != JsonValueKind.Null)
                        {
                            rope.End(which, Recorded.V(ends[which]));
                        }
                    }
                }
                foreach (var hold in Each(op, "holds"))
                {
                    holds.Add(rope.Hold(hold.GetProperty("param").GetDouble(), Recorded.V(hold.GetProperty("at")), hold.GetProperty("owner").GetInt32()));
                }
                foreach (var tether in Each(op, "tethers"))
                {
                    rope.Tether(
                        tether.GetProperty("param").GetDouble(),
                        Recorded.V(tether.GetProperty("from")),
                        tether.GetProperty("reach").GetDouble(),
                        tether.GetProperty("kilos").GetDouble(),
                        tether.GetProperty("owner").GetInt32());
                }
                foreach (var weigh in Each(op, "weighs"))
                {
                    rope.Weigh(weigh.GetProperty("param").GetDouble(), weigh.GetProperty("kilos").GetDouble());
                }
                if (op.TryGetProperty("wake", out var wake) && wake.GetBoolean())
                {
                    rope.Wake();
                }
                var wind = op.TryGetProperty("wind", out var blowing) ? Recorded.V(blowing) : V3.Zero;
                rope.Frame(op.GetProperty("seconds").GetDouble(), op.GetProperty("steps").GetInt32(), wind, op.GetProperty("time").GetDouble(), ground);
            }
            if (op.TryGetProperty("record", out var record) && record.GetBoolean())
            {
                var expected = records[next];
                Assert.Equal(index, expected.GetProperty("op").GetInt32());
                var name = $"{scene.GetProperty("name").GetString()} op {index}";
                // Every point the very same 32-bit number as today's.
                var differing = Recorded.Differing(expected.GetProperty("points"), rope.Points);
                worst = Math.Max(worst, differing);
                Assert.Equal(expected.GetProperty("asleep").GetBoolean(), rope.Asleep);
                Assert.Equal(expected.GetProperty("mends").GetInt32(), rope.Mends);
                var heldAt = expected.GetProperty("held").EnumerateArray().Select(Recorded.V).ToList();
                Assert.Equal(heldAt.Count, holds.Count);
                for (var at = 0; at < holds.Count; at += 1)
                {
                    Recorded.Near(heldAt[at], holds[at], 1e-6, $"{name} hold {at}");
                }
                var parameters = Recorded.Doubles(scene.GetProperty("params"));
                for (var at = 0; at < parameters.Length; at += 1)
                {
                    Recorded.Near(Recorded.V(expected.GetProperty("point")[at]), rope.Point(parameters[at]), 1e-6, $"{name} point {parameters[at]}");
                    Recorded.Near(Recorded.V(expected.GetProperty("ahead")[at]), rope.Ahead(parameters[at]), 1e-4, $"{name} ahead {parameters[at]}");
                }
                var targets = scene.GetProperty("targets").EnumerateArray().Select(Recorded.V).ToList();
                for (var at = 0; at < targets.Count; at += 1)
                {
                    var nearest = expected.GetProperty("nearest")[at];
                    Recorded.Near(nearest[0].GetDouble(), rope.Nearest(targets[at]), 1e-4, $"{name} nearest");
                    Recorded.Near(nearest[1].GetDouble(), rope.Nearest(targets[at], 1, rope.Length - 1), 1e-4, $"{name} nearest within");
                }
                var bent = expected.GetProperty("bent").EnumerateArray().ToList();
                var pieces = 0;
                for (var piece = 0; piece < rope.Count - 1; piece += 1)
                {
                    var count = rope.BentAt(piece, bends);
                    if (count == 0)
                    {
                        continue;
                    }
                    Assert.True(pieces < bent.Count, $"{name}: piece {piece} is bent here, not today");
                    Assert.Equal(bent[pieces][0].GetInt32(), piece);
                    Assert.Equal((bent[pieces].GetArrayLength() - 1) / 3, count);
                    pieces += 1;
                }
                Assert.Equal(bent.Count, pieces);
                next += 1;
            }
            index += 1;
        }
        Assert.Equal(records.Count, next);
        return worst;
    }

    private static IEnumerable<JsonElement> Each(JsonElement op, string name) =>
        op.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : [];

    private JsonElement Scene(string name) =>
        Recorded.Json.GetProperty("scenes").EnumerateArray().First(scene => scene.GetProperty("name").GetString() == name);

    [Theory]
    [InlineData("hang")]
    [InlineData("slope")]
    [InlineData("face")]
    [InlineData("climbers")]
    [InlineData("cowstail")]
    [InlineData("dangle-first")]
    [InlineData("dangle-last")]
    public void HangsAsTodaysGameHangsIt(string name)
    {
        var differing = Replay(Scene(name));
        Assert.True(differing == 0, $"{name}: {differing} of a frame's numbers differ from today's");
    }
}
