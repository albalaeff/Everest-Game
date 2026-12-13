using Everest.Core.Climb;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>Which way the climber looks: today's `first-person-look.test.ts`, but for the page's events.</summary>
public class FirstPersonLookTests
{
    [Fact]
    public void TurnsLeftAndUpByWhatItsToldAndKeepsTheTurn()
    {
        var look = new FirstPersonLook();
        look.Face(0, 0);
        look.Turn(0.4, 0.1);
        look.Turn(0.2, -0.3);
        Assert.Equal(0.6, look.AimYaw, 12);
        Assert.Equal(-0.2, look.AimPitch, 12);
        look.Follow(1, null);
        Assert.Equal(0.6, look.Yaw, 9);
        Assert.Equal(-0.2, look.Pitch, 9);
    }

    [Fact]
    public void TipsNoFurtherThanDownToTheBootsAndUpPastTheTowers()
    {
        var look = new FirstPersonLook();
        look.Turn(0, -5);
        Assert.Equal(FirstPersonLook.Down, look.AimPitch);
        look.Turn(0, 9);
        Assert.Equal(FirstPersonLook.Up, look.AimPitch);
        Assert.True(FirstPersonLook.Down < -1.3);
    }

    [Fact]
    public void BringsTheHeadRoundSmoothlyAndAsFarInASecondHoweverManyFramesItTakes()
    {
        var look = new FirstPersonLook();
        look.Face(0, 0);
        look.Turn(1, -0.5);
        look.Follow(0, null);
        // Not a frame later: the head hasn't moved yet.
        Assert.Equal(0, look.Yaw);
        look.Follow(1.0 / 60, null);
        // Not all the way in a frame, nor stuck: a jolt of the mouse is spread over a few frames.
        Assert.InRange(look.Yaw, 0.2, 0.5);
        var (fast, slow) = (new FirstPersonLook(), new FirstPersonLook());
        foreach (var one in new[] { fast, slow })
        {
            one.Face(0, 0);
            one.Turn(1, -0.5);
        }
        for (var frame = 0; frame < 144; frame++)
        {
            fast.Follow(0.05 / 144, null);
        }
        for (var frame = 0; frame < 30; frame++)
        {
            slow.Follow(0.05 / 30, null);
        }
        Assert.Equal(slow.Yaw, fast.Yaw, 9);
        Assert.Equal(slow.Pitch, fast.Pitch, 9);
        // A quarter of a second after the turn, it's there.
        fast.Follow(0.2, null);
        Assert.Equal(1, fast.Yaw, 2);
    }

    [Fact]
    public void LooksAWayAtOnceWhenItsToldToFaceIt()
    {
        var look = new FirstPersonLook();
        look.Turn(2, 0);
        look.Face(-0.5, 0.2);
        Assert.Equal((-0.5, 0.2), (look.Yaw, look.Pitch));
        look.Follow(1.0 / 60, null);
        Assert.Equal((-0.5, 0.2), (look.Yaw, look.Pitch));
    }

    [Fact]
    public void OnItsFeetTurnsTheBodyAfterItTheHeadComesRoundWithTheBodyAndNoFurther()
    {
        var look = new FirstPersonLook();
        look.Face(0, 0);
        look.Turn(Math.PI, 0);
        look.Follow(1, 0);
        // Where it's going is kept, for the body to turn to; the head is as far round as it goes.
        Assert.Equal(Math.PI, look.AimYaw, 12);
        Assert.Equal(FirstPersonLook.Around, look.Yaw, 12);
        // The body turns, and the head comes round with it, the way it was going.
        look.Follow(1, 1.5);
        Assert.Equal(Math.PI, look.Yaw, 3);
    }

    [Fact]
    public void OnALadderOrAFaceTurnsNoFurtherRoundFromTheBodyThanANeckAndShouldersLetIt()
    {
        var look = new FirstPersonLook();
        look.Face(0.3, 0);
        look.Turn(Math.PI, 0);
        look.Follow(1, 0.3, false);
        Assert.Equal(0.3 + FirstPersonLook.Around, look.AimYaw, 12);
        look.Turn(-2 * Math.PI, 0);
        look.Follow(1, 0.3, false);
        Assert.Equal(0.3 - FirstPersonLook.Around, look.AimYaw, 12);
        // Short of looking behind: the head can't see its own back.
        Assert.InRange(FirstPersonLook.Around, Math.PI / 2, Math.PI * 0.65);
        // Flying, nothing holds it.
        look.Turn(Math.PI, 0);
        look.Follow(1, null);
        Assert.Equal(0.3 - FirstPersonLook.Around + Math.PI, look.AimYaw, 12);
    }

    [Fact]
    public void KeepsItsCountOfWholeTurnsWhenItsHeldSoTheHeadDoesntSpinRound()
    {
        var look = new FirstPersonLook();
        look.Face(4 * Math.PI, 0);
        look.Turn(0.2, 0);
        // The body faces the same way, counted a turn short.
        look.Follow(1, 2 * Math.PI, false);
        Assert.Equal(4 * Math.PI + 0.2, look.AimYaw, 12);
        Assert.Equal(4 * Math.PI + 0.2, look.Yaw, 6);
        // A fast turn, past the limit and further than half round: held at its own side.
        look.Turn(3, 0);
        look.Follow(1.0 / 60, 2 * Math.PI, false);
        Assert.Equal(4 * Math.PI + FirstPersonLook.Around, look.AimYaw, 12);
        Assert.InRange(look.Yaw, 4 * Math.PI, look.AimYaw);
        Assert.True(look.Yaw < look.AimYaw);
    }
}
