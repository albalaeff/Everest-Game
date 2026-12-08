import { Vector3 } from "three";
import type { Object3D } from "three";

import { Breathing } from "../rendering/breathing";
import type { HazardKind, Tiredness } from "../simulation";
import type { Blade, StrikeSink } from "./climber-tools";
import type { RopeClink } from "./climbers";
import type { HazardGoing } from "./hazards-heard";
import type { RopeSoundKind } from "./rope-work";
import type { Spot } from "./trail";
import type { Footfall, Footing } from "./underfoot";

/** Where a sound is made, as the player's ears hear it: whether it's their own, how far from
 * their ears, in metres, and how far to their right, from −1 on their left to 1 on their right. */
export interface HeardFrom {
  readonly own: boolean;
  readonly distance: number;
  readonly pan: number;
}

/** A boot put down where the player can hear it (#352): what it came down on, how far it sank,
 * how soft the snow is, and how much of a walk it was; whose and where. */
export interface HeardStep extends HeardFrom {
  readonly footing: Footing;
  readonly sink: number;
  readonly softness: number;
  readonly pace: number;
}

/** A pick heard (#371): struck into the ice, biting well or poorly, or worked out of it. */
export interface HeardStrike extends HeardFrom {
  readonly kind: "strike" | "poor" | "pull";
}

/** The rope work heard (#371): a carabiner's gate, its snap, the jumar's cam, and the rest. */
export interface HeardRope extends HeardFrom {
  readonly kind: RopeSoundKind;
}

/** A hazard of the route heard (#371): beginning to go, or coming down. */
export interface HeardHazard extends HeardFrom {
  readonly kind: HazardKind;
  readonly phase: "warning" | "falling";
}

/** A breath of the player's (#371): in or out, how hard, 0 at rest at the mountain's foot to 1
 * gasping, and whether it's through an oxygen mask. */
export interface HeardBreath {
  readonly out: boolean;
  readonly hard: number;
  readonly masked: boolean;
}

/** The air round the player this frame (#371): how hard the wind blows, 0 to 1, and a gust on
 * its way to jolt the climbers; how far into a tent they are, 0 to 1, and whether its stove
 * burns; the nearest tent outside, if one is near; how warm the day is for the ice, 0 to 1; and
 * whether they sleep. */
export interface HeardAir {
  readonly wind: number;
  readonly blowing: number;
  readonly inside: number;
  readonly stove: boolean;
  readonly tent: { readonly distance: number; readonly pan: number } | null;
  readonly warmth: number;
  readonly asleep: boolean;
}

/** What hears the 3D picture (#352, #371): the page's sound, which the picture knows only as
 * this. */
export interface SceneListener {
  stepped(step: HeardStep): void;
  struck(strike: HeardStrike): void;
  roped(rope: HeardRope): void;
  hazard(hazard: HeardHazard): void;
  breathed(breath: HeardBreath): void;
  /** Each frame, `seconds` after the last. */
  heard(seconds: number, air: HeardAir): void;
}

/** The player's body as it breathes this frame: how high, how tired, whether on the move, on
 * oxygen, and whether it breathes where it's heard: not dead, nor asleep. */
export interface BreathingBody {
  readonly altitude: number;
  readonly tiredness: Tiredness;
  readonly moving: boolean;
  readonly masked: boolean;
  readonly heard: boolean;
}

/** A pick heard before the frame's ears are placed: what it did, whose, and where. */
interface PickHeard {
  readonly kind: HeardStrike["kind"];
  readonly own: boolean;
  readonly at: Spot;
}

/**
 * The player's ears in the 3D picture (#352, #371): where the camera is, and which way its right
 * is, so each sound the picture makes is told to who listens with how far off it is and to which
 * side: the boots put down, the picks in the ice (told to the ice and the ears both, as
 * `PicksHeard`), the rope work's steel, the route's hazards going where their zones are, the
 * player's own breath at the pace their body breathes (`Breathing`, the 2D picture's), and the
 * air round them each frame. The player's own boots are under them, the left a touch to the
 * left. It holds no game state: only where the ears are and where the breath is.
 */
export class SceneEars {
  /** How far to a side the player's own boots are heard: barely, as they're under them. */
  private static readonly OWN_FEET = 0.06;

  private readonly listeners: SceneListener[] = [];
  private readonly ears = new Vector3();
  private readonly right = new Vector3();
  private readonly to = new Vector3();
  private readonly picks: PickHeard[] = [];
  private readonly breathing = new Breathing();

  /** Tells `listener` of every sound from now on. */
  listen(listener: SceneListener): void {
    this.listeners.push(listener);
  }

  /** Whether anything listens: nothing is worked out for no one. */
  get listening(): boolean {
    return this.listeners.length > 0;
  }

  /** A strike sink that tells `ice` of each pick and the ears too. */
  picksInto(ice: StrikeSink): StrikeSink {
    return new PicksHeard(ice, this);
  }

  /** A pick heard: kept until the frame's ears are placed. */
  pick(kind: HeardStrike["kind"], own: boolean, at: Spot): void {
    if (this.listening) {
      this.picks.push({ kind, own, at: { x: at.x, y: at.y, z: at.z } });
    }
  }

  /** The ears where `head` is this frame, the camera, turned as it is. */
  place(head: Object3D): void {
    this.ears.copy(head.position);
    this.right.set(1, 0, 0).applyQuaternion(head.quaternion);
  }

  /** How far a sound made `at` is from the ears, and to which side. */
  from(at: Spot, own: boolean): HeardFrom {
    const to = this.to.set(at.x, at.y, at.z).sub(this.ears);
    const distance = to.length();
    return { own, distance, pan: distance < 1e-3 ? 0 : to.dot(this.right) / distance };
  }

  /** A boot put down, on snow `softness` soft. */
  stepped(footfall: Footfall, softness: number): void {
    if (!this.listening) {
      return;
    }
    const { at, footing, sink, own, pace, foot } = footfall;
    const from = this.from(at, own);
    const pan = own ? (foot === 0 ? -SceneEars.OWN_FEET : SceneEars.OWN_FEET) : from.pan;
    const step: HeardStep = { ...from, pan, footing, sink, softness, pace };
    for (const listener of this.listeners) {
      listener.stepped(step);
    }
  }

  /** The picks heard since the last frame, and the rope work's steel of this one. */
  gear(clinks: readonly RopeClink[]): void {
    for (const { kind, own, at } of this.picks) {
      const strike: HeardStrike = { ...this.from(at, own), kind };
      for (const listener of this.listeners) {
        listener.struck(strike);
      }
    }
    this.picks.length = 0;
    for (const { kind, own, at } of clinks) {
      const rope: HeardRope = { ...this.from(at, own), kind };
      for (const listener of this.listeners) {
        listener.roped(rope);
      }
    }
  }

  /** A hazard going, made `at`. */
  hazard({ kind, phase }: HazardGoing, at: Spot): void {
    const hazard: HeardHazard = { ...this.from(at, false), kind, phase };
    for (const listener of this.listeners) {
      listener.hazard(hazard);
    }
  }

  /** The player's breath `seconds` on: each breath in and out told as it comes. */
  breathe(seconds: number, body: BreathingBody): void {
    if (!this.listening || !body.heard) {
      return;
    }
    const period = Breathing.period(body.altitude, body.tiredness, body.moving);
    const before = this.breathing.where;
    this.breathing.advance(seconds, period);
    const after = this.breathing.where;
    const { REST_SECONDS, FASTEST_SECONDS, EXHALE } = Breathing;
    const hard = Math.min(
      Math.max((REST_SECONDS - period) / (REST_SECONDS - FASTEST_SECONDS), 0),
      1,
    );
    // The breath out at the middle of a breath, then the next breath in at its end.
    const breaths: boolean[] = [];
    if (before < EXHALE.from && (after >= EXHALE.from || after < before)) {
      breaths.push(true);
    }
    if (after < before) {
      breaths.push(false);
    }
    for (const out of breaths) {
      for (const listener of this.listeners) {
        listener.breathed({ out, hard, masked: body.masked });
      }
    }
  }

  /** The air round the player this frame. */
  air(seconds: number, air: HeardAir): void {
    for (const listener of this.listeners) {
      listener.heard(seconds, air);
    }
  }
}

/** The picks' strikes told to the ice, its scars and chips, and to the ears both (#371). */
class PicksHeard implements StrikeSink {
  constructor(
    private readonly ice: StrikeSink,
    private readonly ears: SceneEars,
  ) {}

  struck(blade: Blade, poor: boolean, own: boolean): void {
    this.ice.struck(blade, poor, own);
    this.ears.pick(poor ? "poor" : "strike", own, blade.point);
  }

  pulled(blade: Blade, own: boolean): void {
    this.ice.pulled(blade, own);
    this.ears.pick("pull", own, blade.point);
  }
}
