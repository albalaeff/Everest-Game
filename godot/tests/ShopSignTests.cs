using System.Xml.Linq;
using Xunit;

namespace Everest.Tests;

public class ShopSignTests
{
    [Fact]
    public void PrintedFrontsHaveMatchingProjectingBoardsWithoutDependingOnInstalledFonts()
    {
        string artwork = Repository.Text("godot/textures/kt_signs.svg");
        Assert.DoesNotContain("/ inter -->", artwork, StringComparison.OrdinalIgnoreCase);
        var atlas = XElement.Parse(artwork);
        XNamespace svg = atlas.Name.Namespace;
        Assert.Equal("0 0 4096 2048", (string?)atlas.Attribute("viewBox"));
        Assert.Empty(atlas.Descendants(svg + "text"));
        Assert.Empty(atlas.Descendants(svg + "image"));
        var tiles = atlas.Elements(svg + "g").ToDictionary(g => (string)g.Attribute("id")!);
        string Tile(string id, int x, int y)
        {
            var tile = tiles[id];
            Assert.Equal($"translate({x} {y})", (string?)tile.Attribute("transform"));
            Assert.NotEmpty(tile.Descendants(svg + "path"));
            return (string)tile.Element(svg + "title")!;
        }

        // Slots 0–31 are street businesses, 32–34 the playable shops, 35–37 the market.
        var names = new HashSet<string>();
        for (int i = 0; i < 38; ++i)
        {
            string name = Tile($"front-{i}", i % 4 * 1024, i / 4 * 128);
            Assert.True(names.Add(name), name);
            Assert.Equal(name, Tile($"blade-{i}", i % 16 * 256, 1280 + i / 16 * 256));
        }
        for (int i = 38; i < 48; ++i)
        {
            string tenant = Tile($"blade-{i}", i % 16 * 256, 1280 + i / 16 * 256);
            Assert.True(names.Add(tenant), tenant);
        }
        Assert.Contains("Khumbu Alpine", names);
        Assert.Contains("Summit Oxygen", names);
        Assert.Contains("Ason Provisions", names);
    }
}
