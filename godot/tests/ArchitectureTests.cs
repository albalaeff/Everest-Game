using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class ArchitectureTests
{
    [Theory]
    [InlineData(-469, -292, "Thamel")]
    [InlineData(-610, 58, "Basantapur")]
    [InlineData(-472, -62, "Asan")]
    [InlineData(-526, -12, "Indra")]
    [InlineData(619, -400, "Boudha")]
    [InlineData(-703, -154, "Swayambhu")]
    [InlineData(453, -113, "Pashupati")]
    [InlineData(-55, 412, "Patan")]
    [InlineData(522, 375, "Bhaktapur")]
    [InlineData(-265, -315, "Lazimpat")]
    [InlineData(-49, -318, "Baluwatar")]
    [InlineData(270, 246, "Baneshwor")]
    [InlineData(-425, 68, "NewRoad")]
    [InlineData(175, -44, "Residential")]
    public void StreetsUseTheirOwnCharacter(int x, int z, string name) =>
        Assert.Equal(name, CityArchitecture.At(x, z).ToString());

    [Fact]
    public void ARepeatableHundredLotsVaryEvenBeforePaintAndSigns()
    {
        foreach (District district in Enum.GetValues<District>())
        {
            var forms = new HashSet<(Facade, Layout, Crown, Opening, int, int, Roof, float)>();
            for (int i = 0; i < 100; ++i)
            {
                float width = 5.2f + i % 12 * .7f;
                var a = CityArchitecture.Plan(district, i * 7 - 350, 110, width);
                Assert.Equal(a, CityArchitecture.Plan(district, i * 7 - 350, 110, width));
                Assert.InRange(a.Storeys, 2, 7);
                Assert.InRange(a.Bays, 2, 5);
                Assert.InRange(a.Recess, 0, 2.4f);
                // Shop signs reach out from 1.12 m, and vans pass under the wires beyond.
                Assert.InRange(a.Jetty, 0, .95f);
                if (a.Style == Facade.Lattice) Assert.Equal(Roof.Tile, a.Top);
                if (a.Crown == Crown.Terrace) Assert.True(a.Recess > 1);
                forms.Add(a.Shape);
            }
            Assert.True(forms.Count >= 30, $"{district} has {forms.Count} forms");
        }
    }

    // The photographs in docs/kathmandu-houses.md: what someone who knows the city would miss first.
    [Theory]
    [InlineData("Baluwatar", "Villa", 50)]
    [InlineData("Basantapur", "Lattice", 40)]
    [InlineData("Patan", "Lattice", 40)]
    [InlineData("Baneshwor", "Curtain", 12)]
    [InlineData("NewRoad", "Ledge", 18)]
    [InlineData("Residential", "Plaster", 45)]
    public void EachDistrictIsKnownByItsHouses(string name, string style, int share)
    {
        var district = Enum.Parse<District>(name);
        int found = Enumerable.Range(0, 400).Count(i => CityArchitecture.Plan(district, i * 13 - 700, i * 7 - 300, 8).Style == Enum.Parse<Facade>(style));
        Assert.True(found >= share * 4, $"{found} of 400 in {name} are {style}");
    }

    [Fact]
    public void OldTownsKeepNoVillasOrGlass()
    {
        foreach (var district in new[] { District.Basantapur, District.Patan, District.Asan, District.Indra })
            for (int i = 0; i < 300; i++)
                Assert.DoesNotContain(CityArchitecture.Plan(district, i * 11, -i * 5, 8).Style, new[] { Facade.Villa, Facade.Curtain, Facade.Ledge });
    }
}
