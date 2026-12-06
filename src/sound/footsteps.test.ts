import { describe, expect, it } from "vitest";

import { Footsteps } from "./footsteps";
import type { StepHeard, StepMix } from "./footsteps";
import type { SoundOut } from "./sound-out";

/** The player's own boot come down on the hard trail in the cold of the night, in full stride. */
function step(overrides: Partial<StepHeard> = {}): StepHeard {
  return {
    footing: "snow",
    sink: 0.01,
    softness: 0,
    own: true,
    distance: 1.6,
    pan: -0.2,
    pace: 1,
    ...overrides,
  };
}

/** How loud a step is played, all its layers together. */
function loudness(mix: StepMix | null): number {
  return mix?.layers.reduce((sum, { gain }) => sum + gain, 0) ?? 0;
}

describe("The boots' steps, heard (#352)", () => {
  it("plays the player's own steps under them, clear, a little to the side of each boot", () => {
    const mix = Footsteps.mix(step());

    expect(mix?.cutoff).toBeGreaterThan(15000);
    expect(mix?.pan).toBe(-0.2);
    expect(loudness(mix)).toBeGreaterThan(0.3);
  });

  it("plays another climber's quieter and duller the farther off, and none past 40 m", () => {
    const near = Footsteps.mix(step({ own: false, distance: 3, pan: 0.6 }));
    const far = Footsteps.mix(step({ own: false, distance: 25, pan: 0.6 }));

    expect(loudness(far)).toBeLessThan(loudness(near) / 3);
    expect(far?.cutoff ?? 0).toBeLessThan((near?.cutoff ?? 0) / 4);
    expect(near?.pan).toBe(0.6);
    expect(Footsteps.mix(step({ own: false, distance: 45 }))).toBeNull();
  });

  it("squeaks in the cold, goes soft as the sun softens the snow, and lower in deep snow", () => {
    const gain = (mix: StepMix | null, kind: string): number =>
      mix?.layers.find((layer) => layer.kind === kind)?.gain ?? 0;
    const night = Footsteps.mix(step({ softness: 0 }));
    const noon = Footsteps.mix(step({ softness: 1, sink: 0.2 }));

    expect(gain(night, "snow-cold")).toBeGreaterThan(0.3);
    expect(gain(night, "snow-soft")).toBe(0);
    expect(gain(noon, "snow-soft")).toBeGreaterThan(gain(noon, "snow-cold"));
    expect(noon?.rate ?? 1).toBeLessThan(0.9);
    expect(night?.rate ?? 0).toBeGreaterThan(0.98);
  });

  it("plays what the boot came down on: ice, stones, a rung or a face of ice", () => {
    for (const footing of ["ice", "rock", "rung", "face"] as const) {
      const mix = Footsteps.mix(step({ footing }));
      expect(mix?.layers.map(({ kind }) => kind)).toEqual([footing]);
      expect(mix?.rate).toBe(1);
    }
  });

  it("plays a shuffle quieter than a stride", () => {
    expect(loudness(Footsteps.mix(step({ pace: 0.1 })))).toBeLessThan(
      loudness(Footsteps.mix(step({ pace: 1 }))) * 0.7,
    );
  });

  it("plays nothing before the player has pressed, clicked or touched", () => {
    const silent = { out: null } as unknown as SoundOut;

    expect(new Footsteps(silent, 1).play(step())).toBe(false);
  });
});
