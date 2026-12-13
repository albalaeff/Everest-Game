using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>
/// A step of ice with no ladder, on the way down: the fixed rope runs down it, and the climbers go
/// down it on the rope through their descenders, as they do on the mountain's fixed lines
/// (technique.down-fixed-ropes). Clipped to that rope, nobody walks off its edge.
/// </summary>
public class DownAStepOfIceOnItsRopeTests
{
    /// <summary>Nobody slips. A whole stride lowers itself down a face at 1 m/s and climbs back at
    /// 0.5.</summary>
    private static readonly SlopeSettings Calm = TestMountain.Calm;

    /// <summary>The fixed rope down a step of ice: from a metre before its foot to a metre back from
    /// its lip, as the route anchors one.</summary>
    private static readonly RopeLayout DownTheStep = new("down", 19, 27, 8.5);

    /// <summary>A rope that runs along the top, both anchors on it, and none down the step.</summary>
    private static readonly RopeLayout AlongTheTop = new("top", 27, 34, 7.5);

    /// <summary>Flat ground to a step of ice 6 m high at x = 20, and flat on top: its foot is 20 m
    /// along the ground, its lip 26. Anna stands on top, <paramref name="along"/> metres along it;
    /// Boris beside her, if asked.</summary>
    private static SlopeLayout Step(IReadOnlyList<RopeLayout> ropes, double along = 27, bool boris = false) =>
        new(
            [new(0, 0), new(20, 0), new(20, 6), new(40, 6)],
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot + 6),
            ropes,
            [],
            boris ? [new ClimberLayout("anna", along), new ClimberLayout("boris", along + 0.5)] : [new ClimberLayout("anna", along)]);

    [Fact]
    public void StopsAClimberClippedToTheRopeDownItAtTheEdgeWhereOneOffItWalksOffAndFalls()
    {
        var climb = new Climb(Calm, Step([DownTheStep], boris: true));
        climb.Play(Steps(1), [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Jumar("anna", true)]);
        climb.Play(Steps(4), [Walk("anna", Direction.Left), Walk("boris", Direction.Left)]);
        var anna = climb.Physics.Climber("anna");
        var boris = climb.Physics.Climber("boris");

        Assert.False(anna.Falling);
        Assert.False(anna.Lowering);
        Assert.Equal(20, anna.X);
        Assert.Equal(6, anna.Y);
        Assert.Empty(anna.Falls);
        Assert.True(boris.Falls.Count + (boris.Falling ? 1 : 0) > 0);
        Assert.True(boris.Y < 1);
    }

    [Fact]
    public void LowersThemDownItWithAKeyThatPointsDownAtTheRappelsSpeedToItsFootOnTheirFeet()
    {
        var climb = new Climb(Calm, Step([DownTheStep]));
        climb.Play(Steps(1), [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Jumar("anna", true)]);
        climb.Play(Steps(2), [Walk("anna", Direction.Left)]);
        climb.Play(Steps(2), [Walk("anna", Direction.Down)]);
        var halfway = climb.Physics.Climber("anna");
        climb.Play(Steps(6));
        var down = climb.Physics.Climber("anna");

        Assert.True(halfway.Lowering);
        Assert.False(halfway.Falling);
        Assert.Equal(20, halfway.X);
        Assert.True(halfway.Y > 3);
        Assert.True(halfway.Y < 5);
        Assert.False(down.Lowering);
        Assert.False(down.Falling);
        Assert.Equal(20, down.X);
        Assert.Equal(0, down.Y);
        Assert.Empty(down.Falls);
        Assert.Equal(20, climb.Physics.Along("anna"));
    }

    [Fact]
    public void TakesThemBackUpItOnTheJumarAndNotOnTheCarabinerAlone()
    {
        var onTheJumar = new Climb(Calm, Step([DownTheStep]));
        var carabiner = new Climb(Calm, Step([DownTheStep]));
        onTheJumar.Play(Steps(1), [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Jumar("anna", true)]);
        carabiner.Play(Steps(1), [Clip("anna", Cowstail.Second)]);
        foreach (var climb in new[] { onTheJumar, carabiner })
        {
            climb.Play(Steps(2), [Walk("anna", Direction.Left)]);
            climb.Play(Steps(2), [Walk("anna", Direction.Down)]);
        }
        var lowered = onTheJumar.Physics.Climber("anna").Y;
        onTheJumar.Play(Steps(10), [Walk("anna", Direction.Up)]);
        carabiner.Play(Steps(10), [Walk("anna", Direction.Up)]);

        Assert.True(lowered < 5);
        var up = onTheJumar.Physics.Climber("anna");
        Assert.False(up.Lowering);
        Assert.Equal(20, up.X);
        Assert.Equal(6, up.Y);
        var stuck = carabiner.Physics.Climber("anna");
        Assert.True(stuck.Lowering);
        Assert.Equal(20, stuck.X);
        Assert.True(stuck.Y < 5);
    }

    [Fact]
    public void DoesntTakeAClimberDownOnARopeThatRunsAlongTheTopTheyWalkOffAndFall()
    {
        var climb = new Climb(Calm, Step([AlongTheTop], along: 27.5));
        climb.Play(Steps(1), [Clip("anna", Cowstail.Second)]);
        climb.Play(Steps(3), [Walk("anna", Direction.Left)]);
        climb.Play(Steps(3), [Walk("anna", Direction.Down)]);
        var anna = climb.Physics.Climber("anna");

        Assert.False(anna.Lowering);
        Assert.True(anna.Falls.Count + (anna.Falling ? 1 : 0) > 0);
    }

    [Fact]
    public void DropsAClimberWhoTakesBothCowstailsOffTheRopeTheyreLoweringOn()
    {
        var climb = new Climb(Calm, Step([DownTheStep]));
        climb.Play(Steps(1), [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Jumar("anna", true)]);
        climb.Play(Steps(2), [Walk("anna", Direction.Left)]);
        climb.Play(Steps(1), [Walk("anna", Direction.Down)]);
        climb.Play(1, [Unclip("anna", Cowstail.First), Unclip("anna", Cowstail.Second)]);
        climb.Play(Steps(3));
        var anna = climb.Physics.Climber("anna");

        Assert.False(anna.Lowering);
        Assert.Single(anna.Falls);
        Assert.False(anna.Falls[0].Held);
    }

    [Fact]
    public void GoesOnLoweringFromASaveAsItWouldHave()
    {
        var climb = new Climb(Calm, Step([DownTheStep]));
        climb.Play(Steps(1), [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Jumar("anna", true)]);
        climb.Play(Steps(2), [Walk("anna", Direction.Left)]);
        climb.Play(Steps(2), [Walk("anna", Direction.Down)]);
        var resumed = new Climb(Calm, climb.ThroughJson());
        climb.Play(Steps(1));
        resumed.Play(Steps(1));

        Expect.SameJson(climb.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
        Assert.True(resumed.Physics.Climber("anna").Lowering);
    }
}
