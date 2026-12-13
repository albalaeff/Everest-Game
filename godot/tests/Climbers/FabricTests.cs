using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class FabricTests
{
    [Fact]
    public void TheClothsPatternMeetsItselfEachWay()
    {
        foreach (var (u, v) in new[] { (0.013, 0.42), (0.5, 0.0007), (0.77, 0.91) })
        {
            var here = Fabric.Pattern(u, v);
            var across = Fabric.Pattern(u + 1, v);
            var up = Fabric.Pattern(u, v + 1);
            Assert.Equal(here.Alpha, across.Alpha, 6);
            Assert.Equal(here.Alpha, up.Alpha, 6);
            Assert.Equal(here.Red, across.Red, 2);
            Assert.Equal(here.Green, up.Green, 2);
        }
    }

    [Fact]
    public void ItsCreasesLeanBothWaysAboutLevel()
    {
        var texels = Fabric.Bake(64);
        Assert.Equal(64 * 64 * 4, texels.Length);
        for (var part = 0; part < 4; part++)
        {
            var mean = texels.Where((_, at) => at % 4 == part).Average(texel => (double)texel);
            Assert.InRange(mean, 110, 145);
        }
        Assert.Contains(texels.Where((_, at) => at % 4 == 0), texel => texel < 100);
        Assert.Contains(texels.Where((_, at) => at % 4 == 0), texel => texel > 155);
    }
}
