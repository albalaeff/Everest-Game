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
