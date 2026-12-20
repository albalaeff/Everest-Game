using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>Which climber a figure draws: Pemba, or the player's own body under their eyes.</summary>
public enum FigureOf { Pemba, Own }

/// <summary>
/// A figure's frame as the hooks see it (<see cref="IFigureHook"/>): who it is, the climb's own id
/// for them (none under the benchmark, where no climb runs), how long the frame was, how the route
/// has them moving, and what the hooks may change before the figure is posed: its stance, how hard
/// each hand grips, the head's look, how far they turned the body, and where the player's eyes go.
/// <see cref="Pose"/> is already placed in the world when the hooks are asked; a hook may place it
/// again (a falling body's root), and the climbers read the root back from it afterwards.
/// </summary>
public sealed class FigureFrame(FigureOf who, string? climber, double seconds, GaitMode mode, FigurePose pose, Stance stance, Pair<double> grips)
{
    public FigureOf Who { get; } = who;

    /// <summary>The climb's id for this climber, or none under the benchmark.</summary>
    public string? Climber { get; } = climber;

    public double Seconds { get; } = seconds;

    /// <summary>How the route has the figure moving: on the ground, up a ladder, on a face of ice; as a
    /// hook says once it takes the figure off the route (a falling body hangs), for the hooks after it.</summary>
    public GaitMode Mode { get; set; } = mode;

    /// <summary>The figure, placed in the world; posed only once every hook's <see cref="IFigureHook.Posing"/>
    /// has run.</summary>
    public FigurePose Pose { get; } = pose;

    /// <summary>The stance it's posed in: the route's, as the hooks change it.</summary>
    public Stance Stance { get; set; } = stance;

    /// <summary>How hard each hand grips, 0 hanging free to 1 closed round what it holds.</summary>
    public Pair<double> Grips { get; set; } = grips;

    /// <summary>Where the empty hand would take the single axe after the current lift.</summary>
    internal Hold? Receiving { get; set; }

    /// <summary>Where the head looks, or none for the climbers' own look (the player's look, less
    /// <see cref="Turn"/>; Pemba's glances).</summary>
    public Gaze? Look { get; set; }

    /// <summary>How far a hook turned the figure's root about its up from the route's, radians to the
    /// left: the climbers take it off the player's head-from-body turn, so the eyes stay where the
    /// look is.</summary>
    public double Turn { get; set; }

    /// <summary>Where the player's eyes go, in the world, when a hook says (on a falling head): the
    /// camera goes there at once, not followed, and the body's own eyes are left alone.</summary>
    public V3? Eyes { get; set; }
}

/// <summary>
/// What a node does to the climbers' figures each frame, before and after they're posed (#455, #456):
/// the hands on the rope or the rungs, the tools in the hands and the body up on its front points for
/// a swing, a falling body's root and head. The climbers ask every node in the group
/// <see cref="Group"/> that is one, in <see cref="Order"/>, lowest first, so a later hook wins what
/// both change (the tools take the hands on the ice from the rope work). Before posing a hook may
/// change the frame's stance, grips, look, turn and eyes, and place the figure again; once it's posed,
/// and before the eyes, the player's gloves and the bones are drawn, it may put things in its hands
/// and hide a hand of its own it draws a glove for (<see cref="FigurePose.HideHand"/>: both hands are
/// shown again before the hooks are asked), or pose it again where it must.
/// </summary>
public interface IFigureHook
{
    /// <summary>The Godot group the climbers look for hooks in.</summary>
    public const string Group = "figure_hooks";

    /// <summary>Lowest first: the rope work 0, the ice tools 10.</summary>
    int Order { get; }

    /// <summary>Before the figure is posed.</summary>
    void Posing(FigureFrame frame);

    /// <summary>Once it's posed.</summary>
    void Posed(FigureFrame frame);
}

/// <summary>The hooks asked in turn, lowest <see cref="IFigureHook.Order"/> first.</summary>
public static class FigureHooks
{
    /// <summary><paramref name="hooks"/> in the order they're asked.</summary>
    public static List<IFigureHook> Ordered(IEnumerable<IFigureHook> hooks) =>
        // OrderBy is stable: two hooks of one order are asked as they were found.
        hooks.OrderBy(hook => hook.Order).ToList();

    /// <summary>Every hook's <see cref="IFigureHook.Posing"/>, in turn.</summary>
    public static void Posing(IReadOnlyList<IFigureHook> hooks, FigureFrame frame)
    {
        foreach (var hook in hooks)
        {
            hook.Posing(frame);
        }
    }

    /// <summary>Both hands shown, then every hook's <see cref="IFigureHook.Posed"/>, in turn.</summary>
    public static void Posed(IReadOnlyList<IFigureHook> hooks, FigureFrame frame)
    {
        frame.Pose.HideHand(0, false);
        frame.Pose.HideHand(1, false);
        foreach (var hook in hooks)
        {
            hook.Posed(frame);
        }
    }
}
