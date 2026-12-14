using Everest.Core.Climbers;
using Everest.Core.Hazards;
using Everest.Core.Level;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Hazards;

/// <summary>The towers standing over the route's serac stretches (<see cref="HazardTowers"/>).</summary>
public class HazardTowersTests
{
    private static readonly IReadOnlyList<HazardZone> Zones = HazardsPlace.Hazards.Zones;

    private static IReadOnlyList<HazardTower> Stand(IEnumerable<HazardZone>? events = null) =>
        HazardTowers.Stand(Zones, events ?? [], HazardsPlace.Physics.Terrain, HazardsPlace.Trail, HazardsPlace.Height, HazardsPlace.Crossed);

    private static double Level(V3 a, V3 b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    [Fact]
    public void TowersStandOverEverySeracStretchBesideTheTrailAndLeanOutOverIt()
    {
        var towers = Stand();
        var seracs = Zones.Where(zone => zone.Kind == HazardKind.Serac).ToList();

        Assert.NotEmpty(seracs);
        foreach (var zone in seracs)
        {
            var over = towers.Where(tower => tower.Over == zone.Id).ToList();
            Assert.True(over.Count >= HazardTowers.Fewest, $"{zone.Id}: {over.Count} towers");
            Assert.All(over, tower =>
            {
                Assert.InRange(tower.Along, zone.From, zone.To);
                Assert.DoesNotContain(HazardsPlace.Crossed, span => tower.Along > span.From + 0.25 && tower.Along < span.To - 0.25);
                // Its foot clear of the trail by its half and the level's margin, and not far off.
                var half = Math.Max(tower.Width, tower.Depth) / 2;
                Assert.InRange(Level(tower.Foot, tower.Trail), half + HazardTowers.Clear, half + HazardTowers.Clear + 1.2);
                // Leaning out towards the trail.
                var toTrail = new V3(tower.Trail.X - tower.Foot.X, 0, tower.Trail.Z - tower.Foot.Z).Normalized();
                Assert.True(tower.Out.Dot(toTrail) > 0.99);
                Assert.InRange(tower.Height, 12, 45);
            });
        }
    }

    [Fact]
    public void ATowersIceStandsOnTheGroundNotOverItAndRisesHighAboveTheTrail()
    {
        var shapes = SeracField.Shapes(Icefall.Seed, SeracField.Fine);
        foreach (var tower in Stand())
        {
            var (low, high, _) = IceMesh.Of(shapes[tower.Shape], tower.Matrix).Bounds();
            var ground = HazardsPlace.Height(tower.Foot.X, tower.Foot.Z);
            Assert.True(low.Y < ground, $"{tower.Over} at {tower.Along:F1}: its foot {low.Y:F2} over the ground {ground:F2}");
            Assert.True(high.Y > tower.Trail.Y + 10, $"{tower.Over} at {tower.Along:F1}: its top {high.Y:F2} over the trail {tower.Trail.Y:F2}");
        }
    }

    [Fact]
    public void TheyStandTheSameEveryClimb()
    {
        var first = Stand();
        var again = Stand();

        Assert.Equal(first.Select(tower => (tower.Over, tower.Along, tower.Foot, tower.Shape)), again.Select(tower => (tower.Over, tower.Along, tower.Foot, tower.Shape)));
        Assert.Equal(first.SelectMany(tower => tower.Matrix), again.SelectMany(tower => tower.Matrix));
    }

    [Fact]
    public void ATrainingCollapseOnAStretchFallsFromATowerRightOverItAndOneOffThemHasItsOwn()
    {
        var field = Zones.Single(zone => zone.Id == "football-field");
        var on = new HazardEvent("training-on", HazardKind.Serac, field.From + 10, field.From + 14, 30);
        // Off the stretches, where the trail goes on foot.
        var off = new HazardEvent("training-off", HazardKind.Serac, 255, 259, 30);

        var towers = Stand([on, off]);

        Assert.Contains(towers, tower => tower.Over == "football-field" && Math.Abs(tower.Along - (on.From + on.To) / 2) < 1e-9);
        var own = Assert.Single(towers, tower => tower.Over == "training-off");
        Assert.Equal(257, own.Along, 9);
        Assert.Equal(Stand().Count(tower => tower.Over == "football-field"), towers.Count(tower => tower.Over == "football-field"));
    }
}
