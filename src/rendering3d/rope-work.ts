/** What a climber is doing with the rope this frame, as the physics has it (#329). */
export interface RopeMoment {
  /** The frame's seconds. */
  readonly seconds: number;
  /** Whether the jumar's cowstail is on a rope, and the carabiner's. */
  readonly first: boolean;
  readonly second: boolean;
  /** Which cowstail's carabiner is going onto a rope: the hand's at it. */
  readonly clipping: "first" | "second" | null;
  /** Whether the hand slides the jumar. */
  readonly jumarHeld: boolean;
  /** Lowering down a step of ice on the rope, through the figure-8. */
  readonly lowering: boolean;
  /** Hanging on the rope, after a slip. */
  readonly hanging: boolean;
  /** On their feet, the haul held: pulling the rope in for whoever hangs on it. */
  readonly hauling: boolean;
  /** Walking down the route on easy ground with a carabiner on the rope: the rope round the arm. */
  readonly downhill: boolean;
  /** Whether a rope held back the step their key asked for. */
  readonly heldBack: boolean;
  /** Whether they can do anything with their hands: not dead, not lying with a bone broken. */
  readonly able: boolean;
}

/** What a hand does with the rope: nothing; takes its device off the harness and clips it on;
 * takes it off the rope and back to the harness; slides the jumar; brakes the rope below a
 * figure-8; holds the rope above them; hauls on it; or has it round the arm going down. */
export type HandJob = "free" | "clip" | "unclip" | "jumar" | "brake" | "above" | "haul" | "wrap";

/** Where a device is: on the rope, in the hand, or clipped to the harness. */
export type DeviceAt = "rope" | "hand" | "harness";

/** A hand at a moment: its job, how far through it it is, 0 to 1 (a clip's reach, an unclip's
 * way back), and how far out to it from where it hangs, 0 to 1. */
export interface Hand {
  readonly job: HandJob;
  readonly progress: number;
  readonly out: number;
}

/**
 * A climber's rope work as the 3D picture shows it (#329), the hands' part of it: the left hand
 * has the carabiner (the second cowstail), the right the jumar (the first), as the 2D picture
 * has them. The physics says what's on the rope and what's going on; this says what each hand
 * is doing about it and how far it's got, in the picture's own seconds: a clip is the hand
 * reaching from the harness to the rope, as long as the physics' clip takes, and an unclip,
 * which the physics does at once, the hand taking the device back to the harness. And how
 * hard the last tug of a rope that held them back is still felt, 1 at once to 0. Pure: the
 * figure and a test take the same steps.
 */
export class RopeWork {
  /** How long a hand takes to go out to a job, and back from one, in seconds. */
  static readonly REACH_SECONDS = 0.3;
  /** How long a clip's reach to the rope takes, and an unclip's way back to the harness. */
  static readonly CLIP_SECONDS = 0.45;
  static readonly UNCLIP_SECONDS = 0.6;
  /** How fast a tug dies away, a second. */
  private static readonly TUG_FADE = 9;

  private hands: [Hand, Hand] = [
    { job: "free", progress: 0, out: 0 },
    { job: "free", progress: 0, out: 0 },
  ];
  private was: { first: boolean; second: boolean; heldBack: boolean } | null = null;
  private tugging = 0;

  /** The left hand, then the right. */
  get both(): readonly [Hand, Hand] {
    return this.hands;
  }

  /** How hard a rope's tug is still felt, 0 to 1. */
  get tug(): number {
    return this.tugging;
  }

  /** Where the jumar is. */
  get jumar(): DeviceAt {
    return this.device(1, this.was?.first ?? false);
  }

  /** Where the carabiner is. */
  get carabiner(): DeviceAt {
    return this.device(0, this.was?.second ?? false);
  }

  /** A frame on. */
  advance(moment: RopeMoment): void {
    const { seconds } = moment;
    const was = this.was ?? moment;
    this.tugging *= Math.exp(-RopeWork.TUG_FADE * seconds);
    if (moment.heldBack && !was.heldBack) {
      this.tugging = 1;
    }
    for (const side of [0, 1] as const) {
      const on = side === 1 ? moment.first : moment.second;
      const wasOn = side === 1 ? was.first : was.second;
      this.hands[side] = this.next(this.hands[side], this.job(side, moment, on, wasOn), seconds);
    }
    this.was = { first: moment.first, second: moment.second, heldBack: moment.heldBack };
  }

  /** What a hand's job is now: an unclip goes on until the device is back on the harness. */
  private job(side: 0 | 1, moment: RopeMoment, on: boolean, wasOn: boolean): HandJob {
    if (!moment.able) {
      return "free";
    }
    const own = side === 1 ? "first" : "second";
    const hand = this.hands[side];
    if (moment.clipping === own) {
      return "clip";
    }
    if (wasOn && !on && !moment.hanging) {
      return "unclip";
    }
    if (hand.job === "unclip" && hand.progress < 1 && !on) {
      return "unclip";
    }
    if (moment.hanging) {
      return "above";
    }
    if (moment.lowering) {
      return side === 1 ? "brake" : "above";
    }
    if (moment.hauling) {
      return "haul";
    }
    if (side === 1 && moment.jumarHeld && on) {
      return "jumar";
    }
    if (side === 0 && moment.downhill && (moment.first || moment.second)) {
      return "wrap";
    }
    return "free";
  }

  private next(hand: Hand, job: HandJob, seconds: number): Hand {
    const { REACH_SECONDS, CLIP_SECONDS, UNCLIP_SECONDS } = RopeWork;
    const fresh = job !== hand.job;
    const lasts = job === "clip" ? CLIP_SECONDS : job === "unclip" ? UNCLIP_SECONDS : REACH_SECONDS;
    const progress = Math.min((fresh ? 0 : hand.progress) + seconds / lasts, 1);
    const toward = job === "free" ? 0 : 1;
    const step = seconds / REACH_SECONDS;
    const out =
      hand.out < toward ? Math.min(hand.out + step, toward) : Math.max(hand.out - step, toward);
    return { job, progress, out };
  }

  /** Where a hand's device is: in the hand while it clips it, and on the way back from the rope
   * after the hand's first half of the way; on the rope while its cowstail is, but the jumar
   * while lowering; else on the harness. */
  private device(side: 0 | 1, on: boolean): DeviceAt {
    const { job, progress } = this.hands[side];
    if (job === "clip" || (job === "unclip" && progress >= 0.4) || (job === "jumar" && on)) {
      return job === "unclip" && progress >= 1 ? "harness" : "hand";
    }
    if (job === "unclip") {
      return "rope";
    }
    // Lowering on the figure-8 the right hand brakes, and the jumar, which can't run down a
    // rope, is off it, on the harness.
    if (job === "brake") {
      return "harness";
    }
    return on ? "rope" : "harness";
  }
}
