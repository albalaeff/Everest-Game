namespace Everest.Physics;

/// <summary>
/// The glacier's ground off the trail's middle, as the level draws it (free movement, #338): the
/// heights of the snow and ice either side of the route's line, its towers and tents, steps too steep
/// for the feet, and the valley's walls. Handed to the slope physics by the game once its level is
/// built, so the physics itself stops every climber where the ground does, and walks them at the
/// pace and effort its real slope costs; none on a mountain of the line alone, as in the tests, where
/// nothing changes.
/// </summary>
public interface IGlacier
{
    /// <summary>How high the ground is <paramref name="side"/> metres to the right of the trail's middle
    /// at <paramref name="at"/> of the route's line, as the slope's own heights go.</summary>
    double Height(Point at, double side);

    /// <summary>Fraction of snow remaining at a point. Line-only models use the whole snowpack.</summary>
    double SnowCover(Point at, double side) => 1;

    /// <summary>How far to the right of the trail's middle a walk across it from <paramref name="side"/>,
    /// the way <paramref name="way"/> (1 to the right, −1 to the left) goes at <paramref name="at"/>
    /// before something's in the way, <paramref name="horizon"/> metres on at the most.</summary>
    double Reach(Point at, double side, int way, double horizon);

    /// <summary>Whether the way along the ground from <paramref name="from"/> to <paramref name="to"/>,
    /// <paramref name="side"/> metres to the right of the trail's middle, is clear: the physics looks
    /// <see cref="Slope.GlacierAhead"/> on, off the trail.</summary>
    bool ClearAlong(Point from, Point to, double side);

    /// <summary>Whether a body stands, or falls, <paramref name="side"/> metres to the right of the
    /// trail's middle at <paramref name="at"/> of the route's line: no tower of ice or tent there.</summary>
    bool Free(Point at, double side);
}
