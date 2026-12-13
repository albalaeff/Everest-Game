using Everest.Core.Camps;
using Everest.Core.Climb;
using Everest.Core.Climbers;
using Everest.Core.Level;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The climb's side of the way into a tent (#454): what it hands the camps each frame, and
/// the look it takes back.</summary>
public class ClimbTentTests
{
    private const string Player = "player";

    private sealed class Camps(Passing? answer) : ITentPassage
    {
        public List<(double Seconds, bool Sheltered, InTent? Tent, Standing Standing)> Asked { get; } = [];

        public Passing? Pass(double seconds, bool sheltered, InTent? tent, Standing standing)
        {
            Asked.Add((seconds, sheltered, tent, standing));
            return answer;
        }
    }

    private static readonly Standing Stands = new(new V3(1, 2, 3), 0.5, 0.25, -0.1);

    [Fact]
    public void WithNoCampsTheresNoWayAndTheLookIsThePlayersOwn()
    {
        var look = new FirstPersonLook();
        look.Face(0.3, 0.1);

        Assert.Null(new ClimbTent().Frame(null, 0.016, true, null, Stands, look));
        Assert.Equal((0.3, 0.1), (look.Yaw, look.Pitch));
    }

    [Fact]
    public void HandsTheCampsTheFrameAndTurnsTheLookWhereTheWayLeadsIt()
    {
        var led = new Passing(null, (1.2, -0.3), 0.5, 0.2, null, Passage.GoingIn, 0);
        var camps = new Camps(led);
        var look = new FirstPersonLook();
        var tent = new ClimbTent();

        var passing = tent.Frame(camps, 0.02, true, null, Stands, look);

        Assert.Same(led, passing);
        Assert.Same(led, tent.Passing);
        Assert.Equal([(0.02, true, (InTent?)null, Stands)], camps.Asked);
        Assert.Equal(1.2, look.Yaw, 9);
        Assert.Equal(-0.3, look.Pitch, 9);
    }

    [Fact]
    public void LeavesTheLookAloneWhenTheWayDoesntLeadIt()
    {
        var look = new FirstPersonLook();
        look.Face(0.3, 0.1);

        new ClimbTent().Frame(new Camps(new Passing(null, null, 0, 1, null, Passage.Inside, 0)), 0.02, true, null, Stands, look);

        Assert.Equal((0.3, 0.1), (look.Yaw, look.Pitch));
    }

    private sealed record Eyes(double Adaptation, double Shut) : ITentEyes;

    [Fact]
    public void LetsInTheLightTheEyesHaveOpenedToDarkenedAsTheLidsShut()
    {
        Assert.Equal(1, ClimbTent.Exposure(null));
        Assert.Equal(1, ClimbTent.Exposure(new Eyes(1, 0)));
        Assert.Equal(2.4, ClimbTent.Exposure(new Eyes(2.4, 0)), 12);
        Assert.Equal(0.6, ClimbTent.Exposure(new Eyes(2.4, 0.75)), 12);
        Assert.Equal(0, ClimbTent.Exposure(new Eyes(2.4, 1.2)));
    }

    [Fact]
    public void ReadsTheCoresTentAsTheCampsDo()
    {
        var view = new TentView("base-camp", 2, Chore.Melt, 0.4, 600, 450, 3.5, false, new Dictionary<Chore, Lack?>(), null);

        Assert.Null(ClimbTent.Of(null));
        Assert.Equal(new InTent("base-camp", 2, "melt", 450, 3, 0.4), ClimbTent.Of(view));
        Assert.Equal(new InTent("base-camp", 2, null, null, null, 0), ClimbTent.Of(view with { Chore = null, Progress = 0, Gas = null, Meals = null }));
    }

    [Fact]
    public void StandsThePlayerWhereTheTrailBendsTheirSpotWithTheLooksTurn()
    {
        var trail = new Trail(281.25);
        var look = new FirstPersonLook();
        look.Face(0.7, 0.2);

        var stood = ClimbTent.Stood(trail, 40, 3, 0.5, 0.6, look);

        var at = trail.Place(new Point(40, 3), 0.5);
        Assert.Equal(new Standing(new V3(at.X, at.Y, at.Z), 0.6, 0.7, 0.2), stood);
    }

    [Fact]
    public void TheCoreTakesThePlayerInAtABaseCampDoorAndTheCampsHearTheirTent()
    {
        var icefall = new TestIcefall(alone: true);
        var physics = icefall.Physics;
        var door = Enumerable.Range(0, 200).Select(step => step * 0.25)
            .FirstOrDefault(along =>
            {
                physics.Stand(Player, along, true);
                return icefall.Rules.Tents.Door(Player) is not null;
            }, -1);
        Assert.True(door >= 0, "no tent's door within reach on the first 50 m");
        var seen = new ClimbControls(Player, () => physics.Climber(Player), action => icefall.Expedition.Advance([action]));

        seen.Press(ClimbKey.Tent);
        var camps = new Camps(null);
        new ClimbTent().Frame(camps, 0.05, physics.Climber(Player).Sheltered, icefall.Rules.Tents.Tent(Player), Stands, new FirstPersonLook());

        var (_, sheltered, tent, _) = Assert.Single(camps.Asked);
        Assert.True(sheltered);
        Assert.Equal("base-camp", tent?.Camp);
    }
}
