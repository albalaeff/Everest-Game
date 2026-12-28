using System;
using System.Collections.Generic;
using System.Numerics;
using Everest.Core.Kathmandu.Crowds;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>Local detours for the companion, including the far side of the 4×4. The caller supplies
/// the swept collision check, so a gate, an open street and a moving crowd use the same search.</summary>
internal static class CompanionPath
{
    // The traveller can step towards a resting dog. Let him get out without passing through them.
    internal static bool Passes(Vector2 from, Vector2 to, Vector2 person, float room)
    {
        var offset = from - person;
        var travel = to - from;
        if (travel == Vector2.Zero) return offset.LengthSquared() >= room * room;
        float along = Vector2.Dot(offset, travel);
        if (along >= 0) return true;
        var near = offset + travel * MathF.Min(1, -along / travel.LengthSquared());
        return near.LengthSquared() >= room * room;
    }

    // Bazaar walkers have no physics capsules. Here includes the sideways
    // step a person took to let the traveller through, even while standing.
    internal static bool PastFeet(Vector2 from, Vector2 to, IReadOnlyList<Passer> people)
    {
        const float room = .28f + .27f; // dog radius plus room for a step
        for (int i = 0; i < people.Count; i++)
            if (!Passes(from, to, people[i].Here, room)) return false;
        return true;
    }

    internal static bool FreeHands(Vector2 centre, IReadOnlyList<Passer> people)
    {
        // Cover the corners of the 60 cm reach box. Include leaning torsos
        // and packs which can swing into the gesture above the dog's head.
        var hands = new Crowds.Body(centre, 0, new(0, .425f));
        for (int i = 0; i < people.Count; i++)
            if (hands.From(people[i].Body).Gap < 0) return false;
        return true;
    }

    private sealed record Step(Vector2 At, float Cost, Step? Previous);

    // A bounded best-first search only when the direct course is closed. Put the grid origin
    // under the paws rather than snapping them to a cell near a wall.
    internal static Vector2 Next(Vector2 from, Vector2 goal, Func<Vector2, Vector2, bool> clear)
    {
        if (clear(from, goal)) return goal;
        const float span = .36f;
        var first = new Step(from, 0, null);
        var best = first;
        var open = new PriorityQueue<(int X, int Y, Step Here), float>();
        var visited = new HashSet<(int, int)> { (0, 0) };
        open.Enqueue((0, 0, first), 0);
        float closest = Vector2.Distance(from, goal);
        for (int i = 0; i < 144 && open.TryDequeue(out var item, out _); i++)
        {
            var (x, y, here) = item;
            if (here != first && clear(here.At, goal)) { best = here; break; }
            for (int a = x - 1; a <= x + 1; a++)
                for (int b = y - 1; b <= y + 1; b++)
                {
                    if (visited.Contains((a, b))) continue;
                    var p = from + new Vector2(a, b) * span;
                    if (!clear(here.At, p)) continue;
                    visited.Add((a, b));
                    float left = Vector2.Distance(p, goal);
                    var step = new Step(p, here.Cost + Vector2.Distance(here.At, p), here);
                    open.Enqueue((a, b, step), step.Cost + left);
                    if (left < closest) (closest, best) = (left, step);
                }
        }
        // Skip the zigzag of the grid, but never cut the corner of an obstacle.
        while (best.Previous is { } previous && !clear(from, best.At)) best = previous;
        return best.At;
    }
}
