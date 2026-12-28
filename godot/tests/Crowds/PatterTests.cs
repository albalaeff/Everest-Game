using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Crowds;

/// <summary>What the shopkeepers say about their shops, and Asan's sellers about their stalls.</summary>
public class PatterTests
{
    // Every trade that is open to the street somewhere: under the old town's painted boards, on the newer roads, or round the stupa.
    private static readonly int[] Trades = [.. Enumerable.Range(0, 32)
        .Concat(Enum.GetValues<District>().SelectMany(area => { var dice = new Random(3); return Enumerable.Range(0, 1500).Select(_ => Trading.Draw(area, dice)); }))
        .Concat(BoudhaHouses.All.SelectMany(h => h.Shops.Concat(h.Side)).Where(s => s.Sells).Select(s => s.Trade))
        .Distinct().Where(t => !Trading.Glazed(t)).Order()];

    // What the stalls and the shops' rooms of Asan sell, by their letters.
    private static readonly int[] Stalls = [.. "sgrjdbkzexohpuFfnmcvtwliaq".Select(Patter.Stall)];

    [Fact]
    public void EveryTradeHasItsOwnWords()
    {
        Assert.True(Trades.Length > 30);
        foreach (int trade in Trades.Concat(Stalls))
            foreach (float hour in (ReadOnlySpan<float>)[8, 12.5f, 19])
                Assert.True(Patter.Lines.Count(l => l.Trades.Contains(trade) && Tales.Now(l.When, hour, 0)) >= 2, $"{trade} has little to say at {hour}");
        // And nothing is written that nobody ever says.
        Assert.All(Patter.Lines.SelectMany(l => l.Trades).Distinct(), trade => Assert.Contains(trade, (int[])[.. Trades, .. Stalls, Patter.Bench]));
    }

    [Fact]
    public void WhoeverOnlyDrinksTeaSellsNothing()
    {
        var patter = new Patter();
        var theirs = Patter.Lines.Where(l => l.Trades.Contains(Patter.Bench)).Select(l => l.Text).ToArray();
        for (int i = 0; i < 12; i++) Assert.Contains(patter.Say(Patter.Bench, i, 7 + i, i % 3 * .4f), theirs);
        Assert.DoesNotContain(Patter.Bench, Stalls);
    }

    [Fact]
    public void AskingAgainBringsSomethingElse()
    {
        foreach (int trade in Trades.Concat(Stalls))
        {
            var patter = new Patter();
            var said = new List<string>();
            for (int i = 0; i < 5; i++) said.Add(patter.Say(trade, trade * 7, 12, 0));
            for (int i = 1; i < said.Count; i++) Assert.NotEqual(said[i - 1], said[i]);
            Assert.Contains(said, line => Patter.Lines.Any(l => l.Text == line && l.Trades.Contains(trade)));
        }
        // Two of one trade next door to each other begin with something else.
        var both = new Patter();
        Assert.NotEqual(both.Say(139, 5, 12, 0), both.Say(139, 5, 12, 0));
    }

    [Fact]
    public void TheWordsFitOnTheScreen()
    {
        Assert.Equal(Patter.Lines.Length, Patter.Lines.Select(l => l.Text).Distinct().Count());
        foreach (var (_, _, text) in Patter.Lines)
        {
            Assert.InRange(text.Length, 8, 96);
            Assert.DoesNotContain('\'', text);
            Assert.DoesNotContain("  ", text);
        }
    }
}
