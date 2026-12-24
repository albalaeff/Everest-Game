using System;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>Whoever is at the wheel, no two alike, so that a queue never moves in lockstep.</summary>
internal sealed class Driver
{
    /// <summary>0 to 1. The patient wait longer before they press on, sound the horn or look for another way.</summary>
    internal readonly float Patience;
    /// <summary>0 to 1. The bold take smaller gaps and claim a junction sooner.</summary>
    internal readonly float Nerve;
    /// <summary>Their own speed against everyone's.</summary>
    internal readonly float Haste;
    /// <summary>Seconds they stay behind the one in front, and metres when both have stopped.</summary>
    internal readonly float Headway, Gap;
    /// <summary>0 to 1. Where in the road they like to be, from the middle to the kerb.</summary>
    internal readonly float Side;

    internal Driver(Machine machine, Random chance)
    {
        float Draw(float from, float to) => from + (to - from) * chance.NextSingle();
        Patience = chance.NextSingle();
        Nerve = chance.NextSingle();
        Haste = Draw(.86f, 1.02f) + .14f * Nerve;
        bool bike = machine.Bike;
        Headway = Draw(bike ? .55f : .8f, bike ? .95f : 1.35f) - .15f * Nerve + (machine.Rank == Rank.Heavy ? .25f : 0);
        Gap = Draw(bike ? .4f : .9f, bike ? .8f : 1.7f) + (machine.Rank == Rank.Heavy ? .4f : 0);
        Side = chance.NextSingle();
    }

    /// <summary>The intelligent-driver model: how hard to press the pedal at <paramref name="speed"/> for something
    /// <paramref name="gap"/> metres in front that moves at <paramref name="lead"/>.</summary>
    internal float Follow(float speed, float wish, float gap, float lead, float pull, float? keep = null)
    {
        const float ease = 2.4f;
        float free = wish <= .01f ? 0 : speed / wish;
        // Slowing down for a bend or a tight gap is done in comfort.
        float ahead = Math.Max(-3.2f, pull * (1 - free * free * (free > 1 ? free : free * free)));
        if (gap > 200) return ahead;
        float closing = speed - lead;
        float want = (keep ?? Gap) + Math.Max(0, speed * Headway + speed * closing / (2 * MathF.Sqrt(pull * ease)));
        gap = Math.Max(gap, .05f);
        float follow = pull * (1 - want / gap * (want / gap));
        // Never later than physics allows, however keen the driver.
        float room = Math.Max(.05f, gap - (keep ?? Gap) * .4f);
        if (closing > 0 && closing * closing / (2 * room) > ease) follow = Math.Min(follow, -closing * closing / (2 * room) * 1.15f);
        return Math.Min(ahead, follow);
    }
}
