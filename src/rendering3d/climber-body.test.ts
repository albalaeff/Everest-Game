import { Vector3 } from "three";
import type { BufferGeometry } from "three";
import { describe, expect, it } from "vitest";

import { ClimberBody } from "./climber-body";
import { ClimberRig } from "./climber-rig";

const { BONES } = ClimberRig;
const RIGHT: readonly number[] = [
  BONES.clavicleR,
  BONES.upperArmR,
  BONES.forearmR,
  BONES.handR,
  BONES.thighR,
  BONES.shinR,
  BONES.footR,
];
const LEFT: readonly number[] = [
  BONES.clavicleL,
  BONES.upperArmL,
  BONES.forearmL,
  BONES.handL,
  BONES.thighL,
  BONES.shinL,
  BONES.footL,
];

/** Each point of a mesh: where it is, and the share of it each bone moves. */
function points(geometry: BufferGeometry): { at: Vector3; shares: Map<number, number> }[] {
  const position = geometry.getAttribute("position");
  const bones = geometry.getAttribute("skinIndex");
  const weights = geometry.getAttribute("skinWeight");
  return Array.from(
    { length: position.count },
    (_, index) => {
      const shares = new Map<number, number>();
      for (let slot = 0; slot < 4; slot += 1) {
        const bone = bones.getComponent(index, slot);
        shares.set(bone, (shares.get(bone) ?? 0) + weights.getComponent(index, slot));
      }
      return {
        at: new Vector3(position.getX(index), position.getY(index), position.getZ(index)),
        shares,
      };
    },
    SCULPTING,
  );
}

/** Sculpting a figure takes a fraction of a second; a slow machine running the suite in parallel
 * takes longer. */
const SCULPTING = 60_000;

describe("a climber sculpted in their kit", () => {
  const outfits = [ClimberBody.PLAYER, ClimberBody.SHERPA, ClimberBody.OTHER];

  it(
    "is a near figure within a laptop's budget of triangles, a far one a fraction of it",
    () => {
      for (const outfit of outfits) {
        const near = new ClimberBody(outfit).build("near");
        const far = new ClimberBody(outfit).build("far");
        expect(near.triangles).toBeGreaterThan(12_000);
        expect(near.triangles).toBeLessThan(40_000);
        expect(far.triangles).toBeLessThan(near.triangles / 3);
        expect(far.triangles).toBeGreaterThan(2_000);
      }
    },
    SCULPTING,
  );

  it(
    "moves each point with bones of its own side: a hand never pulls the other side",
    () => {
      for (const outfit of outfits) {
        for (const { at, shares } of points(new ClimberBody(outfit).build("near").body)) {
          const total = [...shares.values()].reduce((sum, share) => sum + share, 0);
          expect(total).toBeCloseTo(1, 4);
          const wrong = at.x < -0.12 ? RIGHT : at.x > 0.12 ? LEFT : [];
          for (const bone of wrong) {
            expect(shares.get(bone) ?? 0).toBeLessThan(0.01);
          }
        }
      }
    },
    SCULPTING,
  );

  it(
    "stands on its soles, the crampons' points in the snow under them",
    () => {
      const { body } = new ClimberBody(ClimberBody.SHERPA).build("near");
      const heights = points(body).map(({ at }) => at.y);
      const lowest = Math.min(...heights);
      expect(lowest).toBeLessThan(-0.02);
      expect(lowest).toBeGreaterThan(-0.05);
      // The soles: the lowest points that aren't steel, at the ground.
      const kinds = body.getAttribute("aKind");
      const soles = heights.filter((_, index) => kinds.getX(index) !== 4);
      expect(Math.min(...soles)).toBeGreaterThan(-0.008);
      expect(Math.min(...soles)).toBeLessThan(0.01);
      expect(Math.max(...heights)).toBeGreaterThan(1.76);
      expect(Math.max(...heights)).toBeLessThan(1.95);
    },
    SCULPTING,
  );

  it(
    "leaves the player's own eyes clear, the head drawn only for the shadow",
    () => {
      const own = new ClimberBody(ClimberBody.PLAYER).build("near", true);
      const eyes = ClimberRig.rest().eyes(0, 0, new Vector3());
      for (const { at } of points(own.body)) {
        expect(at.distanceTo(eyes)).toBeGreaterThan(0.12);
      }
      expect(own.head).not.toBeNull();
      const head = own.head === null ? [] : points(own.head);
      expect(head.some(({ at }) => at.distanceTo(eyes) < 0.12)).toBe(true);
    },
    SCULPTING,
  );
});
