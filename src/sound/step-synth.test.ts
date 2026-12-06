import { describe, expect, it } from "vitest";

import { SeededRandom } from "../simulation";
import { StepSynth } from "./step-synth";
import type { StepKind } from "./step-synth";

const RATE = 48000;
const KINDS: readonly StepKind[] = ["snow-cold", "snow-soft", "ice", "rock", "rung", "face"];

/** A step's sound, made from its own seed. */
function made(kind: StepKind, seed = 1): Float32Array {
  return new StepSynth(RATE).make(kind, SeededRandom.fromSeed(seed));
}

/** How much of a sound's energy is in a band round `pitch` Hz, from its spectrum's bins near it:
 * a share of all its energy. */
function shareNear(samples: Float32Array, pitch: number, width: number): number {
  let near = 0;
  let all = 0;
  // Bins every 50 Hz up to 12 kHz, enough to compare one band with the rest.
  for (let bin = 50; bin <= 12000; bin += 50) {
    let real = 0;
    let imaginary = 0;
    const turn = (2 * Math.PI * bin) / RATE;
    for (const [index, sample] of samples.entries()) {
      real += sample * Math.cos(turn * index);
      imaginary -= sample * Math.sin(turn * index);
    }
    const energy = real * real + imaginary * imaginary;
    all += energy;
    if (Math.abs(bin - pitch) <= width) {
      near += energy;
    }
  }
  return near / all;
}

/** How much of a sound's energy is in its second half. */
function lateShare(samples: Float32Array): number {
  const half = Math.floor(samples.length / 2);
  const energy = (from: number, to: number): number =>
    samples.subarray(from, to).reduce((sum, sample) => sum + sample * sample, 0);
  return energy(half, samples.length) / energy(0, samples.length);
}

describe("A step's sound, made in code (#352)", () => {
  it("makes each kind a short sound at a level, its loudest at 0.9, fading out at its end", () => {
    for (const kind of KINDS) {
      const samples = made(kind);
      const loudest = samples.reduce((most, sample) => Math.max(most, Math.abs(sample)), 0);

      expect(samples.length).toBeGreaterThan(0.2 * RATE);
      expect(samples.length).toBeLessThan(0.6 * RATE);
      expect(loudest).toBeCloseTo(0.9, 6);
      expect(Math.abs(samples.at(-1) ?? 1)).toBeLessThan(0.01);
      expect(samples.every((sample) => Number.isFinite(sample))).toBe(true);
    }
  });

  it("makes the same sound from the same draws, and another from others", () => {
    expect(made("snow-cold", 4)).toEqual(made("snow-cold", 4));
    expect(made("snow-cold", 4)).not.toEqual(made("snow-cold", 5));
  });

  it("squeaks near 1000 Hz in cold snow, and doesn't in snow the sun has softened", () => {
    const cold = shareNear(made("snow-cold"), 1025, 150);
    const soft = shareNear(made("snow-soft"), 1025, 150);

    expect(cold).toBeGreaterThan(soft * 2);
  });

  it("is muffled in soft snow: most of it low, where cold snow's crunch is bright", () => {
    const low = (kind: StepKind): number => shareNear(made(kind), 300, 300);

    expect(low("snow-soft")).toBeGreaterThan(0.5);
    expect(low("snow-cold")).toBeLessThan(low("snow-soft") / 2);
  });

  it("rings on a ladder's rung after the crampon's bite on ice is gone", () => {
    expect(lateShare(made("rung"))).toBeGreaterThan(lateShare(made("ice")) * 3);
  });
});
