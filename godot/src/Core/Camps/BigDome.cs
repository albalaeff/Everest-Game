using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;

namespace Everest.Core.Camps;

/// <summary>
/// A big dome in 3D (#454, today's <c>BigDome</c>, #314), the 2D picture's: Base Camp's mess tent,
/// which a climber stands up in, and other teams' like it. Its middle on the ground at the origin,
/// its door to +z: a dome as wide and as high as the knowledge base has it, the 2D side view's
/// outline turned round, in gold panels between seams, with a grey door, two windows, a stove's
/// chimney through its top and four guy lines out to rocks.
/// </summary>
public sealed class BigDome(double width, double height)
{
    /// <summary>How finely it's cut: so many steps round it, and up it.</summary>
    private const int Round = 48;
    private const int Up = 16;
    /// <summary>Its door: how far round it reaches each side of the middle, in radians, and how high.</summary>
    private static readonly (double Half, double High) Door = (0.42, 1.52);
    /// <summary>Its windows: how far round from the door, how high up as shares of the dome.</summary>
    private static readonly (double Round, double Up)[] Windows = [(1.15, 0.52), (-1.15, 0.52)];
    private const double Window = 0.17;

    /// <summary>How high the dome stands: its cloth over its poles.</summary>
    public double Tall => height + 0.06;

    /// <summary>Where its lantern hangs, in its own frame.</summary>
    public V3 Lamp => new(0, Tall * 0.62, 0);

    /// <summary>A point of the dome: <paramref name="round"/> radians round from its door,
    /// <paramref name="up"/> of the way from its foot to its top.</summary>
    public V3 At(double round, double up)
    {
        var angle = up * Math.PI / 2;
        var radius = width / 2 * Math.Cos(angle);
        return new V3(radius * Math.Sin(round), Tall * Math.Pow(Math.Sin(angle), 0.86), radius * Math.Cos(round));
    }

    /// <summary>Its cloth, gold, the door grey and the windows dark, the valance along its foot;
    /// cut <paramref name="finer"/> times as finely as today's each way, for the edges of its door
    /// and its windows to be sharp near.</summary>
    public Geometry Cloth(int colour = CampColours.Tent, int finer = 1)
    {
        var rounds = Round * finer;
        var ups = Up * finer;
        var count = (rounds + 1) * (ups + 1);
        var positions = new float[count * 3];
        var colours = new float[count * 3];
        var gold = Colours.Linear(colour);
        var grey = Colours.Linear(CampColours.TentPorch);
        var dark = Colours.Linear(CampColours.TentInside);
        var valance = Colours.Linear(CampColours.TentValance);
        for (var i = 0; i <= rounds; i++)
        {
            var round = (double)i / rounds * 2 * Math.PI - Math.PI;
            for (var j = 0; j <= ups; j++)
            {
                var up = (double)j / ups;
                var point = At(round, up);
                var paint = gold;
                var across = round / Door.Half;
                if (Math.Abs(across) < 1 && point.Y < Door.High * Math.Sqrt(1 - across * across))
                {
                    paint = grey;
                }
                foreach (var window in Windows)
                {
                    var centre = At(window.Round, window.Up);
                    if (point.DistanceTo(centre) < Window)
                    {
                        paint = dark;
                    }
                }
                if (point.Y < 0.07)
                {
                    paint = valance;
                }
                var index = 3 * (i * (ups + 1) + j);
                (positions[index], positions[index + 1], positions[index + 2]) = ((float)point.X, (float)point.Y, (float)point.Z);
                (colours[index], colours[index + 1], colours[index + 2]) = ((float)paint.X, (float)paint.Y, (float)paint.Z);
            }
        }
        var indices = new List<int>();
        for (var i = 0; i < rounds; i++)
        {
            for (var j = 0; j < ups; j++)
            {
                var a = i * (ups + 1) + j;
                var b = a + ups + 1;
                indices.AddRange([a, b, a + 1, a + 1, b, b + 1]);
            }
        }
        var geometry = new Geometry()
            .Set(Geometry.Position, positions, 3)
            .Set(TentCloth.ColourChannel, colours, 3);
        geometry.Index = [.. indices];
        Shapes.ComputeNormals(geometry);
        return geometry;
    }

    /// <summary>Its trim: the seams of its panels, lines of longitude meeting at the top and two
    /// rings round it, the zip round its door, the chimney, and its guy lines out to their rocks;
    /// <paramref name="ground"/> is how high the ground is at a point of its own frame. The rocks
    /// are drawn in code unless <paramref name="drawStones"/> is false, where the scanned rocks'
    /// models stand at <see cref="Stones"/> instead.</summary>
    public Geometry Trim(Func<double, double, double> ground, bool drawStones = true)
    {
        var solid = new CampSolid();
        for (var seam = 0; seam < 8; seam++)
        {
            var round = seam / 8.0 * 2 * Math.PI + Math.PI / 8;
            var line = Enumerable.Range(0, 13).Select(step => Lifted(round, step / 12.0)).ToArray();
            solid.Piece(TentCloth.Tube(line, 0.012, 24), CampColours.TentSeam);
        }
        foreach (var up in new[] { 0.42, 0.74 })
        {
            var ring = Enumerable.Range(0, 49).Select(step => Lifted(step / 48.0 * 2 * Math.PI, up)).ToArray();
            solid.Piece(TentCloth.Tube(ring, 0.01, 72), CampColours.TentSeam);
        }
        var zip = Enumerable.Range(0, 17).Select(step =>
        {
            var across = -1 + step / 8.0;
            var y = Door.High * 0.97 * Math.Sqrt(Math.Max(1 - across * across, 0));
            return At(across * Door.Half * 0.96, UpAt(y)) * 1.012;
        }).ToArray();
        solid.Piece(TentCloth.Tube(zip, 0.008, 32), CampColours.TentZip);
        solid.Tube(CampColours.TentPorchShade, new Placing(new V3(0, Tall + 0.06, -0.05), new V3(0.13, 0.2, 0.13)), 1, 12)
            .Tube(CampColours.Steel, new Placing(new V3(0, Tall + 0.3, -0.05), new V3(0.1, 0.36, 0.1)), 1, 12)
            .Tube(0x2a2d33, new Placing(new V3(0, Tall + 0.5, -0.05), new V3(0.18, 0.03, 0.18)), 0.6, 12);
        foreach (var (round, peg) in Pegs(ground))
        {
            var from = Lifted(round, 0.58);
            solid.Piece(TentCloth.Tube([from, from.Lerp(peg, 0.5), peg], 0.003, 6), CampColours.GuyLine);
            if (drawStones)
            {
                solid.Ball(CampColours.Rock, new Placing(new V3(peg.X, peg.Y - 0.05, peg.Z), new V3(0.22, 0.13, 0.18)), 7);
            }
        }
        return solid.Build();
    }

    /// <summary>The rocks its guy lines are tied to, in its own frame, on the ground
    /// <paramref name="ground"/> has: each as big as the rock drawn in code, turned its own way.</summary>
    public IReadOnlyList<Stone> Stones(Func<double, double, double> ground) =>
        [.. Pegs(ground).Select(peg => new Stone(peg.At with { Y = peg.At.Y - 0.1 }, 0.3, peg.Round * 2.3))];

    /// <summary>Where its four guy lines are tied, round it a metre out from its foot.</summary>
    private IEnumerable<(double Round, V3 At)> Pegs(Func<double, double, double> ground)
    {
        foreach (var round in new[] { Math.PI / 4, 3 * Math.PI / 4, 5 * Math.PI / 4, 7 * Math.PI / 4 })
        {
            var out_ = width / 2 + 1.1;
            var pegX = out_ * Math.Sin(round);
            var pegZ = out_ * Math.Cos(round);
            yield return (round, new V3(pegX, ground(pegX, pegZ) + 0.1, pegZ));
        }
    }

    /// <summary>A point of the dome a little out of its cloth, for what's sewn on it.</summary>
    private V3 Lifted(double round, double up)
    {
        var point = At(round, up);
        var out_ = new V3(point.X, point.Y - Tall * 0.2, point.Z).Normalized();
        return point + out_ * 0.01;
    }

    /// <summary>How far up the dome a height is, as a share of the way from its foot to its top.</summary>
    private double UpAt(double y)
    {
        var share = Math.Min(Math.Max(y / Tall, 0), 1);
        return 2 / Math.PI * Math.Asin(Math.Pow(share, 1 / 0.86));
    }
}
