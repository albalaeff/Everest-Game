using Everest.Core.Kathmandu;
using Xunit;
using static Everest.Core.Kathmandu.BoudhaPlan;

namespace Everest.Tests;

/// <summary>What is heard round the stupa comes from where it is: which of many wheels have a voice, the wind in the flags,
/// and where people talk.</summary>
public class StupaSoundTests
{
    private const float Tick = 1 / 60f;

    private static int[] Heard(Voices voices)
    {
        var things = new List<int>();
        foreach (var voice in voices.All) if (voice.Thing >= 0) things.Add(voice.Thing);
        things.Sort();
        return [.. things];
    }

    private static void Wait(Voices voices, float seconds, params float[] loud)
    {
        for (float t = 0; t < seconds; t += Tick) voices.Step(Tick, loud);
    }

    [Fact]
    public void The_loudest_things_have_the_voices_and_silent_ones_none()
    {
        var voices = new Voices(3);
        Wait(voices, 1, .1f, .5f, 0, .3f, .2f, Voices.Quiet / 2);
        Assert.Equal([1, 3, 4], Heard(voices));
        foreach (var voice in voices.All) Assert.Equal(1, voice.Level);
        Wait(voices, 1, 0, .5f, 0, 0, 0, 0);
        Assert.Equal([1], Heard(voices));
        Wait(voices, 1, 0, 0, 0, 0, 0, 0);
        Assert.Empty(Heard(voices));
    }

    [Fact]
    public void A_voice_stays_until_something_is_clearly_louder()
    {
        var voices = new Voices(1);
        Wait(voices, 1, .30f, .25f);
        Wait(voices, 1, .30f, .40f);
        Assert.Equal([0], Heard(voices));
        Wait(voices, 1, .30f, .50f);
        Assert.Equal([1], Heard(voices));
    }

    [Fact]
    public void A_voice_is_faded_out_before_it_moves_and_never_jumps()
    {
        var voices = new Voices(2);
        var dice = new Random(5);
        var loud = new float[40];
        var before = voices.All.ToArray();
        for (int i = 0; i < 6000; i++)
        {
            // Hands set one after another going; each runs down.
            for (int j = 0; j < loud.Length; j++) loud[j] *= .995f;
            if (i % 20 == 0) loud[dice.Next(loud.Length)] = .2f + .8f * dice.NextSingle();
            voices.Step(Tick, loud);
            for (int v = 0; v < before.Length; v++)
            {
                var (was, now) = (before[v], voices.All[v]);
                Assert.InRange(now.Level, 0, 1);
                if (now.Thing == was.Thing) Assert.InRange(MathF.Abs(now.Level - was.Level), 0, .2f);
                else Assert.True(was.Level < .1f && now.Level == 0, $"a voice went from {was} to {now}");
            }
            Assert.True(before[0].Thing < 0 || voices.All[0].Thing != voices.All[1].Thing);
            before = voices.All.ToArray();
        }
    }

    [Fact]
    public void Cloth_is_heard_with_the_gusts_that_move_the_flags()
    {
        // The shader's own words. Whoever changes the wind there changes it in Breeze as well.
        string shader = Repository.Text("godot/shaders/boudha_flag.gdshader");
        Assert.Contains("(seconds - late) * .9 - dot(p.xz, vec2(.082, .038))", shader);
        Assert.Contains(".5 + .25 * sin(t) + .15 * sin(t * 2.7 + 1.1) + .10 * sin(t * .31)", shader);
        Assert.Contains("(1. - .45 * rain)", shader);
        float least = 1, most = 0;
        for (float t = 0; t < 600; t += .1f)
        {
            float gust = Breeze.Gust(619, -350, t, 0);
            (least, most) = (Math.Min(least, gust), Math.Max(most, gust));
        }
        Assert.InRange(least, 0, .1f);
        Assert.InRange(most, .9f, 1);
        // It crosses the square: what blows here has blown a little further upwind.
        Assert.Equal(Breeze.Gust(619, -350, 10, 0), Breeze.Gust(619 + .9f / .082f, -350, 11, 0), .002f);
        Assert.InRange(Breeze.Gust(619, -350, 7, 1) / Breeze.Gust(619, -350, 7, 0), .54f, .56f);
    }

    [Fact]
    public void People_talk_where_they_stop_and_the_quiet_stretches_stay_quiet()
    {
        var talk = BoudhaSquare.Gatherings;
        Assert.InRange(talk.Length, 6, 10);
        foreach (var (x, z, people) in talk)
        {
            Assert.InRange(MathF.Sqrt(x * x + z * z), KoraOut, Fronts + 1);
            Assert.True(people >= 2);
            foreach (var bench in BoudhaSquare.Places.Where(p => p.Kind == PlaceKind.Bench))
                Assert.True(MathF.Sqrt((x - bench.X) * (x - bench.X) + (z - bench.Z) * (z - bench.Z)) > 9, $"talk at ({x:F1}, {z:F1}) by the bench at {bench}");
        }
        Assert.Equal(BoudhaSquare.Places.Where(p => p.Kind != PlaceKind.Bench && MathF.Sqrt(p.X * p.X + p.Z * p.Z) > KoraOut).Sum(p => p.Room), talk.Sum(t => t.People));
    }
}
