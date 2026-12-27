using System.Collections.Generic;
using System.Linq;
using Everest.Core.Swayambhu.Monkeys;
using Godot;
using N3 = System.Numerics.Vector3;

namespace Everest.Swayambhu;

/// <summary>Brings the troop to the temple: tells it which parts there are, what can be slid down or hung from, and where
/// offerings lie.</summary>
internal static class Den
{
    private static Macaque? _kind;

    internal static readonly Haunt[] Haunts =
    [
        new("the plaza", new(28, 0, 2), 13), new("Harati's court", new(-28, 0, -32), 14), new("the west side", new(-24, 0, 2), 12), new("the north court", new(0, 0, -60), 15),
        new("the south terrace", new(6, 0, 20), 10), new("the head of the stair", new(48, -5, 5), 12), new("the east side", new(30, 0, -24), 12)
    ];

    internal static Macaque Kind => _kind ??= new Macaque(FileAccess.GetFileAsBytes("res://swayambhu/macaque.hide"));

    internal static Troop Settle(Ground ground, Solids solids, Grounds place, Tuning tuning)
    {
        var threads = place.Lines.Where(l => l.Kind is not LineKind.Ledge).Select(l => new Thread([.. l.Points.Select(p => new N3(p.X, p.Y, p.Z))], l.Kind is LineKind.Rail));
        return new Troop(Kind, ground, solids, tuning, Haunts, threads);
    }
}
