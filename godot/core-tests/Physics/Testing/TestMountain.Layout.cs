using System.Text.Json;
using Everest.Simulation;

namespace Everest.Physics.Testing;

// The sections laid out on a test mountain, and the scenarios they start (#414).
public sealed partial class TestMountain
{
    /// <summary>A scenario: the seed, and who climbs, in the layout's order.</summary>
    public static Scenario Scenario(double seed, SlopeLayout layout) =>
        new(
            seed,
            [.. layout.Climbers.Select(climber => climber.Id)],
            new Dictionary<string, JsonElement> { [SlopePhysics.RuleName] = SlopePhysics.StartState(layout) });

    /// <summary>A section on this ground, with these climbers, ropes and ladders, drawn at life size
    /// unless <paramref name="altitude"/> says otherwise, and its <paramref name="ice"/>, if
    /// any.</summary>
    public SlopeLayout Layout(
        IReadOnlyList<ClimberLayout> climbers,
        IReadOnlyList<RopeLayout>? ropes = null,
        IReadOnlyList<LadderLayout>? ladders = null,
        SectionAltitude? altitude = null,
        IReadOnlyList<Stretch>? ice = null) =>
        new(
            Ground,
            altitude ?? LifeSize,
            ropes ?? [],
            ladders ?? [],
            climbers,
            Ice: ice is null || ice.Count == 0 ? null : ice);

    /// <summary>The ends' altitudes with the ground drawn at life size: <see cref="Foot"/>, and the
    /// rise above it.</summary>
    private SectionAltitude LifeSize
    {
        get
        {
            var terrain = Terrain;
            var rise = terrain.Point(terrain.Length).Y - terrain.Point(0).Y;
            return new SectionAltitude(Foot, Foot + rise);
        }
    }
}
