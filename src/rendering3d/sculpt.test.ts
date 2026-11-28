import { describe, expect, it } from "vitest";
import type { BufferGeometry } from "three";

import { Sculpt } from "./sculpt";
import type { Look } from "./sculpt";

const RED: Look = { colour: 0xff0000, kind: "nylon" };
const BLUE: Look = { colour: 0x0000ff, kind: "webbing" };

/** Each point of a mesh, as `[x, y, z]`. */
function points(geometry: BufferGeometry, name = "position"): [number, number, number][] {
  const attribute = geometry.getAttribute(name);
  return Array.from({ length: attribute.count }, (_, index) => [
    attribute.getX(index),
    attribute.getY(index),
    attribute.getZ(index),
  ]);
}

/** Each triangle of a mesh, as the indices of its corners. */
function triangles(geometry: BufferGeometry): [number, number, number][] {
  const index = geometry.getIndex();
  if (index === null) {
    throw new Error("A sculpted mesh is indexed");
  }
  return Array.from({ length: index.count / 3 }, (_, face) => [
    index.getX(3 * face),
    index.getX(3 * face + 1),
    index.getX(3 * face + 2),
  ]);
}

describe("a sculpt, shapes made into one surface", () => {
  it("lies on a ball's surface, its normals pointing out", () => {
    const sculpt = new Sculpt();
    sculpt.part("ball").ball([0, 0, 0], 0.2, RED, 0);
    const { geometry } = sculpt.mesh(0.02);
    const normals = points(geometry, "normal");
    expect(geometry.getAttribute("position").count).toBeGreaterThan(300);
    for (const [index, [x, y, z]] of points(geometry).entries()) {
      const far = Math.hypot(x, y, z);
      expect(Math.abs(far - 0.2)).toBeLessThan(0.002);
      const [nx = 0, ny = 0, nz = 0] = normals[index] ?? [];
      expect((nx * x + ny * y + nz * z) / far).toBeGreaterThan(0.97);
    }
  });

  it("is closed, each triangle facing out: it holds the ball's volume", () => {
    const sculpt = new Sculpt();
    sculpt.part("ball").ball([0.1, -0.3, 0.05], 0.2, RED, 0);
    const { geometry } = sculpt.mesh(0.025);
    const at = points(geometry);
    const edges = new Map<string, number>();
    let volume = 0;
    for (const corners of triangles(geometry)) {
      const origin: [number, number, number] = [0, 0, 0];
      const [a, b, c] = corners.map((index) => at[index] ?? origin);
      if (a === undefined || b === undefined || c === undefined) {
        throw new Error("A triangle has three corners");
      }
      // The signed volume each triangle closes with the origin.
      volume +=
        (a[0] * (b[1] * c[2] - b[2] * c[1]) -
          a[1] * (b[0] * c[2] - b[2] * c[0]) +
          a[2] * (b[0] * c[1] - b[1] * c[0])) /
        6;
      for (const [from, to] of [
        [corners[0], corners[1]],
        [corners[1], corners[2]],
        [corners[2], corners[0]],
      ] as const) {
        const key = from < to ? `${from}-${to}` : `${to}-${from}`;
        edges.set(key, (edges.get(key) ?? 0) + 1);
      }
    }
    const ball = (4 / 3) * Math.PI * 0.2 ** 3;
    expect(volume / ball).toBeGreaterThan(0.97);
    expect(volume / ball).toBeLessThan(1.01);
    expect([...edges.values()].every((uses) => uses === 2)).toBe(true);
  });

  it("is made of fewer triangles the coarser the cell", () => {
    const sculpt = new Sculpt();
    sculpt.part("ball").ball([0, 0, 0], 0.2, RED, 0);
    const fine = sculpt.mesh(0.01).triangles;
    const coarse = sculpt.mesh(0.03).triangles;
    expect(coarse).toBeLessThan(fine / 6);
    expect(coarse).toBeGreaterThan(100);
  });

  it("keeps two parts apart where no joint melts them together", () => {
    // Two limbs side by side, their surfaces 3 cm apart, as an arm hangs beside the ribs.
    const apart = new Sculpt();
    apart.part("arm").cone([0.1, 0, 0], [0.1, -0.5, 0], 0.05, 0.05, RED, 0);
    apart.part("side").cone([-0.03, 0, 0], [-0.03, -0.5, 0], 0.05, 0.05, RED, 1);
    expect(apart.distance(0.035, -0.25, 0)).toBeGreaterThan(0.01);
    // Joined at their tops, as an arm at the shoulder: melted together there, apart lower down.
    const joined = new Sculpt();
    joined.part("arm").cone([0.1, 0, 0], [0.1, -0.5, 0], 0.05, 0.05, RED, 0);
    joined.part("side").cone([-0.03, 0, 0], [-0.03, -0.5, 0], 0.05, 0.05, RED, 1);
    joined.join("arm", "side", [0.035, 0, 0], 0.12, 0.12);
    expect(joined.distance(0.035, -0.02, 0)).toBeLessThan(0);
    expect(joined.distance(0.035, -0.25, 0)).toBeGreaterThan(0.01);
  });

  it("lays a band on a part as thick as asked, only between its slabs", () => {
    const sculpt = new Sculpt();
    sculpt.part("body").ball([0, 0, 0], 0.2, RED, 0);
    sculpt
      .part("belt")
      .band("body", 0.012, [{ at: [0, 0, 0], normal: [0, 1, 0], half: 0.03 }], BLUE, 0);
    expect(sculpt.distance(0.21, 0, 0)).toBeLessThan(0);
    expect(sculpt.distance(0.215, 0, 0)).toBeGreaterThan(0);
    expect(sculpt.distance(0, 0.21, 0)).toBeGreaterThan(0);
  });

  it("gives every point of the surface its own shape's look", () => {
    const sculpt = new Sculpt();
    sculpt.part("body").ball([0, 0, 0], 0.2, RED, 0);
    sculpt
      .part("belt")
      .band("body", 0.012, [{ at: [0, 0, 0], normal: [0, 1, 0], half: 0.03 }], BLUE, 0);
    const { geometry } = sculpt.mesh(0.01);
    const first = points(geometry, "aColor");
    const second = points(geometry, "aColor2");
    const kinds = geometry.getAttribute("aKind");
    const otherKinds = geometry.getAttribute("aKind2");
    const sides = geometry.getAttribute("aSide");
    let edges = 0;
    for (const [index, [, y]] of points(geometry).entries()) {
      // Its own look: the first of the two it carries, or the second on the second's side.
      const theirs = sides.getX(index) > 0;
      const [red = 0, , blue = 0] = (theirs ? second : first)[index] ?? [];
      const kind = (theirs ? otherKinds : kinds).getX(index);
      if (Math.abs(y) < 0.02) {
        expect(blue).toBeGreaterThan(red);
        expect(kind).toBe(Sculpt.KINDS.indexOf("webbing"));
      } else if (Math.abs(y) > 0.05) {
        expect(red).toBeGreaterThan(blue);
        expect(kind).toBe(Sculpt.KINDS.indexOf("nylon"));
      }
      // Near the belt's edge a point knows both looks, and how far it is from where they meet.
      if (Math.abs(Math.abs(y) - 0.03) < 0.006 && Math.abs(sides.getX(index)) < Sculpt.SIDE) {
        edges += 1;
      }
    }
    expect(edges).toBeGreaterThan(20);
  });

  it("weights a point to its own shape's bones and shares it round a joint, the shares summing to one", () => {
    // A thigh and a shin, one bone each, meeting at the knee 0.4 m down.
    const sculpt = new Sculpt();
    sculpt
      .part("leg", 0.03)
      .cone([0, 0, 0], [0, -0.4, 0], 0.08, 0.065, RED, 0)
      .cone([0, -0.4, 0], [0, -0.8, 0], 0.065, 0.05, RED, 1);
    const { geometry } = sculpt.mesh(0.015);
    const bones = geometry.getAttribute("skinIndex");
    const shares = geometry.getAttribute("skinWeight");
    const share = (index: number, bone: number): number => {
      let total = 0;
      for (let slot = 0; slot < 4; slot += 1) {
        if (bones.getComponent(index, slot) === bone) {
          total += shares.getComponent(index, slot);
        }
      }
      return total;
    };
    for (const [index, [, y]] of points(geometry).entries()) {
      let sum = 0;
      for (let slot = 0; slot < 4; slot += 1) {
        sum += shares.getComponent(index, slot);
      }
      expect(sum).toBeCloseTo(1, 5);
      if (y > -0.22) {
        expect(share(index, 0)).toBeGreaterThan(0.99);
      } else if (y < -0.6) {
        expect(share(index, 1)).toBeGreaterThan(0.99);
      } else if (Math.abs(y + 0.4) < 0.01) {
        expect(share(index, 0)).toBeGreaterThan(0.2);
        expect(share(index, 1)).toBeGreaterThan(0.2);
      }
    }
  });

  it("shades its own hollows: where two shapes meet is darker than their open sides", () => {
    const sculpt = new Sculpt();
    sculpt.part("one").ball([-0.15, 0, 0], 0.16, RED, 0);
    sculpt.part("two").ball([0.15, 0, 0], 0.16, RED, 0);
    const { geometry } = sculpt.mesh(0.015);
    const open = geometry.getAttribute("aOcclusion");
    let nook = 1;
    let side = 0;
    for (const [index, [x, y, z]] of points(geometry).entries()) {
      if (Math.abs(x) < 0.03 && Math.hypot(y, z) < 0.08) {
        nook = Math.min(nook, open.getX(index));
      }
      if (x < -0.29) {
        side = Math.max(side, open.getX(index));
      }
    }
    expect(side).toBeGreaterThan(0.95);
    expect(nook).toBeLessThan(0.6);
  });

  it("makes only the parts it is asked for, shaded by the others", () => {
    const sculpt = new Sculpt();
    sculpt.part("head").ball([0, 0.3, 0], 0.1, RED, 0);
    sculpt.part("body").ball([0, 0, 0], 0.2, RED, 1);
    const { geometry } = sculpt.mesh(0.015, { parts: ["body"] });
    expect(points(geometry).every(([, y]) => y < 0.21)).toBe(true);
    const whole = sculpt.mesh(0.015);
    expect(points(whole.geometry).some(([, y]) => y > 0.35)).toBe(true);
  });
});
