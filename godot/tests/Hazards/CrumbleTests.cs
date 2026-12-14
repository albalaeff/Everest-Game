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

    [Fact]
    public void ABridgeLeavesAHoleAcrossTheTrailOverTheCrevasseItSpanned()
    {
        var at = new V3(-3, 20, -140);
        var heading = new V3(0.2, 0.1, -1);
        var bridge = Crumble.Bridge(at, heading, 3);

        var hole = Assert.IsType<Crumble.Pit>(bridge.Hole);
        Assert.Equal(Crumble.RimCorners, hole.Rim.Count);
        Assert.True(Math.Abs(hole.Across.Dot(new V3(0.2, 0, -1).Normalized()) - 1) < 1e-9);
        Assert.True(Math.Abs(hole.Along.Dot(hole.Across)) < 1e-9);
        var across = hole.Rim.Max(corner => Math.Abs((corner - at).Dot(hole.Along)));
        var along = hole.Rim.Max(corner => Math.Abs((corner - at).Dot(hole.Across)));
        Assert.True(across > 1.5 * along, $"{across} across the trail, {along} along it");
        Assert.All(hole.Rim, corner =>
        {
            Assert.Equal(at.Y, corner.Y, 9);
            Assert.True(Math.Abs((corner - at).Dot(hole.Along)) < hole.Reach);
            Assert.True(Math.Abs((corner - at).Dot(hole.Across)) < hole.Half);
        });
        Assert.All(bridge.Lumps, lump => Assert.True(Math.Abs((lump.From - at).Dot(hole.Across)) < 1e-9));
        Assert.Equal(bridge.Lumps.Count, Crumble.Bridge(at, heading, 3).Lumps.Count);
        Assert.Null(new Crumble(at, new V3(0, -1, 0), 1.2, 10, 0.6, 3).Hole);
    }
}
