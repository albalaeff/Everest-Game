using Everest.Core.Climbers;
using Everest.Core.Hazards;
using Xunit;

namespace Everest.Tests.Hazards;

/// <summary>The ground under the puffs (<see cref="PuffGround"/>), for them to thin where it cuts them.</summary>
public class PuffGroundTests
{
    [Fact]
    public void OnASlopeItsPlaneIsTheSlopeItself()
    {
        // Rising 0.3 a metre along x and falling 0.1 a metre along z.
        var ground = new PuffGround((x, z) => 5300 + 0.3 * x - 0.1 * z);

        foreach (var (x, z) in new[] { (0.0, 0.0), (3.7, -141.2), (-55.1, 12.9) })
        {
            var under = Assert.NotNull(ground.Under(x, z));
            Assert.Equal(5300 + 0.3 * x - 0.1 * z, under.Height, 9);
            var normal = new V3(-0.3, 1, 0.1).Normalized();
            Assert.True((under.Normal - normal).Length < 1e-9);
        }
    }

    [Fact]
    public void EachPointOfItsGridIsLookedUpOnce()
    {
        var looked = 0;
        var ground = new PuffGround((x, z) =>
        {
            looked++;
            return x * x * 0.01 + z;
        });

        for (var frame = 0; frame < 50; frame++)
        {
            Assert.NotNull(ground.Under(1.3 + frame * 0.01, -7.9));
        }

        Assert.Equal(4, looked);
        Assert.Equal(4, ground.Kept);
    }

    [Fact]
    public void OffTheGroundThereIsNoneUnderAPuff()
    {
        var ground = new PuffGround((x, _) => x < 10 ? 0 : double.NegativeInfinity);

        Assert.NotNull(ground.Under(5, 0));
        Assert.Null(ground.Under(9, 0));
        Assert.Null(ground.Under(20, 0));
    }

    [Fact]
    public void BetweenItsPointsItFollowsBumpsAndCreases()
    {
        // A crevasse's lip: flat, then down a wall.
        static double Lip(double x, double z) => x < 0 ? 0 : -3 * x;
        var ground = new PuffGround(Lip, 1);

        var flat = Assert.NotNull(ground.Under(-2.5, 4.2));
        Assert.Equal(0, flat.Height, 9);
        Assert.True(flat.Normal.Y > 0.999999);
        var wall = Assert.NotNull(ground.Under(2.5, 4.2));
        Assert.Equal(-7.5, wall.Height, 9);
        Assert.True(wall.Normal.X > 0.9);
    }
}
