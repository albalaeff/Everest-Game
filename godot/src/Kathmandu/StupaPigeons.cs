using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Pigeons;
using Godot;
using static Everest.Kathmandu.PigeonLoft;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>The pigeons of Boudhanath, fed where the south lane comes into the square, with some along the top of the wheel
/// wall. They get to know the place when somebody first comes near: the wall from the triangles it is drawn with, the houses
/// from what one bumps into.</summary>
internal sealed class StupaPigeons(Node3D root, RoadGrade grade, Shrine.Precinct stupa)
{
    private const int Birds = 64;
    private static readonly Vector3 Middle = Stupa + P(0, 61);
    private readonly float[] _tops = new float[PigeonPlace.Squares * PigeonPlace.Squares];
    private int _row;

    internal PigeonLoft? Loft { get; private set; }
    /// <summary>Whether somebody there has to do with the birds.</summary>
    internal static bool Near(Vector3 at) => at.DistanceSquaredTo(Middle with { Y = at.Y }) < 11 * 11;

    internal void Step(float dt, Vector3 viewer, CityDay day)
    {
        if (Loft != null) { Loft.Step(dt, day); return; }
        if (viewer.DistanceSquaredTo(Middle with { Y = viewer.Y }) > 160 * 160) return;
        float level = grade.Height(Middle);
        // A few rows a frame.
        var space = root.GetWorld3D().DirectSpaceState;
        using var ray = PhysicsRayQueryParameters3D.Create(default, default, 1);
        for (int end = Math.Min(_row + 8, PigeonPlace.Squares); _row < end; _row++)
            for (int i = 0; i < PigeonPlace.Squares; i++)
            {
                var at = Middle + new Vector3(PigeonPlace.Square(i), level, PigeonPlace.Square(_row));
                (ray.From, ray.To) = (at + Vector3.Up * 24, at + Vector3.Down);
                using var hit = space.IntersectRay(ray);
                _tops[_row * PigeonPlace.Squares + i] = hit.Count == 0 ? -99 : hit["position"].AsVector3().Y;
            }
        if (_row < PigeonPlace.Squares) return;
        var triangles = new List<Vector3>();
        stupa.Outline(triangles, Middle, 19);
        Loft = new(root, "BoudhaPigeons", Middle, Birds, Task.Run(() => Settle(triangles)));
    }

    private PigeonFlock Settle(List<Vector3> wall)
    {
        var place = new PigeonPlace((x, z) => grade.Height(Middle + new Vector3(x, 0, z)), 1.8f);
        static float FromWall(float x, float z) => BoudhaPlan.FromWall(x + Middle.X - Stupa.X, z + Middle.Z - Stupa.Z);
        const int n = PigeonPlace.Squares;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                if (FromWall(PigeonPlace.Square(i), PigeonPlace.Square(j)) is < -1.8f or > .5f) place.Raise(i, j, _tops[j * n + i]);
        for (int i = 0; i < wall.Count; i += 3) place.Add(N(wall[i] - Middle), N(wall[i + 1] - Middle), N(wall[i + 2] - Middle), true);
        // Grain is thrown for them in the mouth of the lane, clear of the walkers' way, and further up it.
        place.Finish([new(-.7f, 0, -.9f), new(1f, 0, 5.4f)], (x, z) => FromWall(x, z) > .3f && BoudhaPlan.OnSquare(x + Middle.X - Stupa.X, z + Middle.Z - Stupa.Z), new Random(11));
        return new PigeonFlock(place, Birds, 31);
    }
}
