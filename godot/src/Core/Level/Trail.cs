using System;
using Everest.Physics;

namespace Everest.Core.Level;

/// <summary>
/// A point of the 3D world, in metres: <c>X</c> to the right of the route as it goes up, <c>Y</c> up,
/// and <c>Z</c> back down the route, so the climb goes towards −z. Godot's axes, as three.js's are.
/// </summary>
public readonly record struct Spot(double X, double Y, double Z);

/// <summary>
/// Where the route's line lies in the 3D world, as today's game lays it (`Trail` in
/// src/rendering3d/trail.ts). The slope physics knows the route as a line in a plane, metres across
/// and metres up (`Terrain`); here that plane is bent into a trail that winds from side to side
/// between the towers as the Icefall's does: a point <c>x</c> across the physics' plane is <c>x</c>
/// metres up the valley, and the trail's centre there is <see cref="Aside"/> to the right.
/// Everything the physics places, the climbers, the ropes and the ladders, goes into the world
/// through <see cref="Place"/>. The snow's prints are kept on a map that follows the trail
/// (<see cref="PrintMap"/>): a point of it is <c>u</c> metres to the right of the trail's centre and
/// <c>v</c> metres up the valley, so the map is as narrow as the trail however it winds. Pure: the
/// same route winds the same way on every machine.
/// </summary>
public sealed class Trail
{
    /// <summary>
    /// The bends: how long each is in metres along the valley, how far it swings the trail, and
    /// where in its swing it starts. A long one that takes the route out towards the West Shoulder
    /// low in the Icefall, back across the glacier's middle through the maze and out again under the
    /// Upper Icefall, as the Icefall Doctors' line wanders from one side to the other for the
    /// easiest ground (#366), and a shorter one on it; the trail never turns more than 25° off the
    /// valley's line, as a fixed line doesn't.
    /// </summary>
    private static readonly (double Length, double Swing, double Start)[] Bends = [(210, 10, 3.1), (47, 1.1, 2.3)];

    /// <summary>How far from a camp's end the bends are at their full swing: the camps lie straight.</summary>
    private const double EaseIn = 40;

    public Trail(double span)
    {
        Span = span;
    }

    /// <summary>How far across the physics' plane the route runs, in metres.</summary>
    public double Span { get; }

    /// <summary>How far to the right of the valley's axis the trail's centre is, <paramref name="x"/> metres up it.</summary>
    public double Aside(double x)
    {
        var aside = 0.0;
        foreach (var (length, swing, start) in Bends)
        {
            aside += swing * Math.Sin(2 * Math.PI * x / length + start);
        }
        return aside * Eased(x);
    }

    /// <summary>How much the trail goes to the right for each metre up the valley.</summary>
    public double Drift(double x)
    {
        const double step = 0.25;
        return (Aside(x + step) - Aside(x - step)) / (2 * step);
    }

    /// <summary>
    /// Where a point of the physics' plane is in the world, <paramref name="side"/> metres to the right
    /// of the trail's centre.
    /// </summary>
    public Spot Place(Point point, double side = 0) => new(Aside(point.X) + side, point.Y, -point.X);

    /// <summary>
    /// The way the trail heads at <paramref name="x"/> going up the route, as an angle about the
    /// vertical: 0 looks up the valley, towards −z, and it grows to the left, as a camera's yaw does.
    /// </summary>
    public double Heading(double x) => Math.Atan2(-Drift(x), 1);

    /// <summary>Where a point of the world (<paramref name="x"/>, <paramref name="z"/>) is on the trail's map.</summary>
    public (double U, double V) ToMap(double x, double z) => (x - Aside(-z), -z);

    /// <summary>Where a point of the trail's map is in the world.</summary>
    public (double X, double Z) FromMap(double u, double v) => (u + Aside(v), -v);

    /// <summary>The bends' share of their swing: none at the route's ends, all of it past the camps.</summary>
    private double Eased(double x)
    {
        var fromEnd = Math.Min(x, Span - x);
        var share = Math.Clamp(fromEnd / EaseIn, 0, 1);
        return share * share * (3 - 2 * share);
    }
}
