using System.Xml.Linq;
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

    [Fact]
    public void OutlinedBoardsPointBothWaysAndOnlyCounterThreeIsOpen()
    {
        var atlas = XElement.Parse(Repository.Text("godot/textures/wayfinding.svg"));
        XNamespace svg = atlas.Name.Namespace;
        Assert.Equal("0 0 2048 2048", (string?)atlas.Attribute("viewBox"));
        Assert.Empty(atlas.Descendants(svg + "text"));
        Assert.Empty(atlas.Descendants(svg + "image"));
        var boards = atlas.Elements(svg + "g").ToDictionary(g => (string)g.Attribute("id")!);
        string[] Lines(string name, int x, int y)
        {
            var art = boards[name];
            Assert.Equal($"translate({x} {y})", (string?)art.Attribute("transform"));
            return art.Elements(svg + "path").Where(p => ((string?)p.Attribute("d"))?.Length > 0)
                .Elements(svg + "title").Select(t => t.Value).ToArray();
        }
        Assert.Equal(new[] { "गौशाला", "GAUSHALA", "नगर केन्द्र", "CITY CENTRE" }, Lines("city", 14, 14));
        Assert.Equal(new[] { "त्रिभुवन अन्तर्राष्ट्रिय विमानस्थल", "TRIBHUVAN INTERNATIONAL AIRPORT" },
            Lines("inbound", 14, 398));
        Assert.Equal(new[] { "अध्यागमन", "Passport Control" }, Lines("passport", 14, 784));
        Assert.Equal(new[] { "बाहिर", "Exit" }, Lines("exit", 14, 1000));
        Assert.Equal(new[] { "आगमन", "Arrivals" }, Lines("arrivals", 14, 1254));
        Assert.Equal(new[] { "पार्सल", "PARCELS" }, Lines("parcels", 14, 1510));
        for (int lane = 1; lane <= 5; lane++)
            Assert.Equal(new[] { $"{lane:00}", lane == 3 ? "खुला" : "बन्द", lane == 3 ? "OPEN" : "CLOSED" },
                Lines($"lane-{lane}", 1282, 1000 + (lane - 1) * 162));
    }
}
