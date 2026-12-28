using Everest.Coaching;
using Godot;
using Xunit;

namespace Everest.Tests.Coaching;

public class CoachMarkEdgeTests
{
    private static readonly Rect2 Screen = new(40, 70, 1920, 1080);
    private static readonly Rect2 Inset = new(424, 264.4f, 1152, 648);

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void CrossingASideKeepsTheProjectedHeight(int side)
    {
        var centre = Screen.GetCenter();
        var border = side < 0 ? Inset.Position.X : Inset.End.X;
        var (edge, _) = CoachMarkEdge.Place(Screen, Inset, new(border + side, centre.Y), false, new(side, 0));

        Assert.Equal(border, edge.X, .01f);
        Assert.Equal(centre.Y, edge.Y, .01f);
    }

    [Fact]
    public void TheEdgeMarkerStaysOnTheProjectionRay()
    {
        var centre = Screen.GetCenter();
        var beyond = new Vector2(640, 160);
        var (edge, toward) = CoachMarkEdge.Place(Screen, Inset, centre + beyond, false, beyond);

        Assert.Equal(Inset.End.X, edge.X, .01f);
        Assert.Equal(centre.Y + 144, edge.Y, .01f);
        Assert.Equal(beyond.Normalized().Y, toward.Y, .001f);
    }

    [Fact]
    public void ATargetDirectlyBehindStillPointsDown()
    {
        var (edge, toward) = CoachMarkEdge.Place(Screen, Inset, default, true, default);

        Assert.Equal(Vector2.Down, toward);
        Assert.Equal(Inset.End.Y, edge.Y, .01f);
    }
}
