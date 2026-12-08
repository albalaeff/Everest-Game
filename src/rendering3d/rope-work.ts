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
  /** Lowering down a face of ice on the rope, through the figure-8. */
  readonly lowering: boolean;
  /** Hanging on the rope, after a slip. */
  readonly hanging: boolean;
  /** On their feet, the haul held: pulling the rope in for whoever hangs on it. */
  readonly hauling: boolean;
  /** Going down the route on their feet with a carabiner on the rope: a hand runs down it. */
  readonly downhill: boolean;
  /** Whether a rope held back the step their key asked for. */
  readonly heldBack: boolean;
  /** Whether their hands are free for the rope: not dead, not lying with a bone broken, not on
   * their tools on a face of ice. */
  readonly able: boolean;
}

/** What a hand does with the rope: nothing; takes its device off the harness and clips it on;
 * takes it off the rope and back to the harness; slides the jumar; brakes the rope below the
 * figure-8; holds the rope above them; hauls on it, hand over hand; or runs down it. */
export type HandJob = "free" | "clip" | "unclip" | "jumar" | "brake" | "above" | "haul" | "slide";

/** Where a device is: on the rope; on the rope in the hand, as the jumar is slid up it; in the
 * hand, off the rope; or clipped to the harness. */
export type DeviceAt = "rope" | "held" | "hand" | "harness";

/** A hand at a moment: its job, how far through it it is, 0 to 1 (a clip's reach, an unclip's
 * way back), and how far out to it from where it hangs, 0 to 1. */
export interface HandAt {
  readonly job: HandJob;
  readonly progress: number;
  readonly out: number;
}

/** What the rope work is heard to do (#371): a device taken off the harness, a carabiner's gate
 * pressed open, its snap shut on the rope, taken off the rope, and racked on the harness again;
 * and by `ClimberRopes`, the jumar's cam ratcheting up the rope as the hand pushes it. */
export type RopeSoundKind = "unrack" | "gate" | "clip" | "unclip" | "rack" | "jumar";

/** A sound of the rope work, and the hand it's in: 0 the left, 1 the right. */
export interface RopeSound {
  readonly hand: 0 | 1;
  readonly kind: RopeSoundKind;
}

/**
 * A climber's rope work as the 3D picture shows it (#329), the hands' part of it: the left hand
 * has the carabiner (the second cowstail), the right the jumar (the first), as the 2D picture
 * has them. The physics says what's on the rope and what's going on; this says what each hand
 * is doing about it and how far it's got, in the picture's own seconds. A clip is the hand going
 * to the harness for the device and taking it out to the rope, as long as `CLIP_SECONDS`, though
 * the physics' clip is over sooner; an unclip, which the physics does at once, the hand going to
 * the device on the rope and taking it back to the harness. A hand changes job as fast as a
 * hand goes (`REACH_SECONDS`). And how hard the last tug of a rope that held them back is still
 * felt, 1 at once to 0. Pure: the figure and a test take the same steps.
 */
export class RopeWork {
  /** How long a hand takes to go out to a job, and back from one, in seconds. */
  static readonly REACH_SECONDS = 0.3;
  /** How long a clip takes, from the harness to the rope, and an unclip, from the rope back: the
   * body bends down for a rope lying low, and straightens. */
  static readonly CLIP_SECONDS = 1.4;
  static readonly UNCLIP_SECONDS = 1.2;
  /** How far through a clip the device is in the hand, off the harness, and on the rope; how far
   * through an unclip it's off the rope, and on the harness again. */
  static readonly CLIP_TAKEN = 0.22;
  static readonly CLIP_ON = 0.66;
  /** How far through a clip the hand lets the carabiner go, on the rope, its gate shut: the hand
   * comes back from there. */
  static readonly CLIP_LET = 0.78;
  static readonly UNCLIP_OFF = 0.42;
  static readonly UNCLIP_RACKED = 0.86;
  /** How much of a clip or an unclip the carabiner's gate takes to open, the thumb pressing it in
   * as the hand brings it to the rope, before the rope goes in or out; and to snap shut after. */
  static readonly GATE_OPENING = 0.12;
  static readonly GATE_SNAP = 0.03;
  /** How long a pull of the haul takes, one hand's: out along the rope and back. */
  static readonly HAUL_SECONDS = 1.3;
  /** How fast a tug dies away, a second. */
  private static readonly TUG_FADE = 7;
  /** What a clip and an unclip are heard to do, and how far through them (#371): the device off
   * the harness, the gate pressed open, the rope in and the gate's snap; the gate pressed open on
   * the rope, the rope out and the snap, and the device back on the harness. */
  private static readonly HEARD: Readonly<
    Record<"clip" | "unclip", readonly (readonly [number, RopeSoundKind])[]>
  > = {
    clip: [
      [RopeWork.CLIP_TAKEN, "unrack"],
      [RopeWork.CLIP_ON - RopeWork.GATE_OPENING, "gate"],
      [RopeWork.CLIP_ON, "clip"],
    ],
    unclip: [
      [RopeWork.UNCLIP_OFF - RopeWork.GATE_OPENING, "gate"],
      [RopeWork.UNCLIP_OFF, "unclip"],
      [RopeWork.UNCLIP_RACKED, "rack"],
    ],
  };

  private hands: [HandAt, HandAt] = [
    { job: "free", progress: 0, out: 0 },
    { job: "free", progress: 0, out: 0 },
  ];
  private was: { first: boolean; second: boolean; heldBack: boolean } | null = null;
  private tugging = 0;
  private hauled = 0;
  private readonly heard: RopeSound[] = [];

  /** What the hands were heard to do in the last frame (#371). */
  get sounds(): readonly RopeSound[] {
    return this.heard;
  }

  /** The left hand, then the right. */
  get both(): readonly [HandAt, HandAt] {
    return this.hands;
  }

  /** How hard a rope's tug is still felt, 0 to 1. */
  get tug(): number {
    return this.tugging;
  }

  /** How far through the haul's two pulls the hands are, 0 to 1: the left pulls in the first
   * half, the right in the second. */
  get haul(): number {
    return this.hauled;
  }

  /** Where the jumar is: in the right hand, on the rope, or on the harness. */
  get jumar(): DeviceAt {
    return this.device(1, this.was?.first ?? false);
  }

  /** Where the carabiner is: in the left hand, on the rope, or on the harness. */
  get carabiner(): DeviceAt {
    return this.device(0, this.was?.second ?? false);
  }

  /** Whether the figure-8 is on the harness with the rope through it: lowering. */
  get eight(): boolean {
    return this.hands[1].job === "brake";
  }

  /** How far open the carabiner's gate is, 0 shut to 1 open: opened as the clip brings it to the
   * rope and snapped shut on it; opened on the rope as the unclip takes it off, and shut. */
  get gate(): number {
    const { job, progress } = this.hands[0];
    if (job === "clip") {
      return RopeWork.opening(progress, RopeWork.CLIP_ON);
    }
    if (job === "unclip") {
      return RopeWork.opening(progress, RopeWork.UNCLIP_OFF);
    }
    return 0;
  }

  /** A frame on. */
  advance(moment: RopeMoment): void {
    const { seconds } = moment;
    const was = this.was ?? moment;
    this.tugging *= Math.exp(-RopeWork.TUG_FADE * seconds);
    if (moment.heldBack && !was.heldBack) {
      this.tugging = 1;
    }
    this.heard.length = 0;
    for (const side of [0, 1] as const) {
      const on = side === 1 ? moment.first : moment.second;
      const wasOn = side === 1 ? was.first : was.second;
      const before = this.hands[side];
      const after = this.next(before, this.job(side, moment, on, wasOn), seconds);
      this.hands[side] = after;
      this.hear(side, before, after);
    }
    this.hauled = moment.hauling ? (this.hauled + seconds / (2 * RopeWork.HAUL_SECONDS)) % 1 : 0;
    this.was = { first: moment.first, second: moment.second, heldBack: moment.heldBack };
  }

  /** What a hand's job is now: a clip and an unclip go on to their end. */
  private job(side: 0 | 1, moment: RopeMoment, on: boolean, wasOn: boolean): HandJob {
    if (!moment.able) {
      return "free";
    }
    const own = side === 1 ? "first" : "second";
    const hand = this.hands[side];
    if (moment.clipping === own) {
      return "clip";
    }
    if (hand.job === "clip" && hand.progress < 1 && on) {
      return "clip";
    }
    // On a rope again without the physics' clip, as one stepped aside to let another by clips
    // on again: the hand clips it on all the same.
    if (on && !wasOn && !moment.hanging && !moment.lowering) {
      return "clip";
    }
    if (wasOn && !on && !moment.hanging) {
      return "unclip";
    }
    if (hand.job === "unclip" && hand.progress < 1 && !on) {
      return "unclip";
    }
    if (moment.hanging && (moment.first || moment.second)) {
      return "above";
    }
    if (moment.lowering) {
      return side === 1 ? "brake" : "above";
    }
    if (moment.hauling && (moment.first || moment.second)) {
      return "haul";
    }
    if (side === 1 && moment.jumarHeld && on) {
      return "jumar";
    }
    if (side === 0 && moment.downhill && on) {
      return "slide";
    }
    return "free";
  }

  private next(hand: HandAt, job: HandJob, seconds: number): HandAt {
    const { REACH_SECONDS, CLIP_SECONDS, UNCLIP_SECONDS } = RopeWork;
    const fresh = job !== hand.job;
    const lasts = job === "clip" ? CLIP_SECONDS : job === "unclip" ? UNCLIP_SECONDS : REACH_SECONDS;
    const progress = Math.min((fresh ? 0 : hand.progress) + seconds / lasts, 1);
    // A clip and an unclip take the hand there as they go; another job, out as fast as a hand.
    const toward = job === "free" ? 0 : 1;
    const step = seconds / REACH_SECONDS;
    const out =
      hand.out < toward ? Math.min(hand.out + step, toward) : Math.max(hand.out - step, toward);
    return { job, progress, out };
  }

  /** What a hand was heard to do from `before` to `after`: each of its clip's or its unclip's
   * sounds it went past. */
  private hear(side: 0 | 1, before: HandAt, after: HandAt): void {
    if (after.job !== "clip" && after.job !== "unclip") {
      return;
    }
    const from = after.job === before.job ? before.progress : 0;
    for (const [at, kind] of RopeWork.HEARD[after.job]) {
      if (from < at && after.progress >= at) {
        this.heard.push({ hand: side, kind });
      }
    }
  }

  /** A gate `progress` through its job, the rope going in or out of it at `at`: opening before,
   * and snapping shut after. */
  private static opening(progress: number, at: number): number {
    const { GATE_OPENING, GATE_SNAP } = RopeWork;
    if (progress < at) {
      return Math.max((progress - at + GATE_OPENING) / GATE_OPENING, 0);
    }
    return Math.max(1 - (progress - at) / GATE_SNAP, 0);
  }

  /** Where a hand's device is: in the hand from when a clip takes it off the harness to when
   * it's on the rope, and from when an unclip takes it off the rope to when it's on the harness
   * again; on the rope in the right hand while it slides the jumar; on the harness lowering, the
   * jumar, which doesn't run down a rope; else on the rope while its cowstail is, or on the
   * harness. */
  private device(side: 0 | 1, on: boolean): DeviceAt {
    const { job, progress } = this.hands[side];
    const { CLIP_TAKEN, CLIP_ON, UNCLIP_OFF, UNCLIP_RACKED } = RopeWork;
    if (job === "clip") {
      return progress < CLIP_TAKEN ? "harness" : progress < CLIP_ON ? "hand" : "rope";
    }
    if (job === "unclip") {
      return progress < UNCLIP_OFF ? "rope" : progress < UNCLIP_RACKED ? "hand" : "harness";
    }
    if (job === "jumar" && on) {
      return "held";
    }
    if (job === "brake") {
      return "harness";
    }
    return on ? "rope" : "harness";
  }
}
