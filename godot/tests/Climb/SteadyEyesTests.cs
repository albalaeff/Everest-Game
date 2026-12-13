using Everest.Core.Climb;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The player's eyes as the camera carries them: today's `steady-eyes.test.ts`.</summary>
public class SteadyEyesTests
{
    [Fact]
    public void AreWhereTheBodyHasThemTheFirstFrame()
    {
        Assert.Equal(new V3(1, 3.6, 3), new SteadyEyes().Follow(0, new V3(1, 2, 3), new V3(1, 3.6, 3)));
    }

    [Fact]
    public void FollowTheFeetAtOnceSoTheyNeverTrailAClimberWhoMoves()
    {
        var steady = new SteadyEyes();
        steady.Follow(0, new V3(0, 0, 0), new V3(0, 1.6, 0));
        var into = steady.Follow(1.0 / 60, new V3(0.1, 0, -0.2), new V3(0.1, 1.6, -0.2));
        Assert.Equal(0.1, into.X, 12);
        Assert.Equal(1.6, into.Y, 12);
        Assert.Equal(-0.2, into.Z, 12);
    }

    [Fact]
    public void AreCarriedOverAMomentToAStanceThatChangesAtOnceAsFarInASecondHoweverManyFramesItTakes()
    {
        var feet = new V3(0, 0, 0);
        var standing = new V3(0, 1.6, 0);
        // On a ladder: a little lower and further back.
        var onALadder = new V3(0, 1.3, 0.3);
        var fast = new SteadyEyes();
        var slow = new SteadyEyes();
        fast.Follow(0, feet, standing);
        slow.Follow(0, feet, standing);
        var first = fast.Follow(1.0 / 120, feet, onALadder);
        // Not there in a frame.
        Assert.True(first.Y > 1.45);
        var into = first;
        for (var frame = 1; frame < 12; frame++)
        {
            into = fast.Follow(1.0 / 120, feet, onALadder);
        }
        var quick = into.Y;
        for (var frame = 0; frame < 4; frame++)
        {
            into = slow.Follow(1.0 / 40, feet, onALadder);
        }
        // A tenth of a second, in 12 frames or in 4: as far.
        Assert.Equal(quick, into.Y, 9);
        Assert.True(quick < 1.45);
        for (var frame = 0; frame < 60; frame++)
        {
            into = fast.Follow(1.0 / 120, feet, onALadder);
        }
        Assert.True(into.DistanceTo(onALadder) < 1e-3);
    }

    [Fact]
    public void GoAtOnceWhereAClimberIsPutFurtherThanABodyReaches()
    {
        var steady = new SteadyEyes();
        steady.Follow(0, default, new V3(0, 1.6, 0));
        Assert.Equal(new V3(0, 1.6, 3), steady.Follow(1.0 / 60, default, new V3(0, 1.6, 3)));
    }

    [Fact]
    public void GoUpWithABodyThatRisesNoFurtherBelowWhereItHasThemThanTheHeadHasRoomFor()
    {
        var feet = new V3(0, 0, 0);
        var rising = new SteadyEyes();
        var eyes = new V3(0, 1.4, 0.28);
        rising.Follow(0, feet, eyes);
        // Standing up on the ice to swing: the eyes up a third of a metre in a fifth of a second.
        double lowest = 0, trailed = 0;
        for (var frame = 1; frame <= 12; frame++)
        {
            eyes = new V3(0, 1.4 + 0.024 * frame, 0.28 - 0.02 * frame);
            var into = rising.Follow(1.0 / 60, feet, eyes);
            lowest = Math.Max(lowest, eyes.Y - into.Y);
            trailed = Math.Max(trailed, into.Z - eyes.Z);
        }
        Assert.True(lowest <= SteadyEyes.Below + 1e-9);
        Assert.True(lowest > 0.02);
        // Still a moment behind it the other ways.
        Assert.True(trailed > 0.05);

        // Up at once, a stance changed: carried there over a moment, as before.
        var stood = new SteadyEyes();
        stood.Follow(0, feet, new V3(0, 1.3, 0.3));
        Assert.True(stood.Follow(1.0 / 60, feet, new V3(0, 1.6, 0)).Y < 1.6 - 0.1);
    }
}
