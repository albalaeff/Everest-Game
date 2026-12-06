import { Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { KickedSnow } from "./kicked-snow";
import { SceneLight } from "./scene-light";
import type { Footfall } from "./underfoot";

const EYE = new Vector3(0, 1.6, 0);

/** A boot come down on snow a metre ahead of the eye, in full stride. */
function footfall(overrides: Partial<Footfall> = {}): Footfall {
  return {
    own: true,
    foot: 0,
    at: { x: 0, y: 0, z: -1 },
    heading: 0,
    slope: 0,
    footing: "snow",
    sink: 0.01,
    pace: 1,
    ...overrides,
  };
}

/** The grains' points, as the graphics card is given them. */
function grains(snow: KickedSnow): { x: number; y: number; z: number; shown: number }[] {
  const at = snow.points.geometry.getAttribute("position");
  const looks = snow.points.geometry.getAttribute("aGrain");
  return Array.from({ length: at.count }, (_, index) => ({
    x: at.getX(index),
    y: at.getY(index),
    z: at.getZ(index),
    shown: looks.getY(index),
  }));
}

describe("The snow a boot kicks up (#352)", () => {
  it("kicks a few grains off the hard trail and a spray of them off a boot sunk deep", () => {
    const snow = new KickedSnow(new SceneLight(), 1);

    const hard = snow.kick(footfall({ sink: 0.01 }), EYE);
    const soft = snow.kick(footfall({ sink: 0.2 }), EYE);

    expect(hard).toBeGreaterThanOrEqual(2);
    expect(hard).toBeLessThanOrEqual(4);
    expect(soft).toBeGreaterThan(hard * 4);
    expect(snow.flying).toBe(hard + soft);
  });

  it("kicks none off bare ice, stones or a rung, nor out of sight", () => {
    const snow = new KickedSnow(new SceneLight(), 1);

    expect(snow.kick(footfall({ footing: "ice" }), EYE)).toBe(0);
    expect(snow.kick(footfall({ footing: "rock" }), EYE)).toBe(0);
    expect(snow.kick(footfall({ footing: "rung" }), EYE)).toBe(0);
    expect(snow.kick(footfall({ at: { x: 0, y: 0, z: -50 } }), EYE)).toBe(0);
    expect(snow.flying).toBe(0);
  });

  it("throws them up and mostly forward of the boot, and they fall back and are gone", () => {
    const snow = new KickedSnow(new SceneLight(), 7);
    const count = snow.kick(footfall({ sink: 0.15, heading: 0 }), EYE);
    for (let frame = 0; frame < 9; frame += 1) {
      snow.update(1 / 60);
    }
    const thrown = grains(snow).filter(({ shown }) => shown > 0);

    expect(thrown).toHaveLength(count);
    expect(Math.max(...thrown.map(({ y }) => y))).toBeGreaterThan(0.05);
    // Up the valley, towards −z, is forward of a boot heading 0: the boot's at z = −1.
    const forward = thrown.filter(({ z }) => z < -1).length;
    expect(forward).toBeGreaterThan(count * 0.6);

    for (let frame = 0; frame < 120; frame += 1) {
      snow.update(1 / 60);
    }
    expect(snow.flying).toBe(0);
    expect(grains(snow).every(({ shown }) => shown === 0)).toBe(true);
  });

  it("keeps no more grains in the air than it has, the newest in the oldest's place", () => {
    const snow = new KickedSnow(new SceneLight(), 3);
    for (let step = 0; step < 40; step += 1) {
      snow.kick(footfall({ sink: 0.2 }), EYE);
    }

    expect(snow.flying).toBe(KickedSnow.GRAINS);
  });
});
