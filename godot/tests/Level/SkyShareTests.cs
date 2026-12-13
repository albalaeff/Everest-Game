using Everest.Core.Level;
using Xunit;

namespace Everest.Tests.Level;

/// <summary>How much of the sky a point of the ground sees: today's `sky-share.test.ts`.</summary>
public class SkyShareTests
{
    private sealed record Tower(double X, double Z, double Width, double Depth, double Height) : IStanding;

    private readonly SkyShare _open = new([]);

    /// <summary>A sheet of ground a metre between its points, <paramref name="rows"/> up the valley and
    /// <paramref name="columns"/> across, as high at each point as <paramref name="height"/> says.</summary>
    private static float[] Sheet(int rows, int columns, Func<int, int, double> height)
    {
        var positions = new float[rows * columns * 3];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var at = 3 * (row * columns + column);
                (positions[at], positions[at + 1], positions[at + 2]) = (column, (float)height(row, column), -row);
            }
        }
        return positions;
    }

    [Fact]
    public void ItIsAllOfItOnFlatGround()
    {
        Assert.Equal(1, _open.Over(Sheet(40, 40, (_, _) => 3), 40, 40).Min());
    }

    [Fact]
    public void ItIsLessTheDeeperIntoACrevasseItsFloorDarkerThanItsWallItsLipNearlyOpen()
    {
        // A crevasse 4 m wide and 12 m deep, running across the valley.
        static double Depth(int row) => row is >= 18 and <= 22 ? -12 : row is 17 or 23 ? -6 : 0;
        var shares = _open.Over(Sheet(40, 40, (row, _) => Depth(row)), 40, 40);
        double At(int row) => shares[row * 40 + 20];
        Assert.True(At(5) > 0.99);
        Assert.True(At(16) > 0.95);
        Assert.True(At(17) < 0.9);
        Assert.True(At(20) < At(17));
        Assert.True(At(20) < 0.65);
        // Not black: the sky still comes down the crevasse's length.
        Assert.True(At(20) > 0.25);
    }

    [Fact]
    public void ItIsAboutHalfAtTheFootOfAWallAndWholeOnTopOfIt()
    {
        var shares = _open.Over(Sheet(40, 40, (row, _) => row >= 20 ? 15 : 0), 40, 40);
        double At(int row) => shares[row * 40 + 20];
        Assert.InRange(At(19), 0.5, 0.75);
        Assert.Equal(1, At(30));
        Assert.True(At(10) > At(19));
    }

    [Fact]
    public void ItIsLessAtATowersFootThanATowersHeightAwayAndTakesTwoTowersShadeTogether()
    {
        var tower = new Tower(0, 0, 4, 4, 10);
        var one = new SkyShare([tower]);
        Assert.Equal(0.4, one.Under(0, 0), 5e-2);
        Assert.True(one.Under(3, 0) > one.Under(0, 0));
        Assert.True(one.Under(3, 0) < 1);
        Assert.Equal(1, one.Under(12, 0));
        var two = new SkyShare([tower, tower with { X = 5 }]);
        Assert.True(two.Under(2.5, 0) < one.Under(2.5, 0));
        Assert.True(two.Under(2.5, 0) > 0);
    }
}
