using Everest.Climbing;
using Everest.Core;
using Everest.Core.Camps;
using Everest.Simulation;
using Everest.Walking;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The tent's screen over the climb (#487): once the player has crawled into a tent and sat on their
/// mat (the camps' way in, #454, with the eyes on the body, #403), the tent's sheet opens at the
/// right of its inside, and goes as they set off out of it. While it's up it reads the core four
/// times a second (the tent, the body, the pack, the clock) and turns its squares into the game's
/// actions: a chore begun or stopped, a drink, a bar eaten, the way out; the pack's square opens the
/// pack's sheet with the camp's store, and the tent's sheet comes back when that one closes, as it
/// does after the self-check. The devices' square takes the devices out into the hand (#486): the
/// sheet stays shut while one is out, and comes back when it's put away.
/// </summary>
public sealed partial class TentScreen : Node
{
    /// <summary>How often the open sheet reads the core, in seconds.</summary>
    private const double Every = 0.25;

    /// <summary>The devices in the hand (#486): node Main/Devices, which takes them out with
    /// <c>TakeOut()</c> and says whether one is out with <c>Out</c>. Called by name, so that the
    /// tent's screen and the devices can come into the game in either order.</summary>
    private const string DevicesPath = "/root/Main/Devices";

    private readonly WalkHud _walk;
    private Climb? _climb;
    private double _since;

    public TentScreen(WalkHud walk)
    {
        _walk = walk;
        Name = "Tent";
    }

    public override void _Process(double delta)
    {
        _climb ??= _walk.GetNodeOrNull<Climb>("../Climb");
        // Not the stand-in waiting behind Base Camp's screens (#489), nor while the pictures hold the
        // screen with their made-up tents.
        if (_walk.Staged || _climb is not { Running: true, Underway: true } climb)
        {
            return;
        }
        var hud = _walk.Hud;
        var devices = Devices();
        var state = State(climb, devices is not null);
        // Sat in the tent: in it by the core, and through its door by the camps (there are none to
        // ask without the camps drawn, EVEREST_LOOK camps=0); and no device out in the hand.
        if (state is null || climb.Passing?.Passage is Passage.GoingIn or Passage.ComingOut || devices?.Get("Out").AsBool() == true)
        {
            if (hud.Open is TentSheet)
            {
                hud.Close();
            }
            return;
        }
        switch (hud.Open)
        {
            case null:
                Open(climb, state);
                break;
            case TentSheet sheet:
                _since += delta;
                if (_since >= Every)
                {
                    _since = 0;
                    sheet.Show(state);
                }
                break;
        }
    }

    /// <summary>The tent's sheet over the right of the climb (the climb's screen lets the mouse go to
    /// choose on it).</summary>
    private void Open(Climb climb, TentState state)
    {
        var sheet = new TentSheet(climb.Mountain.Tents, state);
        sheet.ChoreUsed += (chore, doing) => Act(climb, new TentChore(climb.Player, doing ? Chore.Stop : chore));
        sheet.ActUsed += act => Do(climb, act);
        _since = 0;
        _walk.Hud.Show(sheet);
        _walk.ShowKeys(false);
    }

    private void Do(Climb climb, TentAct act)
    {
        switch (act)
        {
            case TentAct.Drink:
                Act(climb, new UseItem(climb.Player, Provision.Water));
                break;
            case TentAct.Eat:
                Act(climb, new UseItem(climb.Player, Provision.Food));
                break;
            case TentAct.Pack:
                _walk.OpenPack();
                break;
            case TentAct.Devices when Devices() is { } devices:
                _walk.Hud.Close();
                devices.Call("TakeOut");
                break;
            case TentAct.Leave:
                Act(climb, new TentDoorway(climb.Player, Going.Out));
                break;
        }
    }

    /// <summary>Sends <paramref name="action"/> for the climb's next step, and reads the tent again on
    /// the frame after it.</summary>
    private void Act(Climb climb, GameAction action)
    {
        climb.Send(action);
        _since = Every - SimulationClock.StepSeconds;
    }

    /// <summary>The devices in the hand, where the game has them.</summary>
    private Node? Devices() => _walk.GetNodeOrNull(DevicesPath) is { } node && node.HasMethod("TakeOut") ? node : null;

    /// <summary>The player's tent, body and pack as the core has them now, and whether there are
    /// <paramref name="devices"/> to take out; none outside a tent.</summary>
    public static TentState? State(Climb climb, bool devices)
    {
        var rules = climb.Rules;
        if (rules.Tents.Tent(climb.Player) is not { } tent)
        {
            return null;
        }
        var pack = rules.Packs.Pack(climb.Player).Items;
        return new TentState(
            tent,
            rules.Body.Climber(climb.Player),
            rules.Clock.TimeOfDay,
            pack[PackItem.Water],
            rules.Packs.Most(PackItem.Water),
            pack[PackItem.Food],
            pack[PackItem.Oxygen],
            devices);
    }
}
