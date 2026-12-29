using System;
using System.Collections.Generic;
using Everest.Core.Camps;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Climb;

/// <summary>The keys of the climb that aren't a walk (today's `CONTROLS`): the game's actions alone,
/// since the panels a key opens (the radio, the devices, the pack) are the Godot game's screens'.
/// The tent's key goes in at the door the player stands at, or out of the tent they're in (#258).</summary>
public enum ClimbKey { CheckSelf, OxygenDown, OxygenUp, ClipFirst, ClipSecond, Jumar, Haul, Tent }

/// <summary>
/// The player's keys and buttons turned into the game's actions (today's `PlayerInput` with the
/// keyboard's `Steering`), whatever presses them: W, A, S and D steer in one of eight ways, Shift
/// hurries and C rest-steps (both or neither, the steady pace), each sent once when it changes; a
/// key's press sends its action, and a held key's release sends its letting go, once; a mouse button
/// swings the tool of its hand, which the first-person sink aims where the player looks (#344). The
/// clip keys clip a cowstail that's off the rope, and unclip one that's on it, and the tent's key goes
/// out of a tent for one sheltered in it and in at a door for one who isn't, as the player sees their
/// climber.
/// </summary>
public sealed class ClimbControls(string climber, Func<ClimberView> seen, Action<GameAction> sink)
{
    private readonly HashSet<ClimbKey> _held = [];
    private Direction _direction = Direction.Stop;
    private Gait _pace = Gait.Steady;

    /// <summary>Steers <paramref name="across"/> (−1, 0 or 1 to the right) and <paramref name="up"/>
    /// (−1, 0 or 1 upward), hurrying or rest-stepping as held: whatever changed is sent, the pace first.</summary>
    public void Steer(int across, int up, bool faster, bool restStep)
    {
        var pace = faster == restStep ? Gait.Steady : faster ? Gait.Faster : Gait.RestStep;
        var direction = DirectionOf(Math.Sign(across), Math.Sign(up));
        if (pace != _pace)
        {
            _pace = pace;
            sink(new Pace(climber, pace));
        }
        if (direction != _direction)
        {
            _direction = direction;
            sink(new Walk(climber, direction));
        }
    }

    /// <summary>A key pressed: its action, once while it's held. The tent key waits for the current passage.</summary>
    public void Press(ClimbKey key, Passage? tentPassage = null)
    {
        if (_held.Contains(key) || (key == ClimbKey.Tent && tentPassage is Passage.GoingIn or Passage.ComingOut))
        {
            return;
        }
        if (Held(key))
        {
            _held.Add(key);
        }
        var view = seen();
        sink(key switch
        {
            ClimbKey.CheckSelf => new CheckSelf(climber),
            ClimbKey.OxygenDown => new Oxygen(climber, FlowChange.Down),
            ClimbKey.OxygenUp => new Oxygen(climber, FlowChange.Up),
            ClimbKey.ClipFirst => view.First is null ? new Clip(climber, Cowstail.First) : new Unclip(climber, Cowstail.First),
            ClimbKey.ClipSecond => view.Second is null ? new Clip(climber, Cowstail.Second) : new Unclip(climber, Cowstail.Second),
            ClimbKey.Jumar => new Jumar(climber, true),
            ClimbKey.Tent => new TentDoorway(climber, view.Sheltered ? Going.Out : Going.In),
            _ => new Haul(climber, true),
        });
    }

    /// <summary>A held key let go: its letting go, once.</summary>
    public void Release(ClimbKey key)
    {
        if (!_held.Remove(key))
        {
            return;
        }
        sink(key == ClimbKey.Jumar ? new Jumar(climber, false) : new Haul(climber, false));
    }

    /// <summary>A swing of <paramref name="hand"/>'s tool, which the first-person sink aims.</summary>
    public void Swing(Hand hand) => sink(new Tool(climber, ToolKind.IceAxe, 0, 0, hand));

    /// <summary>Everything let go and the walk stopped: the window lost, the menu opened.</summary>
    public void LetGo()
    {
        foreach (var key in new List<ClimbKey>(_held))
        {
            Release(key);
        }
        Steer(0, 0, false, false);
    }

    private static bool Held(ClimbKey key) => key is ClimbKey.Jumar or ClimbKey.Haul;

    private static Direction DirectionOf(int across, int up) => (across, up) switch
    {
        (0, 0) => Direction.Stop,
        (0, > 0) => Direction.Up,
        (0, _) => Direction.Down,
        (> 0, 0) => Direction.Right,
        (_, 0) => Direction.Left,
        (> 0, > 0) => Direction.UpRight,
        (_, > 0) => Direction.UpLeft,
        (> 0, _) => Direction.DownRight,
        _ => Direction.DownLeft,
    };
}
