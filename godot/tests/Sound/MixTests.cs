using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Everest.Core.Sound;
using Xunit;

namespace Everest.Tests.Sound;

/// <summary>Where the tests' own files are: beside this one, and today's game's two folders up.</summary>
internal static class Here
{
    public static string Folder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    /// <summary>A file of today's game, from the repository's root.</summary>
    public static string Today(string relative) => Path.GetFullPath(Path.Combine(Folder(), "..", "..", "..", relative));
}

public class SeededRandomTests
{
    [Fact]
    public void DrawsTheSameWordsAsTodaysGame()
    {
        // Pinned in today's `src/simulation/seeded-random.test.ts`, and drawn there for 352.
        static uint[] Draw(SeededRandom random, int count) => Enumerable.Range(0, count).Select(_ => random.Word()).ToArray();

        Assert.Equal([11520u, 0u, 5927040u], Draw(SeededRandom.Restore(1, 2, 3, 4), 3));
        Assert.Equal([2442144158u, 3238099751u, 3819917871u, 2104621829u, 2021136066u], Draw(SeededRandom.FromSeed(1), 5));
        Assert.Equal([1436751614u, 742089593u, 1736781944u, 1312845263u, 2711517162u], Draw(SeededRandom.FromSeed(2026), 5));
        Assert.Equal([835879718u, 1921286648u, 2356205009u, 1885780724u, 980451116u], Draw(SeededRandom.FromSeed(4294967295), 5));
        Assert.Equal([770854960u, 3293620759u, 999734065u], Draw(SeededRandom.FromSeed(352), 3));
    }

    [Fact]
    public void GivesFractionsAndWholeNumbersInRange()
    {
        var random = SeededRandom.FromSeed(7);
        for (var draw = 0; draw < 1000; draw++)
        {
            Assert.InRange(random.Fraction(), 0, 0.9999999999);
            Assert.InRange(random.Between(2, 5), 2, 5);
        }
    }
}

public class TakesTests
{
    private static readonly string TodaysTakes = File.ReadAllText(Here.Today("src/sound/takes.ts"));

    /// <summary>A number as today's file writes it.</summary>
    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    internal static Dictionary<TakeKind, TakeSet> Reference()
    {
        var sets = new Dictionary<TakeKind, TakeSet>();
        var blocks = Regex.Matches(TodaysTakes, @"""?([a-z-]+)""?: \{\s*sprite: ""(\w+)"",\s*takes: \[(.*?)\],\s*\}", RegexOptions.Singleline);
        Assert.Equal(Enum.GetValues<TakeKind>().Length, blocks.Count);
        foreach (Match block in blocks)
        {
            var kind = Enum.GetValues<TakeKind>().Single(each => Takes.Name(each) == block.Groups[1].Value);
            var sprite = Enum.Parse<Sprite>(block.Groups[2].Value, ignoreCase: true);
            var takes = Regex.Matches(block.Groups[3].Value, @"\[([\d.]+), ([\d.]+)\]")
                .Select(take => new Take(Number(take.Groups[1].Value), Number(take.Groups[2].Value)))
                .ToList();
            sets.Add(kind, new TakeSet(sprite, takes));
        }
        return sets;
    }

    [Fact]
    public void EachFootingRetainsItsRecordedCutsAndOtherSoundsMatchTheReference()
    {
        foreach (var (kind, reference) in Reference())
        {
            var set = Takes.Of(kind);
            Assert.Equal(reference.Sprite, set.Sprite);
            if (set.Sprite == Sprite.Steps)
            {
                var extra = kind switch
                {
                    TakeKind.SnowCold => 28,
                    TakeKind.SnowSoft => 24,
                    TakeKind.Ice => 8,
                    _ => 0,
                };
                Assert.Equal(reference.Takes.Count + extra, set.Takes.Count);
                Assert.Equal(reference.Takes.Select(t => t.Length), set.Takes.Take(reference.Takes.Count).Select(t => t.Length));
            }
            else
            {
                Assert.Equal(reference.Takes, set.Takes);
            }
        }
    }

    [Fact]
    public void TheStepsTakesFollowOneAnotherWithinTheirSprite()
    {
        // The 150 ms gaps vary slightly at the four joins on MP3 frame boundaries.
        var takes = Enum.GetValues<TakeKind>().Select(Takes.Of).Where(set => set.Sprite == Sprite.Steps)
            .SelectMany(set => set.Takes).ToList();
        Assert.Equal(114, takes.Count);
        for (var index = 1; index < takes.Count; index++)
        {
            var gap = takes[index].Start - (takes[index - 1].Start + takes[index - 1].Length);
            Assert.InRange(gap, 0.13, 0.16);
        }
        var last = takes[^1];
        Assert.InRange(Seconds(File.ReadAllBytes(Here.Today("godot/sounds/steps.mp3"))) - (last.Start + last.Length), 0.1, 0.2);
    }

    /// <summary>How long an MP3 of MPEG-1 layer III frames plays: its frames, less the first, which
    /// only tells the encoder's delay, at 1152 samples each, less that delay of 1105 samples.</summary>
    private static double Seconds(byte[] mp3)
    {
        int[] kilobits = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320];
        int[] rates = [44100, 48000, 32000];
        var at = mp3[..3] is [(byte)'I', (byte)'D', (byte)'3']
            ? 10 + ((mp3[6] & 0x7f) << 21 | (mp3[7] & 0x7f) << 14 | (mp3[8] & 0x7f) << 7 | (mp3[9] & 0x7f))
            : 0;
        var frames = 0;
        var rate = 0;
        while (at + 4 <= mp3.Length && mp3[at] == 0xff && (mp3[at + 1] & 0xfe) == 0xfa)
        {
            rate = rates[(mp3[at + 2] >> 2) & 3];
            at += 144000 * kilobits[mp3[at + 2] >> 4] / rate + ((mp3[at + 2] >> 1) & 1);
            frames++;
        }
        Assert.Equal(mp3.Length, at);
        return ((frames - 1) * 1152.0 - 1105) / rate;
    }

    [Fact]
    public void EveryLoopIsWhereTodaysGameHasItInItsSprite()
    {
        var loops = Regex.Matches(TodaysTakes, @"(\w+): \{ sprite: ""(\w+)"", from: ([\d.]+), length: ([\d.]+) \}");
        Assert.Equal(Enum.GetValues<LoopKind>().Length, loops.Count);
        foreach (Match loop in loops)
        {
            var kind = Enum.GetValues<LoopKind>().Single(each => Takes.Name(each) == loop.Groups[1].Value);
            Assert.Equal(
                new LoopStretch(Enum.Parse<Sprite>(loop.Groups[2].Value, ignoreCase: true), Number(loop.Groups[3].Value), Number(loop.Groups[4].Value)),
                Takes.Of(kind));
        }
    }

    [Fact]
    public void TheSpritesMatchTheCreditedFieldAndFoleyRecordings()
    {
        foreach (var sprite in Enum.GetValues<Sprite>())
        {
            var name = $"{Takes.Name(sprite)}.mp3";
            var actual = File.ReadAllBytes(Here.Today($"godot/sounds/{name}"));
            if (sprite == Sprite.Steps)
            {
                // Pin the recording-only edit documented in sounds/CREDITS.md.
                Assert.Equal("3cb7df5353519e602fac07354e6ab5fa252127b73453642c87de3f4590bf6aa7",
                    Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(actual)));
            }
            else
            {
                Assert.Equal(File.ReadAllBytes(Here.Today($"public/sounds/{name}")), actual);
            }
        }
    }
}

/// <summary>
/// The same climb heard in both games (#404): a scripted climb (steps of every kind, near and far,
/// breaths, picks, rope work, hazards, the air from a calm night to a gale in a tent), told to
/// <see cref="ClimbSounds"/> with today's seed, plays the same events with a wider choice of steps.
/// `golden-plays.json` was recorded from today's `src/sound` with a fake audio context.
/// </summary>
public class GoldenPlaysTests
{
    /// <summary>A sound out that writes down what it's told, as the golden file has it.</summary>
    private sealed class Recorder : ISoundOut
    {
        public List<object?[]> Calls { get; } = [];
        private int _loops;

        public bool On => true;

        public bool Ready(Sprite sprite) => true;

        public void Play(TakePlay play) => Calls.Add(["play", Takes.Name(play.Sprite), play.Start, play.Length, play.Rate, play.Gain, play.Cutoff, play.Pan, play.Echo, play.After]);

        public int Loop(LoopStretch stretch, bool wide, double offset)
        {
            Calls.Add(["loop", Takes.Name(stretch.Sprite), stretch.From, stretch.Length, wide, offset]);
            return _loops++;
        }

        public void Set(int loop, double gain, double cutoff, double pan, double smoothing) =>
            Calls.Add(["set", (double)loop, gain, cutoff, pan, smoothing]);
    }

    /// <summary>The scripted climb, as `golden-plays.json` was recorded from: whole and rational
    /// numbers only, so both games read the same.</summary>
    internal static void Climb(ISceneListener sounds, int frames = 1200)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            var share = (double)frame / frames;
            if (frame % 9 == 0)
            {
                var own = frame % 18 == 0;
                sounds.Stepped(new StepHeard(
                    (Footing)(frame / 9 % 5),
                    frame % 11 / 10.0 * 0.25,
                    frame % 13 / 12.0,
                    (frame % 7 + 1) / 7.0,
                    own,
                    own ? 1.6 : 2 + frame * 7 % 45,
                    own ? (frame % 36 == 0 ? -0.06 : 0.06) : frame * 7 % 21 / 10.0 - 1));
            }
            if (frame % 97 == 0)
            {
                sounds.Breathed(new BreathHeard(frame / 97 % 2 == 1, frame % 10 / 9.0, frame > 800));
            }
            if (frame % 131 == 0)
            {
                sounds.Struck(new StrikeHeard((StrikeKind)(frame / 131 % 3), frame % 262 == 0, 0.8 + frame % 60, (frame % 9 - 4) / 4.0));
            }
            if (frame % 53 == 0)
            {
                sounds.Roped(new RopeHeard((RopeKind)(frame / 53 % 6), frame % 106 == 0, 0.7 + frame % 23, (frame % 5 - 2) / 2.0));
            }
            if (frame % 307 == 0)
            {
                sounds.Hazard(new HazardHeard((HazardKind)(frame / 307 % 4), (HazardPhase)(frame / 307 % 2), false, 5 + frame * 13 % 700, (frame % 7 - 3) / 3.0));
            }
            var tent = frame % 300 < 150;
            sounds.Heard(1.0 / 30, new AirHeard(
                Math.Min(0.05 + share * 0.9, 1),
                frame % 500 > 470 ? (frame % 500 - 470) / 30.0 : 0,
                frame > 950 ? Math.Min((frame - 950) / 60.0, 1) : 0,
                frame > 1000 && frame < 1150,
                tent ? new TentHeard(0.5 + frame % 150 / 150.0 * 14, (frame % 40 - 20) / 20.0) : null,
                share,
                frame > 1120));
        }
    }

    [Fact]
    public void PlaysTheSameFootingsAndMixAsTheReferenceForTheSameClimbAndSeed()
    {
        using var golden = JsonDocument.Parse(File.ReadAllText(Path.Combine(Here.Folder(), "golden-plays.json")));
        var recorder = new Recorder();
        Climb(new ClimbSounds(recorder, golden.RootElement.GetProperty("seed").GetInt64()));

        var footsteps = TakesTests.Reference().Where(pair => pair.Value.Sprite == Sprite.Steps)
            .SelectMany(pair => pair.Value.Takes.Select(take => (take, pair.Key)))
            .ToDictionary(item => item.take, item => item.Key);
        var expected = golden.RootElement.GetProperty("calls").EnumerateArray().ToList();
        Assert.Equal(expected.Count, recorder.Calls.Count);
        for (var index = 0; index < expected.Count; index++)
        {
            var want = expected[index].EnumerateArray().ToList();
            var got = recorder.Calls[index];
            Assert.True(want.Count == got.Length, $"call {index}: {Show(got)}");
            var step = got is ["play", "steps", double, double, ..];
            if (step)
            {
                // A larger pool changes the random take. It must still match the exact footing.
                var kind = footsteps[new Take(want[2].GetDouble(), want[3].GetDouble())];
                Assert.Contains(new Take((double)got[2]!, (double)got[3]!), Takes.Of(kind).Takes);
            }
            for (var field = 0; field < want.Count; field++)
            {
                if (step && field is 2 or 3) continue;
                var same = (want[field].ValueKind, got[field]) switch
                {
                    (JsonValueKind.String, string text) => want[field].GetString() == text,
                    (JsonValueKind.True, bool flag) => flag,
                    (JsonValueKind.False, bool flag) => !flag,
                    (JsonValueKind.Null, null) => true,
                    (JsonValueKind.Number, double number) => Close(want[field].GetDouble(), number),
                    _ => false,
                };
                Assert.True(same, $"call {index}, field {field}: today's {want[field]}, here {Show(got)}");
            }
        }
    }

    /// <summary>Equal to the twelve figures the golden file keeps.</summary>
    private static bool Close(double want, double got) => Math.Abs(want - got) <= 1e-11 + 1e-10 * Math.Abs(want);

    private static string Show(object?[] call) => string.Join(", ", call.Select(field => field?.ToString() ?? "null"));
}

public class EchoTests
{
    private const int Rate = 48000;
    private static readonly Echo Valley = new(Rate);

    private static double Energy(float[] channel, double from, double to)
    {
        var sum = 0.0;
        for (var index = (int)Math.Round(from * Rate); index < (int)Math.Round(to * Rate); index++)
        {
            sum += (double)channel[index] * channel[index];
        }
        return sum;
    }

    private static double Brightness(float[] channel, double from, double to)
    {
        var change = 0.0;
        for (var index = (int)Math.Round(from * Rate) + 1; index < (int)Math.Round(to * Rate); index++)
        {
            var step = (double)channel[index] - channel[index - 1];
            change += step * step;
        }
        return change / Math.Max(Energy(channel, from, to), 1e-12);
    }

    [Fact]
    public void AnswersAfterTheNearestWallIsReachedNotAtOnce()
    {
        Assert.Equal(0, Energy(Valley.Left, 0, 0.02) + Energy(Valley.Right, 0, 0.02));
        Assert.True(Energy(Valley.Left, 0.02, 0.2) + Energy(Valley.Right, 0.02, 0.2) > 0.1);
    }

    [Fact]
    public void DiesAwayOverASecondAndAHalfDullerAsItGoes()
    {
        Assert.True(Energy(Valley.Left, 1.5, 2) < Energy(Valley.Left, 0.05, 0.55) / 100);
        Assert.True(Brightness(Valley.Left, 1, 1.5) < Brightness(Valley.Left, 0.05, 0.3) / 3);
    }

    [Fact]
    public void ComesBackDifferentlyToEachEarAndAsLoudAllToldAsTheSound()
    {
        Assert.Equal(1, Energy(Valley.Left, 0, 2) + Energy(Valley.Right, 0, 2), 6);
        var same = 0.0;
        for (var index = 0; index < Valley.Left.Length; index++)
        {
            same += (double)Valley.Left[index] * Valley.Right[index];
        }
        Assert.True(Math.Abs(same) < 0.2);
    }

    [Fact]
    public void IsTheSameEchoAsTodaysGames()
    {
        // Sampled from today's `Echo` (src/sound/echo.ts) at both rates.
        int[] picks = [1680, 1681, 1700, 1960, 2000, 2500, 3600, 4000, 10000, 50000];
        var today = new Dictionary<int, (float[] Left, float[] Right, int First)>
        {
            [44100] = (
                [0.00027300845249556005f, -0.0005392343155108392f, -0.0004297441046219319f, -0.0021217833273112774f, -0.0030513936653733253f, 0.0024024671874940395f, -0.006735232193022966f, 0.009708826430141926f, 0.004497974645346403f, 0.000023726852305117063f],
                [0.0007691385108046234f, 0.0004982311511412263f, -0.0014470251044258475f, 0.001399629982188344f, -0.0018879420822486281f, 0.0005843377439305186f, 0.004028885159641504f, 0.018771570175886154f, -0.0019180659437552094f, 0.000018640001144376583f],
                1544),
            [48000] = (
                [0f, 0.0000036615433600672986f, -0.00006795975787099451f, 0.0015683752717450261f, -0.0015514336992055178f, 0.002455200534313917f, -0.004296775907278061f, 0.013246132992208004f, -0.0010131719755008817f, 0.00005437610161607154f],
                [0f, -0.000004286534931452479f, -0.00005719746332033537f, 0.0015087199863046408f, 0.0011273152194917202f, -0.002049194648861885f, 0.004704877268522978f, 0.0064956434071063995f, -0.0040894015692174435f, 0.000010377960279583931f],
                1681),
        };
        foreach (var (rate, (left, right, first)) in today)
        {
            var echo = new Echo(rate);
            Assert.Equal(2 * rate, echo.Left.Length);
            Assert.Equal(first, Array.FindIndex(echo.Left, sample => sample != 0));
            Assert.Equal(first, Array.FindIndex(echo.Right, sample => sample != 0));
            for (var pick = 0; pick < picks.Length; pick++)
            {
                Assert.Equal(left[pick], echo.Left[picks[pick]], 1e-9f + 1e-5f * Math.Abs(left[pick]));
                Assert.Equal(right[pick], echo.Right[picks[pick]], 1e-9f + 1e-5f * Math.Abs(right[pick]));
            }
        }
    }
}

public class LowpassTests
{
    /// <summary>How loud a sine of <paramref name="frequency"/> comes out of a low-pass at
    /// <paramref name="cutoff"/>, once it has settled, as a share of how loud it went in.</summary>
    private static double Through(double cutoff, double frequency, int rate = 48000)
    {
        var filter = new Lowpass();
        filter.Tune(cutoff, rate);
        var loudest = 0.0;
        for (var index = 0; index < rate; index++)
        {
            var output = filter.Next((float)Math.Sin(2 * Math.PI * frequency * index / rate));
            if (index > rate / 2)
            {
                loudest = Math.Max(loudest, Math.Abs(output));
            }
        }
        return loudest;
    }

    [Fact]
    public void LetsTheLowNotesThroughPeaksADecibelAtItsPitchAndTakesTheHighOnesOff()
    {
        Assert.Equal(1, Through(2000, 100), 2);
        // Web Audio's default Q for a low-pass is a resonance of 1 dB, at the cutoff.
        Assert.Equal(Math.Pow(10, 1.0 / 20), Through(2000, 2000), 2);
        Assert.True(Through(2000, 8000) < 0.08);
    }

    [Fact]
    public void LetsEverythingThroughAtTheTopAndNothingAtTheBottom()
    {
        Assert.Equal(1, Through(24000, 15000), 4);
        Assert.Equal(0, Through(0, 100), 6);
    }
}

public class ConvolverTests
{
    /// <summary>A sound's echo worked out the long way: every sample times every one of the
    /// impulse's.</summary>
    private static double[] Direct(float[] input, float[] impulse)
    {
        var output = new double[input.Length];
        for (var at = 0; at < input.Length; at++)
        {
            for (var tap = 0; tap < impulse.Length && tap <= at; tap++)
            {
                output[at] += (double)input[at - tap] * impulse[tap];
            }
        }
        return output;
    }

    [Theory]
    [InlineData(128, 64)]
    [InlineData(512, 128)]
    [InlineData(512, 500)]
    public void GivesTheEchoWorkedOutTheLongWayWhateverIsAskedForAtATime(int block, int asked)
    {
        var random = new Random(404);
        var length = block * 7 + 37;
        var left = new float[length];
        var right = new float[length];
        for (var index = block; index < length; index++)
        {
            left[index] = (float)(random.NextDouble() - 0.5) * MathF.Exp(-index / 900f);
            right[index] = (float)(random.NextDouble() - 0.5) * MathF.Exp(-index / 700f);
        }
        // Silences between the sounds, as the game's sends have.
        var input = new float[block * 20];
        for (var index = 0; index < input.Length; index++)
        {
            input[index] = index % (block * 6) < block * 2 ? (float)(random.NextDouble() - 0.5) : 0;
        }

        var convolver = new Convolver(left, right, block);
        var outLeft = new float[input.Length];
        var outRight = new float[input.Length];
        for (var at = 0; at < input.Length; at += asked)
        {
            var count = Math.Min(asked, input.Length - at);
            convolver.Process(input.AsSpan(at, count), outLeft.AsSpan(at, count), outRight.AsSpan(at, count), 0.6f);
        }

        var wantLeft = Direct(input, left);
        var wantRight = Direct(input, right);
        for (var index = 0; index < input.Length; index++)
        {
            Assert.Equal(0.6 * wantLeft[index], outLeft[index], 1e-4);
            Assert.Equal(0.6 * wantRight[index], outRight[index], 1e-4);
        }
    }

    [Fact]
    public void RefusesAnImpulseThatIsntSilentForItsFirstBlock()
    {
        var impulse = new float[1024];
        impulse[100] = 1;
        Assert.Throws<ArgumentException>(() => new Convolver(impulse, impulse, 512));
    }
}

public class CompressorTests
{
    private const int Rate = 48000;

    /// <summary>How loud a steady sine of <paramref name="peak"/> comes out once the limiter has
    /// settled on it, as its peak.</summary>
    private static double Settled(double peak)
    {
        var limit = new Compressor(Rate, threshold: -10, knee: 8, ratio: 12, attack: 0.003f, release: 0.25f);
        var left = new float[Rate];
        var right = new float[Rate];
        for (var index = 0; index < Rate; index++)
        {
            left[index] = right[index] = (float)(peak * Math.Sin(2 * Math.PI * 440 * index / Rate));
        }
        limit.Process(left, right);
        return left.Skip(Rate / 2).Max(sample => Math.Abs(sample));
    }

    [Fact]
    public void RaisesQuietSoundsByItsMakeUpGainAsChromiumsDoes()
    {
        // Chromium's compressor makes up what its curve takes off a full-scale sound: about 3.8 dB
        // with today's settings, as its `reduction` reads (`scripts`' render of today's mix, #374).
        var limit = new Compressor(Rate, threshold: -10, knee: 8, ratio: 12, attack: 0.003f, release: 0.25f);
        Assert.InRange(20 * Math.Log10(limit.MakeupGain), 3.5, 4.2);
        Assert.Equal(0.01 * limit.MakeupGain, Settled(0.01), 3);
    }

    [Fact]
    public void HoldsLoudSoundsUnderFullScale()
    {
        Assert.True(Settled(0.5) < 0.95);
        Assert.True(Settled(2) < 1.05);
        Assert.True(Settled(2) > Settled(0.5));
    }
}

public class MixerTests
{
    private const int Rate = 48000;

    /// <summary>A mixer with every sprite a steady one, so what comes out shows how it was played.</summary>
    private static Mixer Steady(float level = 0.1f)
    {
        var mixer = new Mixer(Rate);
        foreach (var sprite in Enum.GetValues<Sprite>())
        {
            mixer.Add(sprite, Enumerable.Repeat(level, Rate * 120).ToArray());
        }
        return mixer;
    }

    private static (float[] Left, float[] Right) Render(Mixer mixer, int samples)
    {
        var left = new float[samples];
        var right = new float[samples];
        mixer.Render(left, right);
        return (left, right);
    }

    [Fact]
    public void PlaysATakeAtItsLevelToItsSideForItsLengthAfterItsWait()
    {
        var mixer = Steady();
        mixer.Play(new TakePlay(Sprite.Steps, 1, 0.5, 1, 0.5, null, 0, 0, 0.25));

        var (left, right) = Render(mixer, Rate);
        var makeup = new Compressor(Rate, -10, 8, 12, 0.003f, 0.25f).MakeupGain;

        Assert.Equal(0, left[(int)(0.24 * Rate)]);
        // In the middle, equal power: 0.71 of it each side, as Web Audio's panner puts it.
        Assert.Equal(0.1 * 0.5 * Math.Sqrt(0.5) * makeup, left[(int)(0.5 * Rate)], 3);
        Assert.Equal(left[(int)(0.5 * Rate)], right[(int)(0.5 * Rate)], 6);
        Assert.Equal(0, left[(int)(0.76 * Rate)], 4);
    }

    [Fact]
    public void PutsATakeToTheSideItsPannedTo()
    {
        var mixer = Steady();
        mixer.Play(new TakePlay(Sprite.Gear, 0, 1, 1, 1, null, 1, 0, 0));

        var (left, right) = Render(mixer, 24064);

        Assert.Equal(0, left[Rate / 4], 6);
        Assert.True(right[Rate / 4] > 0.1);
    }

    [Fact]
    public void SendsATakeIntoTheEchoWhichComesBackAfterTheNearestWall()
    {
        var mixer = new Mixer(Rate);
        var click = new float[Rate];
        click[0] = 1;
        mixer.Add(Sprite.Gear, click);
        mixer.Play(new TakePlay(Sprite.Gear, 0, 0.5, 1, 1, null, 0, 0.5, 0));

        var (left, right) = Render(mixer, 24064);

        // Everything comes out 6 ms late, as through Chromium's limiter, which looks that far ahead:
        // the click, then nothing until the nearest wall's echo, 35 ms after it.
        var late = (int)(0.006 * Rate);
        Assert.True(left[late] > 0.1);
        Assert.All(left.Skip(late + 1).Take((int)(0.034 * Rate)), sample => Assert.True(Math.Abs(sample) < 1e-6));
        var echoed = left.Skip(late + (int)(0.035 * Rate)).Sum(sample => Math.Abs(sample)) + right.Skip(late + (int)(0.035 * Rate)).Sum(sample => Math.Abs(sample));
        Assert.True(echoed > 0.05);
    }

    [Fact]
    public void GlidesALoopToTheLevelItsSetToAndPlaysItRoundWithoutAGap()
    {
        var mixer = new Mixer(Rate);
        var air = new float[Rate * 70];
        for (var index = 0; index < air.Length; index++)
        {
            air[index] = (float)Math.Sin(2 * Math.PI * index / 480.0) * 0.2f;
        }
        mixer.Add(Sprite.Air, air);
        var loop = mixer.Loop(Takes.Of(LoopKind.Whistle), false, 0.99);
        mixer.Set(loop, 1, 20000, 0, 0.05);

        var (left, _) = Render(mixer, Rate * 2);

        // Silent at first, then up to its level within a few time constants, and on round its
        // stretch (17.5 s, started near its end) with no silence.
        Assert.True(Math.Abs(left[0]) < 1e-3);
        var late = left.Skip(Rate / 2).ToArray();
        Assert.True(late.Max() > 0.1);
        for (var at = 0; at + 480 < late.Length; at += 480)
        {
            Assert.True(late.Skip(at).Take(480).Max() > 0.05);
        }
    }

    [Fact]
    public void StartsATakeBetweenSamplesWhereItsToldAsChromiumDoes()
    {
        var mixer = new Mixer(Rate) { Limited = false };
        mixer.Add(Sprite.Steps, Enumerable.Range(0, Rate).Select(index => index / 1000f).ToArray());
        mixer.Play(new TakePlay(Sprite.Steps, 10.5 / Rate, 99.75 / Rate, 1, 1, null, -1, 0, 0));

        var (left, right) = Render(mixer, 256);

        // Halfway between the 11th and 12th samples, all to the left, up to its end: 100 samples.
        Assert.Equal(0.0105, left[0], 6);
        Assert.Equal(0.0115, left[1], 6);
        Assert.Equal(0.1095, left[99], 6);
        Assert.Equal(0, left[100]);
        Assert.All(right, sample => Assert.Equal(0, sample, 6));
    }

    [Fact]
    public void LetsAMuffledTakeRingOnAfterItsLastSampleThenLetsItGo()
    {
        var mixer = new Mixer(Rate) { Limited = false };
        mixer.Add(Sprite.Breath, Enumerable.Repeat(0.5f, Rate).ToArray());
        mixer.Play(new TakePlay(Sprite.Breath, 0, 480.0 / Rate, 1, 1, 500, -1, 0, 0));

        var (left, _) = Render(mixer, 4096);

        // Web Audio's filter goes on after the sound that went in has stopped, dying away.
        Assert.True(Math.Abs(left[481]) > 0.01);
        Assert.True(left.Skip(2048).All(sample => Math.Abs(sample) < 1e-6));
        Render(mixer, 8192);
        Assert.Equal(0, mixer.Sounding);
    }

    [Fact]
    public void PlaysNothingOfASpriteNotYetGivenIt()
    {
        var mixer = new Mixer(Rate);
        Assert.False(mixer.Ready(Sprite.Camp));
        mixer.Play(new TakePlay(Sprite.Camp, 0, 1, 1, 1, null, 0, 0, 0));

        var (left, right) = Render(mixer, 1024);

        Assert.All(left.Concat(right), sample => Assert.Equal(0, sample));
        Assert.Equal(0, mixer.Sounding);
    }

    [Fact]
    public void RendersOnlyWholeBlocks()
    {
        Assert.Throws<ArgumentException>(() => new Mixer(Rate).Render(new float[100], new float[100]));
    }
}
