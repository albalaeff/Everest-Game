using System.Text.RegularExpressions;
using Everest.Content;
using Everest.Core;
using Everest.Core.BaseCamp;
using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class CityTextTests
{
    private static readonly TextFile File = TextFile.Parse(ContentFiles.Text("kathmandu.json"));

    [Fact]
    public void EnglishAndRussianHaveTheSameFieldsAndPlaceholders()
    {
        var en = File.In(Language.English);
        var ru = File.In(Language.Russian);
        Assert.Equal(en.Names.Order(), ru.Names.Order());
        static IEnumerable<string> Fields(string text) =>
            Regex.Matches(text, @"\{[^{}]+\}").Select(match => match.Value).Order();
        foreach (string name in en.Names)
        {
            Assert.False(string.IsNullOrWhiteSpace(en.Say(name)), name);
            Assert.False(string.IsNullOrWhiteSpace(ru.Say(name)), name);
            Assert.Equal(Fields(en.Say(name)), Fields(ru.Say(name)));
        }
    }

    [Fact]
    public void EverySupplyHasALabelAndAnExplanationForTheBuyer()
    {
        foreach (var supply in Arrival.Stock)
        {
            string key = PackChoice.Name(supply.Item);
            Assert.Equal(supply.Name, File.In(Language.English).Say($"item.{key}"));
            foreach (var lang in Language.All)
            {
                var text = File.In(lang);
                var label = text.Say($"item.{key}");
                Assert.NotEmpty(text.Say($"use.{key}"));
                Assert.Contains(label, text.Say("shop.saved", ("item", label)));
                Assert.Contains(lang.Write(supply.Price), text.Say("price", ("sum", supply.Price)));
            }
        }
    }

    [Fact]
    public void EveryJournalStudyHasAClueAndAnEntryForEachLanguage()
    {
        foreach (var lang in Language.All)
        {
            var text = File.In(lang);
            for (int i = 0; i < 5; ++i)
                foreach (var field in new[] { "title", "clue", "body" })
                    Assert.NotEmpty(text.Say($"study.{i}.{field}"));
            Assert.NotEqual(text.Say("study.1.clue"), text.Say("study.2.clue"));
        }
    }
}
