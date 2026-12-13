using System.Text.Json;
using Everest.Core.Level;
using Xunit;

namespace Everest.Tests.Level;

/// <summary>The route's line as the C# core lays it, against today's game's and the file the nodes walk.</summary>
public class RouteLineTests
{
    private static readonly Lazy<string> Made = new(IcefallRoute.Json);

    /// <summary>
    /// Today's game's own line, read off its 3D Icefall for the test (#393, `tools/export-level.mjs`,
    /// kept as `route-from-todays-game.json`), from Base Camp to past the big crevasse: the core's
    /// ground and ladders, bent by the trail, lie on it to the export's tenth of a millimetre.
    /// </summary>
    [Fact]
    public void ItLiesOnTodaysGamesLine()
    {
        var today = Points(Repository.Text("godot/tests/Level/route-from-todays-game.json"));
        var made = Points(Made.Value);
        Assert.True(made.Count > today.Count);
        for (var at = 0; at < today.Count; at++)
        {
            var (expected, actual) = (today[at], made[at]);
            for (var column = 0; column < 5; column++)
            {
                Assert.True(Math.Abs(expected.Numbers[column] - actual.Numbers[column]) < 2e-4, $"row {at}, column {column}: {expected.Numbers[column]} against {actual.Numbers[column]}");
            }
            Assert.Equal(expected.Ladder, actual.Ladder);
        }
    }

    [Fact]
    public void ItRunsToCampOne()
    {
        using var document = JsonDocument.Parse(Made.Value);
        var root = document.RootElement;
        var last = Points(Made.Value)[^1];
        Assert.Equal(root.GetProperty("span").GetDouble(), -last.Numbers[3], 3);
        var ladders = root.GetProperty("ladders").EnumerateArray().Select(ladder => ladder.GetProperty("id").GetString()!).ToList();
        Assert.Contains("big-crevasse", ladders);
        Assert.Contains("top-crevasse", ladders);
        var named = Points(Made.Value).Select(point => point.Ladder).OfType<string>().Distinct().ToList();
        Assert.Equal(ladders, named);
    }

    /// <summary>`level/route.json` is the core's: `UPDATE_ROUTE=1 dotnet test tests` writes it again.</summary>
    [Fact]
    public void TheFileTheNodesWalkIsTheCores()
    {
        const string path = "godot/level/route.json";
        if (Environment.GetEnvironmentVariable("UPDATE_ROUTE") == "1")
        {
            Repository.Write(path, Made.Value);
        }
        Assert.Equal(Made.Value, Repository.Text(path));
    }

    private sealed record Row(double[] Numbers, string? Ladder);

    private static List<Row> Points(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.GetProperty("points").EnumerateArray().Select(row => new Row(
            [.. Enumerable.Range(0, 5).Select(column => row[column].GetDouble())],
            row[5].ValueKind == JsonValueKind.String ? row[5].GetString() : null))];
    }
}
