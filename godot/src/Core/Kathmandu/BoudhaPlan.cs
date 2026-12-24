using System;

namespace Everest.Core.Kathmandu;

/// <summary>The ground plan and heights of the Boudhanath Stupa, one game metre to a real one. Everything that has to
/// keep clear of the stupa, or go round it, reads its size here. Distances are from the stupa's centre, x east and
/// z south, heights from the plaza. Where the numbers come from: docs/kathmandu-boudhanath.md.</summary>
internal static class BoudhaPlan
{
    /// <summary>The wheel wall is a regular polygon with a side towards each quarter of the sky.</summary>
    internal const int Sides = 16;
    /// <summary>From the centre to the middle of a side's outer face, and how thick the wall is there.</summary>
    internal const float Wall = 47.6f, Thick = 1.25f, WallHigh = 2.15f;
    /// <summary>The middle of the path walked round the stupa, and the band the pilgrims keep to.</summary>
    internal const float Kora = 52, KoraIn = 50.6f, KoraOut = 54.6f;
    /// <summary>The ring of houses: their fronts, their backs, and how many there would be without the lanes.</summary>
    internal const float Fronts = 57.6f, Deep = 7.8f, Backs = Fronts + Deep;
    internal const int Houses = 44;
    /// <summary>Grey stone along the wall, brick from there to the houses.</summary>
    internal const float Stone = 50.8f, Paved = 67;
    /// <summary>Half the width of the four lanes that lead in, and how far out they reach.</summary>
    internal const float Lane = 4, LaneEnd = 88;
    /// <summary>The way in through the wall, on the north side: half its width.</summary>
    internal const float Gate = 1.7f;

    /// <summary>The three plinths: how far a side stands out, half its width, the corner between, and the top.</summary>
    internal readonly record struct Plinth(float Out, float Half, float Corner, float Top);
    internal static readonly Plinth[] Plinths = [new(40.3f, 20.5f, 32.9f, 2.1f), new(31.1f, 15.5f, 25.8f, 3.95f), new(24.6f, 11.3f, 20.7f, 5.8f)];

    /// <summary>The foot of the dome, the harmika's square and where it stands, the first of the thirteen steps, the parasol, the very top.</summary>
    internal const float DomeFoot = 8.3f, DomeRadius = 17.2f, DomeHigh = 10.6f, Harmika = 8, HarmikaFoot = 18.4f, Spire = 23.1f, Parasol = 32.6f, Finial = 37.4f;

    private const float Slice = 2 * MathF.PI / Sides;

    /// <summary>How far a point lies outside the wheel wall's outer face. Negative within.</summary>
    internal static float FromWall(float x, float z)
    {
        float angle = MathF.Atan2(x, z);
        float off = angle - MathF.Round(angle / Slice) * Slice;
        return MathF.Sqrt(x * x + z * z) * MathF.Cos(off) - Wall;
    }

    /// <summary>Whether a point is on one of the lanes that lead in from the streets round the precinct.</summary>
    internal static bool OnLane(float x, float z, float margin = 0)
    {
        float along = MathF.Max(MathF.Abs(x), MathF.Abs(z)), across = MathF.Min(MathF.Abs(x), MathF.Abs(z));
        return across < Lane + margin && along > Fronts - 2 && along < LaneEnd;
    }

    /// <summary>Whether a point is on the square or a lane, and which paving it has there.</summary>
    internal static bool OnSquare(float x, float z) => x * x + z * z < Paved * Paved || OnLane(x, z);
    internal static bool OnStone(float x, float z) => x * x + z * z < Stone * Stone;

    /// <summary>Whether a point is over a plinth: a cross with one step in each corner.</summary>
    internal static bool OnPlinth(in Plinth p, float x, float z)
    {
        float a = MathF.Abs(x), b = MathF.Abs(z);
        return a < p.Out && b < p.Half || b < p.Out && a < p.Half || a < p.Corner && b < p.Corner;
    }

    /// <summary>The bearing of the next point on the way round, clockwise seen from above: the stupa stays on the
    /// walker's right. Bearings run from the south towards the east.</summary>
    internal static float Onward(float bearing, float metres, float radius) => bearing - metres / radius;
}
