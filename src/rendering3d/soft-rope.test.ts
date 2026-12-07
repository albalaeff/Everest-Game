import { Vector3 } from "three";
import { beforeAll, describe, expect, it } from "vitest";

import { RopeGround } from "./rope-ground";
import { RopeStrand } from "./rope-strand";
import { RopeWorld } from "./rope-world";
import { SoftRope } from "./soft-rope";
import type { RopeMake } from "./soft-rope";
import type { Spot } from "./trail";

/** A 9 mm static line from `from` to `to`, `length` long, anchored at both ends. */
function line(from: Spot, to: Spot, length: number, touches = true): RopeMake {
  return {
    laid: [from, to],
    length,
    spacing: 0.15,
    kilos: 0.065,
    radius: 0.005,
    bend: 3,
    damping: 0.4,
    held: [true, true],
    touches,
  };
}

/** How long a rope is drawn, point to point. */
function drawnLength(rope: SoftRope): number {
  let sum = 0;
  const { points } = rope;
  for (let index = 1; index < rope.count; index += 1) {
    sum += Math.hypot(
      (points[3 * index] ?? 0) - (points[3 * index - 3] ?? 0),
      (points[3 * index + 1] ?? 0) - (points[3 * index - 2] ?? 0),
      (points[3 * index + 2] ?? 0) - (points[3 * index - 1] ?? 0),
    );
  }
  return sum;
}

/** The ropes' world stepped for `seconds`, a frame at a time, on no wind. */
function run(world: RopeWorld, seconds: number, each?: () => void): void {
  const calm = new Vector3(1, 0, 0);
  for (let time = 0; time < seconds; time += 1 / 60) {
    each?.();
    world.step(1 / 60, calm, 0);
  }
}

/** A slope rising towards −z at `grade`, a metre up for each `1 / grade` along, from 2 m down
 * the route from the origin to 18 m up it: the ropes' ground. */
function slope(world: RopeWorld, grade: number): void {
  world.ground(
    new RopeGround([
      [-2, -2 * grade],
      [18, 18 * grade],
    ]),
  );
}

describe("SoftRope", () => {
  let maybe: RopeWorld | null = null;
  beforeAll(async () => {
    maybe = await RopeWorld.open();
  });
  const opened = (): RopeWorld => {
    if (maybe === null || !maybe.moving) {
      throw new Error("Rapier didn't load");
    }
    return maybe;
  };

  it("hangs between its anchors in a sag, and doesn't stretch", () => {
    const world = opened();
    const rope = world.rope(line({ x: 0, y: 5, z: 0 }, { x: 6, y: 5, z: 0 }, 6.6, false));
    run(world, 4);
    const middle = rope.point(3.3, new Vector3());
    // A rope a tenth longer than its span sags about a fifth of it in the middle.
    expect(middle.y).toBeLessThan(5 - 1);
    expect(middle.y).toBeGreaterThan(5 - 1.6);
    expect(middle.x).toBeCloseTo(3, 1);
    expect(drawnLength(rope)).toBeGreaterThan(6.6 * 0.995);
    expect(drawnLength(rope)).toBeLessThan(6.6 * 1.01);
    // The anchors stay where they are.
    expect(rope.point(0, new Vector3()).distanceTo(new Vector3(0, 5, 0))).toBeLessThan(1e-3);
    expect(rope.point(6.6, new Vector3()).distanceTo(new Vector3(6, 5, 0))).toBeLessThan(1e-3);
  });

  it("lies on the slope it falls onto, and comes to rest", () => {
    const world = opened();
    slope(world, 0.5);
    // Laid a hand's breadth over the slope, up it towards −z.
    const rope = world.rope({
      ...line({ x: 0, y: 0.2, z: 0 }, { x: 0, y: 4.2, z: -8 }, 9),
      held: [false, true],
    });
    run(world, 6);
    for (const param of [0.5, 2, 4.5, 7]) {
      const point = rope.point(param, new Vector3());
      const above = (point.y - -point.z * 0.5) / Math.hypot(1, 0.5);
      expect(above).toBeGreaterThan(0);
      expect(above).toBeLessThan(0.02);
    }
    expect(rope.asleep).toBe(true);
  });

  it("runs straight through what holds it, where it holds it", () => {
    const world = opened();
    const rope = world.rope(line({ x: 0, y: 5, z: 3 }, { x: 6, y: 5, z: 3 }, 6.6, false));
    run(world, 2);
    const wanted = new Vector3(2, 4.3, 3.4);
    const held = new Vector3();
    run(world, 2, () => rope.hold(2.2, wanted, held));
    expect(held.distanceTo(wanted)).toBeLessThan(1e-6);
    expect(rope.point(2.2, new Vector3()).distanceTo(wanted)).toBeLessThan(0.01);
    expect(drawnLength(rope)).toBeLessThan(6.6 * 1.01);
  });

  it("is held no further from its anchors than its length reaches, and moved no faster than a hand", () => {
    const world = opened();
    const rope = world.rope(line({ x: 0, y: 5, z: 6 }, { x: 6, y: 5, z: 6 }, 6.6, false));
    run(world, 2);
    const before = rope.point(3.3, new Vector3());
    const held = rope.hold(3.3, { x: 3, y: -10, z: 6 }, new Vector3());
    expect(held.distanceTo(before)).toBeLessThanOrEqual(0.2 + 1e-6);
    for (let frame = 0; frame < 120; frame += 1) {
      rope.hold(3.3, { x: 3, y: -10, z: 6 }, held);
      world.step(1 / 60, new Vector3(1, 0, 0), 0);
    }
    const reach = held.distanceTo(new Vector3(0, 5, 6)) + held.distanceTo(new Vector3(6, 5, 6));
    expect(reach).toBeLessThanOrEqual(6.6 * 1.011);
    expect(reach).toBeGreaterThan(6.6 * 0.99);
    expect(rope.point(3.3, new Vector3()).distanceTo(held)).toBeLessThan(0.02);
  });

  it("lets go of what it held, and swings back down", () => {
    const world = opened();
    const rope = world.rope(line({ x: 0, y: 5, z: 9 }, { x: 6, y: 5, z: 9 }, 6.6, false));
    const held = new Vector3();
    run(world, 3, () => rope.hold(3.3, { x: 3, y: 5.2, z: 9.6 }, held));
    expect(rope.point(3.3, new Vector3()).y).toBeGreaterThan(4.5);
    run(world, 5);
    expect(rope.point(3.3, new Vector3()).y).toBeLessThan(4);
  });

  it("is blown downwind where it hangs free", () => {
    const world = opened();
    const rope = world.rope(line({ x: 0, y: 5, z: 12 }, { x: 6, y: 5, z: 12 }, 6.6, false));
    for (let frame = 0; frame < 300; frame += 1) {
      world.step(1 / 60, new Vector3(0, 0, 1), 1);
    }
    expect(rope.point(3.3, new Vector3()).z).toBeGreaterThan(12.2);
  });

  it("holds a cowstail's ends where they're put each frame", () => {
    const world = opened();
    const cowstail = world.rope({
      laid: [
        { x: 0, y: 1, z: 15 },
        { x: 0.6, y: 1, z: 15 },
      ],
      length: 0.6,
      spacing: 0.075,
      kilos: 0.06,
      radius: 0.005,
      bend: 2,
      damping: 0.6,
      held: [true, true],
      touches: false,
    });
    expect(cowstail.count).toBe(9);
    run(world, 1, () => {
      cowstail.end(0, { x: 0.1, y: 1.1, z: 15 });
      cowstail.end(1, { x: 0.3, y: 1.1, z: 15 });
    });
    expect(cowstail.point(0, new Vector3()).distanceTo(new Vector3(0.1, 1.1, 15))).toBeLessThan(
      1e-3,
    );
    expect(cowstail.point(0.6, new Vector3()).distanceTo(new Vector3(0.3, 1.1, 15))).toBeLessThan(
      1e-3,
    );
    // Its ends 20 cm apart, the rest of its 60 cm hangs in a loop below them.
    expect(cowstail.point(0.3, new Vector3()).y).toBeLessThan(1.1 - 0.15);
  });

  it("is laid afresh where its ends are when its climber is put somewhere else", () => {
    const world = opened();
    const cowstail = world.rope({
      laid: [
        { x: 0, y: 1, z: 0 },
        { x: 0.6, y: 1, z: 0 },
      ],
      length: 0.6,
      spacing: 0.075,
      kilos: 0.06,
      radius: 0.005,
      bend: 2,
      damping: 0.6,
      held: [true, true],
      touches: false,
    });
    run(world, 0.5, () => {
      cowstail.end(0, { x: 0, y: 1, z: 0 });
      cowstail.end(1, { x: 0.3, y: 1, z: 0 });
    });
    // Put 200 m up the route: the next frame, the whole cowstail hangs there, none of it
    // stretched back to where it was.
    const here = new Vector3(10, 30, -200);
    cowstail.end(0, here);
    cowstail.end(1, here.clone().add(new Vector3(0.3, 0, 0)));
    world.step(1 / 60, new Vector3(1, 0, 0), 0);
    for (let param = 0; param <= 0.6; param += 0.05) {
      expect(cowstail.point(param, new Vector3()).distanceTo(here)).toBeLessThan(0.6);
    }
    expect(drawnLength(cowstail)).toBeLessThan(0.6 * 1.02);
  });

  it("goes over the lip of a face and lies still there, not stretched across it", () => {
    const world = opened();
    // Flat to 4 m up the route, a face 3 m up, flat above it.
    const lip = new RopeGround([
      [-5, 0],
      [4, 0],
      [4, 3],
      [14, 3],
    ]);
    world.ground(lip);
    // A fixed line's rope from the foot of the face over its lip to an anchor on top, laid on
    // the ground, a little slack: as the route's walls have them.
    const rope = world.rope({
      ...line({ x: 20, y: 0.01, z: -1.5 }, { x: 20, y: 3.01, z: -6.5 }, 8.2),
      laid: [
        { x: 20, y: 0.01, z: -1.5 },
        { x: 20.2, y: 0.01, z: -3.99 },
        { x: 20.2, y: 3.01, z: -3.99 },
        { x: 20, y: 3.01, z: -6.5 },
      ],
      spacing: 0.24,
      bend: 0,
      damping: 1,
    });
    world.rest(2.5);
    run(world, 2);
    const pieces = (): number[] =>
      Array.from({ length: rope.count - 1 }, (_, index) =>
        Math.hypot(
          (rope.points[3 * index + 3] ?? 0) - (rope.points[3 * index] ?? 0),
          (rope.points[3 * index + 4] ?? 0) - (rope.points[3 * index + 1] ?? 0),
          (rope.points[3 * index + 5] ?? 0) - (rope.points[3 * index + 2] ?? 0),
        ),
      );
    // No piece of it stretched across the lip.
    expect(Math.max(...pieces())).toBeLessThan(rope.spacing * 1.03);
    // Still: none of it trembles from one frame to the next, and it dozes.
    let most = 0;
    const before = rope.points.slice();
    run(world, 1, () => {
      for (let index = 0; index < before.length; index += 1) {
        most = Math.max(most, Math.abs((rope.points[index] ?? 0) - (before[index] ?? 0)));
      }
      before.set(rope.points);
    });
    expect(most).toBeLessThan(0.004);
    run(world, 2);
    expect(rope.asleep).toBe(true);
    // Over the lip, not through it: the rope as it's drawn out of the ice all along.
    const out = new Vector3();
    const drawn: Vector3[] = [];
    const count = RopeStrand.smoothed(rope.points, rope.count, 4, drawn, rope.bentAt);
    for (const { y, z } of drawn.slice(0, count)) {
      expect(lip.above(y, z, out)).toBeGreaterThan(-0.005);
    }
  });

  it("finds how far along it a point of the world is nearest", () => {
    const rope = new SoftRope(line({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: -6 }, 6), null);
    expect(rope.nearest({ x: 0.5, y: 0.2, z: -2.25 })).toBeCloseTo(2.25, 5);
    expect(rope.nearest({ x: 0, y: 0, z: 3 })).toBe(0);
    expect(rope.nearest({ x: 0, y: 0, z: -2 }, 3, 5)).toBe(3);
    expect(rope.ahead(2, new Vector3()).z).toBeCloseTo(-1, 6);
  });

  it("lies where it was laid without Rapier, and goes through what holds it", () => {
    const still = RopeWorld.still();
    const rope = still.rope(line({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: -6 }, 6));
    rope.hold(3, { x: 0.1, y: 0.15, z: -3 }, new Vector3());
    still.step(1 / 60, new Vector3(1, 0, 0), 0.5);
    expect(rope.point(3, new Vector3()).distanceTo(new Vector3(0.1, 0.15, -3))).toBeLessThan(1e-6);
    expect(rope.point(1, new Vector3()).distanceTo(new Vector3(0, 0, -1))).toBeLessThan(1e-6);
  });
});
