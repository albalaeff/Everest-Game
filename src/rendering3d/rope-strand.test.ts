import { MeshBasicMaterial, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { RopeStrand } from "./rope-strand";

/** Each ring's attribute, the first side's, as numbers. */
function ring(strand: RopeStrand, name: string, at: number, size: number): number[] {
  const attribute = strand.mesh.geometry.getAttribute(name);
  const index = at * (RopeStrand.SIDES + 1);
  return Array.from({ length: size }, (_, part) => attribute.array[index * size + part] ?? NaN);
}

describe("RopeStrand", () => {
  it("draws as many points as it's given, and no more than it holds", () => {
    const strand = new RopeStrand(10, 0.005, 0xff0000, new MeshBasicMaterial());
    strand.along([new Vector3(0, 0, 0), new Vector3(0, 0, -1), new Vector3(0, 0, -2)]);
    expect(strand.length).toBe(3);
    expect(strand.mesh.geometry.drawRange.count).toBe(2 * RopeStrand.SIDES * 6);
    expect(strand.triangles).toBe(2 * RopeStrand.SIDES * 2);
    const many = Array.from({ length: 30 }, (_, index) => new Vector3(0, 0, -index));
    strand.along(many);
    expect(strand.length).toBe(10);
  });

  it("measures how far along the rope each ring is, from where it's told it starts", () => {
    const strand = new RopeStrand(4, 0.005, 0xff0000, new MeshBasicMaterial());
    strand.along([new Vector3(0, 0, 0), new Vector3(3, 4, 0), new Vector3(3, 4, -1)], 3, 2);
    expect(ring(strand, "aAlong", 0, 1)[0]).toBeCloseTo(2, 6);
    expect(ring(strand, "aAlong", 1, 1)[0]).toBeCloseTo(7, 6);
    expect(ring(strand, "aAlong", 2, 1)[0]).toBeCloseTo(8, 6);
  });

  it("keeps each ring's sides across the rope, and doesn't spin them round a straight rope", () => {
    const strand = new RopeStrand(6, 0.005, 0xff0000, new MeshBasicMaterial());
    const points = Array.from(
      { length: 6 },
      (_, index) => new Vector3(index * 0.3, index * 0.4, 0),
    );
    strand.along(points);
    const first = ring(strand, "aAcross", 0, 3);
    for (let at = 0; at < 6; at += 1) {
      const [x = 0, y = 0, z = 0] = ring(strand, "aAcross", at, 3);
      const [ax = 0, ay = 0, az = 0] = ring(strand, "aAhead", at, 3);
      expect(x * ax + y * ay + z * az).toBeCloseTo(0, 6);
      expect(Math.hypot(x, y, z)).toBeCloseTo(1, 6);
      expect([x, y, z].map((value) => +value.toFixed(5))).toEqual(
        first.map((value) => +value.toFixed(5)),
      );
    }
  });
});
