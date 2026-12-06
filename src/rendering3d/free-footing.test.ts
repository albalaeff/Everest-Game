import { describe, expect, it } from "vitest";

import { FreeFooting } from "./free-footing";
import { SeracField } from "./serac-field";
import { IcefallForTests } from "./testing/icefall";

const icefall = new IcefallForTests();
const { shape, trail, physics, pitch } = icefall;
const seracs = SeracField.stand(shape, IcefallForTests.SEED);
const footing = (): FreeFooting => new FreeFooting(trail, shape, seracs, pitch.pads);
const free = { onLine: false, clipped: false };
const { terrain } = physics;

/** The point of the line `along` metres along the ground. */
const at = (along: number): { x: number; y: number } => terrain.point(along);

describe("the player's footing across the glacier (free movement)", () => {
  it("is the physics' own line on the trail, to the millimetre", () => {
    const feet = footing();
    for (const along of [0, 40, 250, 600, terrain.length - 1]) {
      const spot = feet.spot(at(along), 0);
      const line = trail.place(at(along));
      expect(spot.x).toBeCloseTo(line.x, 6);
      expect(spot.y).toBeCloseTo(line.y, 3);
      expect(spot.z).toBeCloseTo(line.z, 6);
    }
  });

  it("steps off the trail and stands on the glacier's own ground there", () => {
    const feet = footing();
    const point = at(20);
    feet.step(point, 6, free, 10);
    expect(feet.side).toBeGreaterThan(3);
    expect(feet.offTrail).toBe(true);
    const spot = feet.spot(point);
    expect(spot.y).toBeCloseTo(shape.heightAt(spot.x, spot.z), 1);
  });

  it("never stands in a tower, nor goes up or down a step too steep: a wall, a crevasse's lip", () => {
    let checked = 0;
    const feet = footing();
    for (let along = 5; along < terrain.length; along += 61) {
      for (const way of [1, -1]) {
        const point = at(along);
        feet.land(point, 0);
        const near = seracs.filter(({ z }) => Math.abs(z + point.x) < 30);
        for (let step = 0; step < 40; step += 1) {
          const before = feet.spot(point);
          feet.step(point, way * 0.2, free, 0.2);
          const after = feet.spot(point);
          if (Math.abs(feet.side) <= FreeFooting.ON_LINE) {
            continue;
          }
          checked += 1;
          const run = Math.hypot(after.x - before.x, after.z - before.z);
          const rise = Math.abs(after.y - before.y);
          expect(rise).toBeLessThanOrEqual(FreeFooting.STEEPEST * run + 1e-9);
          for (const serac of near) {
            const dx = after.x - serac.x;
            const dz = after.z - serac.z;
            const across = dx * Math.cos(serac.turn) - dz * Math.sin(serac.turn);
            const deep = dx * Math.sin(serac.turn) + dz * Math.cos(serac.turn);
            const inside =
              Math.abs(across) < serac.width * 0.45 && Math.abs(deep) < serac.depth * 0.45;
            expect(inside).toBe(false);
          }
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
    const toward = Math.sign(serac.x - trail.aside(point.x));
    const reach = Math.abs(serac.x - trail.aside(point.x));
    const feet = footing();
    feet.step(point, toward * (reach + 20), free, 100);
    expect(Math.abs(feet.side)).toBeLessThan(reach);
  });

  it("goes no further from the fixed rope than a cowstail lets them, clipped", () => {
    const feet = footing();
    feet.step(at(20), 5, { onLine: false, clipped: true }, 10);
    expect(feet.side).toBeCloseTo(FreeFooting.ROPE_REACH, 9);
  });

  it("eases back onto the line on a ladder, a face or the rope", () => {
    const feet = footing();
    const point = at(20);
    feet.step(point, 4, free, 10);
    expect(feet.side).toBeGreaterThan(3);
    feet.step(point, 4, { onLine: true, clipped: false }, 0.5);
    expect(feet.side).toBeLessThan(3);
    feet.step(point, 0, { onLine: true, clipped: false }, 5);
    expect(feet.side).toBe(0);
  });

  it("keeps to the trench the trail walks down in, between its walls", () => {
    // 225 m along, the trail is down in a crevasse, the glacier's surface far above.
    const feet = footing();
    feet.step(at(225), 10, free, 20);
    expect(feet.side).toBeLessThan(2);
    feet.step(at(225), -20, free, 40);
    expect(feet.side).toBeGreaterThan(-2);
  });

  it("says a step along the route is clear on the trail", () => {
    const feet = footing();
    expect(feet.clearAlong(at(100), at(100.6))).toBe(true);
  });
});
