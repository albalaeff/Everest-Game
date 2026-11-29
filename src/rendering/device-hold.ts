import type { DeviceKind, HandView } from "../simulation";

/** A device a climber has out (#271): which; how far out it is, 0 where it's carried to 1 where
 * it's used; and whether they're talking into it. */
export interface InHand {
  readonly kind: DeviceKind;
  readonly out: number;
  readonly talking: boolean;
}

/** How long a device takes to come out and to go back, and how long a climber talks into the
 * radio after a phrase, in seconds. */
export interface HoldPace {
  readonly out: number;
  readonly away: number;
  readonly talk: number;
}

/**
 * A device on its way out of where it's carried, in the hand, and on its way back (#271), from
 * the hand as the `Devices` rule has it: what's in it, what was, and for how long. It comes out
 * over `OUT` seconds and goes back over `AWAY`; changed for another, the first goes back before
 * the next comes out. A climber talks into the radio for `TALK` seconds after a phrase. The
 * picture's own seconds, not the mountain's (docs/guidelines.md); it keeps nothing, so a
 * teammate's hand and a replay's show the same. The 3D picture's hand, which takes a mitt off
 * first, is given a slower pace of its own (#326).
 */
export class DeviceHold {
  static readonly OUT = 0.7;
  static readonly AWAY = 0.6;
  static readonly TALK = 1.6;

  static readonly PACE: HoldPace = {
    out: DeviceHold.OUT,
    away: DeviceHold.AWAY,
    talk: DeviceHold.TALK,
  };

  constructor(
    private readonly hand: HandView,
    private readonly pace: HoldPace = DeviceHold.PACE,
  ) {}

  /** What the picture shows of the hand: the device, how far out it is, and whether it's talked
   * into; or nothing, with empty hands. */
  get shown(): InHand | null {
    const { device, was, seconds, spoke } = this.hand;
    const { out, away, talk } = this.pace;
    if (was !== null && seconds < away) {
      return { kind: was, out: 1 - seconds / away, talking: false };
    }
    if (device === null) {
      return null;
    }
    const since = was === null ? seconds : seconds - away;
    const talking = device === "radio" && spoke !== null && spoke < talk;
    return { kind: device, out: Math.min(1, since / out), talking };
  }
}
