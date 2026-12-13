using Xunit;

namespace Everest.Physics.Tests;

/// <summary>The snow underfoot (#357).</summary>
public class SnowpackTests
{
    /// <summary>A centimetre into the trail and 3 into untrodden snow frozen, 5 and 20 at their
    /// softest; a terrain factor of 1.3 on snow, and 0.082 more for each centimetre a boot sinks.</summary>
    private static readonly SnowpackSettings Settings = new(
        Trodden: new SinkDepths(Hard: 0.01, Soft: 0.05),
        Untrodden: new SinkDepths(Hard: 0.03, Soft: 0.2),
        Factor: 1.3,
        Deeper: 8.2);

    /// <summary>Snow as soft as <paramref name="now"/>, bare of it from 50 m to 60 m along the ground.</summary>
    private static Snowpack Snow(double now, SnowpackSettings? settings = null) =>
        new(settings ?? Settings, new SteadySoftness(now), [new Stretch(50, 60)]);

    [Fact]
    public void IsTroddenHardDownTheTrailsMiddleAndNobodysPastTheTrenchTheBootsKeepTo()
    {
        Assert.Equal(1, Snowpack.Trodden(0));
        Assert.Equal(1, Snowpack.Trodden(Snowpack.Packed));
        Assert.True(Snowpack.Trodden(0.6) > 0);
        Assert.True(Snowpack.Trodden(0.6) < 1);
        Assert.Equal(Snowpack.Trodden(0.6), Snowpack.Trodden(-0.6));
        Assert.Equal(0, Snowpack.Trodden(Snowpack.TroddenSide));
        Assert.Equal(0, Snowpack.Trodden(40));
    }

    [Fact]
    public void TakesABootACentimetreIntoTheTrailFrozenHardDeeperOffItAndAsItSoftens()
    {
        var frozen = Snow(0);
        var soft = Snow(1);

        Expect.Close(0.01, frozen.Sink(10, 0), 12);
        Expect.Close(0.03, frozen.Sink(10, 3), 12);
        Expect.Close(0.05, soft.Sink(10, 0), 12);
        Expect.Close(0.2, soft.Sink(10, -3), 12);
        Expect.Close(0.115, Snow(0.5).Sink(10, 3), 12);
        Assert.True(Snow(0.5).Sink(10, 0.6) > Snow(0.5).Sink(10, 0));
        Assert.True(Snow(0.5).Sink(10, 0.6) < Snow(0.5).Sink(10, 3));
    }

    [Fact]
    public void TakesNoneInWhereTheGroundIsBare()
    {
        Assert.Equal(0, Snow(1).Sink(55, 3));
        Assert.Equal(0, Snow(1).Sink(50, 0));
    }

    [Fact]
    public void KeepsTheTrailsOwnPaceOnItsPackedMiddleHoweverSoftTheSnow()
    {
        foreach (var now in (double[])[0, 0.3, 1])
        {
            Assert.Equal(1, Snow(now).Pace(10, 0));
            Assert.Equal(1, Snow(now).Pace(10, -Snowpack.Packed));
        }
    }

    [Fact]
    public void SlowsAWalkerOffTheTrailAsTheTerrainFactorRisesWithTheDepthByItsSquareRoot()
    {
        // 1.3 + 0.082 × 1 against 1.3 + 0.082 × 3, frozen; 1.3 + 0.082 × 5 against 1.3 + 0.082 × 20
        // at its softest.
        Expect.Close(Math.Sqrt(1.382 / 1.546), Snow(0).Pace(10, 3), 12);
        Expect.Close(Math.Sqrt(1.71 / 2.94), Snow(1).Pace(10, 3), 12);
        Expect.Close(0.945, Snow(0).Pace(10, 3), 3);
        Expect.Close(0.763, Snow(1).Pace(10, 3), 3);
        Assert.True(Snow(1).Pace(10, 0.6) < 1);
        Assert.True(Snow(1).Pace(10, 0.6) > Snow(1).Pace(10, 3));
    }

    [Fact]
    public void DoesntSlowAWalkerOnBareIceOrStones()
    {
        Assert.Equal(1, Snow(1).Pace(55, 3));
    }

    [Fact]
    public void IsNoSofterThanAtItsSoftestNorHarderThanFrozen()
    {
        Assert.Equal(1, Snow(3).Softness);
        Assert.Equal(0, Snow(-1).Softness);
        Expect.Close(0.2, Snow(3).Sink(10, 3), 12);
    }

    [Fact]
    public void RefusesSnowSofterFrozenThanSoftATrailDeeperThanUntroddenSnowAndNoCost()
    {
        var (trodden, untrodden, _, _) = Settings;

        Assert.Throws<ArgumentException>(() => Snow(0, Settings with { Trodden = new SinkDepths(0.06, 0.05) }));
        Assert.Throws<ArgumentException>(() => Snow(0, Settings with { Untrodden = new SinkDepths(0.005, 0.2) }));
        Assert.Throws<ArgumentException>(() => Snow(0, Settings with { Trodden = trodden with { Soft = 0.3 } }));
        Assert.Throws<ArgumentException>(() => Snow(0, Settings with { Untrodden = untrodden with { Hard = -1 } }));
        Assert.Throws<ArgumentException>(() => Snow(0, Settings with { Factor = 0 }));
        Assert.Throws<ArgumentException>(() => Snow(0, Settings with { Deeper = -1 }));
    }
}
