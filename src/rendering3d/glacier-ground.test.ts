import { Mesh, MeshBasicMaterial } from "three";
import { describe, expect, it } from "vitest";

import { GlacierGround } from "./glacier-ground";
import { IcefallForTests } from "./testing/icefall";
import { instancesOf } from "./testing/instances";

const icefall = new IcefallForTests();
const { shape, physics, trail } = icefall;
const ground = new GlacierGround(shape, new MeshBasicMaterial());

/** Every triangle the ground's meshes draw, its three corners in the world, one after another. */
const corners = new Float64Array(ground.triangles * 9);
let filled = 0;
for (const mesh of instancesOf(ground.group.children, Mesh)) {
  const positions = mesh.geometry.getAttribute("position").array;
  for (const corner of mesh.geometry.index?.array ?? []) {
    corners.set(
      [positions[3 * corner] ?? 0, positions[3 * corner + 1] ?? 0, positions[3 * corner + 2] ?? 0],
      filled,
    );
    filled += 3;
  }
}

/** The top of the triangles drawn over a point, looked for through all of them: −∞ if none is. */
function drawnTop(x: number, z: number): number {
  let top = Number.NEGATIVE_INFINITY;
  const at = (offset: number): number => corners[offset] ?? 0;
  for (let base = 0; base < filled; base += 9) {
    const ax = at(base);
    const az = at(base + 2);
    const bx = at(base + 3);
    const bz = at(base + 5);
    const cx = at(base + 6);
    const cz = at(base + 8);
    if (
      (x < ax && x < bx && x < cx) ||
      (x > ax && x > bx && x > cx) ||
      (z < az && z < bz && z < cz) ||
      (z > az && z > bz && z > cz)
    ) {
      continue;
    }
    const area = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
    if (Math.abs(area) < 1e-9) {
      continue;
    }
    const u = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / area;
    const v = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / area;
    const w = 1 - u - v;
    if (u >= -1e-7 && v >= -1e-7 && w >= -1e-7) {
      top = Math.max(top, u * at(base + 1) + v * at(base + 4) + w * at(base + 7));
    }
  }
  return top;
}

describe("the ground as it's drawn (`DrawnGround`)", () => {
  it("is as high as the triangles its meshes draw over a point, wherever it is: on the trail, beside the route's walls, out in the fields, off them all", () => {
    let seed = 12345;
    const random = (): number => {
      seed = (seed * 1103515245 + 12345) % 2147483648;
      return seed / 2147483648;
    };
    const end = physics.terrain.points.at(-1)?.[0] ?? 0;
    // Beside the Block's wall, where the shape's own height was 2.5 m under the drawn ice.
    const points: [number, number][] = [3, 3.5, 4].map((side) => [
      trail.aside(32.75) + side,
      -32.75,
    ]);
    for (let count = 0; count < 160; count += 1) {
      const up = -20 + random() * (end + 40);
      const side = (random() - 0.5) * 2 * (random() < 0.7 ? 14 : 160);
      points.push([trail.aside(Math.min(Math.max(up, 0), end)) + side, -up]);
    }
    let over = 0;
    for (const [x, z] of points) {
      const top = drawnTop(x, z);
      const height = ground.drawn.heightAt(x, z);
      if (Number.isFinite(top)) {
        over += 1;
        expect(height).toBeCloseTo(top, 6);
      } else {
        expect(height).toBe(Number.NEGATIVE_INFINITY);
      }
    }
    expect(over).toBeGreaterThan(150);
  }, 60_000);
});
