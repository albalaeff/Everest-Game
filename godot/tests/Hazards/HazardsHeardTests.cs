using Everest.Core.Hazards;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Hazards;

/// <summary>The route's hazards as they're heard to go (<see cref="HazardsHeard"/>): today's
/// `hazards-heard.test.ts`.</summary>
public class HazardsHeardTests
{
    /// <summary>A serac over `zone` that began to go on step 100, breaks off on 140 and is down on 160.</summary>
    private static readonly Warning Serac = new("popcorn", HazardKind.Serac, 100, 140, 160);

    private static Strike Strike(string zone, int step, HazardKind kind = HazardKind.Serac) => new(zone, kind, step, 40000, [], []);

    [Fact]
    public void HearsAWarningOnceAsItBeginsAndItsFallAsTheSeracBreaksOff()
    {
        var hazards = new HazardsHeard();
        hazards.Hear([], [], 1);

        Assert.Equal([new HazardGoing("popcorn", HazardKind.Serac, false)], hazards.Hear([Serac], [], 1));
        var heard = new List<HazardGoing>();
        for (var frame = 0; frame < 30; frame++)
        {
            heard.AddRange(hazards.Hear([Serac], [], 2));
        }
        Assert.Equal([new HazardGoing("popcorn", HazardKind.Serac, true)], heard);
        Assert.Empty(hazards.Hear([], [Strike("popcorn", 160)], 2));
    }

    [Fact]
    public void HearsAFallWithNothingBreakingOffFirstAsItComesDownAndOnce()
    {
        var hazards = new HazardsHeard();
        var slab = new Warning("shoulder", HazardKind.Avalanche, 10, null, 50);
        hazards.Hear([], [], 1);

        hazards.Hear([slab], [], 1);
        Assert.Empty(hazards.Hear([slab], [], 60));
        Assert.Equal([new HazardGoing("shoulder", HazardKind.Avalanche, true)], hazards.Hear([], [Strike("shoulder", 50, HazardKind.Avalanche)], 1));
    }

    [Fact]
    public void HearsOneComeDownWithNoWarningAtOnceAndNothingThatCameDownBefore()
    {
        var hazards = new HazardsHeard();

        Assert.Empty(hazards.Hear([], [Strike("old", 5)], 1));
        Assert.Equal(
            [new HazardGoing("bridge", HazardKind.Crevasse, true)],
            hazards.Hear([], [Strike("old", 5), Strike("bridge", 90, HazardKind.Crevasse)], 1));
    }
}
