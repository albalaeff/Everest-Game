using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Sound;

/// <summary>
/// The glacier (#371), from real recordings: the Icefall is moving ice, and it's heard moving, a
/// creak, a crack, a low groan somewhere in it, more often as the day warms it; now and then, far
/// off, a serac coming down or an avalanche off the valley's walls, a rumble from a kilometre away,
/// more of them by day. And the route's own hazards, as the simulation has them go: a serac's crack
/// and groan before it comes down, long enough to stop or back off, and its fall; a slab or a cornice
/// breaking off high above, and the avalanche; a snow bridge creaking, and the snow pouring down into
/// the crevasse. Sat in a tent, the walls take the most of it.
/// </summary>
public sealed class GlacierSounds(IPlayer player, SeededRandom random)
{
    /// <summary>How far the glacier's sounds carry; see <see cref="Earshot"/>. A serac's fall is
    /// heard across the valley, a dull rumble from far off.</summary>
    private static readonly Earshot Ice = new(400, 15, 60);
    private static readonly Earshot Valley = new(6000, 40, 250);

    /// <summary>A take a sound is made of: which, how loud near, and how many seconds after the first.</summary>
    private readonly record struct Part(TakeKind Take, double Gain, double After = 0);

    /// <summary>The glacier's own sounds of a kind, heard at random: how many a minute in the cold of
    /// the night and at the warmest of the day, how near and how far off they're made, in metres, and
    /// the takes they're made of, each as likely as its weight.</summary>
    private sealed record Ambient(double Cold, double Warm, double Near, double Far, IReadOnlyList<(TakeKind Take, double Weight, double Gain)> Takes, Earshot Earshot);

    private static readonly Ambient[] Ambients =
    [
        new(0.4, 2.4, 15, 120, [(TakeKind.Creak, 5, 0.7), (TakeKind.Crack, 3, 0.8), (TakeKind.Groan, 2, 0.8)], Ice),
        new(0.03, 0.2, 400, 1800, [(TakeKind.Collapse, 5, 1), (TakeKind.Avalanche, 3, 1), (TakeKind.Slough, 2, 0.8)], Valley),
    ];

    /// <summary>Each kind of hazard: its warning and its fall, louder than anything else on the
    /// glacier: the limiter holds a near one down.</summary>
    private static readonly Dictionary<(HazardKind, HazardPhase), Part[]> Hazards = new()
    {
        [(HazardKind.Serac, HazardPhase.Warning)] = [new(TakeKind.Crack, 1.4), new(TakeKind.Groan, 1.2, 0.6)],
        [(HazardKind.Serac, HazardPhase.Falling)] = [new(TakeKind.Collapse, 2)],
        [(HazardKind.Avalanche, HazardPhase.Warning)] = [new(TakeKind.Crack, 1.4)],
        [(HazardKind.Avalanche, HazardPhase.Falling)] = [new(TakeKind.Avalanche, 2)],
        [(HazardKind.Cornice, HazardPhase.Warning)] = [new(TakeKind.Crack, 1.4)],
        [(HazardKind.Cornice, HazardPhase.Falling)] = [new(TakeKind.Collapse, 1.6), new(TakeKind.Slough, 1, 1.5)],
        [(HazardKind.Crevasse, HazardPhase.Warning)] = [new(TakeKind.Creak, 1.2), new(TakeKind.Crack, 0.8, 0.8)],
        [(HazardKind.Crevasse, HazardPhase.Falling)] = [new(TakeKind.Slough, 1.4)],
    };

    /// <summary>How much of the glacier a tent's walls let through, sat in it: of its loudness and
    /// of its brightness.</summary>
    private const double WallsGain = 0.6;
    private const double WallsCutoff = 0.3;

    /// <summary>The glacier's own sounds <paramref name="seconds"/> after the last frame, at random,
    /// as warm as <paramref name="air"/> says the day is.</summary>
    public void Listen(double seconds, AirHeard air)
    {
        var warmth = Math.Min(Math.Max(air.Warmth, 0), 1);
        foreach (var ambient in Ambients)
        {
            var often = (ambient.Cold + (ambient.Warm - ambient.Cold) * warmth) / 60;
            if (!random.Chance(often * Math.Max(seconds, 0)))
            {
                continue;
            }
            var (take, _, gain) = Pick(ambient.Takes);
            var distance = ambient.Near + (ambient.Far - ambient.Near) * random.Fraction();
            var pan = 2 * random.Fraction() - 1;
            Sound([new Part(take, gain)], new Heard(false, distance, pan), ambient.Earshot, air.Inside);
        }
    }

    /// <summary>Plays a hazard as it's heard, through a tent's walls <paramref name="inside"/> it:
    /// true when it sounded.</summary>
    public bool Hazard(HazardHeard hazard, double inside = 0) =>
        Sound(Hazards[(hazard.Kind, hazard.Phase)], hazard.From, Valley, inside);

    /// <summary>Plays the takes of a sound made where <paramref name="from"/> says.</summary>
    private bool Sound(Part[] parts, Heard from, Earshot earshot, double inside)
    {
        if (earshot.Reach(from) is not { } reached)
        {
            return false;
        }
        var walls = Math.Min(Math.Max(inside, 0), 1);
        var sounded = false;
        foreach (var part in parts)
        {
            var gain = part.Gain * reached.Gain * (1 - (1 - WallsGain) * walls) * (0.85 + 0.3 * random.Fraction());
            var cutoff = reached.Cutoff * (1 - (1 - WallsCutoff) * walls);
            var rate = 0.9 + 0.15 * random.Fraction();
            sounded = player.Play(part.Take, new Mix(gain, reached.Pan, cutoff, rate, reached.Echo, part.After)) || sounded;
        }
        return sounded;
    }

    /// <summary>One of <paramref name="takes"/>, each as likely as its weight.</summary>
    private (TakeKind Take, double Weight, double Gain) Pick(IReadOnlyList<(TakeKind Take, double Weight, double Gain)> takes)
    {
        var left = random.Fraction() * takes.Sum(take => take.Weight);
        foreach (var take in takes)
        {
            left -= take.Weight;
            if (left < 0)
            {
                return take;
            }
        }
        return takes[^1];
    }
}
