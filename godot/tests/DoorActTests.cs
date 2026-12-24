using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class DoorActTests
{
    [Fact]
    public void ACurvePassesItsPointsAndNeverOvershoots()
    {
        var curve = new Keyed((0, 0), (1, .2f), (1.2f, 1), (3, 1), (4, .5f));
        Assert.Equal(0, curve.At(-1));
        Assert.Equal(.2f, curve.At(1), 4);
        Assert.Equal(.5f, curve.At(9));
        for (float t = 0; t < 4; t += .01f) Assert.InRange(curve.At(t), 0, 1.0001f);
        for (float t = 1.2f; t < 3; t += .01f) Assert.Equal(1, curve.At(t), 4);
    }

    [Theory]
    [InlineData(true, .89f)]
    [InlineData(true, .56f)]
    [InlineData(false, .89f)]
    [InlineData(false, .56f)]
    public void TheDoorWaitsForItsLatchAndSlamsAtItsFastest(bool entering, float room)
    {
        var act = entering ? DoorAct.In : DoorAct.Out;
        foreach (float shut in new[] { 0, act.Latch, act.Slam, act.Length }) Assert.Equal(0, act.Open(shut, room), 4);
        float widest = 0, fastest = 0, last = 0, home = 0;
        for (float t = 0; t < act.Slam - .005f; t += .01f)
        {
            float open = act.Open(t, room);
            Assert.InRange(open, -.0001f, room + .0001f);
            Assert.True(MathF.Abs(open - last) < .05f, $"jumps at {t:F2}");
            widest = MathF.Max(widest, open);
            fastest = MathF.Max(fastest, last - open);
            home = last - open;
            last = open;
        }
        Assert.Equal(room, widest, 3);
        Assert.InRange(home, fastest - .001f, fastest);
    }

    [Fact]
    public void AHandIsOnTheDoorWheneverItMoves()
    {
        Assert.Equal(1, DoorAct.In.Outer.At(DoorAct.In.Latch), 3);
        // Drawn along while sitting down, and pulled home by the loop.
        for (float t = 1.4f; t <= DoorAct.In.Slam; t += .02f) Assert.Equal(1, DoorAct.In.Pull.At(t), 3);
        Assert.Equal(1, DoorAct.Out.Lever.At(DoorAct.Out.Latch), 3);
        Assert.Equal(1, DoorAct.Out.Push.At(2.45f), 3);
    }

    [Fact]
    public void BothEndsAreWhatComesBeforeAndAfter()
    {
        var act = DoorAct.In;
        Assert.Equal((0f, 0f, 0f, 0f), (act.Sit.At(0), act.Walk.At(0), act.Pull.At(0), act.Left.At(0)));
        Assert.Equal((1f, 0f, 0f), (act.Sit.At(act.Length), act.Roll.At(act.Length), act.Pull.At(act.Length)));
        Assert.Equal((1f, 1f), (act.Left.At(act.Length), act.Right.At(act.Length)));
        act = DoorAct.Out;
        Assert.Equal((1f, 1f, 1f), (act.Sit.At(0), act.Left.At(0), act.Right.At(0)));
        Assert.Equal((0f, 0f, 0f), (act.Sit.At(act.Length), act.Walk.At(act.Length), act.Push.At(act.Length)));
        var (yaw, pitch) = act.Gaze(.3f, -.2f);
        Assert.Equal((.3f, -.2f), (yaw.At(0), pitch.At(0)));
    }

    [Fact]
    public void TheFeetTakeTurns()
    {
        foreach (var act in new[] { DoorAct.In, DoorAct.Out })
            foreach (var left in act.LeftSteps)
                foreach (var right in act.RightSteps)
                    Assert.True(MathF.Min(left.Lands, right.Lands) - MathF.Max(left.Lifts, right.Lifts) < .2f);
        // Both are in before the door comes home.
        Assert.True(DoorAct.In.RightSteps[^1].Lands < DoorAct.In.Slam - .3f);
    }
}
