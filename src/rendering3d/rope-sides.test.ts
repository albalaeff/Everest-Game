import { describe, expect, it } from "vitest";

import { RopeSides } from "./rope-sides";

/** A straight rope along x, `metres` long, a point every `step`, rising `rise` over its length. */
function straight(metres: number, step: number, rise = 0): { xs: number[]; ys: number[] } {
  const count = Math.round(metres / step) + 1;
  const xs = Array.from({ length: count }, (_, index) => index * step);
  return { xs, ys: xs.map((x) => (x / metres) * rise) };
}

function sidesOf(
  rope: { xs: number[]; ys: number[] },
  held: Parameters<RopeSides["fill"]>[4],
): number[] {
  const sides = new Float64Array(rope.xs.length);
  new RopeSides().fill(rope.xs, rope.ys, rope.xs.length, 0.55, held, sides);
  return [...sides];
}

describe("RopeSides", () => {
  it("runs a rope nobody holds where its anchors are, beside the trail", () => {
    const sides = sidesOf(straight(10, 0.5), []);
    expect(sides.every((side) => side === 0.55)).toBe(true);
  });

  it("draws a rope out to a hand holding it, back and on with it less and less", () => {
    const rope = straight(10, 0.1);
    const sides = sidesOf(rope, [{ x: 5, y: 0, side: 0.15, load: 0, pulled: false }]);
    expect(sides[50]).toBeCloseTo(0.15, 6);
    // Half a metre on, still near the hand; past the reach, back where the anchors are.
    expect(sides[55]).toBeLessThan(0.2);
    expect(sides[50 + 26]).toBeCloseTo(0.55, 6);
    expect(sides[50 - 26]).toBeCloseTo(0.55, 6);
    expect(sides[0]).toBe(0.55);
    expect(sides[100]).toBe(0.55);
  });

  it("goes straight from a climber it bears to the anchor above them", () => {
    // The rope rises 3 m over 10 m: its last anchor is above a climber hanging at its middle.
    const rope = straight(10, 0.1, 3);
    const sides = sidesOf(rope, [{ x: 5, y: 1.5, side: 0, load: 1, pulled: false }]);
    // Up to the anchor, the side changes evenly: half way, half way across.
    expect(sides[75]).toBeCloseTo(0.275, 2);
    expect(sides[90]).toBeCloseTo(0.44, 2);
    // Below the climber it hangs back to its line over the hand's reach, not straight.
    expect(sides[24]).toBeCloseTo(0.55, 6);
  });

  it("runs from one hold to the next between them, as near each as they are", () => {
    const rope = straight(10, 0.1);
    const sides = sidesOf(rope, [
      { x: 4, y: 0, side: 0.1, load: 0, pulled: false },
      { x: 5, y: 0, side: 0.3, load: 0, pulled: false },
    ]);
    expect(sides[40]).toBeCloseTo(0.1, 6);
    expect(sides[50]).toBeCloseTo(0.3, 6);
    expect(sides[45]).toBeCloseTo(0.2, 2);
  });

  it("is pulled tight both ways from hands that pull it", () => {
    const rope = straight(10, 0.1);
    const sides = sidesOf(rope, [{ x: 5, y: 0, side: 0.05, load: 1, pulled: true }]);
    expect(sides[25]).toBeCloseTo(0.3, 2);
    expect(sides[75]).toBeCloseTo(0.3, 2);
  });
});
