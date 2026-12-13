using System;
using Everest.Core.Level;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Climb;

/// <summary>
/// The player as the first-person sink reads them (<see cref="IFirstPersonView"/>): the head's look,
/// the way the route heads where they stand, their footing, and the way their body faces along the
/// route (today's `Climbers.playerWay`): up a ladder against a wall or a face, the way it climbs;
/// otherwise the way they look along the route, with some give, so a glance sideways doesn't turn
/// them about. Where the ice tools aim, the ice tools' node answers (<see cref="Aiming"/>, #456).
/// </summary>
public sealed class FirstPersonPlayer(SlopePhysics physics, string player, Trail trail, FirstPersonLook look, IFooting footing)
    : IFirstPersonView
{
    /// <summary>How far the look must go along the route, as the cosine of its angle with it, to turn
    /// the body that way.</summary>
    private const double Turned = 0.25;

    public int Way { get; private set; } = 1;

    /// <summary>The way they look along the route, 1 up it and −1 down, with the same give, wherever
    /// they are: on a wall too.</summary>
    public int LookWay { get; private set; } = 1;

    public double LookYaw => look.Yaw;

    public double Heading => trail.Heading(physics.Climber(player).X);

    public IFooting Footing => footing;

    /// <summary>Where a swing of <c>hand</c>'s tool (either hand's when none) would bite, as the ice
    /// tools answer it from the eyes (#456); none until they do.</summary>
    public Func<Hand?, Aimed?>? Aiming { get; set; }

    public Aimed? Aim(Hand? hand) => Aiming?.Invoke(hand);

    /// <summary>A frame: the way the body faces, from where it climbs or where the head looks.</summary>
    public void Update()
    {
        var view = physics.Climber(player);
        var along = Math.Cos(look.Yaw - trail.Heading(view.X));
        LookWay = along > Turned ? 1 : along < -Turned ? -1 : LookWay;
        Way = WallWay(view) ?? LookWay;
    }

    /// <summary>Up a ladder that stands against a wall, on the ice or lowering down it: the way it
    /// climbs, 1 up the route and −1 down it; none on the ground or a ladder across.</summary>
    private int? WallWay(ClimberView view)
    {
        if (view.Dead || view.Down || view.Falling || view.Hanging || view.Hauled)
        {
            return null;
        }
        if (view.OnIce || view.Lowering)
        {
            var face = physics.Face(physics.Along(player));
            return face is null || face.Top >= face.Foot ? 1 : -1;
        }
        if (view.Ladder is { } ladder)
        {
            var shape = physics.Ladder(ladder);
            var (from, to) = (shape[0], shape[1]);
            if (Math.Abs(to.Y - from.Y) > Math.Abs(to.X - from.X))
            {
                return to.Y >= from.Y ? 1 : -1;
            }
        }
        return null;
    }
}
