using System;
using System.Collections.Generic;

namespace Everest.Core.Kathmandu;

/// <summary>The line a motorbike rides: its lane's, or as far to the right of it as gets it past
/// what stands in the way, a car parked at the kerb or a bus letting people out.</summary>
internal static class BikeLine
{
    /// <summary>Something in the road, as seen along the lane: its middle, how far it reaches lengthways,
    /// and how much room it takes across, the gap to leave included.</summary>
    internal readonly record struct Thing(float Ahead, float Right, float Long, float Wide, bool Standing);

    private const float Step = .15f;

    /// <summary>Metres to the right of the lane to ride at. <paramref name="now"/> is the line it's on, and
    /// <paramref name="most"/> the furthest out it may go. Null: there's no way past, wait behind.</summary>
    internal static float? Past(IReadOnlyList<Thing> things, float now, float most, float speed, float side)
    {
        float look = 4.5f + speed * 1.7f;
        bool Free(float line)
        {
            foreach (var thing in things)
            {
                // Back into the lane only once the thing is behind; on it, what moves is followed, not passed.
                if (thing.Ahead < -thing.Long - 1.3f || thing.Ahead > thing.Long + look) continue;
                if (line == 0 && !thing.Standing && thing.Ahead > thing.Long) continue;
                if (MathF.Abs(thing.Right - line) < side + thing.Wide) return false;
            }
            return true;
        }
        if (Free(0)) return 0;
        if (now > Step && now <= most && Free(now)) return now;
        for (float line = Step; line <= most; line += Step)
            if (Free(line)) return line;
        return null;
    }
}
