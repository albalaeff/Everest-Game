namespace Everest.Physics;

/// <summary>
/// How fast a climber goes along a ladder, and what of their stride's power it takes
/// (docs/conventions/slope-physics.md → Ladders): across a crevasse and up a wall at the speed by
/// its steepness times their stride, all their power spent; down one as walking goes down a slope,
/// held back by their footing rather than their breath (#256). Going down, a metre costs
/// <c>downCost</c> of what a metre up the same ladder does at a wall, and as much as a crossing's
/// at the level, in a straight line over the sine between, so a stride's power buys the speed up
/// it over that; and they go no faster than the speed down by its steepness, which is their
/// footing's. Fresh, the footing holds them back and the rungs take only a share of their power;
/// high up or tired, the power runs short and slows them, though less than it does up the same
/// ladder.
/// </summary>
public sealed class LadderClimbing
{
    private readonly SteepnessCurve _speed;
    private readonly double _downCost;

    public LadderClimbing(IReadOnlyList<SteepnessPoint> points, double downCost)
    {
        if (!(downCost > 0 && downCost <= 1))
        {
            throw new ArgumentException("A metre down a ladder costs a share of a metre up it, above nought and up to all of it");
        }
        _downCost = downCost;
        _speed = new SteepnessCurve(points);
    }

    /// <summary>How fast a climber goes along a ladder <paramref name="steepness"/> the way they go,
    /// at <paramref name="stride"/> of a whole stride's power, and what of it that takes.</summary>
    public WalkingStep Step(Steepness steepness, double stride)
    {
        var footing = _speed.At(steepness);
        if (steepness.Sine >= 0)
        {
            return new WalkingStep(footing * stride, 1);
        }
        var cost = 1 + (_downCost - 1) * -steepness.Sine;
        var bought = stride * _speed.At(steepness.Reversed) / cost;
        if (bought <= footing)
        {
            return new WalkingStep(bought, 1);
        }
        return new WalkingStep(footing, footing / bought);
    }
}
