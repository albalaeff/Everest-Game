import { describe, expect, it } from "vitest";

import { Valley } from "./valley";

/** The valley round a route like the Icefall's: Crampon Point 20 m up it, the Cwm's lip at
 * 220 m and its end at 280 m. */
const valley = new Valley(20, 220, 280, 311);

describe("the valley the glacier comes down", () => {
  it("squeezes the Icefall as the real one is: 800 m wide at its foot to 500 m at its top", () => {
    const foot = valley.half(20);
    const lip = valley.half(220);
    expect(lip / foot).toBeCloseTo(500 / 800, 1);
    for (let upValley = 20; upValley < 220; upValley += 10) {
      expect(valley.half(upValley + 10)).toBeLessThanOrEqual(valley.half(upValley));
    }
  });

  it("opens again into the Cwm above the Icefall, and wider below Base Camp", () => {
    expect(valley.half(320)).toBeGreaterThan(valley.half(220) + 20);
    expect(valley.half(-150)).toBeGreaterThan(valley.half(20) + 30);
  });

  it("turns away to the right below the Icefall, Base Camp on the outside of its bend", () => {
    expect(valley.axis(-400)).toBeGreaterThan(valley.axis(20) + 150);
    // The further down, the further right; above Crampon Point it doesn't turn at all.
    expect(valley.axis(-800) - valley.axis(-400)).toBeGreaterThan(200);
    expect(Math.abs(valley.axis(120) - valley.axis(20))).toBeLessThan(25);
    // The route sets off from left of the ice's middle, and is on the ice all the way.
    for (let upValley = 0; upValley <= 280; upValley += 20) {
      expect(valley.outside(0, upValley)).toBeLessThan(-30);
    }
    expect(valley.across(0, 0)).toBeLessThan(0);
  });

  it("has no sides on the ice, a moat at its edge and a wall rising behind it", () => {
    for (const upValley of [-100, 20, 120, 220, 300]) {
      const middle = valley.axis(upValley);
      const half = valley.half(upValley);
      expect(valley.sides(middle, upValley)).toBe(0);
      expect(valley.sides(middle + half * 0.5, upValley)).toBe(0);
      for (const way of [1, -1]) {
        expect(valley.sides(middle + way * (half - 1), upValley)).toBeLessThan(-1);
        const near = valley.sides(middle + way * (half + 80), upValley);
        const far = valley.sides(middle + way * (half + 500), upValley);
        expect(near).toBeGreaterThan(15);
        expect(far).toBeGreaterThan(near + 150);
      }
    }
  });

  it("stands Nuptse on the right higher than the West Shoulder on the left", () => {
    const highest = (way: 1 | -1): number => {
      let top = 0;
      for (let upValley = 0; upValley <= 280; upValley += 20) {
        const edge = valley.axis(upValley) + way * valley.half(upValley);
        for (let out = 400; out <= 2400; out += 100) {
          top = Math.max(top, valley.sides(edge + way * out, upValley));
        }
      }
      return top;
    };
    expect(highest(1)).toBeGreaterThan(highest(-1));
    expect(highest(-1)).toBeGreaterThan(700);
  });

  it("closes the Cwm's head with Lhotse's wall, and the view back with Pumori", () => {
    expect(valley.sides(valley.axis(2800), 2800)).toBe(0);
    expect(valley.sides(valley.axis(4600), 4600)).toBeGreaterThan(900);
    expect(valley.sides(120, -2100)).toBeGreaterThan(900);
  });

  it("is the same valley each time it's built", () => {
    const again = new Valley(20, 220, 280, 311);
    for (const [x, upValley] of [
      [400, 100],
      [-300, 250],
      [900, -700],
    ] as const) {
      expect(again.sides(x, upValley)).toBe(valley.sides(x, upValley));
    }
  });
});
