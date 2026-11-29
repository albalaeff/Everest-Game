import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import type { BufferGeometry } from "three";
import { describe, expect, it } from "vitest";

import { ClimberRig } from "./climber-rig";
import { GarmentModels } from "./garment-models";

/** The garments' mesh, as the game fetches it. */
function garments(): BufferGeometry {
  const file = readFileSync(fileURLToPath(new URL("./garments/garments.bin", import.meta.url)));
  return GarmentModels.parse(file.buffer.slice(file.byteOffset, file.byteOffset + file.byteLength));
}

/** The box of the points of one role, or of all. */
function box(
  geometry: BufferGeometry,
  role: number | null = null,
): { min: number[]; max: number[] } {
  const places = geometry.getAttribute("position");
  const roles = geometry.getAttribute("aRole");
  const min = [Infinity, Infinity, Infinity];
  const max = [-Infinity, -Infinity, -Infinity];
  for (let point = 0; point < places.count; point += 1) {
    if (role !== null && roles.getX(point) !== role) {
      continue;
    }
    const at = [places.getX(point), places.getY(point), places.getZ(point)];
    for (let axis = 0; axis < 3; axis += 1) {
      min[axis] = Math.min(min[axis] ?? Infinity, at[axis] ?? 0);
      max[axis] = Math.max(max[axis] ?? -Infinity, at[axis] ?? 0);
    }
  }
  return { min, max };
}

describe("the climbers' garments, from real models", () => {
  it("is a jacket and trousers thinned to a game's share of triangles", () => {
    const geometry = garments();
    const triangles = (geometry.getIndex()?.count ?? 0) / 3;
    expect(triangles).toBeGreaterThan(15000);
    expect(triangles).toBeLessThan(26000);
    const roles = geometry.getAttribute("aRole");
    const seen = new Set<number>();
    for (let point = 0; point < roles.count; point += 1) {
      seen.add(roles.getX(point));
    }
    expect([...seen].sort()).toEqual(GarmentModels.ROLES.map((_, role) => role));
  });

  it("is worn on the rest pose: the jacket from the hips to under the chin, the trousers from the waist to the boots", () => {
    const geometry = garments();
    const shell = box(geometry, GarmentModels.ROLES.indexOf("shell"));
    const collar = box(geometry, GarmentModels.ROLES.indexOf("collar"));
    const trousers = box(geometry, GarmentModels.ROLES.indexOf("trousers"));
    const rest = ClimberRig.rest();
    const hips = rest.places[ClimberRig.BONES.thighR]?.y ?? 0;
    const neck = rest.places[ClimberRig.BONES.neck]?.y ?? 0;
    // The hem just under the hip joints; the collar up round the neck.
    expect(shell.min[1]).toBeGreaterThan(hips - 0.06);
    expect(shell.min[1]).toBeLessThan(hips);
    expect(collar.max[1]).toBeGreaterThan(neck + 0.05);
    expect(collar.max[1]).toBeLessThan(neck + 0.15);
    // The sleeves out to the hands, as the rest pose holds them.
    const hand = rest.places[ClimberRig.BONES.handR]?.x ?? 0;
    expect(box(geometry).max[0]).toBeGreaterThan(hand - 0.05);
    // The trousers from the waist down to low on the boots, their front towards −z.
    expect(trousers.max[1]).toBeGreaterThan(1.0);
    expect(trousers.max[1]).toBeLessThan(1.1);
    expect(trousers.min[1]).toBeGreaterThan(0.08);
    expect(trousers.min[1]).toBeLessThan(0.2);
  });

  it("moves each point with at most four of the skeleton's bones, their shares making one", () => {
    const geometry = garments();
    const bones = geometry.getAttribute("skinIndex");
    const shares = geometry.getAttribute("skinWeight");
    for (let point = 0; point < bones.count; point += 1) {
      let sum = 0;
      for (let slot = 0; slot < 4; slot += 1) {
        expect(bones.getComponent(point, slot)).toBeLessThan(ClimberRig.COUNT);
        sum += shares.getComponent(point, slot);
      }
      expect(sum).toBeCloseTo(1, 3);
    }
  });

  it("knows how open each point is: the cloth out in the air open, under the straps less", () => {
    const geometry = garments();
    const open = geometry.getAttribute("aOpen");
    let total = 0;
    let shut = 0;
    for (let point = 0; point < open.count; point += 1) {
      total += open.getX(point);
      if (open.getX(point) < 0.2) {
        shut += 1;
      }
    }
    expect(total / open.count).toBeGreaterThan(0.6);
    expect(shut).toBeGreaterThan(open.count * 0.02);
  });

  it("can't be read from another file", () => {
    expect(() => GarmentModels.parse(new ArrayBuffer(16))).toThrow(/garments/);
  });
});
