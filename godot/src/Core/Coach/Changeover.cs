using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Coach;

/// <summary>A step of a changeover (#247): a cowstail's carabiner off the rope the player came on, or
/// onto the next one. The second cowstail ends in the carabiner and the first in the jumar.</summary>
public enum ChangeoverStep { CarabinerOff, CarabinerOn, JumarOff, JumarOn }

/// <summary>Where a step stands for the climber as they are: done, its carabiner going on now, the one
/// to do now, or one for later.</summary>
public enum StepState { Done, Going, Now, Later }

/// <summary>
/// A changeover at a rope's end (#247, today's src/interface/changeover.ts): the anchor where the rope
/// the player came on (<see cref="From"/>) ends, and the next rope (<see cref="Next"/>) to move onto, a
/// cowstail at a time, the carabiner first and then the jumar, so one is always on
/// (technique.changeover), as the agents' <c>Footwork</c> changes over; or, where no rope goes on from
/// there within reach, both cowstails off it, to walk on to where the next one starts. The coach keeps
/// one while the player is at it, the card ticks its steps off and the mark shows the one to do now. A
/// value: where it is never changes, and what's done is read off the climber each time it's asked.
/// </summary>
public sealed class Changeover(Point anchor, string from, string? next)
{
    private static readonly ChangeoverStep[] Across =
        [ChangeoverStep.CarabinerOff, ChangeoverStep.CarabinerOn, ChangeoverStep.JumarOff, ChangeoverStep.JumarOn];

    private static readonly ChangeoverStep[] Off = [ChangeoverStep.CarabinerOff, ChangeoverStep.JumarOff];

    public Point Anchor { get; } = anchor;

    public string From { get; } = from;

    public string? Next { get; } = next;

    /// <summary>Its steps, in order: onto the next rope, the carabiner off the old one and onto the
    /// next, then the jumar; with no next rope, both off.</summary>
    public IReadOnlyList<ChangeoverStep> Steps => Next is null ? Off : Across;

    /// <summary>Whether a step is done, as the climber's cowstails are now: off is off the rope they
    /// came on, on is on the next.</summary>
    public bool Done(ChangeoverStep step, ClimberView view)
    {
        var rope = step is ChangeoverStep.CarabinerOff or ChangeoverStep.CarabinerOn ? view.Second : view.First;
        return step is ChangeoverStep.CarabinerOff or ChangeoverStep.JumarOff
            ? rope != From
            : Next is not null && rope == Next;
    }

    /// <summary>Whether it's over: both cowstails on the next rope, or, with none, both off the old one.</summary>
    public bool Over(ClimberView view) => Steps.All(step => Done(step, view));

    /// <summary>The step to do now, or none once it's over. A cowstail that's off goes back on before
    /// anything else, the carabiner before the jumar, so neither is off a moment longer than it must
    /// be; then the carabiner moves over, then the jumar.</summary>
    public ChangeoverStep? Now(ClimberView view)
    {
        if (Over(view))
        {
            return null;
        }
        if (Next is null)
        {
            return view.Second == From ? ChangeoverStep.CarabinerOff : ChangeoverStep.JumarOff;
        }
        if (view.Second is null)
        {
            return ChangeoverStep.CarabinerOn;
        }
        if (view.First is null)
        {
            return ChangeoverStep.JumarOn;
        }
        return view.Second == Next ? ChangeoverStep.JumarOff : ChangeoverStep.CarabinerOff;
    }

    /// <summary>The step whose carabiner is going onto the next rope now, the hands at it (#197), or none.</summary>
    public ChangeoverStep? Going(ClimberView view)
    {
        if (Next is null || view.Clipping is not { } clipping)
        {
            return null;
        }
        return clipping == Cowstail.Second ? ChangeoverStep.CarabinerOn : ChangeoverStep.JumarOn;
    }

    /// <summary>Where a step stands for the climber as they are.</summary>
    public StepState State(ChangeoverStep step, ClimberView view)
    {
        if (Done(step, view))
        {
            return StepState.Done;
        }
        if (Going(view) == step)
        {
            return StepState.Going;
        }
        return Now(view) == step ? StepState.Now : StepState.Later;
    }

    /// <summary>How far a point is from its anchor, in metres.</summary>
    public double Away(double x, double y) => Math.Sqrt((x - Anchor.X) * (x - Anchor.X) + (y - Anchor.Y) * (y - Anchor.Y));
}
