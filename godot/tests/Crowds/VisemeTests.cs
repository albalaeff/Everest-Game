using System;
using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Crowds;

public class VisemeTests
{
    [Fact]
    public void EveryRecordingHasDistinctArticulationAndASilentTail()
    {
        foreach (Speaker voice in Enum.GetValues<Speaker>())
            for (int word = 0; word < Remarks.Words[(int)voice].Length; word++)
            {
                Assert.Equal(default(Viseme), Viseme.Sample(voice, word, -.1f));
                Assert.Equal(default(Viseme), Viseme.Sample(voice, word, Remarks.Slot - .15f));
                float end = Viseme.End(voice, word);
                Assert.InRange(end, .1f, Remarks.Slot - .15f);
                Assert.Equal(default(Viseme), Viseme.Sample(voice, word, end + .001f));
                float most = 0;
                for (int ms = 0; ms < 2600; ms += 10)
                {
                    var v = Viseme.Sample(voice, word, ms * .001f);
                    Assert.InRange(v.Open, 0, 1);
                    Assert.InRange(v.Round + v.Wide, 0, 1);
                    Assert.InRange(v.Seal, 0, 1);
                    most = MathF.Max(most, v.Open);
                }
                Assert.True(most > .3f, $"{voice} #{word}");
            }
    }

    [Fact]
    public void NamasteClosesForMThenSpreadsForTheFinalVowel()
    {
        Assert.True(Viseme.Sample(Speaker.Man, 5, .17f).Seal > .8f);
        Assert.True(Viseme.Sample(Speaker.Man, 5, .49f).Wide > .5f);
        Assert.True(Viseme.Sample(Speaker.Guest, 4, .42f).Round > .6f);
    }

    [Fact]
    public void TheInvitationPausesBetweenTheTwoCalls()
    {
        Assert.True(Viseme.Sample(Speaker.Man, 6, .10f).Open > .5f);
        Assert.Equal(default(Viseme), Viseme.Sample(Speaker.Man, 6, .63f));
        Assert.True(Viseme.Sample(Speaker.Man, 6, .85f).Open > .5f);
    }

    [Fact]
    public void TextOnlyTurnsHaveClosuresBreathsAndAnEnd()
    {
        const string text = "My. Oh!";
        Assert.True(Viseme.Read(text, .05f).Seal > .8f);
        Assert.Equal(default(Viseme), Viseme.Read(text, .27f));
        Assert.Equal(default(Viseme), Viseme.Read(text, Viseme.Duration(text)));
        Assert.True(Viseme.Duration("My. Oh!") > Viseme.Duration("My Oh"));
    }
}
