using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Core.Level;

namespace Everest.Core.Camps;

/// <summary>One of a camp's own tents where it stands (#454): which camp's and which of its tents,
/// in the route's order; the stake at its vestibule's point, on its pad; the way in from its door,
/// about the vertical, as a camera's yaw is (0 looks up the valley); and whether it stands on Base
/// Camp's rubble or on snow. Where the route pitches it is <c>TentPitch</c>'s (#452).</summary>
public sealed record TentStand(string Camp, int Index, V3 At, double Heading, bool Rubble);

/// <summary>Base Camp's big dome where it stands: its middle, and the way in from its door.</summary>
public sealed record DomeStand(V3 At, double Heading);

/// <summary>Another expedition's tent: where it stands (a tent by its vestibule's stake, a dome by
/// its middle) and its way in, its colour (sRGB), whether it's lit from inside at night, and
/// whether it's a big dome, a team's mess tent, rather than a climbers' tent.</summary>
public sealed record FarStand(V3 At, double Heading, int Colour, bool Lit, bool Big);

/// <summary>A tent's frame in the world.</summary>
public static class TentFrame
{
    /// <summary>A tent's own frame into the world: its ground at <paramref name="at"/>, turned
    /// <paramref name="heading"/> about the vertical.</summary>
    public static Affine World(V3 at, double heading) => Affine.Compose(at, Quat.FromEuler(0, heading, 0), V3.One);
}

/// <summary>Where the camps stand (#454): each camp's own tents, Base Camp's big dome (none where
/// there's no Base Camp), the other expeditions' tents round both camps, and how high the ground is
/// at a point of the world, under the guy lines' stones and stakes and the dome's trim.</summary>
public sealed record CampSite(IReadOnlyList<TentStand> Tents, DomeStand? Dome, IReadOnlyList<FarStand> Far, Func<double, double, double> Ground)
{
    /// <summary>One of the camps' own tents, by its camp and which of its tents it is.</summary>
    public TentStand? Tent(string camp, int index) => Tents.FirstOrDefault(tent => tent.Camp == camp && tent.Index == index);

    /// <summary>The camps where the level pitches them (<see cref="TentPitch"/>, #452), on the ground
    /// as it's drawn.</summary>
    public static CampSite Of(TentPitch pitch, Func<double, double, double> ground) => new(
        [.. pitch.Tents.Select(tent => new TentStand(tent.Camp, tent.Index, At(tent.At), tent.Heading, tent.Rubble))],
        pitch.Dome is { } dome ? new DomeStand(At(dome.At), dome.Heading) : null,
        [.. pitch.Far.Select(far => new FarStand(At(far.At), far.Heading, far.Colour, far.Lit, far.Big))],
        ground);

    private static V3 At(Spot spot) => new(spot.X, spot.Y, spot.Z);
}

/// <summary>The other expeditions' tents in the groups they stand in, for each group to be drawn
/// at its own fineness by how near it is (#454): a team's row of tents of one colour, or the mess
/// domes round a camp, each of a group within <c>apart</c> of another of it.</summary>
public static class FarTeams
{
    /// <summary>The groups of <paramref name="stands"/>: tents of a colour, or domes, each within
    /// <paramref name="apart"/> metres of another of its group across the ground, in the order
    /// their first tents come.</summary>
    public static IReadOnlyList<IReadOnlyList<FarStand>> Of(IEnumerable<FarStand> stands, double apart)
    {
        var groups = new List<List<FarStand>>();
        foreach (var stand in stands)
        {
            var near = groups.Where(group => group.Any(other => Same(other, stand) && V8.Hypot(other.At.X - stand.At.X, other.At.Z - stand.At.Z) <= apart)).ToList();
            if (near.Count == 0)
            {
                groups.Add([stand]);
                continue;
            }
            // A tent between two groups joins them.
            near[0].Add(stand);
            foreach (var other in near.Skip(1))
            {
                near[0].AddRange(other);
                groups.Remove(other);
            }
        }
        return groups;
    }

    /// <summary>The middle of a group, among its tents' stakes.</summary>
    public static V3 Middle(IReadOnlyList<FarStand> group) => group.Aggregate(new V3(0, 0, 0), (sum, stand) => sum + stand.At) / group.Count;

    private static bool Same(FarStand one, FarStand other) => one.Big == other.Big && (one.Big || one.Colour == other.Colour);
}
