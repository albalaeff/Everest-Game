using System.Text.RegularExpressions;
using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>The numbers Pemba says, from the knowledge base (#212, #218), as
/// <c>sherpa-facts.test.ts</c> says.</summary>
public class SherpaFactsTests
{
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    /// <summary>A fill in one of his lines, <c>{name}</c>: a word of JavaScript's <c>\w</c>.</summary>
    private static readonly Regex Fill = new(@"\{(\w+)\}", RegexOptions.ECMAScript);

    [Fact]
    public void FillsHisLinesWithTheKnowledgeBasesNumbersTheYearsAsTheyAreWritten()
    {
        var fills = new SherpaFacts(Knowledge).Fills;
        var ladders = Knowledge.Range("route.icefall-ladders");

        Expect.SameJson<IReadOnlyDictionary<string, object>>(
            new Dictionary<string, object>
            {
                ["flow"] = JsMath.Round(Knowledge.Number("route.icefall-flow") * 10) / 10,
                ["least"] = ladders.Min,
                ["most"] = ladders.Max,
                ["fallYear"] = "2012",
                ["avalancheYear"] = "2014",
                ["stormYear"] = "1996",
                ["quakeYear"] = "2015",
                ["fieldAltitude"] = JsMath.Round(Knowledge.Number("route.football-field-altitude") / 10) * 10,
                ["campAltitude"] = JsMath.Round(Knowledge.Number("route.camp-1-altitude") / 10) * 10,
                ["camp2Altitude"] = JsMath.Round(Knowledge.Number("route.camp-2-altitude") / 10) * 10,
                ["water"] = JsMath.Round(Knowledge.Number("body.water-loss") * 10) / 10,
                ["clientLeast"] = Knowledge.Range("sherpas.client-crossings").Min,
                ["clientMost"] = Knowledge.Range("sherpas.client-crossings").Max,
                ["crossLeast"] = Knowledge.Range("sherpas.icefall-crossings").Min,
                ["crossMost"] = Knowledge.Range("sherpas.icefall-crossings").Max,
                ["firstYear"] = "1953",
                ["firstTime"] = "11:30",
                ["kamiRita"] = Knowledge.Number("history.most-ascents"),
                ["lhakpa"] = Knowledge.Number("history.most-ascents-woman"),
                ["babuHours"] = Knowledge.Number("history.longest-on-top"),
            },
            fills);
    }

    [Fact]
    public void HasANumberForEveryFillHisLinesNameButTheClocksTime()
    {
        var fills = new SherpaFacts(Knowledge).Fills;
        var named = ContentFiles.Json("sherpa.json").GetProperty("en").EnumerateObject()
            .SelectMany(line => Fill.Matches(line.Value.GetString()!).Select(found => found.Groups[1].Value));

        Assert.Equal(
            named.Distinct(StringComparer.Ordinal).Where(fill => fill != "time").Order(StringComparer.Ordinal),
            fills.Keys.Order(StringComparer.Ordinal));
    }
}
