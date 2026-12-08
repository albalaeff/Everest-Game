import { describe, expect, it } from "vitest";

import { Echo } from "./echo";

const RATE = 48000;

/** The energy of a stretch of a channel, from `from` to `to` seconds. */
function energy(channel: Float32Array, from: number, to: number): number {
  let sum = 0;
  for (let index = Math.round(from * RATE); index < Math.round(to * RATE); index += 1) {
    sum += (channel[index] ?? 0) ** 2;
  }
  return sum;
}

/** How much a stretch of a channel changes from one sample to the next, against how loud it is:
 * the brighter, the more. */
function brightness(channel: Float32Array, from: number, to: number): number {
  let change = 0;
  for (let index = Math.round(from * RATE) + 1; index < Math.round(to * RATE); index += 1) {
    change += ((channel[index] ?? 0) - (channel[index - 1] ?? 0)) ** 2;
  }
  return change / Math.max(energy(channel, from, to), 1e-12);
}

describe("The Icefall's echo (#371)", () => {
  const [left, right] = new Echo(RATE).channels;

  it("answers after the nearest wall is reached, not at once", () => {
    expect(energy(left, 0, 0.02) + energy(right, 0, 0.02)).toBe(0);
    expect(energy(left, 0.02, 0.2) + energy(right, 0.02, 0.2)).toBeGreaterThan(0.1);
  });

  it("dies away over a second and a half, duller as it goes", () => {
    expect(energy(left, 1.5, 2)).toBeLessThan(energy(left, 0.05, 0.55) / 100);
    expect(brightness(left, 1, 1.5)).toBeLessThan(brightness(left, 0.05, 0.3) / 3);
  });

  it("comes back differently to each ear, and as loud, all told, as the sound", () => {
    expect(energy(left, 0, 2) + energy(right, 0, 2)).toBeCloseTo(1, 6);
    const samples = left.length;
    let same = 0;
    for (let index = 0; index < samples; index += 1) {
      same += (left[index] ?? 0) * (right[index] ?? 0);
    }
    expect(Math.abs(same)).toBeLessThan(0.2);
  });

  it("is the same echo every time, as a place sounds", () => {
    expect(new Echo(RATE).channels[0]).toEqual(left);
  });
});
