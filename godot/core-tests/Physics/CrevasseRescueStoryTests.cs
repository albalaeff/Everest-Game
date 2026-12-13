using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>
/// A climber their rope holds in a crevasse comes back out: up the rope on the jumar, along the ice
/// where they hang against it, onto ground they can walk off. A ledge down the wall is no place to
/// be left standing, and no step of the way goes through the ice.
/// </summary>
public class OutOfACrevasseOnTheRopeTests
{
    /// <summary>Every step on a ladder slips, and no landing kills.</summary>
    private static readonly SlopeSettings Icy = TestMountain.IcyLadders with { LethalLanding = 1000 };

    /// <summary>A crevasse from x = 20 to 23 with a ledge a metre wide 2 m down its near wall, and
    /// 12 m deep past it: the near lip is 20 m along the ground, the ledge from 22 to 23, the far lip
    /// 49. A ladder from lip to lip, and a rope along it from 2 m before to 2 m past, 2 m slack.</summary>
    private static readonly Pair[] LedgedGround =
        [new(0, 0), new(20, 0), new(20, -2), new(21, -2), new(21, -12), new(23, -12), new(23, 0), new(40, 0)];

    private static SlopeLayout Ledged(double along = 20, Gear? gear = null) =>
        new(
            LedgedGround,
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
            [new RopeLayout("fixed", 18, 51, 9)],
            [new LadderLayout("long", 20, 49)],
            [new ClimberLayout("anna", along, Gear: gear ?? new Gear(true, 1))]);

    /// <summary>Twin crevasses a metre wide and 10 m deep with a fin of ice 25 cm thick between
    /// them, from x = 20 to 22.25: one ladder over both, 20 m along the ground to 62.25, and a rope
    /// along it.</summary>
    private static readonly Pair[] TwinsGround =
    [
        new(0, 0), new(20, 0), new(20, -10), new(21, -10), new(21, -1), new(21.25, -1), new(21.25, -10),
        new(22.25, -10), new(22.25, 0), new(40, 0),
    ];

    private static SlopeLayout Twins() =>
        new(
            TwinsGround,
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
            [new RopeLayout("fixed", 18, 64.25, 9)],
            [new LadderLayout("long", 20, 62.25)],
            [new ClimberLayout("anna", 20)]);

    [Fact]
    public void StillHangsAClimberWhoseFallEndsOnALedgeDownTheWallAndUpTheyComeToTheLip()
    {
        var climb = new Climb(Icy, Ledged());
        climb.Play(Steps(2));
        climb.Play(Steps(10), [Clip("anna", Cowstail.First), Jumar("anna", true), Walk("anna", Direction.Right)]);
        var landed = climb.Physics.Climber("anna");
        climb.Play(Steps(30), [Jumar("anna", false), Walk("anna", Direction.Up)]);
        var @out = climb.Physics.Climber("anna");

        Assert.True(landed.Falling);
        Assert.True(landed.Hanging);
        Assert.False(landed.Dead);
        // On the ledge 2 m down, or just over it on the rope.
        Assert.True(landed.Y > -2.01);
        Assert.True(landed.Y < -1.5);
        Assert.False(@out.Falling);
        Assert.False(@out.Hanging);
        Assert.Equal(20, @out.X);
        Assert.Equal(0, @out.Y);
        Assert.True(Assert.Single(@out.Falls).Held);
        Assert.False(climb.Physics.DeadEnd(climb.Physics.Along("anna")));
    }

    [Fact]
    public void LeavesOneWithNoRopeOnTheirFeetOnTheLedgeToClimbOutOnTheirTools()
    {
        var climb = new Climb(Icy, Ledged(22.5));
        var onTheLedge = climb.Physics.Climber("anna");
        climb.Play(Steps(3), [Walk("anna", Direction.Left)]);
        var atTheWall = climb.Physics.Climber("anna");
        climb.Play(1, [Swing("anna", 19.8, 0)]);
        climb.Play(Steps(10), [Walk("anna", Direction.Up)]);

        Assert.False(onTheLedge.Falling);
        Assert.False(onTheLedge.Hanging);
        Assert.Equal(-2, onTheLedge.Y);
        Assert.True(climb.Physics.DeadEnd(22.5));
        Assert.Equal(20, atTheWall.X);
        Assert.Equal(-2, atTheWall.Y);
        Assert.False(atTheWall.Falling);
        var anna = climb.Physics.Climber("anna");
        Assert.False(anna.OnIce);
        Assert.Equal(20, anna.X);
        Assert.Equal(0, anna.Y);
    }

    [Fact]
    public void NeverTakesAStepThroughTheIceFallingOrClimbingBackWhereverOnTheLadderTheySlip()
    {
        var terrain = new Terrain(TwinsGround);
        double Through(ClimberView from, ClimberView to)
        {
            var deepest = 0.0;
            for (var part = 1; part <= 8; part += 1)
            {
                var point = new Point(from.X + (to.X - from.X) * part / 8, from.Y + (to.Y - from.Y) * part / 8);
                if (terrain.Holds(point))
                {
                    var surface = terrain.Nearest(point);
                    deepest = Math.Max(deepest, Distance(point, surface));
                }
            }
            return deepest;
        }
        var deepest = 0.0;
        var @out = 0;
        foreach (var seed in new[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            // On an icy ladder, a seed's slip comes at its own rung.
            var settings = Icy with { LadderSlipChance = [new(0, 0.4 * seed)] };
            var climb = new Climb(settings, Twins(), seed);
            climb.Play(Steps(2));
            climb.Play(1, [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Jumar("anna", true), Walk("anna", Direction.Right)]);
            var last = climb.Physics.Climber("anna");
            for (var step = 0; step < Steps(40); step += 1)
            {
                if (step == Steps(8))
                {
                    climb.Play(1, [Jumar("anna", false), Walk("anna", Direction.Up)]);
                }
                else
                {
                    climb.Play(1);
                }
                var now = climb.Physics.Climber("anna");
                deepest = Math.Max(deepest, Through(last, now));
                last = now;
            }
            if (!last.Falling && last.Falls.Count > 0)
            {
                @out += 1;
            }
        }

        Assert.True(deepest < 0.02);
        Assert.True(@out > 4);
    }
}
