using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class TextsTests
{
    private static readonly Texts English = new(Language.English, [
        ("took", "Base Camp to Camp 1: {time}."),
        ("duration", "{hours} h {minutes} min"),
        ("plain", "Continue"),
    ]);

    [Fact]
    public void ItSaysATextWithItsFillsFilledInNumbersToo()
    {
        var time = English.Say("duration", ("hours", 4), ("minutes", 50));

        Assert.Equal("4 h 50 min", time);
        Assert.Equal("Base Camp to Camp 1: 4 h 50 min.", English.Say("took", ("time", time)));
    }

    [Fact]
    public void ItWritesANumberAsItsLanguageDoes()
    {
        Assert.Equal("A 7,000 m peak first", new Texts(Language.English, [("peak", "A {peak} m peak first")]).Say("peak", ("peak", 7000)));
        Assert.Equal("Сначала пик 7 000 м", new Texts(Language.Russian, [("peak", "Сначала пик {peak} м")]).Say("peak", ("peak", 7000.0)));
    }

    [Fact]
    public void ItSaysATextWithNoFillsAsItIs()
    {
        Assert.Equal("Continue", English.Say("plain"));
    }

    [Fact]
    public void ItNamesTheTextsItHasInTheirOrder()
    {
        Assert.Equal(["took", "duration", "plain"], English.Names);
        Assert.True(English.Has("plain"));
        Assert.False(English.Has("missing"));
    }

    [Fact]
    public void ItRefusesANameItHasNoTextFor()
    {
        Assert.Throws<ArgumentException>(() => English.Say("missing"));
    }
}
