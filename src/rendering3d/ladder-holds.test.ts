import { describe, expect, it } from "vitest";

import { LadderHolds } from "./ladder-holds";
import type { LadderLimbs } from "./ladder-holds";

/** A ladder 6 m up a wall, as the route lays them: a rung every 28 cm from 14 cm up. */
const WALL = { lowest: 0.14, highest: 0.14 + 20 * LadderHolds.SPACING };
const ON_THE_WALL = new LadderHolds(WALL);
const HANDS = [0, 1] as const;
const FEET = [2, 3] as const;
const LIMBS: readonly (0 | 1 | 2 | 3)[] = [...HANDS, ...FEET];

/** The limbs at each centimetre of a climb from `from` to `to` metres up the ladder. */
function climb(from: number, to: number): { readonly up: number; readonly limbs: LadderLimbs }[] {
  const way = Math.sign(to - from);
  const frames = [];
  for (let up = from; (to - up) * way >= 0; up += way * 0.01) {
    frames.push({ up, limbs: ON_THE_WALL.limbs(up) });
  }
  return frames;
}

/** Whether `up` is one of the ladder's rungs. */
function aRung(up: number): boolean {
  const index = (up - WALL.lowest) / LadderHolds.SPACING;
  return Math.abs(index - Math.round(index)) < 1e-9 && up <= WALL.highest + 1e-9;
}

describe("hands and feet on a ladder up a wall, rung by rung", () => {
  it("holds every hand and foot not moving on a rung, or a foot on the ground", () => {
    for (const { limbs } of climb(0, 2.4)) {
      for (const limb of LIMBS) {
        const { up, moving } = limbs[limb];
        if (moving === 0) {
          expect(aRung(up) || (FEET.includes(limb as 2 | 3) && up === 0)).toBe(true);
        }
      }
    }
  });

  it("keeps a hand or foot on its rung while the body climbs past it, and moves it two rungs up", () => {
    for (const limb of LIMBS) {
      let held: number | null = null;
      let moves = 0;
      for (const { limbs } of climb(0.6, 2.4)) {
        const { up, moving } = limbs[limb];
        if (moving > 0) {
          held = null;
        } else if (held === null) {
          held = up;
          moves += 1;
        } else {
          expect(up).toBeCloseTo(held, 9);
        }
      }
      expect(moves).toBeGreaterThanOrEqual(3);
    }
  });

  it("moves one limb after another, right hand, left foot, left hand, right foot, never three at once", () => {
    const started: number[] = [];
    let before = ON_THE_WALL.limbs(0.6);
    for (const { limbs } of climb(0.61, 1.8)) {
      for (const limb of LIMBS) {
        if (before[limb].moving === 0 && limbs[limb].moving > 0) {
          started.push(limb);
        }
      }
      expect(limbs.filter(({ moving }) => moving > 0).length).toBeLessThanOrEqual(2);
      before = limbs;
    }
    const order = [1, 2, 0, 3];
    const first = order.indexOf(started[0] ?? -1);
    expect(first).toBeGreaterThanOrEqual(0);
    for (const [index, limb] of started.entries()) {
      expect(limb).toBe(order[(first + index) % order.length]);
    }
  });

  it("has the hands on rungs above the head and the feet on rungs under the hips", () => {
    for (const { up, limbs } of climb(0.3, 1.2)) {
      for (const hand of HANDS) {
        expect(limbs[hand].up - up).toBeGreaterThan(1.2);
        expect(limbs[hand].up - up).toBeLessThan(1.9);
      }
      for (const foot of FEET) {
        expect(limbs[foot].up - up).toBeGreaterThan(-0.05);
        expect(limbs[foot].up - up).toBeLessThan(0.6);
      }
    }
  });

  it("comes down the way it went up, each limb moving down two rungs onto the one it held before", () => {
    const up = climb(0.6, 2.4);
    const down = climb(2.4, 0.6);
    const held = (frames: typeof up, limb: 0 | 1 | 2 | 3): number[] =>
      frames
        .map(({ limbs }) => limbs[limb])
        .filter(({ moving }) => moving === 0)
        .map(({ up: rung }) => Math.round(rung * 1000))
        .filter((rung, index, all) => index === 0 || all[index - 1] !== rung);
    for (const limb of LIMBS) {
      expect(held(down, limb)).toEqual(held(up, limb).reverse());
    }
  });

  it("puts each boot down on a rung once every two rungs climbed, the left and the right in turn, up and down (#352)", () => {
    for (const [from, to] of [
      [0.6, 2.84],
      [2.84, 0.6],
    ] as const) {
      const landed: (0 | 1)[] = [];
      let before = ON_THE_WALL.limbs(from);
      for (const { limbs } of climb(from, to)) {
        for (const foot of LadderHolds.landed(before, limbs)) {
          // Down on a rung, holding it, where the boot stays till its next turn.
          expect(limbs[FEET[foot]].moving).toBe(0);
          expect(aRung(limbs[FEET[foot]].up)).toBe(true);
          landed.push(foot);
        }
        before = limbs;
      }
      // 2.24 m is eight rungs: four turns of each boot's.
      expect(landed.length).toBeGreaterThanOrEqual(7);
      expect(landed.length).toBeLessThanOrEqual(9);
      for (const [index, foot] of landed.entries()) {
        expect(foot).not.toBe(landed[index - 1]);
      }
    }
  });

  it("puts no boot down while the climber stands on the rungs, nor a boot already on one", () => {
    const standing = ON_THE_WALL.limbs(1.3);
    expect(LadderHolds.landed(standing, ON_THE_WALL.limbs(1.3))).toEqual([]);
    const moving = climb(0.6, 2.4).find(({ limbs }) => limbs[2].moving > 0.5);
    expect(moving).toBeDefined();
    const at = moving?.limbs ?? standing;
    expect(LadderHolds.landed(at, at)).toEqual([]);
  });

  it("puts the last boot down on the ground, stepping off the lowest rung below the ladder's foot", () => {
    const landed: { readonly foot: 0 | 1; readonly up: number }[] = [];
    let before = ON_THE_WALL.limbs(1.2);
    for (const { limbs } of climb(1.2, -0.6)) {
      for (const foot of LadderHolds.landed(before, limbs)) {
        landed.push({ foot, up: limbs[FEET[foot]].up });
      }
      before = limbs;
    }
    expect(landed.at(-1)?.up).toBe(0);
  });

  it("stands a foot on the ground below the lowest rung, and keeps a hand on the highest at the top", () => {
    const bottom = ON_THE_WALL.limbs(0);
    expect(FEET.some((foot) => bottom[foot].up === WALL.lowest || bottom[foot].up === 0)).toBe(
      true,
    );
    for (const foot of FEET) {
      expect(bottom[foot].up).toBeLessThanOrEqual(WALL.lowest + 2 * LadderHolds.SPACING);
    }
    const top = ON_THE_WALL.limbs(WALL.highest + 0.14);
    for (const hand of HANDS) {
      expect(top[hand].up).toBeLessThanOrEqual(WALL.highest + 1e-9);
    }
  });
});
