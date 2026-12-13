using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;

namespace Everest.Physics.Tests;

/// <summary>
/// The Icefall's ladders (#26, route.icefall-lessons): a slip off a ladder over a crevasse is a
/// fall into it, as the Sherpa fell in 2012, unless a rope holds the climber. The ground is the
/// test mountain's crevasse, and its ladder is icy: a slip about once a second on it, and nowhere
/// else.
/// </summary>
public class ASlipOffALadderOverACrevasseTests
{
    /// <summary>Across the crevasse's top: its near edge is 20 m along the ground, its far edge 83,
    /// past the walls and the bottom between.</summary>
    private static readonly LadderLayout Ladder = new("crevasse", 20, 83);

    /// <summary>A rope fixed along the ladder, from 4 m before it to 4 m past it, a metre slack.</summary>
    private static readonly RopeLayout Rope = new("fixed", 16, 87, 12);

    [Fact]
    public void DropsTheClimberWhoIsntClippedToTheBottom()
    {
        var layout = TestMountain.Crevasse.Layout([new ClimberLayout("anna", 20)], [Rope], [Ladder]);
        var climb = new Climb(TestMountain.IcyLadders, layout);

        climb.Play(400, [Walk("anna", Direction.Right)]);
        var anna = climb.Physics.Climber("anna");

        Assert.Single(anna.Falls);
        Expect.Close(-30, anna.Y, 6);
        Assert.True(anna.X >= 20);
        Assert.True(anna.X <= 23);
    }

    [Fact]
    public void HoldsTheClimberClippedToTheRopeInTheCrevasseWellAboveItsBottom()
    {
        var layout = TestMountain.Crevasse.Layout([new ClimberLayout("boris", 20)], [Rope], [Ladder]);
        var climb = new Climb(TestMountain.IcyLadders, layout);

        climb.Play(400, [Clip("boris", Cowstail.Second), Walk("boris", Direction.Right)]);
        var boris = climb.Physics.Climber("boris");

        Assert.Equal("fixed", boris.Second);
        Assert.True(boris.Y > -10);
        Assert.True(boris.Y < 0);
        Assert.True(boris.X >= 20);
        Assert.True(boris.X <= 23);
    }
}
