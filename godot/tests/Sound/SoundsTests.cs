using Everest.Core.Sound;
using Xunit;

namespace Everest.Tests.Sound;

/// <summary>The sounds' own tests, as today's game has them (`src/sound/*.test.ts`), ported with
/// them (#404).</summary>
public class EarshotTests
{
    private static readonly Earshot Steps = new(40, 2, 12);

    [Fact]
    public void HearsThePlayersOwnAtTheirEarsBrightWithHardlyAnyEcho()
    {
        Assert.Equal(new Reached(1, 18000, -0.2, 0.04), Steps.Reach(new Heard(true, 1.6, -0.2)));
    }

    [Fact]
    public void HearsOneFartherOffQuieterDullerAndMoreInTheEchoAndNonePastEarshot()
    {
        var near = Steps.Reach(new Heard(false, 3, 0.6))!.Value;
        var far = Steps.Reach(new Heard(false, 25, 1.4))!.Value;

        Assert.True(far.Gain < near.Gain / 3);
        Assert.True(far.Cutoff < near.Cutoff / 4);
        Assert.True(far.Echo > near.Echo * 2);
        Assert.Equal(1, far.Pan);
        Assert.Null(Steps.Reach(new Heard(false, 41, 0)));
    }

    [Fact]
    public void CarriesASeracsFallFromAKilometreOffAsALowRumble()
    {
        var fall = new Earshot(6000, 60, 250).Reach(new Heard(false, 1000, 0))!.Value;

        Assert.True(fall.Cutoff < 1000);
        Assert.True(fall.Gain > 0.04);
    }
}

public class FootstepsTests
{
    /// <summary>The player's own boot come down on the hard trail in the cold of the night, in full
    /// stride.</summary>
    private static StepHeard Step(Footing footing = Footing.Snow, double sink = 0.01, double softness = 0, bool own = true, double distance = 1.6, double pan = -0.06, double pace = 1) =>
        new(footing, sink, softness, pace, own, distance, pan);

    /// <summary>The recordings played for <paramref name="count"/> steps alike, each with how many
    /// times it was.</summary>
    private static Dictionary<TakeKind, int> Played(StepHeard heard, int count = 200)
    {
        var player = new FakePlayer();
        var footsteps = new Footsteps(player, SeededRandom.FromSeed(3));
        for (var made = 0; made < count; made++)
        {
            Assert.True(footsteps.Play(heard));
        }
        return player.Kinds.GroupBy(kind => kind).ToDictionary(group => group.Key, group => group.Count());
    }

    [Fact]
    public void PlaysThePlayersOwnStepsUnderThemClearWhereThePicturePutsEachBoot()
    {
        var mix = Footsteps.Mix(Step())!;

        Assert.True(mix.Cutoff > 15000);
        Assert.Equal(-0.06, mix.Pan);
        Assert.True(mix.Gain > 0.3);
    }

    [Fact]
    public void PlaysAnotherClimbersQuieterAndDullerTheFartherOffAndNonePast40Metres()
    {
        var near = Footsteps.Mix(Step(own: false, distance: 3, pan: 0.6))!;
        var far = Footsteps.Mix(Step(own: false, distance: 25, pan: 0.6))!;

        Assert.True(far.Gain < near.Gain / 3);
        Assert.True(far.Cutoff < near.Cutoff / 4);
        Assert.Equal(0.6, near.Pan);
        Assert.Null(Footsteps.Mix(Step(own: false, distance: 45)));
    }

    [Fact]
    public void PlaysOneRecordingAStepNeverTwoAtOnce()
    {
        var player = new FakePlayer();
        var footsteps = new Footsteps(player, SeededRandom.FromSeed(3));

        foreach (var softness in new[] { 0, 0.3, 0.5, 0.8, 1 })
        {
            footsteps.Play(Step(softness: softness));
        }
        foreach (var footing in new[] { Footing.Ice, Footing.Rock, Footing.Rung, Footing.Face })
        {
            footsteps.Play(Step(footing));
        }

        Assert.Equal(9, player.Kinds.Count);
        Assert.Equal([TakeKind.Ice, TakeKind.Rock, TakeKind.Rung, TakeKind.Face], player.Kinds.Skip(5));
    }

    [Fact]
    public void CrunchesInTheColdAndGoesSoftInMoreOfTheStepsTheMoreTheSunSoftensTheSnow()
    {
        var night = Played(Step(softness: 0));
        var morning = Played(Step(softness: 0.3));
        var noon = Played(Step(softness: 1));

        Assert.Equal([TakeKind.SnowCold], night.Keys);
        Assert.Equal([TakeKind.SnowSoft], noon.Keys);
        Assert.True(morning.GetValueOrDefault(TakeKind.SnowSoft) > 30);
        Assert.True(morning.GetValueOrDefault(TakeKind.SnowSoft) < morning.GetValueOrDefault(TakeKind.SnowCold));
    }

    [Fact]
    public void PlaysABootSunkDeepInTheSnowLouderNotLower()
    {
        var deep = Footsteps.Mix(Step(sink: 0.2))!;
        var trail = Footsteps.Mix(Step(sink: 0.01))!;

        Assert.True(deep.Gain > trail.Gain * 1.3);
        var player = new FakePlayer();
        new Footsteps(player, SeededRandom.FromSeed(3)).Play(Step(sink: 0.2));
        Assert.True(player.Of(TakeKind.SnowCold)[0].Rate > 0.96);
    }

    [Fact]
    public void PlaysAShuffleQuieterThanAStride()
    {
        Assert.True(Footsteps.Mix(Step(pace: 0.1))!.Gain < Footsteps.Mix(Step(pace: 1))!.Gain * 0.7);
    }

    [Fact]
    public void PlaysEachStepALittleLouderOrQuieterAndFasterOrSlowerThanTheLast()
    {
        var player = new FakePlayer();
        var footsteps = new Footsteps(player, SeededRandom.FromSeed(3));

        for (var count = 0; count < 20; count++)
        {
            footsteps.Play(Step(Footing.Ice));
        }

        var gains = player.Of(TakeKind.Ice).Select(mix => mix.Gain).ToList();
        var rates = player.Of(TakeKind.Ice).Select(mix => mix.Rate).ToList();
        Assert.True(gains.Max() / gains.Min() > 1.2);
        Assert.True(rates.Max() <= 1.03);
        Assert.True(rates.Min() >= 0.97);
        Assert.True(rates.Max() - rates.Min() > 0.03);
    }

    [Fact]
    public void PlaysNothingWithSoundOff()
    {
        Assert.False(new Footsteps(new FakePlayer(false), SeededRandom.FromSeed(3)).Play(Step()));
    }
}

public class BreathSoundTests
{
    private static (BreathSound Sound, FakePlayer Player) Breath()
    {
        var player = new FakePlayer();
        return (new BreathSound(player, SeededRandom.FromSeed(4)), player);
    }

    [Fact]
    public void BreathesInAndOutBetweenTheirEars()
    {
        var (sound, player) = Breath();

        sound.Breathe(new BreathHeard(false, 0.2, false));
        sound.Breathe(new BreathHeard(true, 0.2, false));

        Assert.Equal([TakeKind.BreathIn, TakeKind.BreathOut], player.Kinds);
        Assert.Equal([0.0, 0.0], player.Plays.Select(play => play.Mix.Pan));
    }

    [Fact]
    public void IsQuietAtRestAndLoudGasping()
    {
        var (sound, player) = Breath();

        sound.Breathe(new BreathHeard(true, 0, false));
        sound.Breathe(new BreathHeard(true, 1, false));

        var outs = player.Of(TakeKind.BreathOut);
        Assert.True(outs[0].Gain < 0.1);
        Assert.True(outs[1].Gain > outs[0].Gain * 4);
    }

    [Fact]
    public void IsMuffledThroughAnOxygenMask()
    {
        var (sound, player) = Breath();

        sound.Breathe(new BreathHeard(true, 0.5, false));
        sound.Breathe(new BreathHeard(true, 0.5, true));

        var outs = player.Of(TakeKind.BreathOut);
        Assert.True(outs[1].Cutoff < outs[0].Cutoff / 3);
    }
}

public class WindSoundTests
{
    /// <summary>A clear, still night outside.</summary>
    private static AirHeard Air(double wind = 0.12, double blowing = 0, double inside = 0) =>
        new(wind, blowing, inside, false, null, 0, false);

    private static (WindSound Sound, FakePlayer Player) Wind()
    {
        var player = new FakePlayer();
        return (new WindSound(player, SeededRandom.FromSeed(11)), player);
    }

    [Fact]
    public void BreathesOverTheGlacierOnAClearNightAllRoundAndNothingOfAStorm()
    {
        var (sound, player) = Wind();

        sound.Blow(0.016, Air());

        var bed = player.Loops[LoopKind.Wind];
        Assert.InRange(bed.Gain, 0.05, 0.15);
        Assert.True(player.Wide[LoopKind.Wind]);
        Assert.False(player.Loops.ContainsKey(LoopKind.Storm));
        Assert.False(player.Loops.ContainsKey(LoopKind.Whistle));
    }

    [Fact]
    public void RoarsInAGaleAStormsWindAndTheRidgesWhistleOverItAndHissesHigher()
    {
        var (sound, player) = Wind();

        sound.Blow(0.016, Air());
        var calm = player.Loops[LoopKind.Wind].Cutoff;
        sound.Blow(0.016, Air(0.85));

        Assert.True(player.Loops[LoopKind.Wind].Gain > 0.45);
        Assert.True(player.Loops[LoopKind.Storm].Gain > 0.5);
        Assert.True(player.Loops[LoopKind.Whistle].Gain > 0.1);
        Assert.True(player.Loops[LoopKind.Wind].Cutoff > calm * 3);
    }

    [Fact]
    public void IsMuffledByATentsWallsSatInIt()
    {
        var (sound, player) = Wind();

        sound.Blow(0.016, Air(0.85));
        var outside = player.Loops[LoopKind.Storm].Gain;
        sound.Blow(0.016, Air(0.85, inside: 1));

        Assert.True(player.Loops[LoopKind.Storm].Gain < outside * 0.5);
        Assert.True(player.Loops[LoopKind.Storm].Cutoff < 1500);
    }

    [Fact]
    public void IsHeardGustingInAWindAndNeverInACalm()
    {
        var calm = Wind();
        var gale = Wind();

        for (var frame = 0; frame < 60 * 60; frame++)
        {
            calm.Sound.Blow(1.0 / 60, Air());
            gale.Sound.Blow(1.0 / 60, Air(0.78));
        }

        Assert.Empty(calm.Player.Of(TakeKind.Gust));
        Assert.InRange(gale.Player.Of(TakeKind.Gust).Count, 1, 5);
    }

    [Fact]
    public void IsHeardComingOnceAsAGustOnItsWayToJoltTheClimbersRises()
    {
        var (sound, player) = Wind();

        foreach (var blowing in new[] { 0, 0.1, 0.2, 0.5, 0.9, 0.6, 0.3 })
        {
            sound.Blow(0.016, Air(blowing: blowing));
        }

        Assert.Single(player.Of(TakeKind.Gust));
        Assert.True(player.Of(TakeKind.Gust)[0].Gain > 0.6);
    }
}

public class GlacierSoundsTests
{
    private static AirHeard Air(double warmth) => new(0.2, 0, 0, false, null, warmth, false);

    private static (GlacierSounds Sounds, FakePlayer Player) Glacier(long seed = 2)
    {
        var player = new FakePlayer();
        return (new GlacierSounds(player, SeededRandom.FromSeed(seed)), player);
    }

    /// <summary>An hour of the glacier at <paramref name="warmth"/>, a frame at a time.</summary>
    private static void Hour(GlacierSounds sounds, double warmth)
    {
        for (var frame = 0; frame < 60 * 60 * 20; frame++)
        {
            sounds.Listen(1.0 / 20, Air(warmth));
        }
    }

    [Fact]
    public void IsHeardMovingNowAndThenInTheColdOfTheNightAndFarMoreAsTheDayWarmsIt()
    {
        var night = Glacier();
        var noon = Glacier();

        Hour(night.Sounds, 0);
        Hour(noon.Sounds, 1);

        static int Near(FakePlayer player) =>
            player.Kinds.Count(kind => kind is TakeKind.Creak or TakeKind.Crack or TakeKind.Groan);
        Assert.InRange(Near(night.Player), 11, 44);
        Assert.True(Near(noon.Player) > Near(night.Player) * 3);
    }

    [Fact]
    public void HearsASeracComeDownFarOffNowAndThenByDayAsADullRumble()
    {
        var (sounds, player) = Glacier(9);

        Hour(sounds, 1);

        var falls = player.Plays.Where(play => play.Kind is TakeKind.Collapse or TakeKind.Avalanche or TakeKind.Slough).ToList();
        Assert.InRange(falls.Count, 4, 29);
        foreach (var (_, mix) in falls)
        {
            Assert.True(mix.Cutoff < 5000);
            Assert.True(mix.Gain < 0.15);
            Assert.True(mix.Echo > 0.3);
        }
    }

    [Fact]
    public void CracksAndGroansOverASeracThatBeginsToGoAndItComesDown()
    {
        var (sounds, player) = Glacier();

        Assert.True(sounds.Hazard(new HazardHeard(HazardKind.Serac, HazardPhase.Warning, false, 20, 0.5)));
        Assert.Equal([TakeKind.Crack, TakeKind.Groan], player.Kinds);
        Assert.True(player.Of(TakeKind.Groan)[0].After > 0);
        Assert.True(player.Of(TakeKind.Crack)[0].Gain > 0.4);

        sounds.Hazard(new HazardHeard(HazardKind.Serac, HazardPhase.Falling, false, 20, 0.5));
        Assert.Contains(TakeKind.Collapse, player.Kinds);
    }

    [Fact]
    public void HearsAnAvalanchesSlabBreakOffHighAboveAndItsRoarAndASnowBridgeGo()
    {
        var (sounds, player) = Glacier();

        sounds.Hazard(new HazardHeard(HazardKind.Avalanche, HazardPhase.Warning, false, 300, -0.6));
        sounds.Hazard(new HazardHeard(HazardKind.Avalanche, HazardPhase.Falling, false, 250, -0.6));
        sounds.Hazard(new HazardHeard(HazardKind.Crevasse, HazardPhase.Falling, false, 5, 0));

        Assert.Equal([TakeKind.Crack, TakeKind.Avalanche, TakeKind.Slough], player.Kinds);
    }

    [Fact]
    public void IsMuffledSatInATent()
    {
        var outside = Glacier();
        var inside = Glacier();

        outside.Sounds.Hazard(new HazardHeard(HazardKind.Serac, HazardPhase.Falling, false, 50, 0), 0);
        inside.Sounds.Hazard(new HazardHeard(HazardKind.Serac, HazardPhase.Falling, false, 50, 0), 1);

        var outer = outside.Player.Of(TakeKind.Collapse)[0];
        var inner = inside.Player.Of(TakeKind.Collapse)[0];
        Assert.True(inner.Cutoff < outer.Cutoff * 0.5);
        Assert.True(inner.Gain < outer.Gain);
    }
}

public class CampSoundsTests
{
    /// <summary>A breezy day outside, no tent near.</summary>
    private static AirHeard Air(double wind = 0.3, double inside = 0, bool stove = false, TentHeard? tent = null, bool asleep = false) =>
        new(wind, 0, inside, stove, tent, 0.5, asleep);

    [Fact]
    public void HearsNothingOfTheTentsFarFromThem()
    {
        var player = new FakePlayer();

        new CampSounds(player).Listen(Air());

        Assert.Empty(player.Loops);
    }

    [Fact]
    public void HearsATentsClothShakeInTheWindFromWhereItStandsLouderComingUpToIt()
    {
        var player = new FakePlayer();
        var camp = new CampSounds(player);

        camp.Listen(Air(tent: new TentHeard(12, -0.8)));
        var far = (player.Loops[LoopKind.Tent].Gain, player.Loops[LoopKind.Tent].Cutoff);
        camp.Listen(Air(tent: new TentHeard(2, -0.8)));
        var near = player.Loops[LoopKind.Tent];

        Assert.True(far.Gain > 0);
        Assert.True(near.Gain > far.Gain * 3);
        Assert.Equal(-0.8, near.Pan);
        Assert.True(far.Cutoff < near.Cutoff);
    }

    [Fact]
    public void IsAllRoundThemSatInItTheLouderTheHarderItBlowsAndTheStoveRoarsByThem()
    {
        var player = new FakePlayer();
        var camp = new CampSounds(player);

        camp.Listen(Air(0.1, 1, tent: new TentHeard(0.5, 0.4)));
        var calm = player.Loops[LoopKind.Tent].Gain;
        camp.Listen(Air(0.8, 1, true, new TentHeard(0.5, 0.4)));

        Assert.True(player.Loops[LoopKind.Tent].Gain > calm * 4);
        Assert.Equal(0, player.Loops[LoopKind.Tent].Pan);
        Assert.True(player.Loops[LoopKind.Stove].Gain > 0.2);
    }

    [Fact]
    public void PutsTheStoveOutWhenItsDoneAndHearsTheTentQuieterAsleep()
    {
        var player = new FakePlayer();
        var camp = new CampSounds(player);

        camp.Listen(Air(inside: 1, stove: true));
        var awake = player.Loops[LoopKind.Tent].Gain;
        camp.Listen(Air(inside: 1, asleep: true));

        Assert.Equal(0, player.Loops[LoopKind.Stove].Gain);
        Assert.True(player.Loops[LoopKind.Tent].Gain < awake);
    }
}

public class GearSoundsTests
{
    private static (GearSounds Sounds, FakePlayer Player) Gear()
    {
        var player = new FakePlayer();
        return (new GearSounds(player, SeededRandom.FromSeed(5)), player);
    }

    [Fact]
    public void ThudsAPickIntoTheIceAndShattersTheIceRoundOneThatBitesPoorly()
    {
        var (sounds, player) = Gear();

        sounds.Play(new StrikeHeard(StrikeKind.Strike, true, 0.8, 0.3));
        sounds.Play(new StrikeHeard(StrikeKind.Poor, true, 0.8, -0.3));
        sounds.Play(new StrikeHeard(StrikeKind.Pull, true, 0.8, -0.3));

        Assert.Equal([TakeKind.Strike, TakeKind.StrikePoor, TakeKind.Strike, TakeKind.Pull], player.Kinds);
        Assert.Equal(0.3, player.Of(TakeKind.Strike)[0].Pan);
        Assert.Equal(-0.3, player.Of(TakeKind.StrikePoor)[0].Pan);
    }

    [Fact]
    public void ClicksTheRopeWorksSteel()
    {
        var (sounds, player) = Gear();

        foreach (var kind in new[] { RopeKind.Unrack, RopeKind.Gate, RopeKind.Clip, RopeKind.Unclip, RopeKind.Rack, RopeKind.Jumar })
        {
            sounds.Play(new RopeHeard(kind, true, 0.7, -0.2));
        }

        Assert.Equal([TakeKind.Jingle, TakeKind.Gate, TakeKind.Clip, TakeKind.Unclip, TakeKind.Jingle, TakeKind.Jumar], player.Kinds);
    }

    [Fact]
    public void HearsAnothersPickAcrossTheIceButTheirCarabinerOnlyARopesLengthOrTwoOff()
    {
        var (sounds, player) = Gear();

        Assert.True(sounds.Play(new StrikeHeard(StrikeKind.Strike, false, 40, 0)));
        Assert.False(sounds.Play(new RopeHeard(RopeKind.Clip, false, 40, 0)));
        Assert.True(sounds.Play(new RopeHeard(RopeKind.Clip, false, 10, 0)));

        var far = player.Of(TakeKind.Strike)[0];
        var near = player.Of(TakeKind.Clip)[0];
        Assert.True(far.Gain < 0.1);
        Assert.True(far.Cutoff < 2000);
        Assert.True(near.Echo > 0.1);
    }

    [Fact]
    public void PlaysEachALittleLouderOrQuieterFasterOrSlowerThanTheLast()
    {
        var (sounds, player) = Gear();

        for (var count = 0; count < 10; count++)
        {
            sounds.Play(new RopeHeard(RopeKind.Clip, true, 0.7, 0));
        }

        var clips = player.Of(TakeKind.Clip);
        Assert.Equal(10, clips.Select(mix => mix.Gain).Distinct().Count());
        Assert.True(clips.Min(mix => mix.Rate) >= 0.95);
        Assert.True(clips.Max(mix => mix.Rate) <= 1.05);
    }
}

public class VoicesTests
{
    private static readonly Mix Plain = new(1, 0, 20000, 1, 0);

    private static (Voices Voices, FakeSoundOut Out) Playing(bool on = true, bool ready = true)
    {
        var sound = new FakeSoundOut(on, ready);
        return (new Voices(sound, SeededRandom.FromSeed(7)), sound);
    }

    [Fact]
    public void PlaysATakeOfTheKindAskedFromItsSpriteAtItsLevelSidePitchAndSpeed()
    {
        var (voices, sound) = Playing();

        Assert.True(voices.Play(TakeKind.Strike, new Mix(0.5, 0.4, 3000, 0.9, 0.3, 1)));

        var play = Assert.Single(sound.Plays);
        Assert.Equal(Sprite.Gear, play.Sprite);
        Assert.Equal(0.9, play.Rate);
        Assert.Equal(1, play.After);
        Assert.Contains(new Take(play.Start, play.Length), Takes.Of(TakeKind.Strike).Takes);
        Assert.Equal(0.5, play.Gain);
        Assert.Equal(3000, play.Cutoff);
        Assert.Equal(0.4, play.Pan);
        Assert.Equal(0.3, play.Echo);
        Assert.Equal(new Dictionary<string, int> { ["strike"] = 1 }, voices.Played);
    }

    [Fact]
    public void NeverPlaysTheSameTakeOfAKindTwiceRunning()
    {
        var (voices, sound) = Playing();

        for (var step = 0; step < 40; step++)
        {
            voices.Play(TakeKind.SnowCold, Plain);
        }

        var starts = sound.Plays.Select(play => play.Start).ToList();
        Assert.True(starts.Distinct().Count() > 6);
        for (var index = 1; index < starts.Count; index++)
        {
            Assert.NotEqual(starts[index - 1], starts[index]);
        }
    }

    [Fact]
    public void PlaysNothingBeforeSoundIsOnOrTheSpriteHasComeOrTooQuietToHear()
    {
        Assert.False(Playing(false).Voices.Play(TakeKind.Clip, Plain));
        Assert.False(Playing(true, false).Voices.Play(TakeKind.Clip, Plain));
        Assert.False(Playing().Voices.Play(TakeKind.Clip, Plain with { Gain = 0.001 }));
        Assert.Null(Playing(false).Voices.Loop(LoopKind.Wind, true));
    }

    [Fact]
    public void PlaysNothingAndChangesNoLoopMixedWithASettingThatIsntANumber()
    {
        var (voices, sound) = Playing();

        Assert.False(voices.Play(TakeKind.Clip, Plain with { Gain = double.NaN }));
        Assert.False(voices.Play(TakeKind.Clip, Plain with { Rate = double.PositiveInfinity }));
        Assert.False(voices.Play(TakeKind.Clip, Plain with { After = double.NaN }));
        voices.Loop(LoopKind.Wind, true)?.Set(double.NaN, 2500, 0, 1);
        Assert.Empty(sound.Sets);
    }

    [Fact]
    public void StartsALoopOnceRoundItsStretchSilentTillSet()
    {
        var (voices, sound) = Playing();

        var loop = voices.Loop(LoopKind.Wind, true);
        Assert.Same(loop, voices.Loop(LoopKind.Wind, true));
        loop!.Set(0.4, 2500, -0.2, 1);

        var started = Assert.Single(sound.Loops);
        Assert.Equal(Takes.Of(LoopKind.Wind), started.Stretch);
        Assert.True(started.Wide);
        Assert.InRange(started.Offset, 0, 1);
        Assert.Equal((0, 0.4, 2500.0, -0.2, 1.0), Assert.Single(sound.Sets));
        Assert.Equal(new Dictionary<string, int> { ["wind"] = 1 }, voices.Played);
    }

    [Fact]
    public void SendsALoopsSettingsOnOnlyWhenTheyChangeNotEveryFrame()
    {
        var (voices, sound) = Playing();
        var loop = voices.Loop(LoopKind.Stove, false)!;

        loop.Set(0.3, 12000, 0.3, 0.4);
        loop.Set(0.3005, 12010, 0.3, 0.4);
        Assert.Single(sound.Sets);
        loop.Set(0.2, 12000, 0.3, 0.4);
        Assert.Equal(0.2, sound.Sets[^1].Gain);
    }
}

public class ClimbSoundsTests
{
    /// <summary>A windy afternoon outside.</summary>
    private static readonly AirHeard Windy = new(0.6, 0, 0, false, null, 0.8, false);

    [Fact]
    public void PlaysNothingWithSoundOff()
    {
        var sounds = new ClimbSounds(new FakeSoundOut(on: false), 352);

        sounds.Heard(0.016, Windy);
        sounds.Stepped(new StepHeard(Footing.Snow, 0.02, 0.3, 1, true, 1.6, 0.2));

        Assert.Empty(sounds.Played);
    }

    [Fact]
    public void PlaysTheClimbIntoTheSoundOut()
    {
        var sound = new FakeSoundOut();
        var sounds = new ClimbSounds(sound, 352);

        sounds.Heard(0.016, Windy);
        sounds.Stepped(new StepHeard(Footing.Ice, 0, 0, 1, true, 1.6, 0.2));
        sounds.Struck(new StrikeHeard(StrikeKind.Strike, true, 0.8, 0.3));
        sounds.Roped(new RopeHeard(RopeKind.Clip, true, 0.7, -0.2));
        sounds.Breathed(new BreathHeard(true, 0.5, false));
        sounds.Hazard(new HazardHeard(HazardKind.Serac, HazardPhase.Warning, false, 30, 0));

        foreach (var name in new[] { "wind", "storm", "ice", "strike", "clip", "breath-out", "crack", "groan" })
        {
            Assert.Equal(1, sounds.Played[name]);
        }
    }
}
