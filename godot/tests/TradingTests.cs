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

    [Fact]
    public void EveryShopHasAPhotographOfItsOwn()
    {
        var trades = Enumerable.Range(0, 32).Concat(Enumerable.Range(Trading.City, Trading.Painted));
        var places = trades.SelectMany(t => Enumerable.Range(0, Trading.Looks).Select(look => Trading.Photograph(t, look))).ToList();
        Assert.Equal(Enumerable.Range(0, (32 + Trading.Painted) * Trading.Looks), places.Order());
    }

    [Fact]
    public void EveryTradeIsSetOutInALayoutOfItsOwn()
    {
        string source = Repository.Text("godot/src/Kathmandu/ShopFront.gd");
        string layouts = source[source.IndexOf("func _lay_out", StringComparison.Ordinal)..];
        var laid = Regex.Matches(layouts, @"^        (\d+(?:, \d+)*):", RegexOptions.Multiline).SelectMany(m => m.Groups[1].Value.Split(", ").Select(int.Parse)).ToHashSet();
        foreach (int trade in Enumerable.Range(0, 32).Concat(Enumerable.Range(Trading.City, Trading.Painted))) Assert.Contains(trade, laid);
    }
}
