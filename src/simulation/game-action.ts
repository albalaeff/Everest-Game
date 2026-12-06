/** Which climber an action is for. Players' climbers and NPCs' are alike to the core. */
export type ClimberId = string;

interface ClimberAction {
  readonly climber: ClimberId;
}

type Vertical = "up" | "down";
type Horizontal = "left" | "right";

/**
 * Walks one of eight ways until another `walk` says otherwise: a held key is two actions. Left and
 * right go along the slope, up and down on ladders and ropes, and a diagonal is both at once.
 */
export interface Walk extends ClimberAction {
  readonly kind: "walk";
  readonly direction: Vertical | Horizontal | `${Vertical}-${Horizontal}` | "stop";
}

/**
 * Walks across the glacier, off the trail or back onto it, until another `across` says otherwise
 * (free movement, #338). `share` is the sine of the angle the way they go makes with the route,
 * to the right of it and, below nought, to the left: on its own it's the walk, and with a `walk`
 * along the ground, the two make one way. They go no further than `to`, metres to the right of
 * the trail's middle, or to its left below nought: as far as the player's game finds the glacier
 * clear, of its towers, walls and tents. A share of nought stops it.
 */
export interface Across extends ClimberAction {
  readonly kind: "across";
  readonly share: number;
  readonly to: number;
}

/** Turns to face out of the slope, toward the viewer, standing (#235): the first push back the
 * way a climber came, which the next `walk` turns into a walk, side-on again. */
export interface Turn extends ClimberAction {
  readonly kind: "turn";
  readonly toward: "viewer";
}

/** Sets the walking pace, until another `pace` says otherwise. */
export interface Pace extends ClimberAction {
  readonly kind: "pace";
  readonly pace: "rest-step" | "steady" | "faster";
}

/** Clips a cowstail onto the next rope. */
export interface Clip extends ClimberAction {
  readonly kind: "clip";
  readonly cowstail: "first" | "second";
}

/** Takes a cowstail off its rope, which is possible and dangerous. */
export interface Unclip extends ClimberAction {
  readonly kind: "unclip";
  readonly cowstail: "first" | "second";
}

/** Holds the jumar, sliding it along the fixed rope, or lets it go. */
export interface Jumar extends ClimberAction {
  readonly kind: "jumar";
  readonly held: boolean;
}

/** Hauls a partner who hangs on the rope below up to the edge, while held, or lets go (#209);
 * and, held by a casualty, helps them as a rescuer does (#241): first aid, the anchor of a rescue
 * line, the haul up it, onto the back and off it (docs/conventions/slope-physics.md → Rescue). */
export interface Haul extends ClimberAction {
  readonly kind: "haul";
  readonly held: boolean;
}

/** A climber's hand. */
export type Hand = "left" | "right";

/**
 * Places the ice axe or the crampons at a point on the slope, in metres. The pick goes in with
 * the tool in `hand` (#344): it comes out of the ice, if it's in, and goes in at the point, the
 * other hand's pick staying in, and on the axe alone the axe goes into that hand; the crampons'
 * step down plants the axe over the lip with it. With no hand, the tool in the hand whose pick
 * they don't hang from, so the tools take turns, the first in the right.
 */
export interface Tool extends ClimberAction {
  readonly kind: "tool";
  readonly tool: "ice-axe" | "crampons";
  readonly x: number;
  readonly y: number;
  readonly hand?: Hand;
}

/** In a camp: takes one of an item from its store into the pack, or leaves one there: a jumar, a
 * second ice tool, a litre of water, a bar of food, a bottle of oxygen, a first-aid kit or a
 * rescue kit (`Packs`). */
export interface PackChange extends ClimberAction {
  readonly kind: "pack";
  readonly item: "jumar" | "ice-tool" | "water" | "food" | "oxygen" | "first-aid" | "rescue-kit";
  readonly change: "take" | "leave";
}

/** Drinks from the water in the pack, or eats a bar of its food. */
export interface UseItem extends ClimberAction {
  readonly kind: "use";
  readonly item: "water" | "food";
}

/** Turns the oxygen flow up or down a notch. */
export interface Oxygen extends ClimberAction {
  readonly kind: "oxygen";
  readonly change: "up" | "down";
}

/** Checks symptoms, the pulse oximeter and the fingers. */
export interface CheckSelf extends ClimberAction {
  readonly kind: "check-self";
}

/** Says a ready phrase on the radio. */
export interface Radio extends ClimberAction {
  readonly kind: "radio";
  readonly channel: "guide" | "base-camp" | "group";
  readonly phrase: string;
}

/** Works the satellite tracker a climber carries (#260): starts its tracking or stops it, sends a
 * check-in to Base Camp, asks for a weather forecast (#272), or raises its SOS. */
export interface Tracker extends ClimberAction {
  readonly kind: "tracker";
  readonly do: "track" | "stop" | "check-in" | "weather" | "sos";
}

/** Takes one of the devices they carry out into the hand (#271): the radio, the GPS watch on the
 * wrist, turned up to be read, the weather meter or the tracker, in place of the one in it; or,
 * with `none`, puts away the one they hold. */
export interface DeviceInHand extends ClimberAction {
  readonly kind: "device";
  readonly device: "radio" | "gps" | "wind" | "tracker" | "none";
}

/** In a camp: goes into the tent at whose door the climber stands, or comes out of the one
 * they're in (`Tents`). */
export interface TentDoorway extends ClimberAction {
  readonly kind: "tent";
  readonly go: "in" | "out";
}

/** In a tent: takes up a chore, melting snow into the bottles, cooking a meal, a nap, a night's
 * sleep or the camp's guitar, in place of the one in hand; or stops (`Tents`). */
export interface TentChore extends ClimberAction {
  readonly kind: "chore";
  readonly chore: "melt" | "cook" | "nap" | "sleep" | "guitar" | "stop";
}

/**
 * Everything a climber can do: the spec's controls table (Gameplay). It's all the core ever hears:
 * the input layer (#18) turns keys, the mouse, touch and a gamepad into these, and an NPC's
 * agent sends the same. Plain data, because replays and the room server keep and send them.
 */
export type GameAction =
  | Walk
  | Across
  | Turn
  | Pace
  | Clip
  | Unclip
  | Jumar
  | Haul
  | Tool
  | PackChange
  | UseItem
  | Oxygen
  | CheckSelf
  | Radio
  | Tracker
  | DeviceInHand
  | TentDoorway
  | TentChore;

/**
 * A climber let go: stopped where they stand, along the ground and across it, at a steady pace,
 * the jumar's slide and any haul let go. What a
 * climber does when the releases of whoever steered them will never come: a room's player who
 * left, a climb alone resumed from a save made mid-stride (docs/conventions/room-server.md).
 */
export class LetGo {
  constructor(private readonly climber: ClimberId) {}

  actions(): readonly GameAction[] {
    const { climber } = this;
    return [
      { kind: "walk", climber, direction: "stop" },
      { kind: "across", climber, share: 0, to: 0 },
      { kind: "pace", climber, pace: "steady" },
      { kind: "jumar", climber, held: false },
      { kind: "haul", climber, held: false },
    ];
  }
}
