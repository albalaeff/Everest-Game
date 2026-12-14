using Everest.Core.Climbers;
using Everest.Core.Hazards;
using Everest.Core.Level;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Hazards;

/// <summary>Ice as the hazards cut it (<see cref="IceMesh"/>): closed pieces, whatever cuts them,
/// whose volumes add up to what was cut.</summary>
public class IceMeshTests
{
    /// <summary>Whether <paramref name="mesh"/> is closed all round, but for gaps of
    /// <paramref name="gaps"/> square metres at most: the ice it holds is the same reckoned from
    /// anywhere, where a hole would let it change as the mesh moves, by the hole's area times how far.
    /// A face a cut closed may meet its neighbours at a point along their edge rather than at its
    /// corners (Earcut leaves out the points of an edge on a line), which leaves it as closed; where the
    /// tower's surface folds through itself, a twist in the break is undone and leaves a hair's gap.</summary>
    private static bool Closed(IceMesh mesh, double gaps = 1e-9)
    {
        var shift = new V3(100, -50, 30);
        var moved = mesh.Moved(Affine.Translation(shift.X, shift.Y, shift.Z)).Volume;
        return Math.Abs(mesh.Volume - moved) <= gaps * shift.Length;
    }

    [Fact]
    public void ABoxCutAslantIsTwoClosedPiecesAsBigAsItTogether()
    {
        var box = IceMesh.Box(new V3(1, 2, 1.5));
        var normal = new V3(0.3, 1, -0.2).Normalized();
        var (under, over) = box.Cut(normal, 0.4, 0.5);

        Assert.True(Closed(box));
        Assert.True(Closed(under));
        Assert.True(Closed(over));
        Assert.Equal(box.Volume, under.Volume + over.Volume, 9);
        Assert.All(under.Points, point => Assert.True(point.Dot(normal) <= 0.4 + 1e-9));
        Assert.All(over.Points, point => Assert.True(point.Dot(normal) >= 0.4 - 1e-9));
        // The break as fresh as it's asked to be, the box's own faces as they were.
        Assert.Contains(under.Fresh, fresh => fresh == 0.5);
        Assert.Contains(over.Fresh, fresh => fresh == 0.5);
        Assert.Contains(under.Fresh, fresh => fresh == 1);
    }

    [Fact]
    public void ATowersIceCutAgainAndAgainStaysClosedAndAddsUp()
    {
        var shapes = SeracField.Shapes(Icefall.Seed, SeracField.Fine);
        var random = SeededRandom.FromSeed(31);
        foreach (var shape in shapes.Take(4))
        {
            var tower = IceMesh.Of(shape, HazardTowers.Matrix(new V3(3, -1, -40), new V3(1, 0, 0.2), 6, 18, 5, 0.1));
            Assert.True(Closed(tower));
            var pieces = new List<IceMesh> { tower };
            for (var cut = 0; cut < 3; cut++)
            {
                var way = new V3(random.Fraction() - 0.5, random.Fraction() - 0.5, random.Fraction() - 0.5).Normalized();
                var through = tower.Middle + new V3(random.Fraction() - 0.5, (random.Fraction() - 0.5) * 6, random.Fraction() - 0.5);
                pieces = [.. pieces.SelectMany(piece =>
                {
                    var (a, b) = piece.Cut(way, way.Dot(through));
                    return new[] { a, b };
                }).Where(piece => piece.Triangles > 0)];
            }
            Assert.True(pieces.Count >= 4);
            Assert.All(pieces, piece => Assert.True(Closed(piece, 5e-4)));
            Assert.Equal(tower.Volume, pieces.Sum(piece => piece.Volume), 3);
        }
    }

    [Fact]
    public void AChipIsAClosedLumpOfIceAboutItsMiddle()
    {
        var chip = IceMesh.Chip(0.4, SeededRandom.FromSeed(5));

        Assert.True(Closed(chip));
        Assert.True(chip.Volume > 0);
        Assert.True(chip.Middle.Length < 0.1);
    }
}
