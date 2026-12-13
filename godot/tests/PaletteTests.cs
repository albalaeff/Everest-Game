using Everest.Core;
using Xunit;

namespace Everest.Tests;

/// <summary>
/// Words stand out from whatever passes behind them (docs/guidelines/interface.md → Text): 4.5:1,
/// or 3:1 for large words and for the marks of what's chosen (WCAG 2.2, 1.4.3 and 1.4.11), against
/// the worst the mountain can put behind them, sunlit snow.
/// </summary>
public class PaletteTests
{
    private static readonly Rgba Sunlit = Rgba.Hex("#ffffff");

    [Fact]
    public void TheMenusWordsStandOutOverSunlitSnowInTheirShade()
    {
        Assert.True(Palette.Contrast(Palette.Snow, Palette.ShadeAtWords, Sunlit) >= 7);
        Assert.True(Palette.Contrast(Palette.Mist, Palette.ShadeAtWords, Sunlit) >= 4.5);
        Assert.True(Palette.Contrast(Palette.Ice, Palette.ShadeAtWords, Sunlit) >= 4.5);
    }

    [Fact]
    public void TheFaintestWordsStandOutInTheShadeAndOnGlass()
    {
        Assert.True(Palette.Contrast(Palette.Faint, Palette.ShadeAtWords, Sunlit) >= 4.5);
        Assert.True(Palette.Contrast(Palette.Faint, Palette.Glass, Sunlit) >= 4.5);
    }

    [Fact]
    public void TheMarkOfWhatsChosenStandsOut()
    {
        Assert.True(Palette.Contrast(Palette.Rope, Palette.ShadeAtWords, Sunlit) >= 3);
        Assert.True(Palette.Contrast(Palette.RopeInk, Palette.Rope, Sunlit) >= 4.5);
    }

    [Fact]
    public void TheClimbsScreenReadsOnItsGlassOverSunlitSnow()
    {
        Assert.True(Palette.Contrast(Palette.Snow, Palette.Plate, Sunlit) >= 7);
        Assert.True(Palette.Contrast(Palette.Mist, Palette.Plate, Sunlit) >= 4.5);
        Assert.True(Palette.Contrast(Palette.Ice, Palette.Plate, Sunlit) >= 4.5);
        Assert.True(Palette.Contrast(Palette.Rope, Palette.Plate, Sunlit) >= 4.5);
        Assert.True(Palette.Contrast(Palette.Sun, Palette.Plate, Sunlit) >= 4.5);
        Assert.True(Palette.Contrast(Palette.Snow, Palette.PlateDanger, Sunlit) >= 7);
        Assert.True(Palette.Contrast(Palette.Faint, Palette.SheetGlass, Sunlit) >= 4.5);
        Assert.True(Palette.Contrast(Palette.Danger, Palette.SheetGlass, Sunlit) >= 4.5);
    }

    [Fact]
    public void ContrastIsCountedAsWcagCountsIt()
    {
        var black = Rgba.Hex("#000000");

        Assert.Equal(21, Palette.Contrast(Sunlit, black, black), 6);
        Assert.Equal(1, Palette.Contrast(black, black, black), 6);
    }
}
