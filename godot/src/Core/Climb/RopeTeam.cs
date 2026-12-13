using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Agents;
using Everest.Physics;

namespace Everest.Core.Climb;

/// <summary>
/// The player keeps a rope team's spacing behind their Sherpa (#451): the core's line has no bodies
/// to bump, and the player walks as fast as he does, so without this they'd walk into him, and in
/// first person the eyes would end up inside him. They hold back while he's less than
/// <see cref="Spacing"/> ahead of them the way they go, or level with them (within the half metre his
/// own rules count as level, where he leads on), short of where he walks on again (his lead's near end,
/// <c>technique.sherpa-lead</c>, 3 m), so he always goes on; and, one at a time on a ladder as climbers
/// go, while he's on a ladder whose end they're about to step onto. Once held back, they go on when
/// he's <see cref="Resume"/> ahead, still short of his lead's near end, so they don't stop and go
/// with every step he takes. Where he stands at the far end of
/// a ladder holding its line taut for them, they cross to him, as the technique has it, and he goes on
/// once they're over. One who lies down or dead isn't waited for: the player goes to him.
/// </summary>
public sealed class RopeTeam(SlopePhysics physics, string player, string? sherpa)
{
    /// <summary>How near behind their Sherpa the player comes, in metres along the ground.</summary>
    public const double Spacing = 2;

    /// <summary>How far ahead of the player, held back, their Sherpa is when they go on, in metres along
    /// the ground.</summary>
    public const double Resume = 2.75;

    /// <summary>How far apart along the ground his rules count two climbers level: <c>Sherpa.Level</c>.</summary>
    private const double Level = 0.5;

    /// <summary>How near a ladder's end counts as at it, in metres along the ground.</summary>
    private const double AtEnd = 0.5;

    /// <summary>Each ladder's ends, in metres along the ground, the nearer first.</summary>
    private readonly Dictionary<string, (double From, double To)> _ends = [];

    /// <summary>Whether the player held back last step.</summary>
    private bool _held;

    /// <summary>Whether the player, going <paramref name="way"/> along the route, holds back for their
    /// Sherpa this step.</summary>
    public bool HoldsBack(RouteWay? way) => _held = Holds(way);

    private bool Holds(RouteWay? way)
    {
        if (way is not { } going || sherpa is null)
        {
            return false;
        }
        var him = physics.Climber(sherpa);
        if (him.Dead || him.Down)
        {
            return false;
        }
        var sign = going == RouteWay.Up ? 1 : -1;
        var mine = physics.Along(player);
        var his = physics.Along(sherpa);
        var yours = physics.Climber(player).Ladder;
        foreach (var ladder in physics.Ladders)
        {
            var (from, to) = Ends(ladder);
            var (onto, off) = going == RouteWay.Up ? (from, to) : (to, from);
            if (him.Ladder == ladder)
            {
                // On it ahead of them: they wait off it until he's over.
                var toIt = (onto - mine) * sign;
                if (yours != ladder && toIt >= -AtEnd && toIt < Spacing)
                {
                    return true;
                }
            }
            else if (Math.Abs(off - his) <= AtEnd && (yours == ladder || (onto - mine) * sign >= -AtEnd))
            {
                // At its far end, its line held for them: they cross to him.
                return false;
            }
        }
        var ahead = (his - mine) * sign;
        return ahead > -Level && ahead < (_held ? Resume : Spacing);
    }

    private (double From, double To) Ends(string ladder)
    {
        if (!_ends.TryGetValue(ladder, out var ends))
        {
            var along = physics.Ladder(ladder).Select(point => physics.Terrain.Nearest(point).Along).ToList();
            ends = (along.Min(), along.Max());
            _ends[ladder] = ends;
        }
        return ends;
    }
}
