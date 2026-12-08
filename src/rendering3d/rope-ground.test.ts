import { Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { RopeGround } from "./rope-ground";
import type { LipTouch } from "./rope-ground";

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

  it("bends a piece that cuts across the lip round its edge", () => {
    const touch: LipTouch = { lift: 0, share: 0, y: 0, z: 0, out: new Vector3() };
    // From the flat above, 15 cm back from the edge, to the face, 15 cm under it: through the
    // ice under the edge, its middle 10 cm into it.
    expect(ground.lip(3.005, -4.15, 2.85, -3.995, 0.005, touch)).toBe(true);
    expect(touch.y).toBe(3);
    expect(touch.z).toBe(-4);
    expect(touch.share).toBeCloseTo(0.5, 9);
    expect(touch.lift).toBeCloseTo(0.005 + Math.hypot(0.0725, 0.0725), 9);
    // Out of the edge between its two faces: up, and down the route.
    expect(touch.out.y).toBeGreaterThan(0.5);
    expect(touch.out.z).toBeGreaterThan(0.5);
  });

  it("leaves a piece lying at the foot of the face, or hanging in front of it, straight (#391)", () => {
    const touch: LipTouch = { lift: 0, share: 0, y: 0, z: 0, out: new Vector3() };
    // On the snow at the foot, under the edge 3 m above: the edge's nearest point on its line is
    // on it, but it's in front of the face, outside the ice.
    expect(ground.lip(0.005, -3.99, 0.007, -3.75, 0.005, touch)).toBe(false);
    // Hanging in front of the face, a metre under the edge.
    expect(ground.lip(2, -3.5, 1.93, -3.7, 0.005, touch)).toBe(false);
    // Tied into the ice at the foot, 2 cm into the face, and lying on the snow from there: in the
    // ice, but 3 m under the edge, the ground's to push out, not the edge's to bend round.
    expect(ground.lip(0.01, -4.02, 0.009, -3.78, 0.005, touch)).toBe(false);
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
