import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import { Vector3 } from "three";
import type { BufferGeometry } from "three";
import { describe, expect, it } from "vitest";

import { ClimberBody } from "./climber-body";
import { ClimberRig } from "./climber-rig";
import { GearModels } from "./gear-models";
import { HeadModel } from "./head-model";
import { Sculpt } from "./sculpt";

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
    "wears real gear: a helmet over the head, goggles before the eyes, boots, crampons, an axe, a pack",
    () => {
      const gear = GearModels.together(
        ["./gear/gear.bin", "./gear/pack.bin"].map((name) => {
          const file = readFileSync(fileURLToPath(new URL(name, import.meta.url)));
          return GearModels.parse(
            file.buffer.slice(file.byteOffset, file.byteOffset + file.byteLength),
          );
        }),
      );
      const fit = HeadModel.FITS[HeadModel.CLIMBER] ?? null;
      const rest = ClimberRig.rest();
      const { head } = ClimberRig.BONES;
      const top = new Vector3();
      rest.from(head, 0, fit?.max[1] ?? 0, 0, top);
      const eyes = [-1, 1].map((side) =>
        rest.from(head, side * 0.032, fit?.eyes[1] ?? 0, fit?.eyes[2] ?? 0, new Vector3()),
      );
      const built = new ClimberBody(ClimberBody.OTHER, fit, gear).build("near");
      expect(built.triangles).toBeLessThan(52_000);
      const all = points(built.body);
      const kinds = built.body.getAttribute("aKind");
      const kindOf = (index: number): string => Sculpt.KINDS[kinds.getX(index)] ?? "";
      // The helmet's shell is the top of the climber, over the crown of the head.
      const highest = all.reduce(
        (best, point, index) => (point.at.y > (all[best]?.at.y ?? -Infinity) ? index : best),
        0,
      );
      expect(kindOf(highest)).toBe("plastic");
      expect(all[highest]?.at.y ?? 0).toBeGreaterThan(top.y + 0.01);
      // Nothing worn touches the eyes; the goggles' lens is in front of them.
      for (const { at } of all) {
        for (const eye of eyes) {
          expect(at.distanceTo(eye)).toBeGreaterThan(0.025);
        }
      }
      const lens = all.filter((_, index) => kindOf(index) === "lens");
      for (const eye of eyes) {
        const before = lens.filter(
          ({ at }) => Math.abs(at.x - eye.x) < 0.02 && Math.abs(at.y - eye.y) < 0.02,
        );
        expect(before.length).toBeGreaterThan(0);
        expect(before.every(({ at }) => at.z < eye.z - 0.02)).toBe(true);
      }
      // The crampons' steel is the lowest of it, in the snow under the soles.
      const lowest = all.reduce(
        (best, point, index) => (point.at.y < (all[best]?.at.y ?? Infinity) ? index : best),
        0,
      );
      expect(kindOf(lowest)).toBe("metal");
      expect(all[lowest]?.at.y ?? 0).toBeLessThan(-0.02);
      expect(all[lowest]?.at.y ?? 0).toBeGreaterThan(-0.06);
      // The axe rides on the pack, a mesh of its own, so it can go from it into the hand (#344).
      const axe = built.axe === null ? [] : points(built.axe);
      const axeKinds = built.axe?.getAttribute("aKind");
      const onPack = axe.filter(
        ({ shares }, index) =>
          Sculpt.KINDS[axeKinds?.getX(index) ?? -1] === "metal" &&
          (shares.get(BONES.pack) ?? 0) > 0.99,
      );
      expect(onPack.length).toBeGreaterThan(100);
      expect(
        all.filter(
          ({ shares }, index) => kindOf(index) === "metal" && (shares.get(BONES.pack) ?? 0) > 0.99,
        ),
      ).toHaveLength(0);
      // The real pack (#334) on the back, its bag in the outfit's green: the furthest of the
      // climber back, 40 to 50 cm behind the pack's bone, wholly on it.
      const colours = built.body.getAttribute("aColor");
      const bag = all
        .map((point, index) => ({ ...point, index }))
        .filter(
          ({ shares }, index) =>
            kindOf(index) === "cordura" && (shares.get(BONES.pack) ?? 0) > 0.99,
        );
      expect(bag.length).toBeGreaterThan(1000);
      const bone = rest.from(BONES.pack, 0, 0, 0, new Vector3());
      const furthest = Math.max(...bag.map(({ at }) => at.z - bone.z));
      expect(furthest).toBeGreaterThan(0.4);
      expect(furthest).toBeLessThan(0.5);
      const green = bag.filter(
        ({ index }) =>
          colours.getY(index) >= colours.getX(index) && colours.getY(index) >= colours.getZ(index),
      );
      expect(green.length / bag.length).toBeGreaterThan(0.9);
      // Real boots, in their scan's own leather, stand on the crampons' frame; their shafts bend
      // with the shins.
      const leather = all.filter((_, index) => kindOf(index) === "leather");
      const boots = leather.filter(({ at }) => at.y < 0.3);
      expect(boots.length).toBeGreaterThan(1000);
      const soles = Math.min(...boots.map(({ at }) => at.y));
      expect(soles).toBeGreaterThan(-0.012);
      expect(soles).toBeLessThan(0.012);
      expect(boots.some(({ shares }) => (shares.get(BONES.shinL) ?? 0) > 0.5)).toBe(true);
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

  it(
    "dressed in real garments near, leaves out its own suit and the pack's straps, which they draw; far, keeps them",
    () => {
      const plain = new ClimberBody(ClimberBody.OTHER).build("near");
      const dressed = new ClimberBody(ClimberBody.OTHER, null, null, true).build("near");
      // Nothing of the sculpt is left on the chest's front, under the jacket and its straps: its
      // gloves, hanging by the thighs, and the harness's gear below.
      const chest = (built: { body: BufferGeometry }): number =>
        points(built.body).filter(
          ({ at }) => Math.abs(at.x) < 0.12 && at.y > 1.1 && at.y < 1.4 && at.z < -0.1,
        ).length;
      expect(chest(plain)).toBeGreaterThan(100);
      expect(chest(dressed)).toBe(0);
      expect(dressed.triangles).toBeLessThan(plain.triangles * 0.8);
      // The gloves and the boots are still the sculpt's.
      const hands = points(dressed.body).filter(
        ({ shares }) => (shares.get(BONES.handR) ?? 0) > 0.5,
      );
      expect(hands.length).toBeGreaterThan(100);
      const far = new ClimberBody(ClimberBody.OTHER, null, null, true).build("far");
      expect(far.triangles).toBe(new ClimberBody(ClimberBody.OTHER).build("far").triangles);
    },
    SCULPTING,
  );
});
