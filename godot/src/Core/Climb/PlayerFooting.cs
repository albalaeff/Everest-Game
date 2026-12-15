using Everest.Core.Level;
using Everest.Physics;

namespace Everest.Core.Climb;

/// <summary>The glacier's ground off the trail, as the picture builds it (today's `FreeFooting`, #338):
/// #452's drawn ground hands one in once the level is built.</summary>
public interface IFreeFooting
{
    /// <summary>Whether a step from <paramref name="from"/> to <paramref name="to"/> on the physics'
    /// plane is clear, <paramref name="side"/> metres to the right of the trail's middle.</summary>
    bool ClearAlong(Point from, Point to, double side);

    /// <summary>How far to the right of the trail's middle a walk across <paramref name="way"/> from
    /// <paramref name="side"/> at <paramref name="at"/> goes before something's in the way, within
    /// <paramref name="horizon"/> metres.</summary>
    double Reach(Point at, double side, int way, double horizon);

    /// <summary>Where a climber the physics has at <paramref name="at"/>, <paramref name="side"/>
    /// metres to the right of the trail's middle, stands in the world: on the ground as it's drawn.</summary>
    Spot Spot(Point at, double side);
}

/// <summary>
/// Where the player stands across the glacier, as the physics has them, and the glacier's ground
/// around them as the picture has it (today's `PlayerFooting`): until the level hands its ground in
/// (<see cref="Ready"/>) there's only the trail, so a walk across it goes nowhere.
/// </summary>
public sealed class PlayerFooting(SlopePhysics slope, string player) : IFooting
{
    /// <summary>How far a step along is looked at ahead, as the physics looks (#338), and a walk
    /// across, in metres.</summary>
    private const double Ahead = Slope.GlacierAhead;
    private const double Horizon = 4;

    private IFreeFooting? _free;

    /// <summary>The level is built: from now on the glacier's ground is theirs.</summary>
    public void Ready(IFreeFooting free) => _free = free;

    /// <summary>The glacier's ground off the trail, once the level has handed it in.</summary>
    public IFreeFooting? Free => _free;

    /// <summary>How far to the right of the trail's middle the player stands, in metres: the physics'.</summary>
    public double Side => slope.Climber(player).Side;

    public bool OnLine
    {
        get
        {
            var view = slope.Climber(player);
            return view.Ladder is not null || view.Falling || view.Hanging || view.OnIce || view.Lowering;
        }
    }

    public bool OffTrail => !slope.Climber(player).OnTrail;

    public bool ClearAlong(int way)
    {
        // On the trail the route's line is the ground (#338): only off it does the glacier's stop a walk.
        if (_free is null || !OffTrail)
        {
            return true;
        }
        var along = slope.Along(player);
        var terrain = slope.Terrain;
        return _free.ClearAlong(terrain.Point(along), terrain.Point(along + way * Ahead), Side);
    }

    public double Reach(int way)
    {
        var view = slope.Climber(player);
        return _free?.Reach(new Point(view.X, view.Y), view.Side, way, Horizon) ?? view.Side;
    }
}
