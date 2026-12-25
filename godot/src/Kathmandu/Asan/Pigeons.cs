using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Kathmandu.Pigeons;
using Godot;
using static Everest.Kathmandu.PigeonLoft;

namespace Everest.Kathmandu.Asan;

/// <summary>The square's pigeons learn it from the triangles it is drawn with.</summary>
internal sealed partial class Tole
{
    private const int Birds = 76;
    internal PigeonLoft Loft { get; private set; } = null!;

    // This comes before the triangles are handed over.
    private void Pigeons(Node3D root) => Loft = new(root, "AsanPigeons", Streets.Ason, Birds, Settle(_c.Drawn(), [.. _pieces.Select(p => N(p.At.Origin - Streets.Ason))]));

    private Task<PigeonFlock> Settle(List<(List<Vector3> Points, List<int> Index, List<Vector2> Kind)> drawn, System.Numerics.Vector3[] goods) => Task.Run(() =>
    {
        var place = new PigeonPlace((x, z) => Floor(new(x, 0, z)));
        foreach (var (points, index, kind) in drawn)
        {
            if (points.Count == 0 || points[0].DistanceSquaredTo(Streets.Ason) > 60 * 60) continue;
            for (int i = 0; i < index.Count; i += 3)
            {
                int a = index[i];
                bool hard = (Stuff)(int)(kind[a].X + .5f) is Stuff.Timber or Stuff.Brick or Stuff.Plaster or Stuff.Stone or Stuff.Tile or Stuff.Metal or Stuff.Sheet;
                place.Add(N(points[a] - Streets.Ason), N(points[index[i + 1]] - Streets.Ason), N(points[index[i + 2]] - Streets.Ason), hard);
            }
        }
        foreach (var at in goods) place.Add(at);
        // Grain is thrown for them by the fish stone and in front of the goddess's steps.
        place.Finish([new(-1.2f, 0, -1.6f), new(3.4f, 0, .6f)], (x, z) => Plan.Paving(Streets.Ason + new Vector3(x, 0, z)) < 0, new Random(5));
        return new PigeonFlock(place, Birds, 77);
    });
}
