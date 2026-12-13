using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;

namespace Everest.Physics.Tests;

/// <summary>Two friends on a steep fixed rope, one of them careless.</summary>
public class TwoFriendsOnASteepFixedRopeOneOfThemCarelessTests
{
    private const double FrameSeconds = 1.0 / 60;
    private static readonly string[] Friends = ["anna", "boris"];

    [Fact]
    public void HoldsTheOneClippedInLetsTheOtherSlideAndReplaysTheSameInTheDebrief()
    {
        // A 40° slope above a run-out, with a fixed rope from 10 m up it to 30 m up, a metre slack.
        var rope = new RopeLayout("fixed", TestMountain.UpTheSlope(10), TestMountain.UpTheSlope(30), 21);
        var climbers = Friends.Select(id => new ClimberLayout(id, TestMountain.UpTheSlope(15))).ToArray();
        var layout = TestMountain.Slope.Layout(climbers, [rope]);
        var physics = new SlopePhysics(TestMountain.Settings);
        var expedition = Expedition.Start(TestMountain.Scenario(2026, layout), [physics]);
        var pacer = new StepPacer(100);
        var shaken = new HashSet<string>(StringComparer.Ordinal);
        var pressed = new List<GameAction>
        {
            new Clip("anna", Cowstail.Second),
            new Walk("anna", Direction.Right),
            new Walk("boris", Direction.Right),
        };

        // The page's loop: each frame turns real time into steps, and sends what was pressed. A
        // player who sees their climber slip lets go of the key.
        bool SomeoneFalling() => Friends.Any(id => physics.Climber(id).Falling);
        while ((shaken.Count < Friends.Length || SomeoneFalling()) && expedition.Seconds < 120)
        {
            var due = pacer.Due(FrameSeconds);
            for (var done = 0; done < due; done += 1)
            {
                expedition.Advance(pressed);
                pressed = [];
            }
            foreach (var id in Friends)
            {
                if (physics.Climber(id).Falling && shaken.Add(id))
                {
                    pressed.Add(new Walk(id, Direction.Stop));
                }
            }
        }
        var anna = physics.Climber("anna");
        var boris = physics.Climber("boris");
        var lowerAnchor = TestMountain.Slope.Terrain.Point(rope.From);

        // Both slipped on the steep ice, once each.
        Assert.Single(anna.Falls);
        Assert.Single(boris.Falls);

        // Anna stayed clipped: she slid down the rope to its lower anchor, and it held her there,
        // a cowstail and half the slack below it, on her feet again.
        var fromAnchor = Climb.Distance(lowerAnchor, new Point(anna.X, anna.Y));
        Assert.Equal("fixed", anna.Second);
        Assert.True(fromAnchor <= 0.5 + TestMountain.Settings.Cowstail + 0.01);

        // Boris skipped the clip, and slid all the way to the run-out, fast and far.
        Expect.Close(0, boris.Y, 6);
        Assert.True(boris.Falls[0].Drop > anna.Falls[0].Drop);
        Assert.True(boris.Falls[0].Speed > anna.Falls[0].Speed);

        // The debrief plays it again from the save, with no screen, and sees the same climb.
        var save = expedition.Save();
        var again = new SlopePhysics(TestMountain.Settings);
        var debrief = Expedition.Start(save.Scenario, [again]);
        new HeadlessRunner(debrief, new ActionLog(save.Actions)).Play(save.Step);
        Expect.SameJson(anna, again.Climber("anna"));
        Expect.SameJson(boris, again.Climber("boris"));
        Expect.SameJson(save, debrief.Save());
    }
}
