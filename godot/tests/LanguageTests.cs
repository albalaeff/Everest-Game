using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class LanguageTests
{
    [Theory]
    [InlineData("ru")]
    [InlineData("ru_RU")]
    [InlineData("ru-RU")]
    [InlineData("RU_ru")]
    public void ARussianComputerIsSpokenToInRussian(string locale)
    {
        Assert.Same(Language.Russian, Language.OfLocale(locale));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("en_GB")]
    [InlineData("de_DE")]
    [InlineData("uk_UA")]
    [InlineData("")]
    public void AnyOtherIsSpokenToInEnglish(string locale)
    {
        Assert.Same(Language.English, Language.OfLocale(locale));
    }

    [Fact]
    public void ALanguageIsFoundByItsCodeInTheContentFiles()
    {
        Assert.Same(Language.Russian, Language.Of("ru"));
        Assert.Same(Language.English, Language.Of("en"));
        Assert.Null(Language.Of("fr"));
        Assert.Equal([Language.English, Language.Russian], Language.All);
    }

    [Fact]
    public void ANumberIsWrittenAsTheLanguageWritesIt()
    {
        Assert.Equal("8,412", Language.English.Write(8412));
        Assert.Equal("8 412", Language.Russian.Write(8412));
        Assert.Equal("5,340.5", Language.English.Write(5340.5));
        Assert.Equal("0,25", Language.Russian.Write(0.25));
        Assert.Equal("-12", Language.English.Write(-12));
        Assert.Equal("1.235", Language.English.Write(1.23456));
    }
}
