import { describe, expect, it } from "vitest";

import { Earshot } from "./earshot";

describe("How far a kind of sound carries (#371)", () => {
  const steps = new Earshot(40, 2, 12);

  it("hears the player's own at their ears, bright, with hardly any echo", () => {
    const own = steps.reach({ own: true, distance: 1.6, pan: -0.2 });

    expect(own).toEqual({ gain: 1, cutoff: 18000, pan: -0.2, echo: 0.04 });
  });

  it("hears one farther off quieter, duller and more in the echo, and none past earshot", () => {
    const near = steps.reach({ own: false, distance: 3, pan: 0.6 });
    const far = steps.reach({ own: false, distance: 25, pan: 1.4 });

    expect(far?.gain ?? 1).toBeLessThan((near?.gain ?? 0) / 3);
    expect(far?.cutoff ?? 20000).toBeLessThan((near?.cutoff ?? 0) / 4);
    expect(far?.echo ?? 0).toBeGreaterThan((near?.echo ?? 1) * 2);
    expect(far?.pan).toBe(1);
    expect(steps.reach({ own: false, distance: 41, pan: 0 })).toBeNull();
  });

  it("carries a serac's fall from a kilometre off as a low rumble", () => {
    const glacier = new Earshot(6000, 60, 250);
    const fall = glacier.reach({ own: false, distance: 1000, pan: 0 });

    expect(fall?.cutoff ?? 20000).toBeLessThan(1000);
    expect(fall?.gain ?? 0).toBeGreaterThan(0.04);
  });
});
