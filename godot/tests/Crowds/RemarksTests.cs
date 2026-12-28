using System.Buffers.Binary;
using Everest.Core.Kathmandu.Crowds;
using Xunit;

namespace Everest.Tests.Crowds;

/// <summary>A word here and there, and never the same reaction voiced on every frame.</summary>
public class RemarksTests
{
    private const float Dt = 1 / 60f;

    private static List<(float At, Remarks.Remark What)> Hear(Remarks remarks, IReadOnlyList<Passer> people, float seconds, Action<float> happens)
    {
        List<(float, Remarks.Remark)> said = [];
        for (int t = 0; t < seconds * 60; t++)
        {
            happens(t * Dt);
            if (remarks.Step(Dt, people) is { } remark) said.Add((t * Dt, remark));
        }
        return said;
    }

    private static Passer[] People(int many) => [.. Enumerable.Range(0, many).Select(i => new Passer { Voice = (Speaker)(i % 7) })];

    [Fact]
    public void LeaningOnSomebodyDoesNotMakeThemSayItAgainAndAgain()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var who = People(1);
            float next = 0;
            var said = Hear(new(seed), who, 20, at =>
            {
                if (at < next) return;
                next = at + .5f;
                who[0].React(Reaction.Turn, 0);
            });
            Assert.True(said.Count <= 1, $"{said.Count} words in 20 s");
        }
    }

    [Fact]
    public void NobodyAsksThePlayerInWhileSomebodyElseTalksWithThem()
    {
        var remarks = new Remarks(5);
        var two = People(2);
        Assert.NotNull(remarks.Speak(two[0], Meant.Hello));
        for (float t = 0; t < Kora.Word - .1f; t += Dt)
        {
            Assert.Null(remarks.Speak(two[1], Meant.Come));
            remarks.Step(Dt, two);
        }
        for (float t = 0; t < .2f; t += Dt) remarks.Step(Dt, two);
        Assert.NotNull(remarks.Speak(two[1], Meant.Come));
    }

    [Fact]
    public void OfAGroupPushedPastOneSpeaksAndThenItIsQuietForAWhile()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var group = People(9);
            int turn = 0;
            float next = 0;
            var said = Hear(new(seed), group, 12, at =>
            {
                if (at < next) return;
                next = at + .2f;
                for (int i = 0; i < 3; i++) group[turn++ % 9].React(i == 0 ? Reaction.Recover : Reaction.Aside, 0);
            });
            Assert.InRange(said.Count, 2, 5);
            for (int i = 1; i < said.Count; i++) Assert.True(said[i].At - said[i - 1].At > Remarks.Quiet - .02f);
            Assert.Equal(said.Count, said.Select(s => s.What.Who).Distinct().Count());
        }
    }

    [Fact]
    public void NobodyRepeatsTheWordHeardLastFromThatVoice()
    {
        var crowd = Enumerable.Range(0, 60).Select(_ => new Passer { Voice = Speaker.OldWoman }).ToArray();
        int turn = 0;
        float next = 0;
        var said = Hear(new(3), crowd, 150, at =>
        {
            if (at < next) return;
            next = at + 2;
            crowd[turn++ % 60].React(Reaction.Recover, 0);
        });
        Assert.True(said.Count > 20);
        for (int i = 1; i < said.Count; i++) Assert.NotEqual(said[i - 1].What.Word, said[i].What.Word);
    }

    [Fact]
    public void MostPeopleMakeRoomWithoutAWord()
    {
        var crowd = People(700);
        int turn = 0;
        var said = Hear(new(5), crowd, 700 * 3, at =>
        {
            if (at >= turn * 3f && turn < 700) crowd[turn++].React(turn % 2 == 0 ? Reaction.Aside : Reaction.Sway, 0);
        });
        Assert.InRange(said.Count, 35, 105);
        // And not as loud as somebody who has been pushed.
        Assert.All(said, s => Assert.True(s.What.Level < -3));
    }

    [Fact]
    public void AMonkIsNeverCross()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var monk = new Passer { Voice = seed % 2 == 0 ? Speaker.Man : Speaker.Woman, Mild = true };
            foreach (var (_, what) in Hear(new(seed), [monk], 1, at => { if (at == 0) monk.React(seed % 3 == 0 ? Reaction.Recover : Reaction.Turn, 0); }))
                Assert.Equal(Meant.None, Remarks.Words[(int)monk.Voice][what.Word].For & Meant.Cross);
        }
    }

    [Fact]
    public void EverybodyHasAWordForEveryOccasion()
    {
        foreach (var voice in Enum.GetValues<Speaker>())
            foreach (var what in (Meant[])[Meant.Shoved, Meant.Pressed, Meant.Aside, Meant.Brushed, Meant.Hello, Meant.Come])
                foreach (bool mild in (bool[])[false, true])
                    Assert.NotNull(new Remarks(1).Speak(new Passer { Voice = voice, Mild = mild }, what));
    }

    [Fact]
    public void AGreetingIsNotTalkedOver()
    {
        var people = People(2);
        var remarks = new Remarks(2);
        Assert.NotNull(remarks.Speak(people[0], Meant.Hello));
        var said = Hear(remarks, people, 2.5f, at => people[1].React(Reaction.Recover, 0));
        Assert.Empty(said);
    }

    // The words are found in the recording by their number.
    [Fact]
    public void EachRecordingHoldsItsWords()
    {
        foreach (var voice in Enum.GetValues<Speaker>())
        {
            byte[] ogg = Repository.Bytes($"godot/sounds/city/voice{voice}.ogg");
            int last = ogg.AsSpan().LastIndexOf("OggS"u8);
            double seconds = BinaryPrimitives.ReadInt64LittleEndian(ogg.AsSpan(last + 6)) / 48000.0;
            Assert.Equal(Remarks.Words[(int)voice].Length * Remarks.Slot, seconds, 1);
        }
    }
}
