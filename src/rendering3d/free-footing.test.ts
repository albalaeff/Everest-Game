import { describe, expect, it } from "vitest";

import { SlopePhysics } from "../physics";
import { FreeFooting, PlayerFooting } from "./free-footing";
import type { FootedSlope } from "./free-footing";
import { GlacierGround } from "./glacier-ground";
import { SeracField } from "./serac-field";
import { IcefallForTests } from "./testing/icefall";

const icefall = new IcefallForTests();
const { shape, trail, physics, pitch } = icefall;
const seracs = SeracField.stand(shape, IcefallForTests.SEED);
const drawn = GlacierGround.cut(shape);
const feet = new FreeFooting(trail, drawn, seracs, pitch.pads);
const { terrain } = physics;

/** The point of the line `along` metres along the ground. */
const at = (along: number): { x: number; y: number } => terrain.point(along);

/** Whether a point of the world is inside a tower of ice, as its block stands. */
const inATower = (spot: { x: number; z: number }): boolean =>
  seracs.some((serac) => {
    const dx = spot.x - serac.x;
    const dz = spot.z - serac.z;
    const across = dx * Math.cos(serac.turn) - dz * Math.sin(serac.turn);
    const deep = dx * Math.sin(serac.turn) + dz * Math.cos(serac.turn);
    return Math.abs(across) < serac.width * 0.45 && Math.abs(deep) < serac.depth * 0.45;
  });

describe("the glacier's ground across the trail (free movement, #338)", () => {
  it("is the physics' own line on the trail, to the millimetre", () => {
    for (const along of [0, 40, 250, 600, terrain.length - 1]) {
      const spot = feet.spot(at(along), 0);
      const line = trail.place(at(along));
      expect(spot.x).toBeCloseTo(line.x, 6);
      expect(spot.y).toBeCloseTo(line.y, 3);
      expect(spot.z).toBeCloseTo(line.z, 6);
    }
  });

  it("stands a climber off the trail on the glacier's own ground there, as it's drawn", () => {
    const point = at(20);
    const side = feet.reach(point, 0, 1, 6);
    expect(side).toBeGreaterThan(3);
    const spot = feet.spot(point, side);
    expect(spot.y).toBeCloseTo(drawn.heightAt(spot.x, spot.z), 6);
  });

  it("stands them on the drawn ice beside a wall of the route, never under it, however far the shape's own height is from it there", () => {
    // Beside the Block, where the corridor's rows are carried along the valley at its wall: the
    // shape's own height put the feet 2.5 m under the drawn ice, the eyes inside it.
    const point = at(32.75);
    let checked = 0;
    for (const way of [1, -1] as const) {
      const furthest = feet.reach(point, 0, way, 12);
      for (let side = 0; Math.abs(side) <= Math.abs(furthest); side += way * 0.1) {
        if (Math.abs(side) < 2 * FreeFooting.ON_LINE) {
          continue;
        }
        const spot = feet.spot(point, side);
        expect(spot.y).toBeCloseTo(drawn.heightAt(spot.x, spot.z), 6);
        checked += 1;
      }
    }
    expect(checked).toBeGreaterThan(20);
  });

  it("takes no walk across into a tower, nor up or down a step too steep: a wall, a crevasse's lip", () => {
    let checked = 0;
    for (let along = 5; along < terrain.length; along += 61) {
      for (const way of [1, -1] as const) {
        const point = at(along);
        let side = 0;
        for (let step = 0; step < 40; step += 1) {
          const before = feet.spot(point, side);
          side = feet.reach(point, side, way, 0.2);
          const after = feet.spot(point, side);
          if (Math.abs(side) <= FreeFooting.ON_LINE) {
            continue;
          }
          checked += 1;
          const run = Math.hypot(after.x - before.x, after.z - before.z);
          const rise = Math.abs(after.y - before.y);
          expect(rise).toBeLessThanOrEqual(FreeFooting.STEEPEST * run + 1e-9);
          expect(inATower(after)).toBe(false);
        }
      }
    }
    expect(checked).toBeGreaterThan(150);
  });

  it("is stopped by a tower of ice standing beside the trail", () => {
    const span = terrain.points.at(-1)?.[0] ?? 0;
    const serac = [...seracs]
      .filter(({ height, z }) => height > 3 && -z > 50 && -z < span - 50)
      .sort((a, b) => Math.abs(a.x - trail.aside(-a.z)) - Math.abs(b.x - trail.aside(-b.z)))[0];
    expect(serac).toBeDefined();
    if (serac === undefined) {
      return;
    }
    const along = terrain.nearest({ x: -serac.z, y: shape.heightAt(serac.x, serac.z) }).along;
    const point = at(along);
    const toward = serac.x > trail.aside(point.x) ? 1 : -1;
    const reach = Math.abs(serac.x - trail.aside(point.x));
    expect(Math.abs(feet.reach(point, 0, toward, reach + 20))).toBeLessThan(reach);
    // One whom a jump left inside it walks out of it.
    const inside = serac.x - trail.aside(point.x);
    expect(inATower(feet.spot(point, inside))).toBe(true);
    expect(feet.reach(point, inside, toward, 30)).not.toBe(inside);
  });

  it("keeps to the crevasse the trail walks down into, along its floor, never up its walls", () => {
    // 225 m along, the trail is down in a crevasse across the route, its walls a metre or two
    // up and down the valley, the glacier's surface 20 m above: across the route is along it.
    const point = at(225);
    const right = feet.reach(point, 0, 1, 30);
    const left = feet.reach(point, 0, -1, 30);
    expect(right).toBeLessThan(10);
    expect(left).toBeGreaterThan(-10);
    for (let side = left; side <= right; side += 0.25) {
      expect(feet.spot(point, side).y).toBeLessThan(point.y + 1.5);
    }
  });

  it("looks no further than its horizon, nor past the valley's walls", () => {
    expect(feet.reach(at(20), 0, 1, 0.5)).toBeLessThanOrEqual(0.5);
    const { VALLEY } = SlopePhysics;
    expect(feet.reach(at(20), VALLEY - 0.1, 1, 5)).toBeLessThanOrEqual(VALLEY);
  });

  it("says a step along the route is clear on the trail", () => {
    expect(feet.clearAlong(at(100), at(100.6), 0)).toBe(true);
  });
});

describe("the player's footing (#338)", () => {
  /** A physics that has the player `along` the ground, `side` metres to the right of the
   * trail, on their feet, on the trail or off it as the trail's width says. */
  const slope = (along: number, side: number): FootedSlope => ({
    climber: () => ({
      ...at(along),
      ladder: null,
      falling: false,
      hanging: false,
      onIce: false,
      lowering: false,
      side,
      onTrail: Math.abs(side) <= SlopePhysics.TRAIL,
    }),
    along: () => along,
    terrain,
  });

  it("stands where the physics has them across the glacier, and walks across it nowhere till the level is built", () => {
    const footing = new PlayerFooting(slope(20, 2.5), "player");
    expect(footing).toMatchObject({ side: 2.5, offTrail: true, onLine: false });
    expect(footing.reach(1)).toBe(2.5);
    footing.ready(feet);
    expect(footing.reach(1)).toBeGreaterThan(2.5);
  });
});
