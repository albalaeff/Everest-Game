using Everest.Simulation;
using Xunit;

namespace Everest.Replays.Tests;

/// <summary>The replays' digest, the same as today's game takes (<c>godot-replays.test.ts</c> pins
/// the same digests of the same data).</summary>
public class ReplayDigestTests
{
    public static TheoryData<string, string> Pinned => new()
    {
        { "null", "050c5d1f" },
        { "true", "070c6045" },
        { "false", "040c5b8c" },
        { "0", "ea2e42f2" },
        { "[0.30000000000000004, 1e21, -1.5, 3, 5e-324, 1.7976931348623157e308]", "6f66dc80" },
        { "\"Khumbu Icefall – Camp 1, 6,065 m\"", "83339755" },
        { """{ "b": 1, "a": [true, false, "é"], "c": { "d": -0 } }""", "60529466" },
        { "{}", "ca71aada" },
        { """{ "a": null }""", "63060d98" },
        {
            """{ "rules": { "mountain-clock": { "date": "2026-04-20", "time": "04:00", "steps": 0, "skipped": 0 } }, "random": [1, -2, 3, -4] }""",
            "c53b9ee6"
        },
    };

    [Theory]
    [MemberData(nameof(Pinned))]
    public void GivesTheDigestsTodaysGameGives(string json, string digest)
    {
        Assert.Equal(digest, ReplayDigest.Of(JsonState.Parse(json)));
    }

    [Fact]
    public void ReadsAnObjectsKeysInOrderWhateverOrderTheyCameIn()
    {
        Assert.Equal("60529466", ReplayDigest.Of(JsonState.Parse("""{ "c": { "d": 0 }, "a": [true, false, "é"], "b": 1 }""")));
    }

    [Fact]
    public void ReadsNoughtAsNoughtWhateverItsSignAndTellsEveryKindOfValueApart()
    {
        Assert.Equal(ReplayDigest.Of(JsonState.Parse("0")), ReplayDigest.Of(JsonState.Parse("-0")));
        string[] kinds = ["null", "false", "true", "0", "\"\"", "[]", "{}", "[null]", """{ "": null }"""];
        Assert.Equal(kinds.Length, kinds.Select(kind => ReplayDigest.Of(JsonState.Parse(kind))).Distinct().Count());
    }
}
