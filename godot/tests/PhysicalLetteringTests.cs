using System.Xml.Linq;
using Xunit;

namespace Everest.Tests;

public class PhysicalLetteringTests
{
    [Theory]
    [InlineData("src/Kathmandu/ShopKit.gd")]
    [InlineData("src/Kathmandu/StreetMesh.cs")]
    [InlineData("src/Kathmandu/Shrine/Wheels.cs")]
    [InlineData("src/Kathmandu/Passport/props.gd")]
    [InlineData("src/Devices/DeviceFace.cs")]
    [InlineData("textures/kt_signs.svg")]
    public void WorldTextDoesNotUseTheInterfaceFace(string asset)
    {
        string source = Repository.Text("godot/" + asset);
        Assert.DoesNotContain("fonts/Inter.ttf", source, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/ inter -->", source, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"Inter\"", source, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CounterAndLanePrintSurvivesImportWithoutSystemFonts()
    {
        var atlas = XElement.Parse(Repository.Text("godot/textures/counter_print.svg"));
        XNamespace svg = atlas.Name.Namespace;
        Assert.Empty(atlas.Descendants(svg + "text"));
        Assert.Empty(atlas.Descendants(svg + "image"));
        var panels = atlas.Elements(svg + "g").ToDictionary(g => (string)g.Attribute("id")!);
        Assert.Equal("0 0 4096 2048", (string?)atlas.Attribute("viewBox"));
        Assert.Equal(32, panels.Count);
        int index = 0;
        foreach (var panel in panels.Values)
        {
            Assert.Equal($"translate({16 + index % 4 * 1024} {16 + index / 4 * 256})",
                (string?)panel.Attribute("transform"));
            Assert.NotEmpty(panel.Descendants(svg + "path").Elements(svg + "title"));
            ++index;
        }
        Assert.Equal(new[] { "shechen", "lane1", "lane2", "lane3", "court", "collection",
            "wrap", "wrap1", "wrap2", "produce", "produce1", "produce2", "fitting", "fitting1",
            "fitting2", "returns0", "returns1", "returns2", "drinks", "chiya", "gift", "dhaka",
            "barber", "repair", "pharmacy", "bakery", "coffee", "pickup", "tailor", "rice",
            "chicken", "chops" }, panels.Keys.ToArray());
        foreach (var name in new[] { "collection", "wrap", "produce", "fitting", "shechen", "court" })
        {
            var lines = panels[name].Descendants(svg + "title").Select(t => t.Value).ToArray();
            Assert.Contains(lines, t => t.Any(c => c is >= 'अ' and <= 'ॿ'));
            Assert.Contains(lines, t => t.Any(char.IsAsciiLetter));
        }
        Assert.Contains("mipmaps/generate=true", Repository.Text("godot/textures/counter_print.svg.import"));
    }
}
