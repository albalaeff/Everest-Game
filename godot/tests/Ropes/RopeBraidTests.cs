using Everest.Core.Ropes;
using Xunit;

namespace Everest.Tests.Ropes;

/// <summary>The sheath's braid, baked as today's game bakes it.</summary>
public class RopeBraidTests
{
    [Fact]
    public void The_yarns_cross_at_45_degrees_with_tracers_among_them()
    {
        var bytes = RopeBraid.Bake(64);
        Assert.Equal(64 * 64 * 4, bytes.Length);
        var tracers = new HashSet<byte>();
        for (var at = 2; at < bytes.Length; at += 4)
        {
            tracers.Add(bytes[at]);
        }
        // No tracer, a light one and a dark one.
        Assert.Equal(new byte[] { 0, 128, 255 }, tracers.Order());
        // The pattern repeats once round the rope and once along it: its edges meet.
        for (var v = 0.05; v < 1; v += 0.1)
        {
            Assert.Equal(RopeBraid.Pattern(0.001, v).B, RopeBraid.Pattern(1.001, v).B);
            Assert.Equal(RopeBraid.Pattern(v, 0.001).A, RopeBraid.Pattern(v, 1.001).A, 9);
        }
    }

    [Fact]
    public void A_yarn_stands_highest_along_its_middle()
    {
        // On a yarn's middle line, across it, the yarn is at its height; at its edge, in a groove.
        Assert.True(RopeBraid.Pattern(1.0 / 64, 1.0 / 64).A > 0.6);
        Assert.True(RopeBraid.Pattern(0.0001, 0.0001).A < 0.1);
    }
}
