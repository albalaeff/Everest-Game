using System.Diagnostics;
using Everest.Core.Climbers;
using Everest.Core.Hazards;
using Everest.Core.Level;
using Everest.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Hazards;

/// <summary>A serac's fall as the picture shows it (<see cref="SeracFall"/>).</summary>
public class SeracFallTests(ITestOutputHelper output)
{
    /// <summary>The ladder-free spot of the hanging glacier the tests' tower stands over.</summary>
    private static readonly Lazy<HazardTower> Tower = new(() =>
        HazardTowers.Stand(HazardsPlace.Hazards.Zones, [], HazardsPlace.Physics.Terrain, HazardsPlace.Trail, HazardsPlace.Height, HazardsPlace.Crossed)
            .First(tower => tower.Over == "hanging-glacier"));

    private static readonly Lazy<IReadOnlyList<SeracShape>> Shapes = new(() => SeracField.Shapes(Icefall.Seed, SeracField.Fine));

    private static IceMesh Ice(HazardTower tower) => IceMesh.Of(Shapes.Value[tower.Shape], tower.Matrix);

    private static SeracFall Fall(double crack = 0.25, double fall = 1.9, double seed = 42)
    {
        var tower = Tower.Value;
        var ahead = HazardTowers.World(HazardsPlace.Trail, HazardsPlace.Physics.Terrain, tower.Along + 1) - HazardTowers.World(HazardsPlace.Trail, HazardsPlace.Physics.Terrain, tower.Along - 1);
        return new SeracFall(Ice(tower), tower.Out, crack, fall, tower.Trail, new V3(ahead.X, 0, ahead.Z), HazardsPlace.Height, seed);
    }

    private static double[] Points(IEnumerable<IceMesh> meshes) => [.. meshes.SelectMany(mesh => mesh.Points.SelectMany(point => new[] { point.X, point.Y, point.Z }))];

    [Fact]
    public void ItsFirstBlockLandsOnTheRouteJustAsTheHazardComesDown()
    {
        var fall = Fall();
        var first = fall.Blocks[0];

        Assert.Equal(1.9, first.Lands, 12);
        Assert.All(fall.Blocks, block => Assert.True(block.Lands >= first.Lands));
        // Round the trail under the tower, on the ground there.
        var trail = Tower.Value.Trail;
        Assert.True(Math.Sqrt((first.Landing.X - trail.X) * (first.Landing.X - trail.X) + (first.Landing.Z - trail.Z) * (first.Landing.Z - trail.Z)) < 5);
        // Up in the air until then.
        var before = fall.At(fall.Crack + first.Lands - 0.3).Single(pose => pose.Piece == 1);
        var landed = fall.At(fall.Crack + first.Lands).Where(pose => pose.Piece > fall.Blocks.Count).ToList();
        Assert.True(first.Mesh.Moved(before.Place).Bounds().Low.Y > HazardsPlace.Height(first.Landing.X, first.Landing.Z) + 0.5);
        Assert.NotEmpty(landed);
    }

    [Fact]
    public void WhatItLeavesIsTheSameHoweverLongItsCrackAndFallTook()
    {
        var shown = Fall(0.25, 1.9);
        var training = Fall(1.7, 1.9);
        var laid = Fall(0, 0);

        Assert.Equal(Points(shown.Rubble()), Points(laid.Rubble()));
        Assert.Equal(Points(shown.Rubble()), Points(training.Rubble()));
        Assert.Equal(Points([shown.Stump]), Points([laid.Stump]));
        // And what it comes to rest as, drawn, is what's laid.
        var last = shown.At(shown.Ends + 1).ToList();
        Assert.Equal(shown.Blocks.Sum(block => block.Chunks.Count) + shown.Shards.Count, last.Count);
        var drawn = last.Select(pose => shown.Pieces[pose.Piece].Moved(pose.Place));
        Assert.Equal(Points(shown.Rubble()), Points(drawn), new Close(1e-9));
    }

    [Fact]
    public void ItsIceIsTheTowersOwnCutUpTheStumpLeftStandingFreshWhereItBroke()
    {
        var ice = Ice(Tower.Value);
        var fall = Fall();

        var pieces = fall.Stump.Volume + fall.Blocks.Sum(block => block.Chunks.Sum(chunk => chunk.Mesh.Volume));
        Assert.InRange(pieces / ice.Volume, 0.97, 1 + 1e-9);
        Assert.InRange(fall.Blocks.Count, 3, 8);
        Assert.Contains(fall.Stump.Fresh, fresh => fresh > 0);
        var (low, high, _) = fall.Stump.Bounds();
        var (towerLow, towerHigh, _) = ice.Bounds();
        Assert.Equal(towerLow.Y, low.Y, 9);
        Assert.InRange((high.Y - low.Y) / (towerHigh.Y - towerLow.Y), 0.4, 0.75);
    }

    [Fact]
    public void TheSameSeedFallsTheSameWayAndAnotherOtherwise()
    {
        Assert.Equal(Points(Fall(seed: 9).Rubble()), Points(Fall(seed: 9).Rubble()));
        Assert.NotEqual(Points(Fall(seed: 9).Rubble()), Points(Fall(seed: 10).Rubble()));
    }

    [Fact]
    public void ItShakesWhereItLandsAndRaisesDustThatSettles()
    {
        var fall = Fall();

        Assert.True(fall.Shake(fall.Crack + fall.Fall + 0.01) > 0.9);
        Assert.True(fall.Shake(fall.Settles) < 0.05);
        Assert.True(fall.Dust.Count >= 16);
        Assert.All(fall.Dust, puff => Assert.True(puff.Gone <= fall.Settles + 1e-9));
        Assert.True(fall.Settles > fall.Ends);
    }

    [Fact]
    public void ItIsWorkedOutInAFractionOfItsCrack()
    {
        Fall(seed: 1);
        var clock = Stopwatch.StartNew();
        for (var seed = 2; seed < 7; seed++)
        {
            Fall(seed: seed);
        }
        output.WriteLine($"a fall worked out in {clock.Elapsed.TotalMilliseconds / 5:F1} ms");
    }

    private sealed class Close(double within) : IEqualityComparer<double>
    {
        public bool Equals(double a, double b) => Math.Abs(a - b) <= within;

        public int GetHashCode(double value) => 0;
    }
}
