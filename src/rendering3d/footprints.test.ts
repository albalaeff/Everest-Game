import { Matrix4, Texture, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { Footprints } from "./footprints";
import { SceneLight } from "./scene-light";
import type { Footfall } from "./underfoot";

const EYE = new Vector3(0, 1.6, 0);

/** A boot come down on snow a metre ahead of the eye, pointing up the valley on the flat. */
function footfall(overrides: Partial<Footfall> = {}): Footfall {
  return {
    own: true,
    foot: 1,
    at: { x: 0, y: 0, z: -1 },
    heading: 0,
    slope: 0,
    footing: "snow",
    sink: 0.08,
    pace: 1,
    ...overrides,
  };
}

/** Where a kept print lies: its middle, and the ways its right, its up and its back point. */
function placed(prints: Footprints, index: number) {
  const matrix = new Matrix4();
  prints.mesh.getMatrixAt(index, matrix);
  const middle = new Vector3();
  const right = new Vector3();
  const up = new Vector3();
  const back = new Vector3();
  matrix.extractBasis(right, up, back);
  middle.setFromMatrixPosition(matrix);
  return { middle, right, up, back };
}

describe("The boots' prints in the snow (#352)", () => {
  it("presses a print where a boot came down on snow, as deep as it sank", () => {
    const prints = new Footprints(new SceneLight(), new Texture());

    expect(prints.press(footfall({ at: { x: 0.3, y: 2, z: -1.5 } }), EYE)).toBe(true);

    const { middle, up } = placed(prints, 0);
    expect(prints.prints).toBe(1);
    expect(prints.mesh.count).toBe(1);
    expect(middle.x).toBeCloseTo(0.3, 6);
    expect(middle.y).toBeGreaterThan(2);
    expect(middle.y).toBeLessThan(2.02);
    expect(middle.z).toBeCloseTo(-1.5, 6);
    expect(up.y).toBeCloseTo(1, 6);
    const marks = prints.mesh.geometry.getAttribute("aPrint");
    expect(marks.getX(0)).toBeCloseTo(0.08, 6);
  });

  it("presses none on bare ice, the moraine's stones or a ladder's rungs, nor out of sight", () => {
    const prints = new Footprints(new SceneLight(), new Texture());

    expect(prints.press(footfall({ footing: "ice" }), EYE)).toBe(false);
    expect(prints.press(footfall({ footing: "rock" }), EYE)).toBe(false);
    expect(prints.press(footfall({ footing: "rung" }), EYE)).toBe(false);
    expect(prints.press(footfall({ at: { x: 0, y: 0, z: -60 } }), EYE)).toBe(false);
    expect(prints.prints).toBe(0);
    expect(prints.mesh.count).toBe(0);
  });

  it("lays a print the way its boot pointed, tilted up the slope it stood on", () => {
    const prints = new Footprints(new SceneLight(), new Texture());
    // Turned a quarter to the left, up a slope that rises half a metre a metre.
    prints.press(footfall({ heading: Math.PI / 2, slope: 0.5 }), EYE);

    const { right, up, back } = placed(prints, 0);
    // Pointing towards −x, the boot's right is up the valley, towards −z.
    expect(back.x).toBeGreaterThan(0.8);
    expect(back.y).toBeCloseTo(-0.5 / Math.hypot(1, 0.5), 6);
    expect(right.z).toBeCloseTo(-1, 6);
    // The ground rising towards −x, its up leans the other way, downhill.
    expect(up.x).toBeCloseTo(0.5 / Math.hypot(1, 0.5), 6);
    expect(up.dot(back)).toBeCloseTo(0, 6);
    expect(up.dot(right)).toBeCloseTo(0, 6);
  });

  it("mirrors a left boot's print", () => {
    const prints = new Footprints(new SceneLight(), new Texture());
    prints.press(footfall({ foot: 0 }), EYE);
    prints.press(footfall({ foot: 1 }), EYE);

    const marks = prints.mesh.geometry.getAttribute("aPrint");
    expect(marks.getY(0)).toBe(-1);
    expect(marks.getY(1)).toBe(1);
  });

  it("keeps the last few hundred, a new one in the oldest's place", () => {
    const prints = new Footprints(new SceneLight(), new Texture(), 4);
    for (let step = 0; step < 6; step += 1) {
      prints.press(footfall({ at: { x: 0, y: 0, z: -step } }), EYE);
    }

    expect(prints.prints).toBe(4);
    expect(prints.mesh.count).toBe(4);
    // The fifth and the sixth went where the first and the second were.
    expect(placed(prints, 0).middle.z).toBeCloseTo(-4, 6);
    expect(placed(prints, 1).middle.z).toBeCloseTo(-5, 6);
    expect(placed(prints, 2).middle.z).toBeCloseTo(-2, 6);
    expect(prints.mesh.material.uniforms.uNewest?.value).toBe(1);
  });
});
