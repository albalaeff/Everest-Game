/** A ladder's rungs as a climber on it reaches them, in metres up it from its lower end: the
 * lowest and the highest, the others `LadderHolds.SPACING` apart between them. */
export interface Rungs {
  readonly lowest: number;
  readonly highest: number;
}

/** Where one of a climber's hands or feet is on a ladder: how far up it, in metres from its
 * lower end, the rung it holds or stands on, or one between two as it moves; and how far
 * through that move it is, 0 holding to 1 at the next rung, or 0 on a rung. Nought up the
 * ladder for a foot on the ground at its foot. */
export interface LadderLimb {
  readonly up: number;
  readonly moving: number;
}

/** A climber's hands and feet on a ladder: left hand, right hand, left foot, right foot. */
export type LadderLimbs = readonly [LadderLimb, LadderLimb, LadderLimb, LadderLimb];

/**
 * Hands and feet on a ladder that stands against a wall, rung by rung. The physics moves a
 * climber up a ladder as a point; a climber's hands and feet go up it a rung at a time, one after
 * the other: the right hand, the left foot, the left hand, the right foot, each moved two rungs up
 * while the other three hold, and held on its rung while the body goes up past it. Each is
 * where it is from how far up the ladder the climber is, so a hand on a rung stays on it however
 * the body moves, standing still or climbing, up or down, and a hand that moves comes off one rung
 * and onto another. Below the lowest rung a foot stands on the ground; above the highest a hand
 * keeps the highest. Pure: the picture and a test in Node take the same holds.
 */
export class LadderHolds {
  /** How far apart a ladder's rungs are, in metres: the route's ladders (`RouteKit`). */
  static readonly SPACING = 0.28;
  /** Each limb's turn and reach: when in the climb it moves, in rungs of the climber's own way
   * up, of the two a limb's moves come round in; and how high over the climber's feet, in
   * metres, the rung it holds is when it's just been put there, the highest it's held. A hand
   * goes on a rung above the head, a foot on one just over the ground it stands on. */
  private static readonly LIMBS: readonly (readonly [number, number])[] = [
    [1, 1.72],
    [0, 1.72],
    [0.5, 0.36],
    [1.5, 0.36],
  ];
  /** How much of a limb's turn, in rungs, its move up to the next rung takes: the rest it holds. */
  private static readonly MOVE = 0.8;

  /** The holds on a ladder with these rungs. */
  constructor(private readonly rungs: Rungs) {}

  /** Where each hand and foot is with the climber's feet `up` metres up the ladder from its lower
   * end. */
  limbs(up: number): LadderLimbs {
    const [leftHand, rightHand, leftFoot, rightFoot] = LadderHolds.LIMBS.map(([turn, reach]) =>
      this.limb(up, turn, reach, reach < 1),
    );
    if (
      leftHand === undefined ||
      rightHand === undefined ||
      leftFoot === undefined ||
      rightFoot === undefined
    ) {
      throw new RangeError("A climber has two hands and two feet");
    }
    return [leftHand, rightHand, leftFoot, rightFoot];
  }

  /** The boots put down between two moments of a climb, `before` and `now` (#352): 0 the left,
   * 1 the right, each that was moving and holds now, on its rung, or on the ground at the
   * ladder's foot. */
  static landed(before: LadderLimbs, now: LadderLimbs): readonly (0 | 1)[] {
    const feet = [
      [before[2], now[2]],
      [before[3], now[3]],
    ] as const;
    return ([0, 1] as const).filter((foot) => {
      const [was, is] = feet[foot];
      return was.moving > 0 && is.moving === 0;
    });
  }

  /** One limb: `turn` and `reach` as `LIMBS` gives them; a foot steps off the lowest rung onto
   * the ground. */
  private limb(up: number, turn: number, reach: number, foot: boolean): LadderLimb {
    const { SPACING, MOVE } = LadderHolds;
    const { rungs } = this;
    // The climber's way up in rungs from the lowest, and where in its turns the limb is: each
    // turn two rungs of it, the limb on one rung for the first part and moving to the next.
    const climbed = (up - rungs.lowest) / SPACING;
    const turns = (climbed - turn) / 2;
    const round = Math.floor(turns);
    const into = turns - round;
    // The rung it has held since its turn began: at its reach over the feet then, and lower
    // under them as they climb past it.
    const rung = 2 * round + Math.round(reach / SPACING + turn);
    const hold = 1 - MOVE / 2;
    const moving = into < hold ? 0 : (into - hold) / (MOVE / 2);
    const eased = moving * moving * (3 - 2 * moving);
    const from = this.rungAt(rung, foot);
    const to = this.rungAt(rung + 2, foot);
    return { up: from + (to - from) * eased, moving: from === to ? 0 : moving };
  }

  /** How far up the ladder its rung `index` from the lowest is, kept to its rungs: the ground
   * under the lowest for a foot, and the highest above it for anything. */
  private rungAt(index: number, foot: boolean): number {
    const { rungs } = this;
    const up = rungs.lowest + index * LadderHolds.SPACING;
    if (up > rungs.highest + 1e-9) {
      return rungs.highest;
    }
    if (up < rungs.lowest - 1e-9) {
      return foot ? 0 : rungs.lowest;
    }
    return up;
  }
}
