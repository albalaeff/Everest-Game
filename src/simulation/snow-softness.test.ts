import { describe, expect, it } from "vitest";

import { DayWarmth } from "./day-warmth";
import { MountainClock } from "./mountain-clock";
import type { HazardWeather } from "./objective-hazards";
import { SnowSoftness } from "./snow-softness";

/** The ice warms from 06:00, warmest at 14:00, cold again from 20:00; half the sun gets through
 * cloud, and none through falling snow. */
const WARMTH = new DayWarmth({ from: 6, peak: 14, until: 20 }, { cloud: 0.5, snow: 0 });

/** How soft the snow is at `time`, the sky turned `share` of the way from `from` to `to`. */
const softness = (time: string, from: HazardWeather, to = from, share = 1): number => {
  const clock = new MountainClock(72);
  clock.load(MountainClock.start({ date: "2026-04-20", time }));
  return new SnowSoftness(WARMTH, clock, { turn: { from, to, share } }).now;
};

describe("How soft the snow is (#357)", () => {
  it("is frozen hard in the night, and softens with the day's warmth to its softest", () => {
    expect(softness("03:00", "clear")).toBe(0);
    expect(softness("10:00", "clear")).toBeCloseTo(0.5, 12);
    expect(softness("14:00", "clear")).toBe(1);
    expect(softness("21:00", "clear")).toBe(0);
  });

  it("softens less under cloud, as less of the sun's warmth gets through", () => {
    expect(softness("14:00", "cloud")).toBeCloseTo(0.5, 12);
    expect(softness("14:00", "wind")).toBe(1);
  });

  it("is at its softest while snow falls, in the night too", () => {
    expect(softness("03:00", "snow")).toBe(1);
    expect(softness("03:00", "storm")).toBe(1);
  });

  it("goes from one weather's to the next as the sky turns", () => {
    expect(softness("03:00", "clear", "snow", 0.5)).toBeCloseTo(0.5, 12);
    expect(softness("10:00", "cloud", "clear", 0.25)).toBeCloseTo(0.25 * 0.75 + 0.5 * 0.25, 12);
  });
});
