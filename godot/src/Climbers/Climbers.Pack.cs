using System;
using Everest.Climbing;
using Everest.Core.BaseCamp;
using Everest.Core.Climb;
using Everest.Core.Climbers;
using Everest.Core.Ropework;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Climbers;

public sealed partial class Climbers
{
    // Match the sampling span to the rig's usual standing support.
    private static readonly double PackSupportHalfWidth =
        (ClimberRig.RestStance.Ankles.Right.X - ClimberRig.RestStance.Ankles.Left.X) / 2;

    // A small visual lean leaves movement, camera orientation and the hips' support to the gait.
    private const double MaxPackLean = 0.12;

    private readonly Sprung _packLean = new(12);
    private Expedition? _packExpedition;
    private int _packStep = -1;
    private double? _packTarget;

    private double OwnPackLean(Climb? climb, bool onGround, double rightX, double pace, double seconds)
    {
        if (!onGround || climb is null || !climb.Underway || climb.Footing.Free is not { } ground)
        {
            _packStep = -1;
            _packLean.Put(0);
            return 0;
        }

        // Footing and pack contents advance at simulation cadence. Only the spring and
        // the body-relative direction need to follow each rendered frame.
        var expedition = climb.Expedition;
        if (_packExpedition != expedition || _packStep != expedition.Step)
        {
            _packExpedition = expedition;
            _packStep = expedition.Step;
            _packTarget = GroundPackLean(climb, ground);
        }

        if (_packTarget is not { } target)
        {
            _packLean.Put(0);
            return 0;
        }

        return _packLean.Go(target * rightX * pace, Math.Max(0, seconds));
    }

    private static double? GroundPackLean(Climb climb, IFreeFooting ground)
    {
        var view = climb.Physics.Climber(climb.Player);
        if (view is not
            {
                OnTrail: false, OnLine: null, Falling: false, Hanging: false, OnIce: false,
                Ladder: null, Lowering: false, Down: false, Dead: false, Sheltered: false,
                CarriedBy: null, Carrying: null, Helping: null, Hauling: false, HaulHeld: false,
                Clipping: null, JumarHeld: false, HeldBack: null,
            })
        {
            return null;
        }

        var point = new Point(view.X, view.Y);
        var side = view.Side;
        var span = PackSupportHalfWidth;
        var left = side - span;
        var right = side + span;
        if (ground.Reach(point, side, -1, span) > left || ground.Reach(point, side, 1, span) < right)
        {
            return 0;
        }

        // Across the trail, positive world X is to its right.
        var drop = ground.Spot(point, left).Y - ground.Spot(point, right).Y;
        if (!double.IsFinite(drop) || drop == 0)
        {
            return 0;
        }

        var angle = Math.Atan2(drop, 2 * span);
        var weight = climb.Rules.Packs.Pack(climb.Player).Weight;
        var load = Math.Clamp(weight / PackChoice.FullLoad, 0, 1);
        return Math.Clamp(angle, -MaxPackLean, MaxPackLean) * load;
    }
}
