using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public sealed class TreeHabitatTests
{
    [Fact]
    public void WaterAndAspectChangeTheWoodAtTheSameHeight()
    {
        Assert.Equal(TreeSpecies.Alder, TreeHabitat.Valley(48, 8, .2f, .34f));
        Assert.Equal(TreeSpecies.Chir, TreeHabitat.Valley(48, 90, .2f, .34f));
        Assert.Equal(TreeSpecies.Schima, TreeHabitat.Valley(48, 90, -.2f, .34f));
    }

    [Fact]
    public void OakAndRhododendronMixAboveThePines()
    {
        Assert.Equal(TreeSpecies.Rhododendron, TreeHabitat.Valley(295, 200, .1f, .19f));
        Assert.Equal(TreeSpecies.Oak, TreeHabitat.Valley(295, 200, -.2f, .82f));
    }

    [Fact]
    public void UpperForestDoesNotLeakOntoTheValleyFloor()
    {
        for (int i = 0; i < 100; i++)
            Assert.Contains(TreeHabitat.Valley(0, 65, 0, i / 100f),
                new[] { TreeSpecies.Pipal, TreeSpecies.Schima });
    }
}
