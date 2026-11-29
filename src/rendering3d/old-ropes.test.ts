import { MeshBasicMaterial } from "three";
import type { Mesh } from "three";
import { describe, expect, it } from "vitest";

import type { Point } from "../physics";
import { OldRopes } from "./old-ropes";
import type { OldRopeSlope } from "./old-ropes";
import { Trail } from "./trail";

/** Twenty fixed lines 10 m long, end to end, on flat snow but for the eighth, which crosses a
 * crevasse 20 m deep between x = 75 and x = 78. */
function slope(): OldRopeSlope {
  const height = (x: number): number => (x > 75 && x < 78 ? -20 : 0);
  const ropes = Array.from({ length: 20 }, (_, index) => `rope-${index}`);
  const line = (index: number): Point[] =>
    Array.from({ length: 11 }, (_, at) => {
      const x = index * 10 + at;
      return { x, y: 0 };
    });
  return { ropes, rope: (id) => line(ropes.indexOf(id)), terrain: { height } };
}

function laid(seed: number): OldRopes {
  return new OldRopes(slope(), new Trail(300), 0.55, new MeshBasicMaterial(), seed);
}

describe("OldRopes", () => {
  it("lays old ropes beside some of the fixed lines, the same on every device", () => {
    const one = laid(7);
    const again = laid(7);
    expect(one.group.children.length).toBeGreaterThan(0);
    expect(one.group.children.length).toBeLessThan(20);
    expect(again.triangles).toBe(one.triangles);
  });

  it("lays none across a crevasse's gap, and each within the trodden trail", () => {
    const trail = new Trail(300);
    for (const seed of [1, 2, 3, 4, 5]) {
      for (const child of laid(seed).group.children) {
        const positions = (child as Mesh).geometry.getAttribute("position");
        for (let index = 0; index < positions.count; index += 9) {
          const x = -positions.getZ(index);
          expect(x > 75 && x < 78).toBe(false);
          const side = positions.getX(index) - trail.aside(x);
          expect(side).toBeGreaterThanOrEqual(0.15 - 1e-4);
          expect(side).toBeLessThanOrEqual(1.1 + 1e-4);
        }
      }
    }
  });
});
