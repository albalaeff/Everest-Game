using System.Collections.Generic;

namespace Everest.Core.Sound;

/// <summary>
/// The climbers' gear, heard (#371), from real recordings: an ice tool's pick thudding into hard ice,
/// the ice shattering round one that bites poorly, a pick worked out; and the steel of the rope work,
/// a carabiner off the harness's gear loop with the jingle of the rest, its gate pressed open and
/// snapping shut on the rope, and the jumar's cam ratcheting up it. The player's own at their hands,
/// another climber's from where they are (<see cref="Earshot"/>): a pick's thud carries across the
/// ice, a carabiner's click only a rope's length or two. Each a little louder or quieter, faster or
/// slower than the last.
/// </summary>
public sealed class GearSounds(IPlayer player, SeededRandom random)
{
    /// <summary>How far a pick's thud carries, and the steel's clicks; see <see cref="Earshot"/>.</summary>
    private static readonly Earshot Picks = new(70, 3, 15);
    private static readonly Earshot Steel = new(25, 1.5, 8);

    /// <summary>A kind of the gear's sounds: its takes, each as loud as it is near, and how far it
    /// carries.</summary>
    private sealed record GearKind(IReadOnlyList<(TakeKind Take, double Gain)> Takes, Earshot Earshot);

    private static readonly Dictionary<StrikeKind, GearKind> Strikes = new()
    {
        [StrikeKind.Strike] = new([(TakeKind.Strike, 0.8)], Picks),
        // Ice that shatters round the pick: the crash of it over a duller thud.
        [StrikeKind.Poor] = new([(TakeKind.StrikePoor, 0.7), (TakeKind.Strike, 0.3)], Picks),
        [StrikeKind.Pull] = new([(TakeKind.Pull, 0.45)], Picks),
    };

    private static readonly Dictionary<RopeKind, GearKind> Ropes = new()
    {
        [RopeKind.Unrack] = new([(TakeKind.Jingle, 0.3)], Steel),
        [RopeKind.Gate] = new([(TakeKind.Gate, 0.28)], Steel),
        [RopeKind.Clip] = new([(TakeKind.Clip, 0.5)], Steel),
        [RopeKind.Unclip] = new([(TakeKind.Unclip, 0.42)], Steel),
        [RopeKind.Rack] = new([(TakeKind.Jingle, 0.34)], Steel),
        [RopeKind.Jumar] = new([(TakeKind.Jumar, 0.4)], Steel),
    };

    /// <summary>Plays a pick's sound where it's heard: true when it sounded.</summary>
    public bool Play(StrikeHeard strike) => Sound(Strikes[strike.Kind], strike.From);

    /// <summary>Plays the rope work's sound where it's heard: true when it sounded.</summary>
    public bool Play(RopeHeard rope) => Sound(Ropes[rope.Kind], rope.From);

    private bool Sound(GearKind kind, Heard from)
    {
        if (kind.Earshot.Reach(from) is not { } reached)
        {
            return false;
        }
        var sounded = false;
        foreach (var (take, gain) in kind.Takes)
        {
            var loud = gain * reached.Gain * (0.85 + 0.3 * random.Fraction());
            var rate = 0.95 + 0.1 * random.Fraction();
            sounded = player.Play(take, new Mix(loud, reached.Pan, reached.Cutoff, rate, reached.Echo)) || sounded;
        }
        return sounded;
    }
}
