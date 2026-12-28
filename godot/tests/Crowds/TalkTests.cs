using System.Numerics;
using Everest.Core.Kathmandu.Crowds;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Crowds;

/// <summary>A word with somebody at the stupa: who has time for one, how they turn to the player, and that they go back to
/// what they were at.</summary>
public class TalkTests(ITestOutputHelper output)
{
    private const float Dt = 1 / 60f;
    private static readonly Vector2 Door = new(1, 56);

    private static (Kora Kora, Soul Who) Meet(int seed, Func<Soul, bool> which)
    {
        var kora = new Kora(seed);
        for (int t = 0; t < 400 * 60; t++)
        {
            kora.Step(Dt, Door, 7 * 60);
            if (t < 300) continue;
            if (kora.Souls.FirstOrDefault(s => Kora.Hosts(s) && s.Party.Stay is > 8 and < 60 && which(s)) is { } who) return (kora, who);
        }
        throw new Xunit.Sdk.XunitException("nobody of that kind had time");
    }

    private static float Off(Soul s, Vector2 from) => MathF.Abs(Body.Between(s.Yaw, Body.Heading(from - s.At)));

    [Theory]
    [InlineData(51, 1f)]
    [InlineData(52, -1f)]
    [InlineData(53, 2.6f)]
    public void WhoeverStandsTurnsToThePlayerAndBack(int seed, float side)
    {
        var (kora, who) = Meet(seed, s => s.Sat <= 0);
        var (at, yaw, deed) = (who.At, who.Yaw, who.Deed);
        kora.You = who.At + Body.Ahead(who.Yaw + side) * 1.2f;
        Kora.Hail(who);
        float fastest = 0, was = who.Yaw;
        for (int t = 0; t < 120; t++)
        {
            kora.Step(Dt, kora.You, 7 * 60);
            fastest = MathF.Max(fastest, MathF.Abs(Body.Between(was, who.Yaw)) / Dt);
            was = who.Yaw;
        }
        Assert.True(who.Tells && who.Deed == Deed.Talk, "they say something");
        Assert.Equal(kora.You, who.Eyes);
        Assert.True(Off(who, kora.You) < .5f, $"still {Off(who, kora.You):0.0} rad off");
        Assert.True(fastest < 3.1f, $"spun at {fastest:0.0} rad/s");
        Assert.False(Kora.Hosts(who), "one thing after another");
        for (float t = 2; t < Kora.Word + 1.6f; t += Dt) kora.Step(Dt, kora.You, 7 * 60);
        output.WriteLine($"{who.Party.Caller} at the {who.Halt?.Reason}, {(who.At - at).Length() * 1000:0} mm and {Body.Between(yaw, who.Yaw):0.00} rad off afterwards");
        Assert.True((who.At - at).Length() < .06f);
        Assert.True(MathF.Abs(Body.Between(yaw, who.Yaw)) < .1f, "looks again at what they came for");
        Assert.Equal(deed, who.Deed);
        Assert.False(who.Tells && who.Party.Souls.Length < 2);
    }

    [Fact]
    public void WhoeverSitsStaysSeated()
    {
        var (kora, who) = Meet(54, s => s.Sat >= 1);
        float yaw = who.Yaw;
        kora.You = who.At + Body.Ahead(who.Yaw + .8f) * 1.3f;
        Kora.Hail(who);
        for (int t = 0; t < 120; t++) kora.Step(Dt, kora.You, 7 * 60);
        Assert.True(MathF.Abs(Body.Between(yaw, who.Yaw)) < .02f && who.Sat >= 1 && who.Deed == Deed.Sit);
        Assert.Equal(kora.You, who.Eyes);
        Assert.True(who.Tells);
    }

    [Fact]
    public void NobodyGoesInTheMiddleOfAWord()
    {
        var (kora, who) = Meet(55, s => s.Sat <= 0);
        kora.You = who.At + Body.Ahead(who.Yaw) * 1.2f;
        Kora.Hail(who);
        who.Party.Stay = .1f;
        for (float t = 0; t < Kora.Word - .2f; t += Dt)
        {
            kora.Step(Dt, kora.You, 7 * 60);
            Assert.True(who.There && who.Party.Stage == Stage.Stop);
        }
    }

    [Fact]
    public void AndNobodyTalksToOneWhoHasGone()
    {
        var (kora, who) = Meet(56, s => s.Sat <= 0);
        kora.You = who.At + Body.Ahead(who.Yaw + 1.5f) * 1.2f;
        Kora.Hail(who);
        for (int t = 0; t < 60; t++) kora.Step(Dt, kora.You, 7 * 60);
        Assert.True(who.Tells);
        kora.You += Vector2.Normalize(kora.You - who.At) * 5;
        for (int t = 0; t < 60; t++) kora.Step(Dt, kora.You, 7 * 60);
        Assert.True(who.Hears <= 0);
    }

    [Fact]
    public void OnlySomeHaveTimeForAWord()
    {
        var kora = new Kora(57);
        int stand = 0, hosts = 0;
        for (int t = 0; t < 240 * 60; t++)
        {
            kora.Step(Dt, Door, 7 * 60);
            if (t % 300 != 0) continue;
            foreach (var s in kora.Souls)
            {
                if (!s.Party.Here) continue;
                stand += s.There ? 1 : 0;
                if (!Kora.Hosts(s)) continue;
                hosts++;
                Assert.True(s.There && s.Halt is not null && !s.Engaged);
                Assert.DoesNotContain(s.Halt!.Reason, new[] { Reason.Wheel, Reason.GreatWheel, Reason.Talk });
            }
        }
        output.WriteLine($"{hosts} of {stand}");
        Assert.InRange((float)hosts / stand, .08f, .45f);
    }

    [Theory]
    [InlineData(6.5f, 0)]
    [InlineData(12.5f, 0)]
    [InlineData(17.5f, 0)]
    [InlineData(12.5f, 1)]
    public void NobodyRepeatsThemselvesNorSomebodyElse(float hour, float rain)
    {
        var kora = new Kora(58);
        var tales = new Tales();
        var said = new List<string>();
        for (int t = 0; t < 120 * 60; t++)
        {
            kora.Step(Dt, Door, hour * 60);
            if (t % 200 != 0) continue;
            foreach (var s in kora.Souls.Where(Kora.Hosts).Take(3))
            {
                string line = tales.Tell(s, hour, rain);
                Assert.InRange(line.Length, 8, 96);
                Assert.DoesNotContain(line, said.TakeLast(2));
                said.Add(line);
                Assert.InRange(Tales.Name(s, s.Id % 2 == 0).Length, 2, 9);
            }
        }
        output.WriteLine($"{said.Count} answers, {said.Distinct().Count()} different ones");
        Assert.True(said.Distinct().Count() > 11);
    }

    // Lines for the morning are said in the morning, and what goes with the lamps by the lamps.
    [Fact]
    public void WhatIsSaidGoesWithTheHourAndThePlace()
    {
        foreach (var (who, at, when, text) in Tales.Lines)
        {
            Assert.DoesNotContain("  ", text);
            Assert.False(when.HasFlag(Tales.When.Rain) && when != Tales.When.Rain, text);
            Assert.False(who == Caller.Pupil && at is not null, text);
        }
        // Whatever they came for and whenever, there is enough for a few questions.
        foreach (var who in Enum.GetValues<Caller>())
            foreach (float hour in (ReadOnlySpan<float>)[6, 12, 18, 21])
                foreach (float rain in (ReadOnlySpan<float>)[0, 1])
                    Assert.True(Tales.Lines.Count(l => l.Who == who && l.At is null && Tales.Now(l.When, hour, rain)) >= (who == Caller.Pupil ? 1 : 3), $"{who} has little to say at {hour}, rain {rain}");
    }
}
