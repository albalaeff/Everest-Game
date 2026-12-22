using System;
using Everest.Simulation;

namespace Everest.Core.Sound;

/// <summary>Where a sound is made, as the player's ears hear it (#371): whether it's their own, how
/// far from their ears it is, in metres, and how far to their right, from −1 on their left to 1 on
/// their right. The 3D picture tells it.</summary>
public readonly record struct Heard(bool Own, double Distance, double Pan);

/// <summary>What a boot comes down on: the glacier's snow, the route's bare ice, the moraine's
/// stones, a ladder's rung, or a face of ice it's kicked into on its front points.</summary>
public enum Footing
{
    Snow,
    Ice,
    Rock,
    Rung,
    Face,
}

/// <summary>A boot put down as it's heard (#352): what it came down on, how far it sank in metres,
/// how soft the snow is from 0 frozen hard to 1 at its softest, how much of a walk it was, from 0 a
/// shuffle to 1 in full stride, and whose it is and where.</summary>
public readonly record struct StepHeard(Footing Footing, double Sink, double Softness, double Pace, bool Own, double Distance, double Pan)
{
    public Heard From => new(Own, Distance, Pan);
}

/// <summary>What a pick did: struck into the ice, biting well or poorly, or worked out of it.</summary>
public enum StrikeKind
{
    Strike,
    Poor,
    Pull,
}

/// <summary>A pick heard (#371): what it did, whose and where.</summary>
public readonly record struct StrikeHeard(StrikeKind Kind, bool Own, double Distance, double Pan)
{
    public Heard From => new(Own, Distance, Pan);
}

/// <summary>The rope work's steel: a device taken off the harness, a carabiner's gate pressed open,
/// its snap shut on the rope, taken off the rope, racked on the harness again, or the jumar's cam
/// ratcheting up the rope.</summary>
public enum RopeKind
{
    Unrack,
    Gate,
    Clip,
    Unclip,
    Rack,
    Jumar,
}

/// <summary>The rope work heard (#371): what it was, whose and where.</summary>
public readonly record struct RopeHeard(RopeKind Kind, bool Own, double Distance, double Pan)
{
    public Heard From => new(Own, Distance, Pan);
}

/// <summary>The route's hazards, as today's simulation names them.</summary>
public enum HazardKind
{
    Serac,
    Avalanche,
    Cornice,
    Crevasse,
}

/// <summary>A hazard beginning to go, or what goes coming down.</summary>
public enum HazardPhase
{
    Warning,
    Falling,
}

/// <summary>A hazard heard (#371): a serac cracking, a slab or a cornice breaking off high above, a
/// snow bridge creaking, or what goes coming down; where it is.</summary>
public readonly record struct HazardHeard(HazardKind Kind, HazardPhase Phase, bool Own, double Distance, double Pan)
{
    public Heard From => new(Own, Distance, Pan);
}

/// <summary>A breath of the player's heard (#371): in or out; how hard, from 0 at rest at the
/// mountain's foot to 1 gasping; and whether it's through an oxygen mask.</summary>
public readonly record struct BreathHeard(bool Out, double Hard, bool Masked);

/// <summary>The nearest tent outside, heard: how far off it is, in metres, and to which side.</summary>
public readonly record struct TentHeard(double Distance, double Pan);

/// <summary>The air round the player this frame (#371): how hard the wind blows, 0 to 1, as it
/// gusts, and how hard a gust on its way to jolt the climbers does; how far into a tent they are, 0
/// outside to 1 sat in it, and whether its stove burns; the nearest tent outside, if one is near;
/// how warm the day is for the ice, 0 in the cold of the night to 1 at its warmest; and whether they
/// sleep.</summary>
public readonly record struct AirHeard(double Wind, double Blowing, double Inside, bool Stove, TentHeard? Tent, double Warmth, bool Asleep)
{
    /// <summary>Use the wind that drives the snow, with full volume at the Icefall's strongest gust.
    /// A gust about to hit the player has its own warning, independent of the continuous wind.</summary>
    public static AirHeard Outside(IcefallWind wind, SkyTurn sky, double hour, double seconds, double gale, bool gust)
    {
        double Blend(double from, double to) => from + sky.Share * (to - from);
        var speed = Blend(wind.At(hour, sky.From, seconds), wind.At(hour, sky.To, seconds));
        var warmth = Blend(wind.Warmth(hour, sky.From), wind.Warmth(hour, sky.To));
        return new AirHeard(Math.Clamp(speed / gale, 0, 1), gust ? 1 : 0, 0, false, null, warmth, false);
    }
}

/// <summary>
/// What hears the climb (#352, #371, #404): told each sound the 3D picture makes, with where it's
/// made, as today's `SceneListener` is. `ClimbSounds` plays them; the Godot test tells its steps,
/// breath and air (`WalkEars`), and the core (#399) tells the rest as it comes.
/// </summary>
public interface ISceneListener
{
    void Stepped(StepHeard step);

    void Struck(StrikeHeard strike);

    void Roped(RopeHeard rope);

    void Hazard(HazardHeard hazard);

    void Breathed(BreathHeard breath);

    /// <summary>Each frame, <paramref name="seconds"/> after the last, in the air as it is.</summary>
    void Heard(double seconds, AirHeard air);
}
