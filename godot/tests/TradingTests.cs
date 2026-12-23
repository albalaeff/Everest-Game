using System.Text.RegularExpressions;
using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class TradingTests
{
    private static HashSet<int> Seen(District area)
    {
        var random = new Random(7);
        return [.. Enumerable.Range(0, 2000).Select(_ => Trading.Draw(area, random))];
    }

    [Fact]
    public void EveryTradeHasABoard()
    {
        foreach (var area in Enum.GetValues<District>())
            Assert.All(Seen(area), t => Assert.True(t is >= 0 and < 32 or >= Trading.City and < Trading.City + Trading.Painted, $"{area}: {t}"));
    }

    [Fact]
    public void ADistrictHasManyTradesAndItsOwnMix()
    {
        foreach (var area in Enum.GetValues<District>()) Assert.True(Seen(area).Count >= 20, $"{area}: {Seen(area).Count}");
        // Tyres and water tanks are sold in Baneshwor, not among the thangkas of Patan or the watches of New Road.
        Assert.Contains(115, Seen(District.Baneshwor));
        Assert.DoesNotContain(115, Seen(District.Patan));
        Assert.DoesNotContain(115, Seen(District.NewRoad));
        Assert.Contains(139, Seen(District.Patan));
    }

    [Fact]
    public void ThePainterLettersAsManyBoardsAsTheCityHangs()
    {
        string source = Repository.Text("godot/tools/paint-city-signs.mjs");
        string boards = source[source.IndexOf("const BOARDS", StringComparison.Ordinal)..source.IndexOf("const ENGLISH_FIRST", StringComparison.Ordinal)];
        var rows = Regex.Matches(boards, @"^  \[""", RegexOptions.Multiline);
        Assert.Equal(Trading.Painted, rows.Count);
        Assert.Contains($"BOARDS.slice(0, {Trading.Hanging})", source);
    }
}
