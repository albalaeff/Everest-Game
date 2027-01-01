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
    }

    [Fact]
    public void CounterAndLanePrintSurvivesImportWithoutSystemFonts()
    {
        var atlas = XElement.Parse(Repository.Text("godot/textures/counter_print.svg"));
        XNamespace svg = atlas.Name.Namespace;
        Assert.Empty(atlas.Descendants(svg + "text"));
        Assert.Empty(atlas.Descendants(svg + "image"));
        var panels = atlas.Elements(svg + "g").ToDictionary(g => (string)g.Attribute("id")!);
        foreach (var name in new[] { "collection", "wrap", "produce", "fitting", "shechen", "court" })
        {
            var lines = panels[name].Descendants(svg + "title").Select(t => t.Value).ToArray();
            Assert.Contains(lines, t => t.Any(c => c is >= 'अ' and <= 'ॿ'));
            Assert.Contains(lines, t => t.Any(char.IsAsciiLetter));
        }
        Assert.Contains("mipmaps/generate=true", Repository.Text("godot/textures/counter_print.svg.import"));
    }
}
