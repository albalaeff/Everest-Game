using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class BootPrintTests
{
    [Fact]
    public void ABootPressesInAsDeepAsItSankAndNotOutsideItsSole()
    {
        var (heel, inside) = BootPrint.Pressed(0, -0.11, 0.04, 0);
        Assert.Equal(1, inside, 3);
        Assert.InRange(heel, 0.035, 0.05);
        Assert.Equal((0.0, 0.0), BootPrint.Pressed(0.07, 0, 0.04, 0));
        Assert.Equal((0.0, 0.0), BootPrint.Pressed(0, 0.17, 0.04, 0));
    }

    [Fact]
    public void TheArchPressesInLessThanTheHeelOrTheBall()
    {
        var arch = BootPrint.Pressed(0, -0.015, 0.04, 1).Depth;
        Assert.True(arch < BootPrint.Pressed(0, -0.1, 0.04, 1).Depth);
        Assert.True(arch < BootPrint.Pressed(0, 0.08, 0.04, 1).Depth);
    }

    [Fact]
    public void AFreshPrintHasItsCramponsHolesAndASlumpedOneNone()
    {
        // A point of the outer row, under the ball; with no depth of its own, a print is its holes.
        var (x, y) = (0.034, 0.061);
        Assert.True(BootPrint.Points(x, y) > 0.9);
        Assert.InRange(BootPrint.Pressed(x, y, 0, 0).Depth, 0.009, 0.013);
        Assert.Equal(0, BootPrint.Pressed(x, y, 0, 1).Depth, 9);
        Assert.Equal(0, BootPrint.Pressed(x, y + 0.028, 0, 0).Depth, 3);
    }
}
