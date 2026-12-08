import { describe, expect, it } from "vitest";

import { StandOff } from "./stand-off";

/** How far back a body stands frame by frame at 60 a second, from a wall's stand-off to `to`. */
function frames(to: number, count: number): number[] {
  const off = new StandOff();
  const at = [off.go(0.34, 1 / 60, false)];
  for (let frame = 0; frame < count; frame += 1) {
    at.push(off.go(to, 1 / 60, false));
  }
  return at;
}

describe("how far a body stands back from where the physics has its feet (#373)", () => {
  it("stands there at once, the first frame", () => {
    expect(new StandOff().go(0.34, 1 / 60, false)).toBe(0.34);
  });

  it("comes over a face's lip onto the top a body's depth forward over a moment, not in a frame", () => {
    const at = frames(0, 60);
    const moves = at.slice(1).map((back, frame) => (at[frame] ?? 0) - back);

    // Never more than 2.5 cm in a 60th of a second: no jump the eyes could trail.
    expect(Math.max(...moves)).toBeLessThan(0.025);
    // Always forward, and never past where it stands.
    expect(Math.min(...moves)).toBeGreaterThanOrEqual(0);
    // Most of the way in half a second, there in a second.
    expect(at[30]).toBeLessThan(0.34 * 0.05);
    expect(at[60]).toBeCloseTo(0, 3);
  });

  it("stands at once where a climber is put somewhere, not walked there", () => {
    const off = new StandOff();
    off.go(0.34, 1 / 60, false);
    expect(off.go(0, 1 / 60, true)).toBe(0);
    expect(off.go(0, 1 / 60, false)).toBe(0);
  });
});
