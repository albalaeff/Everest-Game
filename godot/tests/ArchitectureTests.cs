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
            var forms = new HashSet<(Facade, int, int, Roof, int, float, float)>();
            for (int i = 0; i < 100; ++i)
            {
                float width = 5.2f + i % 12 * .7f;
                var a = CityArchitecture.Plan(district, i * 7 - 350, 110, width);
                Assert.Equal(a, CityArchitecture.Plan(district, i * 7 - 350, 110, width));
                Assert.InRange(a.Storeys, 2, 7);
                Assert.InRange(a.Bays, 2, 5);
                Assert.InRange(a.Recess, 0, 1.8f);
                if (a.Style == Facade.Lattice) Assert.Equal(Roof.Tile, a.Top);
                forms.Add(a.Shape);
            }
            Assert.True(forms.Count >= 30, $"{district} has {forms.Count} forms");
        }
    }
}
