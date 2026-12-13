using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Sound;

/// <summary>How a step is played: the recordings it may be, each with its share of the steps, one of
/// them played; how loud; how far to a side; above what pitch the air and the snow have taken it,
/// in Hz; and how much of it is the Icefall's echo.</summary>
public sealed record StepMix(IReadOnlyList<(TakeKind Kind, double Share)> Kinds, double Gain, double Pan, double Cutoff, double Echo);

/// <summary>
/// The boots' steps, heard (#352), from real recordings (#371): the player's own under them, and
/// each other climber's from where they are (<see cref="Earshot"/>), quieter and duller the farther
/// off, as the snow all round soaks up the high notes, and to the side they're on. Each step is one
/// recording of what the boot came down on, never two at once, which would sound like two boots: a
/// step in the snow crunches hard in the cold of the night and goes soft and muffled as the sun
/// softens the snow, more of the steps the softer it is, and a boot sunk deep in it is louder; on
/// bare ice the crampons bite, on a ladder they ring on the rung, kicked into a face of ice the
/// front points go in, and on the moraine's stones the boots crunch on rock. A take is picked at
/// random each step, a little louder or quieter and faster or slower, so no two steps sound alike.
/// </summary>
public sealed class Footsteps(IPlayer player, SeededRandom random)
{
    /// <summary>How far off a step is heard at all, how near it's as loud as the player's own, and
    /// how far the snow takes a third of its brightness, in metres; how loud the player's own are.</summary>
    private static readonly Earshot Reach = new(40, 2, 12);
    private const double Own = 0.7;
    /// <summary>How much louder or quieter, and faster or slower, a take may be played than recorded.</summary>
    private const double Louder = 0.15;
    private const double Faster = 0.03;

    /// <summary>How a step sounds where it's heard; none when it's too far off to hear.</summary>
    public static StepMix? Mix(StepHeard step)
    {
        if (Reach.Reach(step.From) is not { } reached)
        {
            return null;
        }
        // A shuffle is quieter than a stride, and a boot sunk deep in snow makes more of it.
        var gain = Own * reached.Gain * (0.55 + 0.45 * step.Pace) * (1 + Math.Min(step.Sink, 0.25) * 2);
        var soft = Math.Min(Math.Max(step.Softness, 0), 1);
        IReadOnlyList<(TakeKind, double)> kinds = step.Footing == Footing.Snow
            ? new[] { (TakeKind.SnowCold, 1 - soft), (TakeKind.SnowSoft, soft) }.Where(kind => kind.Item2 > 0).ToArray()
            : [(Take(step.Footing), 1)];
        return new StepMix(kinds, gain, reached.Pan, reached.Cutoff, reached.Echo);
    }

    /// <summary>Plays a step as it's heard: true when it sounded, false when sound isn't on, its
    /// recordings aren't ready or the step is too far off.</summary>
    public bool Play(StepHeard step)
    {
        if (Mix(step) is not { } mix)
        {
            return false;
        }
        var kind = Pick(mix.Kinds);
        var gain = mix.Gain * (1 + Louder * (2 * random.Fraction() - 1));
        var rate = 1 + Faster * (2 * random.Fraction() - 1);
        return player.Play(kind, new Mix(gain, mix.Pan, mix.Cutoff, rate, mix.Echo));
    }

    /// <summary>The recording a boot on ground other than snow is.</summary>
    private static TakeKind Take(Footing footing) => footing switch
    {
        Footing.Ice => TakeKind.Ice,
        Footing.Rock => TakeKind.Rock,
        Footing.Rung => TakeKind.Rung,
        Footing.Face => TakeKind.Face,
        _ => TakeKind.SnowCold,
    };

    /// <summary>One of the recordings a step may be, each as often as its share.</summary>
    private TakeKind Pick(IReadOnlyList<(TakeKind Kind, double Share)> kinds)
    {
        var left = random.Fraction() * kinds.Sum(kind => kind.Share);
        foreach (var (kind, share) in kinds)
        {
            left -= share;
            if (left < 0)
            {
                return kind;
            }
        }
        return kinds.Count > 0 ? kinds[^1].Kind : TakeKind.SnowCold;
    }
}
