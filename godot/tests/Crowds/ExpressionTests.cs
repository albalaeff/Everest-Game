using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Crowds;

public class ExpressionTests
{
    [Fact]
    public void AListenerDoesNotStartTalkingOrMimicTheOtherFace()
    {
        var eyes = new Expression();
        eyes.Reset(.19f);
        for (int i = 0; i < 360; i++)
        {
            eyes.Step(1f / 60, false, true, null, Meant.None, default);
            Assert.Equal(0f, eyes.Open);
        }
        Assert.True(eyes.Nods > 0);
    }

    [Fact]
    public void SpeakerStopsAtAnAudioPauseAndReleasesAfterInterruption()
    {
        var face = new Expression();
        face.Reset(.67f);
        for (int i = 0; i < 15; i++)
            face.Step(.016f, true, false, "Welcome", Meant.Hello, new Viseme(.8f, .6f, 0, 0));
        Assert.True(face.Open > .6f && face.Round > .4f);
        for (int i = 0; i < 10; i++)
            face.Step(.016f, true, false, "Welcome", Meant.Hello, default);
        Assert.InRange(face.Open, 0, .015f);
        face.Step(.016f, false, false, null, Meant.None, default);
        Assert.InRange(face.Round, 0, .015f);
        face.Reset(.25f);
        Assert.Equal(0f, face.Open);
        Assert.Equal(0f, face.Brow);
    }

    [Fact]
    public void DifferentPeopleBlinkAtDifferentIntervalsAndOccasionallyTwice()
    {
        var a = new Expression();
        var b = new Expression();
        a.Reset(.04f);
        b.Reset(.83f);
        int different = 0, close = 0, last = -100, count = 0;
        bool closed = false;
        for (int i = 0; i < 3600; i++)
        {
            a.Step(1f / 60, false, false, null, Meant.None, default);
            b.Step(1f / 60, false, false, null, Meant.None, default);
            if (a.Blink > .6f && !closed)
            {
                if (i - last < 36) close++;
                last = i;
                count++;
            }
            closed = a.Blink > .6f;
            if (closed && b.Blink < .1f) different++;
        }
        Assert.InRange(count, 10, 27);
        Assert.True(close > 0 && different > 15);
    }
}
