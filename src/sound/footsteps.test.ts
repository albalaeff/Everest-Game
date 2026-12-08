import { describe, expect, it } from "vitest";

import { SeededRandom } from "../simulation";
import { Footsteps } from "./footsteps";
import type { StepHeard, StepMix } from "./footsteps";
import { FakePlayer } from "./testing/fakes";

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

describe("The boots' steps, heard (#352), from recordings (#371)", () => {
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

  it("plays what the boot came down on, the crampons' points biting under it but on stones", () => {
    for (const footing of ["ice", "rung", "face"] as const) {
      const mix = Footsteps.mix(step({ footing }));
      expect(mix?.layers.map(({ kind }) => kind)).toEqual([footing, "points"]);
      expect(mix?.rate).toBe(1);
    }
    expect(Footsteps.mix(step({ footing: "rock" }))?.layers.map(({ kind }) => kind)).toEqual([
      "rock",
    ]);
  });

  it("hears the points in snow frozen hard, and none in snow the sun has softened", () => {
    const points = (softness: number): number =>
      Footsteps.mix(step({ softness }))?.layers.find(({ kind }) => kind === "points")?.gain ?? 0;

    expect(points(0)).toBeGreaterThan(0.1);
    expect(points(1)).toBe(0);
  });

  it("plays a shuffle quieter than a stride", () => {
    expect(loudness(Footsteps.mix(step({ pace: 0.1 })))).toBeLessThan(
      loudness(Footsteps.mix(step({ pace: 1 }))) * 0.7,
    );
  });

  it("plays a take of each layer loud enough, each a little louder or quieter, faster or slower", () => {
    const player = new FakePlayer();
    const footsteps = new Footsteps(player, SeededRandom.fromSeed(3));

    for (let count = 0; count < 20; count += 1) {
      expect(footsteps.play(step({ footing: "ice" }))).toBe(true);
    }

    expect(new Set(player.kinds)).toEqual(new Set(["ice", "points"]));
    const gains = player.of("ice").map(({ gain }) => gain);
    const rates = player.of("ice").map(({ rate }) => rate);
    expect(Math.max(...gains) / Math.min(...gains)).toBeGreaterThan(1.2);
    expect(Math.max(...rates)).toBeLessThanOrEqual(1.06);
    expect(Math.min(...rates)).toBeGreaterThanOrEqual(0.94);
    expect(Math.max(...rates) - Math.min(...rates)).toBeGreaterThan(0.05);
  });

  it("leaves out a layer too quiet to hear: the soft snow's at night", () => {
    const player = new FakePlayer();

    new Footsteps(player, SeededRandom.fromSeed(3)).play(step({ softness: 0 }));

    expect(player.kinds).toEqual(["snow-cold", "points"]);
  });

  it("plays nothing before the player has pressed, clicked or touched", () => {
    const footsteps = new Footsteps(new FakePlayer(false), SeededRandom.fromSeed(3));

    expect(footsteps.play(step())).toBe(false);
  });
});
