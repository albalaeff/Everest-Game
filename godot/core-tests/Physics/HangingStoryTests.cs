using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>
/// What hanging.story.test.ts's stories share. A climber off their feet on their rope comes back
/// up it only as far as it reaches (#305): to where they slipped, on the jumar or by a partner's
/// haul; and a partner hauls them to a ladder's end, or up a face to its lip, only on a rope that
/// goes there.
/// </summary>
internal static class Hanging
{
    /// <summary>Flat to a wall 10 m high, as the Icefall's walls stand: a ramp at its foot, a metre
    /// high at 53°, which nobody comes to rest on, 20 m along the ground to 21.25, then straight up
    /// to its top, 30.25 m along it, and flat above. A ladder from the ramp's foot to the top leans
    /// clear of the wall, so a climber who hangs beside it hangs free.</summary>
    public static readonly Pair[] Wall = [new(0, 0), new(20, 0), new(20.75, 1), new(20.75, 10), new(50.75, 10)];

    /// <summary>Where the ladder that leans against it stands, and where it tops out.</summary>
    public const double Foot = 20;

    public const double Top = 30.25;

    /// <summary>A rope along the flat that ends at the ladder's foot, half a metre slack; and the
    /// ladder's own from there to a metre past its top, a little slack.</summary>
    public static readonly RopeLayout Below = new("below", 10, Foot, 10.5);

    public static readonly RopeLayout UpIt = new("up-it", Foot, Top + 1, 11);

    /// <summary>Nobody slips, and a landing faster than 12 m/s, a drop of about 7 m, kills.</summary>
    public static readonly SlopeSettings FallsKill = TestMountain.Calm with { LethalLanding = 12 };

    /// <summary>The wall with its ladder, clear of the ice all the way up, and these ropes and
    /// climbers.</summary>
    public static SlopeLayout LadderUp(IReadOnlyList<RopeLayout> ropes, IReadOnlyList<ClimberLayout> climbers) =>
        new(Wall, new SectionAltitude(TestMountain.Foot, TestMountain.Foot + 10), ropes, [new LadderLayout("ladder", Foot, Top)], climbers);

    /// <summary>The seconds Anna takes to be on her feet from now, playing
    /// <paramref name="actions"/> first, up to 60.</summary>
    public static double OutIn(Climb climb, IReadOnlyList<GameAction>? actions = null)
    {
        climb.Play(1, actions);
        for (var step = 1; step < Steps(60); step += 1)
        {
            if (!climb.Physics.Climber("anna").Falling)
            {
                return (double)step / SimulationClock.StepsPerSecond;
            }
            climb.Play(1);
        }
        return double.PositiveInfinity;
    }

    /// <summary>Anna a metre short of the ladder's foot, Boris at <paramref name="boris"/> along
    /// the ground, holding the haul. She clips both cowstails to the first rope within her reach,
    /// walks to the foot and climbs the ladder without changing ropes there, until
    /// <paramref name="high"/> metres up it or until the rope she came on holds her.</summary>
    public static Climb ClimbsOn(IReadOnlyList<RopeLayout> ropes, double boris, double high = double.PositiveInfinity)
    {
        var climb = new Climb(FallsKill, LadderUp(ropes, [new ClimberLayout("anna", 19), new ClimberLayout("boris", boris)]));
        climb.Play(1, [Walk("anna", Direction.Right), Jumar("anna", true), Haul("boris", true)]);
        for (var step = 0; step < Steps(3) && climb.Physics.RopeWithin("anna") is null; step += 1)
        {
            climb.Play(1);
        }
        climb.Play(Steps(3), [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second)]);
        climb.Play(1, [Walk("anna", Direction.Up)]);
        for (var step = 0; step < Steps(40); step += 1)
        {
            var anna = climb.Physics.Climber("anna");
            if (anna.Y >= high || anna.HeldBack == HeldBack.Rope)
            {
                break;
            }
            climb.Play(1);
        }
        return climb;
    }

    /// <summary>A fall a rope held, as a partner's haul ended it: pulled out by Boris.</summary>
    public static void PulledByBoris(ClimberView climber)
    {
        var fall = Assert.Single(climber.Falls);
        Assert.True(fall.Held);
        Assert.True(fall.Pulled);
        Assert.Equal(["boris"], fall.PulledBy!);
    }
}

public class SlippingOffAWallsLadderOnTheRopeTheyCameOnWhichEndsAtItsFootTests
{
    [Fact]
    public void SaysAPartnerHaulsThemBackToTheirRungNotToTheLaddersTopWhichThatRopeDoesntReach()
    {
        var climb = Hanging.ClimbsOn([Hanging.Below, Hanging.UpIt], Hanging.Top + 0.2);
        var stood = climb.Physics.Climber("anna");
        climb.Physics.Upset("anna", 0);

        Assert.Equal("ladder", stood.Ladder);
        Assert.Equal("below", stood.First);
        Assert.Equal("below", stood.Second);
        // Up the wall as far as two cowstails and the rope's half metre of slack let her.
        Assert.True(stood.Y > 1);
        Assert.True(stood.Y < 3);
        var anna = climb.Physics.Climber("anna");
        Assert.True(anna.Falling);
        Assert.True(anna.Hanging);
        Assert.Equal([new Point(stood.X, stood.Y)], climb.Physics.HaulPoints("anna"));
    }

    [Fact]
    public void ClimbsStraightBackToTheirRungHoldingOnWhoeverHoldsTheHaulAtTheTop()
    {
        var climb = Hanging.ClimbsOn([Hanging.Below, Hanging.UpIt], Hanging.Top + 0.2);
        var stood = climb.Physics.Climber("anna");
        climb.Physics.Upset("anna", 0);
        var hauled = false;
        for (var step = 0; step < Steps(2); step += 1)
        {
            climb.Play(1);
            hauled = hauled || climb.Physics.Climber("boris").Hauling;
        }
        var anna = climb.Physics.Climber("anna");

        Assert.False(hauled);
        Assert.False(anna.Falling);
        Assert.Equal("ladder", anna.Ladder);
        Assert.False(anna.Dead);
        Expect.Close(stood.X, anna.X, 6);
        Expect.Close(stood.Y, anna.Y, 6);
        Assert.True(Assert.Single(anna.Falls).Held);
        Assert.Null(anna.Falls[0].Pulled);
    }

    [Fact]
    public void FallsNoHarderThanFromThatHeightLettingGoToTheLaddersFootOnTheirRopeNobodyDraggingThemUpAndTheJumarsGripJerkingThemNowhere()
    {
        var climb = Hanging.ClimbsOn([Hanging.Below, Hanging.UpIt], Hanging.Top + 0.2);
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        var stood = climb.Physics.Climber("anna");
        climb.Physics.Upset("anna", 0);
        var hauled = false;
        var @out = double.PositiveInfinity;
        for (var step = 1; step <= Steps(10); step += 1)
        {
            climb.Play(1);
            hauled = hauled || climb.Physics.Climber("boris").Hauling;
            if (double.IsPositiveInfinity(@out) && !climb.Physics.Climber("anna").Falling)
            {
                @out = (double)step / SimulationClock.StepsPerSecond;
            }
        }
        var anna = climb.Physics.Climber("anna");
        var fall = anna.Falls[0];

        Assert.False(hauled);
        Assert.True(climb.Physics.Climber("boris").HaulHeld);
        Assert.True(@out < 5);
        // Onto the ramp under the ladder, and down it to the flat at its foot.
        Assert.False(anna.Dead);
        Assert.Null(anna.Ladder);
        Assert.Equal(0, anna.Y);
        Assert.Equal("below", anna.First);
        Assert.Equal("below", anna.Second);
        Assert.True(anna.X > Hanging.Foot - 2);
        Assert.True(anna.X <= Hanging.Foot);
        Assert.True(Assert.Single(anna.Falls).Held);
        Assert.Null(fall.Pulled);
        // A drop of her height on the ladder, no faster than gravity makes it: under 2.5 m, 7 m/s.
        var freeFall = Math.Sqrt(2 * Hanging.FallsKill.Gravity * stood.Y);
        Expect.Close(stood.Y, fall.Drop, 1);
        Assert.True(fall.Speed < freeFall + 0.5);
        Assert.True(fall.Impact < freeFall + 0.5);
    }
}

public class SlippingOffAWallsLadderOnItsOwnRopeAnchoredPastItsTopTests
{
    [Fact]
    public void SaysAPartnerHaulsThemBackToTheirRungOrUpToItsTopAndOneAtTheTopDoes()
    {
        var climb = Hanging.ClimbsOn([Hanging.UpIt], Hanging.Top + 0.2, 4);
        var stood = climb.Physics.Climber("anna");
        climb.Physics.Upset("anna", 0);
        var points = climb.Physics.HaulPoints("anna");
        var @out = Hanging.OutIn(climb);
        var anna = climb.Physics.Climber("anna");

        Assert.Equal("ladder", stood.Ladder);
        Assert.Equal("up-it", stood.First);
        Assert.Equal("up-it", stood.Second);
        Assert.Equal([new Point(stood.X, stood.Y), new Point(20.75, 10)], points);
        Assert.True(@out < 30);
        Assert.False(anna.Falling);
        Assert.Null(anna.Ladder);
        Assert.Equal(20.75, anna.X);
        Assert.Equal(10, anna.Y);
        Hanging.PulledByBoris(anna);
    }
}

public class HangingOnAFaceOfIceOnTheRopeThatRunsDownItTests
{
    /// <summary>The wall, 10 m of ice with no ladder, its rope from a metre before its foot to a
    /// metre past its lip, a little slack; Anna at its foot on two tools, Boris at its lip. She
    /// clips in once the rope has come to rest, climbs 3 m up it on six picks, and her feet
    /// slip.</summary>
    private static Climb HangingOnIt()
    {
        var layout = TestMountain.Wall.Layout(
            [new ClimberLayout("anna", 20, Gear: new Gear(true, 2)), new ClimberLayout("boris", 30.5)],
            [new RopeLayout("fixed", 19, 31, 12.3)]);
        var climb = new Climb(TestMountain.Calm, layout);
        climb.Play(Steps(5));
        climb.Play(1, [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Jumar("anna", true)]);
        // Each pick 1.9 m over her feet: her feet stop 1.4 m under it, half a metre higher.
        for (var pick = 0; pick < 6; pick += 1)
        {
            var y = climb.Physics.Climber("anna").Y;
            climb.Play(Steps(1.5), [Swing("anna", 20, y + 1.9), Walk("anna", Direction.Up)]);
        }
        return climb;
    }

    /// <summary>Her feet slip, and two seconds on she hangs still.</summary>
    private static void Slip(Climb climb)
    {
        climb.Physics.Upset("anna", 0);
        climb.Play(Steps(2), [Walk("anna", Direction.Stop)]);
    }

    [Fact]
    public void SaysTheyreHauledUpToItsLipWhereAPartnerCanStandNotToWhereTheySlipped()
    {
        var climb = HangingOnIt();
        var climbing = climb.Physics.Climber("anna");
        Slip(climb);
        var hung = climb.Physics.Climber("anna");

        Assert.True(climbing.OnIce);
        Assert.Equal(20, climbing.X);
        Assert.Equal("fixed", climbing.First);
        Assert.Equal("fixed", climbing.Second);
        Expect.Close(3, climbing.Y, 6);
        Assert.True(hung.Hanging);
        Assert.Equal("fixed", hung.First);
        Assert.Equal("fixed", hung.Second);
        // Off the ground, and more than the haul's 3 m below the lip.
        Assert.True(hung.Y > 0.5);
        Assert.True(hung.Y < 3);
        Assert.Equal(new Point(20, 10), climb.Physics.LiftPoint("anna"));
        Assert.Equal([new Point(20, 10)], climb.Physics.HaulPoints("anna"));
    }

    [Fact]
    public void IsHauledUpItByAPartnerHoldingTheHaulAtItsLipHoweverFarBelowTheyHang()
    {
        var climb = HangingOnIt();
        Slip(climb);
        climb.Play(Steps(1), [Haul("boris", true)]);
        var boris = climb.Physics.Climber("boris");
        var @out = Hanging.OutIn(climb);
        var anna = climb.Physics.Climber("anna");

        Assert.True(boris.Hauling);
        Assert.Equal(1, boris.Exertion);
        Assert.True(@out < 30);
        Assert.False(anna.Falling);
        Assert.False(anna.OnIce);
        Assert.Equal(20, anna.X);
        Assert.Equal(10, anna.Y);
        Hanging.PulledByBoris(anna);
    }
}

public class HangingLowOnAFaceOfIceBetweenTwoRopesTheJumarOnTheOneThatRunsUpItTests
{
    /// <summary>The wall of ice with a rope along the flat that ends at its foot, half a metre
    /// slack, and one up it from there to its lip, 20 cm slack. Anna clips her second cowstail to
    /// the first, a metre short of the wall, and her jumar to the other at its foot; climbs on two
    /// tools as far as the rope below lets her, under 2 m; and there her feet slip. Boris holds the
    /// haul at <paramref name="boris"/> along the ground.</summary>
    private static Climb Between(double boris)
    {
        var layout = TestMountain.Wall.Layout(
            [new ClimberLayout("anna", 19, Gear: new Gear(true, 2)), new ClimberLayout("boris", boris)],
            [new RopeLayout("below", 10, 20, 10.5), new RopeLayout("fixed", 20, 30, 10.2)]);
        var climb = new Climb(TestMountain.Calm, layout);
        climb.Play(Steps(5), [Haul("boris", true)]);
        climb.Play(Steps(2), [Clip("anna", Cowstail.Second), Jumar("anna", true), Walk("anna", Direction.Right)]);
        climb.Play(1, [Clip("anna", Cowstail.First)]);
        for (var pick = 0; pick < 5; pick += 1)
        {
            var y = climb.Physics.Climber("anna").Y;
            climb.Play(Steps(1.5), [Swing("anna", 20, y + 1.9), Walk("anna", Direction.Up)]);
        }
        return climb;
    }

    /// <summary>Her feet slip, and she does nothing.</summary>
    private static void Slip(Climb climb)
    {
        climb.Physics.Upset("anna", 0);
        climb.Play(1, [Walk("anna", Direction.Stop)]);
    }

    [Fact]
    public void SaysAPartnerHelpsThemDownToItsFootTheRopeBelowReachingNoHigherAndNotUpToItsLip()
    {
        var climb = Between(30.5);
        var climbing = climb.Physics.Climber("anna");
        Slip(climb);
        climb.Play(Steps(2));
        var hung = climb.Physics.Climber("anna");

        Assert.True(climbing.OnIce);
        Assert.Equal(20, climbing.X);
        Assert.Equal("fixed", climbing.First);
        Assert.Equal("below", climbing.Second);
        Assert.Equal(HeldBack.Rope, climbing.HeldBack);
        Assert.True(climbing.Y > 1.5);
        Assert.True(climbing.Y < 2);
        // The jumar holds her off the ground, under where she slipped.
        Assert.True(hung.Hanging);
        Assert.Equal(20, hung.X);
        Assert.Equal("fixed", hung.First);
        Assert.Equal("below", hung.Second);
        Assert.True(hung.Y > 0.3);
        Assert.True(hung.Y < climbing.Y);
        Assert.Equal(new Point(20, 0), climb.Physics.LiftPoint("anna"));
        Assert.Equal([new Point(20, 0)], climb.Physics.HaulPoints("anna"));
    }

    [Fact]
    public void IsHelpedDownByAPartnerHoldingTheHaulAtItsFootAndLeftHangingByOneAtItsLip()
    {
        var helped = Between(18);
        Slip(helped);
        var @out = Hanging.OutIn(helped);
        var anna = helped.Physics.Climber("anna");
        var left = Between(30.5);
        Slip(left);
        left.Play(Steps(10));

        Assert.True(@out < 10);
        Assert.False(anna.Falling);
        Assert.False(anna.OnIce);
        Assert.Equal(20, anna.X);
        Assert.Equal(0, anna.Y);
        Hanging.PulledByBoris(anna);
        Assert.True(left.Physics.Climber("anna").Hanging);
        var boris = left.Physics.Climber("boris");
        Assert.True(boris.HaulHeld);
        Assert.False(boris.Hauling);
    }
}
