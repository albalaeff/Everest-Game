using System.Numerics;
using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class MenuDriftTests
{
    private static readonly MenuDrift Drift = new(
        new(new Vector3(0, 10, 20), new Vector3(0, 5, -100)),
        new(new Vector3(10, 14, 0), new Vector3(20, 5, -120)),
        seconds: 60);

    [Fact]
    public void ItStartsAtTheFirstShotAndReachesTheSecond()
    {
        Assert.Equal(new Vector3(0, 10, 20), Drift.At(0).Eyes);
        Assert.Equal(new Vector3(10, 14, 0), Drift.At(60).Eyes);
        Assert.Equal(new Vector3(20, 5, -120), Drift.At(60).Target);
    }

    [Fact]
    public void ItDriftsBackAndAgain()
    {
        Assert.Equal(Drift.At(15).Eyes, Drift.At(105).Eyes);
        Assert.Equal(Drift.At(0).Eyes, Drift.At(120).Eyes);
        Assert.Equal(Drift.At(30).Eyes, Drift.At(150).Eyes);
    }

    [Fact]
    public void ItEasesAtEachEnd()
    {
        var start = Vector3.Distance(Drift.At(0).Eyes, Drift.At(1).Eyes);
        var middle = Vector3.Distance(Drift.At(29.5).Eyes, Drift.At(30.5).Eyes);

        Assert.True(start < middle / 50, $"a second at the start moves {start} m, one in the middle {middle} m");
        Assert.Equal(new Vector3(5, 12, 10), Drift.At(30).Eyes);
    }
}
