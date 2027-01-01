using Xunit;

namespace Everest.Tests;

public class WayfindingTests
{
    [Theory]
    [InlineData("ArchivoBlack")]
    [InlineData("Mukta")]
    [InlineData("Overpass")]
    [InlineData("Laila")]
    [InlineData("Khand")]
    [InlineData("Kalam")]
    [InlineData("YatraOne")]
    public void StreetFacesShipWithOutlinesAndLicenceAndNeedNoInstalledFonts(string family)
    {
        string name = $"godot/fonts/{family}";
        var bytes = Repository.Bytes(name + ".ttf");
        Assert.Equal(new byte[] { 0, 1, 0, 0 }, bytes[..4]);
        Assert.Contains("SIL OPEN FONT LICENSE", Repository.Text(name + "-OFL.txt"),
            StringComparison.OrdinalIgnoreCase);
        var options = Repository.Text(name + ".ttf.import");
        Assert.Contains("generate_mipmaps=true", options);
        Assert.Contains("allow_system_fallback=false", options);
        Assert.Contains($"source_file=\"res://fonts/{family}.ttf\"", options);
    }
}
