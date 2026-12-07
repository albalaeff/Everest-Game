import { Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { RopeGround } from "./rope-ground";

/** Flat for 4 m up the route, then a face 3 m up, then flat on; in the physics' plane. */
const ground = new RopeGround([
  [-5, 0],
  [4, 0],
  [4, 3],
  [14, 3],
]);

describe("RopeGround", () => {
  it("says how far a point is over the flat, and that out of it is up", () => {
    const out = new Vector3();
    // 2 m up the route is z = −2, whatever x.
    expect(ground.above(0.3, -2, out)).toBeCloseTo(0.3, 9);
    expect(out.y).toBeCloseTo(1, 9);
    expect(ground.above(-0.1, -2, out)).toBeCloseTo(-0.1, 9);
    expect(out.y).toBeCloseTo(1, 9);
  });

  it("has a face's own way out of it: down the route, towards +z", () => {
    const out = new Vector3();
    // Half a metre in front of the face, a metre and a half up it.
    expect(ground.above(1.5, -3.5, out)).toBeCloseTo(0.5, 9);
    expect(out.z).toBeCloseTo(1, 9);
    // Inside the ice behind the face.
    expect(ground.above(1.5, -4.2, out)).toBeCloseTo(-0.2, 9);
    expect(out.z).toBeCloseTo(1, 9);
  });

  it("goes round the lip of the face, and over the flat above it", () => {
    const out = new Vector3();
    // Out over the lip, up and in front of it: the lip's corner is nearest.
    expect(ground.above(3.3, -3.7, out)).toBeCloseTo(Math.hypot(0.3, 0.3), 9);
    expect(out.y).toBeGreaterThan(0.5);
    expect(out.z).toBeGreaterThan(0.5);
    expect(ground.above(3.2, -6, out)).toBeCloseTo(0.2, 9);
    expect(out.y).toBeCloseTo(1, 9);
  });
});
