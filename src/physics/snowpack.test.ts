import { describe, expect, it } from "vitest";

import { Snowpack } from "./snowpack";
import type { SnowpackSettings } from "./snowpack";

/** A centimetre into the trail and 3 into untrodden snow frozen, 5 and 20 at their softest; a
 * terrain factor of 1.3 on snow, and 0.082 more for each centimetre a boot sinks. */
const SETTINGS: SnowpackSettings = {
  trodden: { hard: 0.01, soft: 0.05 },
  untrodden: { hard: 0.03, soft: 0.2 },
  factor: 1.3,
  deeper: 8.2,
};

/** Snow as soft as `now`, bare of it from 50 m to 60 m along the ground. */
const snow = (now: number, settings = SETTINGS): Snowpack =>
  new Snowpack(settings, { now }, [{ from: 50, to: 60 }]);

describe("The snow underfoot (#357)", () => {
  it("is trodden hard down the trail's middle, and nobody's past the trench the boots keep to", () => {
    expect(Snowpack.trodden(0)).toBe(1);
    expect(Snowpack.trodden(Snowpack.PACKED)).toBe(1);
    expect(Snowpack.trodden(0.6)).toBeGreaterThan(0);
    expect(Snowpack.trodden(0.6)).toBeLessThan(1);
    expect(Snowpack.trodden(-0.6)).toBe(Snowpack.trodden(0.6));
    expect(Snowpack.trodden(Snowpack.TRODDEN)).toBe(0);
    expect(Snowpack.trodden(40)).toBe(0);
  });

  it("takes a boot a centimetre into the trail frozen hard, deeper off it and as it softens", () => {
    const frozen = snow(0);
    const soft = snow(1);

    expect(frozen.sink(10, 0)).toBeCloseTo(0.01, 12);
    expect(frozen.sink(10, 3)).toBeCloseTo(0.03, 12);
    expect(soft.sink(10, 0)).toBeCloseTo(0.05, 12);
    expect(soft.sink(10, -3)).toBeCloseTo(0.2, 12);
    expect(snow(0.5).sink(10, 3)).toBeCloseTo(0.115, 12);
    expect(snow(0.5).sink(10, 0.6)).toBeGreaterThan(snow(0.5).sink(10, 0));
    expect(snow(0.5).sink(10, 0.6)).toBeLessThan(snow(0.5).sink(10, 3));
  });

  it("takes none in where the ground is bare", () => {
    expect(snow(1).sink(55, 3)).toBe(0);
    expect(snow(1).sink(50, 0)).toBe(0);
  });

  it("keeps the trail's own pace on its packed middle, however soft the snow", () => {
    for (const now of [0, 0.3, 1]) {
      expect(snow(now).pace(10, 0)).toBe(1);
      expect(snow(now).pace(10, -Snowpack.PACKED)).toBe(1);
    }
  });

  it("slows a walker off the trail as the terrain factor rises with the depth, by its square root", () => {
    // 1.3 + 0.082 × 1 against 1.3 + 0.082 × 3, frozen; 1.3 + 0.082 × 5 against 1.3 + 0.082 × 20
    // at its softest.
    expect(snow(0).pace(10, 3)).toBeCloseTo(Math.sqrt(1.382 / 1.546), 12);
    expect(snow(1).pace(10, 3)).toBeCloseTo(Math.sqrt(1.71 / 2.94), 12);
    expect(snow(0).pace(10, 3)).toBeCloseTo(0.945, 3);
    expect(snow(1).pace(10, 3)).toBeCloseTo(0.763, 3);
    expect(snow(1).pace(10, 0.6)).toBeLessThan(1);
    expect(snow(1).pace(10, 0.6)).toBeGreaterThan(snow(1).pace(10, 3));
  });

  it("doesn't slow a walker on bare ice or stones", () => {
    expect(snow(1).pace(55, 3)).toBe(1);
  });

  it("is no softer than at its softest, nor harder than frozen", () => {
    expect(snow(3).softness).toBe(1);
    expect(snow(-1).softness).toBe(0);
    expect(snow(3).sink(10, 3)).toBeCloseTo(0.2, 12);
  });

  it("refuses snow softer frozen than soft, a trail deeper than untrodden snow, and no cost", () => {
    const { trodden, untrodden } = SETTINGS;

    expect(() => snow(0, { ...SETTINGS, trodden: { hard: 0.06, soft: 0.05 } })).toThrow(RangeError);
    expect(() => snow(0, { ...SETTINGS, untrodden: { hard: 0.005, soft: 0.2 } })).toThrow(
      RangeError,
    );
    expect(() => snow(0, { ...SETTINGS, trodden: { ...trodden, soft: 0.3 } })).toThrow(RangeError);
    expect(() => snow(0, { ...SETTINGS, untrodden: { ...untrodden, hard: -1 } })).toThrow(
      RangeError,
    );
    expect(() => snow(0, { ...SETTINGS, factor: 0 })).toThrow(RangeError);
    expect(() => snow(0, { ...SETTINGS, deeper: -1 })).toThrow(RangeError);
  });
});
