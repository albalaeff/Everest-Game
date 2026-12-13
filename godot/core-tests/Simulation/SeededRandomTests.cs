using System.Text.Json;
using Everest.Simulation;
using Xunit;

namespace Everest.Simulation.Tests;

public class SeededRandomTests
{
    private static uint[] Draws(SeededRandom random, int count) => [.. Enumerable.Range(0, count).Select(_ => random.Word())];

    [Fact]
    public void DrawsThePublishedNumbersOfXoshiro128StarStarFromItsReferenceState()
    {
        Assert.Equal([11520u, 0u, 5927040u], Draws(SeededRandom.Restore([1, 2, 3, 4]), 3));
    }

    [Fact]
    public void KeepsEachSeedsDrawsChangingThemWouldBreakEveryReplayEverSaved()
    {
        // Worked out apart from this code, and the same as today's game draws.
        Assert.Equal([2442144158u, 3238099751u, 3819917871u, 2104621829u, 2021136066u], Draws(SeededRandom.FromSeed(1), 5));
        Assert.Equal([1436751614u, 742089593u, 1736781944u, 1312845263u, 2711517162u], Draws(SeededRandom.FromSeed(2026), 5));
        Assert.Equal([835879718u, 1921286648u, 2356205009u, 1885780724u, 980451116u], Draws(SeededRandom.FromSeed(4294967295), 5));
    }

    [Fact]
    public void GivesTheSameDrawsForTheSameSeed()
    {
        Assert.Equal(Draws(SeededRandom.FromSeed(42), 100), Draws(SeededRandom.FromSeed(42), 100));
    }

    [Fact]
    public void GivesOtherDrawsForAnotherSeed()
    {
        Assert.NotEqual(Draws(SeededRandom.FromSeed(42), 100), Draws(SeededRandom.FromSeed(43), 100));
    }

    [Fact]
    public void DrawsFractionsFromNoughtUpToAndNotIncludingOne()
    {
        var random = SeededRandom.FromSeed(5);
        var fractions = Enumerable.Range(0, 10_000).Select(_ => random.Fraction()).ToList();

        Assert.True(fractions.All(fraction => fraction >= 0 && fraction < 1));
        var mean = fractions.Sum() / fractions.Count;
        Assert.InRange(mean, 0.48, 0.52);
    }

    [Fact]
    public void TakesAChanceAsOftenAsItsProbabilitySays()
    {
        var random = SeededRandom.FromSeed(6);
        var share = Enumerable.Range(0, 100_000).Count(_ => random.Chance(0.25)) / 100_000.0;

        Assert.InRange(share, 0.24, 0.26);
    }

    [Fact]
    public void NeverTakesAChanceOfNoughtAndAlwaysOneOfOne()
    {
        var random = SeededRandom.FromSeed(7);

        for (var draw = 0; draw < 10_000; draw += 1)
        {
            Assert.False(random.Chance(0));
            Assert.True(random.Chance(1));
        }
    }

    [Fact]
    public void RollsWholeNumbersWithinBothEndsAndReachesBoth()
    {
        var random = SeededRandom.FromSeed(8);
        var rolls = Enumerable.Range(0, 1_000).Select(_ => random.Between(1, 6)).ToHashSet();

        Assert.Equal([1, 2, 3, 4, 5, 6], rolls.Order());
    }

    [Fact]
    public void GoesOnFromASaveThroughJsonExactlyWhereItLeftOff()
    {
        var random = SeededRandom.FromSeed(9);
        Draws(random, 10);

        var saved = JsonSerializer.Deserialize<double[]>(JsonSerializer.Serialize(random.Save()))!;
        var restored = SeededRandom.Restore(saved);

        Assert.Equal(Draws(random, 100), Draws(restored, 100));
    }

    [Fact]
    public void KeepsASaveApartFromTheGeneratorItCameFrom()
    {
        var random = SeededRandom.FromSeed(10);
        var saved = random.Save();
        var before = saved.ToList();

        Draws(random, 10);

        Assert.Equal(before, saved);
    }

    [Fact]
    public void SavesItsWordsSignedAsTodaysGameDoes()
    {
        // `| 0` in JavaScript keeps a word signed: a save from either game loads in the other.
        Assert.Contains(SeededRandom.FromSeed(1).Save(), word => word < 0);
        Assert.All(SeededRandom.FromSeed(1).Save(), word => Assert.InRange(word, int.MinValue, int.MaxValue));
    }
}
