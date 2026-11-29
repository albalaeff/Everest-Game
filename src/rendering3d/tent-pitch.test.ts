import { describe, expect, it } from "vitest";

import { TentPitch } from "./tent-pitch";
import { IcefallForTests } from "./testing/icefall";

const icefall = new IcefallForTests();
const { pitch, physics, trail, form, shape } = icefall;

/** How far a point of the world is to the side of the trail's middle, level with it. */
const offTrail = (x: number, z: number): number => Math.abs(x - trail.aside(-z));

describe("the camps' tents in 3D (#314)", () => {
  it("stands each tent of the route's at its door: two at Base Camp and two at Camp 1", () => {
    expect(pitch.tents.map(({ camp, door }) => [camp, door])).toEqual([
      ["base-camp", 3.625],
      ["base-camp", 8.25],
      ["camp-1", 660.375],
      ["camp-1", 665],
    ]);
    for (const tent of pitch.tents) {
      const door = physics.terrain.point(tent.door);
      expect(tent.trail.z).toBeCloseTo(-door.x, 6);
      expect(tent.at.y).toBeCloseTo(door.y, 6);
    }
    expect(pitch.tents.map(({ rubble }) => rubble)).toEqual([true, true, false, false]);
  });

  it("puts each beside the trail, its door a step past the trodden trail's edge and facing it", () => {
    for (const tent of pitch.tents) {
      const out = Math.hypot(tent.at.x - tent.trail.x, tent.at.z - tent.trail.z);
      expect(out).toBeCloseTo(TentPitch.TRAIL + TentPitch.OFF, 6);
      // In through the door is away from the trail.
      const into = TentPitch.inward(tent.heading);
      const back = { x: tent.at.x + into.x * form.span, z: tent.at.z + into.z * form.span };
      expect(offTrail(back.x, back.z)).toBeGreaterThan(out + form.span - 0.05);
    }
  });

  it("levels the ground under each tent to its floor, and leaves the trail its own line", () => {
    for (const tent of pitch.tents) {
      const into = TentPitch.inward(tent.heading);
      for (const along of [0.1, form.span / 2, form.span - 0.1]) {
        for (const across of [-form.width / 2, 0, form.width / 2]) {
          const x = tent.at.x + into.x * along + into.z * across;
          const z = tent.at.z + into.z * along - into.x * across;
          expect(shape.heightAt(x, z)).toBeCloseTo(tent.at.y, 2);
        }
      }
    }
    for (const row of shape.rows.filter(({ along }) => along >= 0 && along <= 12)) {
      expect(shape.across(row, 0).y).toBeCloseTo(physics.terrain.point(row.along).y, 3);
      expect(shape.across(row, -1.1).y).toBeCloseTo(physics.terrain.point(row.along).y, 2);
    }
  });

  it("stands Base Camp's big dome down the valley from its tents, clear of them and the trail", () => {
    const { dome } = pitch;
    expect(dome).not.toBeNull();
    if (dome === null) {
      return;
    }
    const radius = icefall.sizes.dome.width / 2;
    expect(offTrail(dome.at.x, dome.at.z)).toBeGreaterThan(TentPitch.TRAIL + radius);
    const first = pitch.tents[0];
    expect(first === undefined ? 0 : -dome.at.z).toBeLessThan(-(first?.at.z ?? 0) - 2);
  });

  it("has other expeditions' tents round both camps, clear of the trail, the crevasses and each other", () => {
    const base = pitch.far.filter(({ at }) => -at.z < 100);
    const high = pitch.far.filter(({ at }) => -at.z > 100);
    expect(base.length).toBeGreaterThanOrEqual(15);
    expect(high.length).toBeGreaterThanOrEqual(4);
    expect(base.some(({ big }) => big)).toBe(true);
    for (const [index, tent] of pitch.far.entries()) {
      expect(offTrail(tent.at.x, tent.at.z)).toBeGreaterThan(5);
      expect(shape.crevassed(tent.at.x, tent.at.z, 1)).toBe(false);
      for (const other of pitch.far.slice(index + 1)) {
        expect(Math.hypot(other.at.x - tent.at.x, other.at.z - tent.at.z)).toBeGreaterThan(1.5);
      }
    }
  });

  it("is the same camp every time: seeded by the level", () => {
    const again = new IcefallForTests().pitch;
    expect(again.far).toEqual(pitch.far);
  });
});
