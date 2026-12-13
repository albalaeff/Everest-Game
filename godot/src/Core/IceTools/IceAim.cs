using System;
using Everest.Physics;

namespace Everest.Core.IceTools;

/// <summary>What the aim reads of the ground: the physics' line, by how far along it (a
/// <see cref="Terrain"/> is one, through <see cref="TerrainGround"/>).</summary>
public interface IAimedGround
{
    double Length { get; }

    Point Point(double along);

    /// <summary>How far along the ground the next corner the way <paramref name="way"/> points is, or its end.</summary>
    double CornerAhead(double along, int way);
}

/// <summary>The physics' own ground, as the aim reads it.</summary>
public sealed class TerrainGround(Terrain terrain) : IAimedGround
{
    public double Length => terrain.Length;

    public Point Point(double along) => terrain.Point(along);

    public double CornerAhead(double along, int way) => terrain.CornerAhead(along, way);
}

/// <summary>Where a look meets the ground: the point of the physics' line, how far along it, and how
/// far from the eyes, in metres.</summary>
public readonly record struct Gazed(double X, double Y, double Along, double Distance);

/// <summary>
/// Where the climber's eyes meet the ground in front of them (#344, today's <c>IceAim</c>): where the
/// tool their hand swings goes. The physics knows the ground as a line in a plane, and the picture
/// bends that plane into the trail by sliding each point of it sideways (<c>Trail.Place</c>): a point
/// of the world is as far up the valley as its <c>−z</c>, the plane's <c>x</c>, and as high as its
/// <c>y</c>, whatever it is to the side. So a look cast from the eyes meets the ground where its
/// shadow on the plane, the same ray with its sideways part left out, meets the line, within the
/// trodden trail's width, where the ground is the line to the millimetre. Pure.
/// </summary>
public sealed class IceAim(IAimedGround ground, double reach = IceAim.Reach)
{
    /// <summary>How far from the eyes a look is followed, in metres: past an arm's reach with a tool.</summary>
    public const double Reach = 2.6;

    /// <summary>How far of the line, along it, is looked over behind the climber and ahead of them.</summary>
    private const double Behind = 4;
    private const double Ahead = 10;
    private const double Exact = 1e-12;

    /// <summary>
    /// The first point where a look meets the line, near the climber <paramref name="near"/> metres
    /// along it: from the eyes <paramref name="eye"/>, a point of the plane, along
    /// <paramref name="look"/>, the look's direction in the world with its sideways part left out (its
    /// <c>−z</c> and its <c>y</c>, from a direction one metre long), within reach. None where the look
    /// meets nothing so near.
    /// </summary>
    public Gazed? Gaze(double near, Point eye, Point look)
    {
        var from = Math.Max(near - Behind, 0);
        var to = Math.Min(near + Ahead, ground.Length);
        Gazed? best = null;
        var along = from;
        var start = ground.Point(along);
        while (along < to)
        {
            var next = Math.Min(ground.CornerAhead(along, 1), to);
            if (next <= along)
            {
                break;
            }
            var end = ground.Point(next);
            if (Cross(eye, look, start, end) is { } hit && hit.T <= reach && (best is null || hit.T < best.Value.Distance))
            {
                best = new Gazed(
                    start.X + (end.X - start.X) * hit.S,
                    start.Y + (end.Y - start.Y) * hit.S,
                    along + (next - along) * hit.S,
                    hit.T);
            }
            along = next;
            start = end;
        }
        return best;
    }

    /// <summary>Whether a look from <paramref name="eye"/> along <paramref name="look"/> goes over
    /// <paramref name="lip"/>, the top of a face, within reach: from below, where the flat beyond it
    /// can't be seen, the pick is swung over it.</summary>
    public bool Over(Point eye, Point look, Point lip)
    {
        var across = lip.X - eye.X;
        if (Math.Abs(look.X) < Exact || across / look.X < 0)
        {
            return false;
        }
        var t = across / look.X;
        return t <= reach && eye.Y + t * look.Y >= lip.Y;
    }

    /// <summary>Where the ray from <paramref name="eye"/> along <paramref name="look"/> crosses the
    /// segment from <paramref name="start"/> to <paramref name="end"/>: how far along the ray, and the
    /// share of the segment; none where it misses or runs beside.</summary>
    private static (double T, double S)? Cross(Point eye, Point look, Point start, Point end)
    {
        var ex = end.X - start.X;
        var ey = end.Y - start.Y;
        var across = look.X * ey - look.Y * ex;
        if (Math.Abs(across) < Exact)
        {
            return null;
        }
        var ax = start.X - eye.X;
        var ay = start.Y - eye.Y;
        var t = (ax * ey - ay * ex) / across;
        var s = (ax * look.Y - ay * look.X) / across;
        return t >= 0 && s >= 0 && s <= 1 ? (t, s) : null;
    }
}
