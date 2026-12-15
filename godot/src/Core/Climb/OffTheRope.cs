using System.Collections.Generic;
using System.Linq;
using Everest.Core.Ropework;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Climb;

/// <summary>
/// The assisted body's cowstails as the player walks across the glacier (#338): both come off where
/// the rope they're clipped to holds the walk back short of where the player goes, as Pemba's do
/// (the core's <c>Sherpa.AcrossTo</c>), and the footwork clips none again till they're on the trail
/// within a cowstail's reach of a rope, going nowhere across it: back there, the careful climber's
/// clips.
/// They stand while their hands take the carabiners off the rope, as a climber does, not walk on with
/// a hand left reaching back for it.
/// </summary>
public sealed class OffTheRope(SlopePhysics physics, string climber)
{
    /// <summary>How long they stand to unclip, seconds: till the hand has the carabiner off the rope
    /// (<see cref="RopeWork.UnclipOff"/> of an unclip's <see cref="RopeWork.UnclipSeconds"/>).</summary>
    public const double Unclip = RopeWork.UnclipSeconds * RopeWork.UnclipOff;

    private double _unclipping;

    /// <summary>Whether the player has walked off the rope and the footwork leaves their cowstails off.</summary>
    public bool Off { get; private set; }

    /// <summary>Whether they stand to take their cowstails off the rope now: the walk waits.</summary>
    public bool Unclipping => _unclipping > 0;

    /// <summary>This step's actions for the body: the footwork's, its clips left out while off the
    /// rope, and the cowstails taken off where the rope holds the walk across back.
    /// <paramref name="across"/>: whether the player pushes to go across the glacier, walked there yet
    /// or not.</summary>
    public IReadOnlyList<GameAction> Step(IReadOnlyList<GameAction> footwork, bool across)
    {
        var view = physics.Climber(climber);
        _unclipping -= SimulationClock.StepSeconds;
        if (view.HeldBack == HeldBack.Cowstail)
        {
            Off = true;
            var off = footwork.Where(action => action is not Clip).ToList();
            foreach (var cowstail in Clipped(view))
            {
                off.Add(new Unclip(climber, cowstail));
                _unclipping = Unclip;
            }
            if (Unclipping)
            {
                // Stood where the rope held them, not a step on with the carabiners off.
                off.Add(new Across(climber, 0, view.Side));
            }
            return off;
        }
        if (Off && !Unclipping && !across && view.Across == 0 && view.OnTrail && physics.RopeWithin(climber) is not null)
        {
            Off = false;
        }
        return Off ? [.. footwork.Where(action => action is not Clip)] : footwork;
    }

    /// <summary>The cowstails on a rope or going onto one.</summary>
    private static IEnumerable<Cowstail> Clipped(ClimberView view)
    {
        if (view.First is not null || view.Clipping == Cowstail.First)
        {
            yield return Cowstail.First;
        }
        if (view.Second is not null || view.Clipping == Cowstail.Second)
        {
            yield return Cowstail.Second;
        }
    }
}
