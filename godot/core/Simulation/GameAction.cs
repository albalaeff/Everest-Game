using System.Text.Json.Serialization;

namespace Everest.Simulation;

/// <summary>Which way a <see cref="Walk"/> goes: left and right along the slope, up and down on
/// ladders and ropes, a diagonal both at once, or stopped.</summary>
public enum Direction { Up, Down, Left, Right, UpLeft, UpRight, DownLeft, DownRight, Stop }

/// <summary>The walking pace a <see cref="Pace"/> sets.</summary>
public enum Gait { RestStep, Steady, Faster }

/// <summary>A climber's two cowstails: the first carries the jumar.</summary>
public enum Cowstail { First, Second }

/// <summary>Which way a <see cref="Turn"/> faces: out of the slope, toward the viewer.</summary>
public enum Toward { Viewer }

/// <summary>A climber's hand.</summary>
public enum Hand { Left, Right }

/// <summary>What a <see cref="Tool"/> places on the slope.</summary>
public enum ToolKind { IceAxe, Crampons }

/// <summary>What a climber chooses to carry or leave (<c>Packs</c>): the jumar, a second ice tool,
/// litres of water, bars of food, bottles of oxygen, a first-aid kit and a rescue kit (#241).</summary>
public enum PackItem { Jumar, IceTool, Water, Food, Oxygen, FirstAid, RescueKit }

/// <summary>Whether a <see cref="PackChange"/> takes an item from a camp's store or leaves one there.</summary>
public enum PackMove { Take, Leave }

/// <summary>What a <see cref="UseItem"/> drinks or eats.</summary>
public enum Provision { Water, Food }

/// <summary>Which way an <see cref="Oxygen"/> turns the flow.</summary>
public enum FlowChange { Up, Down }

/// <summary>The channel a <see cref="Radio"/> call goes out on.</summary>
public enum RadioChannel { Guide, BaseCamp, Group }

/// <summary>What a <see cref="Tracker"/> action does with the satellite tracker (#260, #272).</summary>
public enum TrackerCommand { Track, Stop, CheckIn, Weather, Sos }

/// <summary>The device a <see cref="DeviceInHand"/> takes out (#271), or none.</summary>
public enum HandDevice { Radio, Gps, Wind, Tracker, None }

/// <summary>Whether a <see cref="TentDoorway"/> goes in or out.</summary>
public enum Going { In, Out }

/// <summary>A chore in a tent (<c>Tents</c>), or stopping the one in hand.</summary>
public enum Chore { Melt, Cook, Nap, Sleep, Guitar, Stop }

/// <summary>
/// Everything a climber can do: the spec's controls table (Gameplay). It's all the core ever
/// hears: the input layer turns keys, the mouse and a gamepad into these, and an NPC's agent sends
/// the same. Plain data, because replays and the room server keep and send them, in the JSON of
/// today's game: <c>{"kind": "walk", "climber": "player", "direction": "up"}</c>. Which climber
/// an action is for is a <c>ClimberId</c>, a string: players' climbers and NPCs' are alike to the
/// core.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(Walk), "walk")]
[JsonDerivedType(typeof(Across), "across")]
[JsonDerivedType(typeof(Turn), "turn")]
[JsonDerivedType(typeof(Pace), "pace")]
[JsonDerivedType(typeof(Clip), "clip")]
[JsonDerivedType(typeof(Unclip), "unclip")]
[JsonDerivedType(typeof(Jumar), "jumar")]
[JsonDerivedType(typeof(Haul), "haul")]
[JsonDerivedType(typeof(Tool), "tool")]
[JsonDerivedType(typeof(PackChange), "pack")]
[JsonDerivedType(typeof(UseItem), "use")]
[JsonDerivedType(typeof(Oxygen), "oxygen")]
[JsonDerivedType(typeof(CheckSelf), "check-self")]
[JsonDerivedType(typeof(Radio), "radio")]
[JsonDerivedType(typeof(Tracker), "tracker")]
[JsonDerivedType(typeof(DeviceInHand), "device")]
[JsonDerivedType(typeof(TentDoorway), "tent")]
[JsonDerivedType(typeof(TentChore), "chore")]
public abstract record GameAction([property: JsonPropertyOrder(-1)] string Climber);

/// <summary>Walks one of eight ways until another <see cref="Walk"/> says otherwise: a held key is
/// two actions. Left and right go along the slope, up and down on ladders and ropes, and a
/// diagonal is both at once.</summary>
public sealed record Walk(string Climber, Direction Direction) : GameAction(Climber);

/// <summary>Walks across the glacier, off the trail or back onto it, until another
/// <see cref="Across"/> says otherwise (free movement, #338). <paramref name="Share"/> is the sine
/// of the angle the way they go makes with the route, to the right of it and, below nought, to the
/// left: on its own it's the walk, and with a <see cref="Walk"/> along the ground, the two make one
/// way. They go no further than <paramref name="To"/>, metres to the right of the trail's middle,
/// or to its left below nought: as far as the player's game finds the glacier clear, of its
/// towers, walls and tents. A share of nought stops it.</summary>
public sealed record Across(string Climber, double Share, double To) : GameAction(Climber);

/// <summary>Turns to face out of the slope, toward the viewer, standing (#235): the first push back
/// the way a climber came, which the next <see cref="Walk"/> turns into a walk, side-on again.</summary>
public sealed record Turn(string Climber, Toward Toward) : GameAction(Climber);

/// <summary>Sets the walking pace, until another <see cref="Pace"/> says otherwise. Its pace is
/// <c>pace</c> in JSON.</summary>
public sealed record Pace(string Climber, [property: JsonPropertyName("pace")] Gait Gait) : GameAction(Climber);

/// <summary>Clips a cowstail onto the next rope.</summary>
public sealed record Clip(string Climber, Cowstail Cowstail) : GameAction(Climber);

/// <summary>Takes a cowstail off its rope, which is possible and dangerous.</summary>
public sealed record Unclip(string Climber, Cowstail Cowstail) : GameAction(Climber);

/// <summary>Holds the jumar, sliding it along the fixed rope, or lets it go.</summary>
public sealed record Jumar(string Climber, bool Held) : GameAction(Climber);

/// <summary>Hauls a partner who hangs on the rope below up to the edge, while held, or lets go
/// (#209); and, held by a casualty, helps them as a rescuer does (#241): first aid, the anchor of a
/// rescue line, the haul up it, onto the back and off it (docs/conventions/slope-physics.md →
/// Rescue).</summary>
public sealed record Haul(string Climber, bool Held) : GameAction(Climber);

/// <summary>
/// Places the ice axe or the crampons at a point on the slope, in metres. The pick goes in with the
/// tool in <paramref name="Hand"/> (#344): it comes out of the ice, if it's in, and goes in at the
/// point, the other hand's pick staying in, and on the axe alone the axe goes into that hand; the
/// crampons' step down plants the axe over the lip with it. With no hand, the tool in the hand
/// whose pick they don't hang from, so the tools take turns, the first in the right. Which tool is
/// <c>tool</c> in JSON.
/// </summary>
public sealed record Tool(
    string Climber,
    [property: JsonPropertyName("tool")] ToolKind Which,
    double X,
    double Y,
    Hand? Hand = null) : GameAction(Climber);

/// <summary>In a camp: takes one of an item from its store into the pack, or leaves one there
/// (<c>Packs</c>).</summary>
public sealed record PackChange(string Climber, PackItem Item, PackMove Change) : GameAction(Climber);

/// <summary>Drinks from the water in the pack, or eats a bar of its food.</summary>
public sealed record UseItem(string Climber, Provision Item) : GameAction(Climber);

/// <summary>Turns the oxygen flow up or down a notch.</summary>
public sealed record Oxygen(string Climber, FlowChange Change) : GameAction(Climber);

/// <summary>Checks symptoms, the pulse oximeter and the fingers.</summary>
public sealed record CheckSelf(string Climber) : GameAction(Climber);

/// <summary>Says a ready phrase on the radio.</summary>
public sealed record Radio(string Climber, RadioChannel Channel, string Phrase) : GameAction(Climber);

/// <summary>Works the satellite tracker a climber carries (#260): starts its tracking or stops it,
/// sends a check-in to Base Camp, asks for a weather forecast (#272), or raises its SOS.</summary>
public sealed record Tracker(string Climber, TrackerCommand Do) : GameAction(Climber);

/// <summary>Takes one of the devices they carry out into the hand (#271): the radio, the GPS watch
/// on the wrist, turned up to be read, the weather meter or the tracker, in place of the one in
/// it; or, with <see cref="HandDevice.None"/>, puts away the one they hold.</summary>
public sealed record DeviceInHand(string Climber, HandDevice Device) : GameAction(Climber);

/// <summary>In a camp: goes into the tent at whose door the climber stands, or comes out of the one
/// they're in (<c>Tents</c>).</summary>
public sealed record TentDoorway(string Climber, Going Go) : GameAction(Climber);

/// <summary>In a tent: takes up a chore, melting snow into the bottles, cooking a meal, a nap, a
/// night's sleep or the camp's guitar, in place of the one in hand; or stops (<c>Tents</c>).</summary>
public sealed record TentChore(string Climber, Chore Chore) : GameAction(Climber);

/// <summary>
/// A climber let go: stopped where they stand, along the ground and across it, at a steady pace,
/// the jumar's slide and any haul let go. What a climber does when the releases of whoever steered
/// them will never come: a room's player who left, a climb alone resumed from a save made
/// mid-stride (docs/conventions/room-server.md).
/// </summary>
public sealed class LetGo(string climber)
{
    public IReadOnlyList<GameAction> Actions() =>
    [
        new Walk(climber, Direction.Stop),
        new Across(climber, 0, 0),
        new Pace(climber, Gait.Steady),
        new Jumar(climber, false),
        new Haul(climber, false),
    ];
}
