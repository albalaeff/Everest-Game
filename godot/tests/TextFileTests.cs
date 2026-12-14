using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class TextFileTests
{
    [Fact]
    public void ItReadsEachLanguageOfAContentFile()
    {
        var file = TextFile.Parse("""{ "en": { "join": "Join", "code": "Room {code}" }, "ru": { "join": "Войти", "code": "Комната {code}" } }""");

        Assert.Equal("Join", file.In(Language.English).Say("join"));
        Assert.Equal("Комната AB12C", file.In(Language.Russian).Say("code", ("code", "AB12C")));
        Assert.Same(Language.Russian, file.In(Language.Russian).Language);
        Assert.Equal([Language.English, Language.Russian], file.Languages);
    }

    [Fact]
    public void ItRefusesALanguageTheFileHasNot()
    {
        var file = TextFile.Parse("""{ "en": { "join": "Join" } }""");

        Assert.Throws<ArgumentException>(() => file.In(Language.Russian));
    }

    [Fact]
    public void ItRefusesWhatIsNotWords()
    {
        Assert.Throws<FormatException>(() => TextFile.Parse("""{ "en": { "join": 5 } }"""));
        Assert.Throws<FormatException>(() => TextFile.Parse("""{ "en": ["Join"] }"""));
    }

    /// <summary>Russian and English are equals (docs/guidelines/interface.md → Words): each file
    /// the screens say has every text in both.</summary>
    [Theory]
    [InlineData("content/menu.json")]
    [InlineData("content/room.json")]
    [InlineData("content/sherpa.json")]
    [InlineData("content/screens.json")]
    [InlineData("content/climber.json")]
    [InlineData("content/pack.json")]
    [InlineData("content/gear.json")]
    public void TheScreensFilesSayEverythingInBothLanguages(string path)
    {
        var file = TextFile.Parse(Repository.Text(path));

        Assert.Equal(file.In(Language.English).Names.Order(), file.In(Language.Russian).Names.Order());
    }

    [Fact]
    public void EachLanguageNamesItselfInItself()
    {
        var file = TextFile.Parse(Repository.Text("content/screens.json"));

        Assert.Equal("English", file.In(Language.English).Say("language"));
        Assert.Equal("Русский", file.In(Language.Russian).Say("language"));
    }
}
