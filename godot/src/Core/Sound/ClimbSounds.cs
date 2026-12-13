using System.Collections.Generic;

namespace Everest.Core.Sound;

/// <summary>
/// What the player hears of the climb (#352, #371, #404), all from real recordings
/// (`sounds/CREDITS.md`): the boots' steps, the picks and the rope work's steel, the player's own
/// breath, the wind, the camps' tents and stoves, and the glacier moving and its hazards going, each
/// where the picture says it is. One <see cref="Voices"/> plays them all into the sound out; each
/// kind of sound draws its chances from a generator of its own, seeded from the scenario's seed as
/// today's game seeds them, so the same seed sounds alike in both games. With sound off, nothing
/// sounds, and the climb goes on.
/// </summary>
public sealed class ClimbSounds : ISceneListener
{
    private readonly ISoundOut _sound;
    private readonly Voices _voices;
    private readonly Footsteps _footsteps;
    private readonly GearSounds _gear;
    private readonly WindSound _wind;
    private readonly CampSounds _camp;
    private readonly GlacierSounds _glacier;
    private readonly BreathSound _breath;
    /// <summary>How far into a tent the player was last frame, for what the walls muffle.</summary>
    private double _inside;

    public ClimbSounds(ISoundOut sound, long seed)
    {
        _sound = sound;
        var seeds = SeededRandom.FromSeed(seed);
        SeededRandom Next() => SeededRandom.FromSeed(seeds.Word());
        _voices = new Voices(sound, Next());
        _footsteps = new Footsteps(_voices, Next());
        _gear = new GearSounds(_voices, Next());
        _wind = new WindSound(_voices, Next());
        _camp = new CampSounds(_voices);
        _glacier = new GlacierSounds(_voices, Next());
        _breath = new BreathSound(_voices, Next());
    }

    /// <summary>How many takes of each kind have been played, and which loops started.</summary>
    public IReadOnlyDictionary<string, int> Played => _voices.Played;

    public void Stepped(StepHeard step) => _footsteps.Play(step);

    public void Struck(StrikeHeard strike) => _gear.Play(strike);

    public void Roped(RopeHeard rope) => _gear.Play(rope);

    public void Hazard(HazardHeard hazard) => _glacier.Hazard(hazard, _inside);

    public void Breathed(BreathHeard breath) => _breath.Breathe(breath);

    /// <summary>Each frame, <paramref name="seconds"/> after the last, in the air as it is: the wind,
    /// the camps and the glacier's own sounds.</summary>
    public void Heard(double seconds, AirHeard air)
    {
        if (!_sound.On)
        {
            return;
        }
        _inside = air.Inside;
        _wind.Blow(seconds, air);
        _camp.Listen(air);
        _glacier.Listen(seconds, air);
    }
}
