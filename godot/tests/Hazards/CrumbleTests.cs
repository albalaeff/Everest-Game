using Everest.Core.Climbers;
using Everest.Core.Hazards;
using Xunit;

namespace Everest.Tests.Hazards;

/// <summary>Snow and ice giving way into a crevasse (<see cref="Crumble"/>).</summary>
public class CrumbleTests
{
    [Fact]
    public void ItsLumpsFallInAndAreGoneAndItsSnowHangsOverTheHole()
    {
        var at = new V3(-3, 20, -140);
        var bridge = new Crumble(at, new V3(0, -1, 0), 1.8, 14, 1, 3);

        Assert.Contains(bridge.Lumps, lump => lump.At(0.1) is not null);
        Assert.All(bridge.Lumps, lump => Assert.Null(lump.At(bridge.Settles)));
        foreach (var lump in bridge.Lumps)
        {
            var seen = Enumerable.Range(0, 200).Select(frame => lump.At(frame * 0.02)).OfType<(Affine Place, double Scale)>().ToList();
            Assert.NotEmpty(seen);
            Assert.True(seen[^1].Place.Point(V3.Zero).Y < seen[0].Place.Point(V3.Zero).Y);
        }
        Assert.Contains(bridge.Puffs, puff => puff.Rise > 0);
        Assert.Contains(bridge.Puffs, puff => puff.Rise < 0);
        Assert.All(bridge.Puffs, puff => Assert.True(puff.Gone <= bridge.Settles + 1e-9));
    }
}
