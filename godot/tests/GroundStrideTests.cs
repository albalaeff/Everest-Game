using System.Numerics;
using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class GroundStrideTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void SprintReleaseCollectsInOneStepWithoutDrift(int rate)
    {
        float dt = 1f / rate, distance = 0;
        var v = Vector2.UnitY * GroundStride.RunSpeed(1);
        for (int i = 0; i < rate; i++)
        {
            var next = GroundStride.Steer(v, default, dt);
            Assert.InRange(next.Y, 0, v.Y);
            distance += next.Y * dt;
            v = next;
            if (i >= rate / 4) Assert.Equal(Vector2.Zero, v);
        }
        Assert.InRange(distance, .49f, .65f);
    }

    [Fact]
    public void AReversalBrakesBeforeItDrivesTheOtherWay()
    {
        var v = Vector2.UnitY * GroundStride.RunSpeed(1);
        var back = -Vector2.UnitY * GroundStride.RunSpeed(-1);
        const float dt = 1f / 60;
        var cut = GroundStride.Steer(v, Vector2.UnitX * GroundStride.RunSpeed(0), dt);
        Assert.True(cut.Y < v.Y - .38f && cut.X > 0);
        for (int i = 0; i < 28; ++i)
        {
            v = GroundStride.Steer(v, back, dt);
            if (i < 7) Assert.True(v.Y > 0);
        }
        Assert.Equal(back, v);
        var walk = new Vector2(0, 1.44f);
        var adjustment = new Vector2(.2f, 1.42f);
        Assert.Equal(adjustment, GroundStride.Steer(walk, adjustment, dt));
        Assert.Equal(GroundStride.RunSpeed(1), GroundStride.RunSpeed(.707f));
    }
}
