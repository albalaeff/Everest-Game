import { MeshBasicMaterial, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import type { Pair, Point } from "../physics";
import { FixedLines } from "./fixed-lines";
import type { LinedSlope } from "./fixed-lines";
import { RopeWorld } from "./rope-world";
import { IcefallForTests } from "./testing/icefall";
import type { SoftRope } from "./soft-rope";
import { Trail } from "./trail";

/** A slope of the physics' plane: flat for 4 m, then up a face 3 m high, then flat again; one
 * rope from the flat below to the flat above, straight from anchor to anchor as the physics'
 * chain lies, but `slack` longer than its chain. */
function face(slack: number): LinedSlope {
  const points: Pair[] = [
    [-5, 0],
    [4, 0],
    [4.01, 3],
    [14, 3],
  ];
  const chain: Point[] = [
    { x: 1, y: 0 },
    { x: 2.5, y: 0 },
    { x: 4, y: 0 },
    { x: 4, y: 1.5 },
    { x: 4, y: 3 },
    { x: 5.5, y: 3 },
    { x: 7, y: 3 },
  ];
  return {
    ropes: ["face"],
    rope: () => chain,
    ropeLength: () => 9 + slack,
    ice: [],
    terrain: {
      points,
      nearest: (point: Point) => ({
        along: point.x < 4 ? point.x : 4 + Math.min(point.y, 3) + (point.x - 4),
      }),
      point: (along: number): Point =>
        along < 4
          ? { x: along, y: 0 }
          : along < 7
            ? { x: 4, y: along - 4 }
            : { x: along - 3, y: 3 },
    },
  };
}

/** Flat ground, and one rope 10 m along it, `slack` longer than its chain. */
function flat(slack: number): LinedSlope {
  const chain: Point[] = Array.from({ length: 11 }, (_, index) => ({ x: 2 + index, y: 0 }));
  return {
    ropes: ["flat"],
    rope: () => chain,
    ropeLength: () => 10 + slack,
    ice: [],
    terrain: {
      points: [
        [-5, 0],
        [30, 0],
      ],
      nearest: (point: Point) => ({ along: point.x }),
      point: (along: number): Point => ({ x: along, y: 0 }),
    },
  };
}

const material = new MeshBasicMaterial();

/** The fixed lines of a slope, in `world`, on a trail as long as the slope. */
function lines(world: RopeWorld, on: LinedSlope): FixedLines {
  return new FixedLines(on, new Trail(40), world, material, material);
}

/** The sharpest bend between two pieces of a rope, in degrees, over its points `from` to `to`. */
function sharpest(rope: SoftRope, from = 1, to = rope.count - 1): number {
  const { points } = rope;
  const piece = (index: number): Vector3 =>
    new Vector3(
      (points[3 * index + 3] ?? 0) - (points[3 * index] ?? 0),
      (points[3 * index + 4] ?? 0) - (points[3 * index + 1] ?? 0),
      (points[3 * index + 5] ?? 0) - (points[3 * index + 2] ?? 0),
    );
  let most = 0;
  for (let index = from; index < to - 1; index += 1) {
    most = Math.max(most, (piece(index - 1).angleTo(piece(index)) * 180) / Math.PI);
  }
  return most;
}

/** How much further from an anchor its point furthest past it is than the rope between them
 * reaches, in metres: none for a rope that's whole. */
function beyond(rope: SoftRope, from: Vector3, to: Vector3): number {
  let most = 0;
  const at = new Vector3();
  for (let index = 0; index < rope.count; index += 1) {
    at.set(
      rope.points[3 * index] ?? 0,
      rope.points[3 * index + 1] ?? 0,
      rope.points[3 * index + 2] ?? 0,
    );
    const param = index * rope.spacing;
    most = Math.max(most, at.distanceTo(from) - param, at.distanceTo(to) - (rope.length - param));
  }
  return most;
}

describe("FixedLines", () => {
  it("lays a rope longer than the physics' chain slack on the snow, in lazy curves, not kinks", () => {
    const rope = lines(RopeWorld.open(), flat(0.8)).rope("flat");
    if (rope === null) {
      throw new Error("no rope");
    }
    expect(rope.length).toBeGreaterThan(10.7);
    const { points, spacing, count } = rope;
    for (let index = 1; index < count; index += 1) {
      const apart = Math.hypot(
        (points[3 * index] ?? 0) - (points[3 * index - 3] ?? 0),
        (points[3 * index + 1] ?? 0) - (points[3 * index - 2] ?? 0),
        (points[3 * index + 2] ?? 0) - (points[3 * index - 1] ?? 0),
      );
      // Neither squeezed nor stretched: each piece as long as the rope's own.
      expect(apart).toBeGreaterThan(spacing * 0.97);
      expect(apart).toBeLessThan(spacing * 1.03);
      // Lying on the snow, beside the trail, where the snow under it is: from its knots, tied
      // a hand off the snow, down to it.
      expect(points[3 * index + 1] ?? 0).toBeLessThan(index < 3 || index > count - 4 ? 0.15 : 0.05);
      expect(
        Math.abs(
          (points[3 * index] ?? 0) -
            FixedLines.SIDE -
            new Trail(40).aside(-(points[3 * index + 2] ?? 0)),
        ),
      ).toBeLessThan(0.5);
    }
    expect(sharpest(rope)).toBeLessThan(30);
  });

  it("hangs down a face from its anchor above, near the face, its slack on the snow at its foot", () => {
    const rope = lines(RopeWorld.open(), face(0.9)).rope("face");
    if (rope === null) {
      throw new Error("no rope");
    }
    const { points, count } = rope;
    for (let index = 0; index < count; index += 1) {
      const y = points[3 * index + 1] ?? 0;
      const up = -(points[3 * index + 2] ?? 0);
      // Never in the snow or the ice; and in front of the face, no further from it than a stiff
      // rope stands off over its lip, the rest on the snow below.
      expect(y).toBeGreaterThan(up > 4.02 ? 2.98 : -0.02);
      if (up < 3.7) {
        expect(y).toBeLessThan(0.3);
      }
    }
  });

  it("finds where a device rides the rope as it lies, beside where the physics has it", () => {
    const fixed = lines(RopeWorld.open(), face(0.9));
    const rope = fixed.rope("face");
    if (rope === null) {
      throw new Error("no rope");
    }
    const at: Point = { x: 2.5, y: 0 };
    const param = fixed.along("face", at, null);
    const lying = rope.point(param, new Vector3());
    const physics = new Trail(40).place(at, FixedLines.SIDE);
    expect(lying.distanceTo(new Vector3(physics.x, physics.y, physics.z))).toBeLessThan(0.5);
    // Moved on a little from where it was, it looks no further than near there.
    const near = fixed.along("face", { x: 2.6, y: 0 }, param);
    expect(Math.abs(near - param)).toBeLessThan(0.5);
  });

  it("lays every line of the route whole, and keeps it whole as a hand pulls it about (#391)", () => {
    const icefall = new IcefallForTests();
    const world = RopeWorld.open();
    const fixed = new FixedLines(icefall.physics, icefall.trail, world, material, material);
    const calm = new Vector3(1, 0, 0);
    for (const id of icefall.physics.ropes) {
      const rope = fixed.rope(id);
      const from = fixed.anchor(id, 0);
      const to = fixed.anchor(id, 1);
      if (rope === null || from === null || to === null) {
        throw new Error(`no rope ${id}`);
      }
      // As it settled before the climb: every point within the rope's reach of both anchors.
      expect(beyond(rope, from, to), id).toBeLessThan(0.02);
      // A hand takes it a quarter, half and three quarters along, pulls it up and about, and lets
      // it go: up the walls too, where it lies at the foot under the lip.
      let worst = 0;
      for (const share of [0.25, 0.5, 0.75]) {
        const param = rope.length * share;
        const start = rope.point(param, new Vector3());
        for (let frame = 0; frame < 40; frame += 1) {
          const t = frame / 40;
          const wanted = new Vector3(0.6 * Math.sin(3 * t), 0.5 * t, 0.4 * Math.sin(5 * t));
          rope.hold(param, wanted.add(start), new Vector3());
          world.step(1 / 60, calm, 0);
          worst = Math.max(worst, beyond(rope, from, to));
        }
        for (let frame = 0; frame < 20; frame += 1) {
          world.step(1 / 60, calm, 0);
          worst = Math.max(worst, beyond(rope, from, to));
        }
      }
      // A little long while the hand pulls it straight round a lip from where it lies, at most:
      // never metres, nor flung across the glacier.
      expect(worst, id).toBeLessThan(0.5);
      expect(beyond(rope, from, to), id).toBeLessThan(0.02);
      expect(rope.mends, id).toBe(0);
    }
  });

  it("is drawn finely near the eye, coarsely further off, and not at all far away", () => {
    const fixed = lines(RopeWorld.open(), face(0.9));
    fixed.draw(new Vector3(0, 1.6, 0));
    const near = fixed.triangles;
    fixed.draw(new Vector3(0, 1.6, 60));
    const middle = fixed.triangles;
    fixed.draw(new Vector3(0, 1.6, 300));
    const far = fixed.triangles;
    expect(near).toBeGreaterThan(middle);
    expect(middle).toBeGreaterThan(0);
    expect(far).toBe(0);
  });
});
