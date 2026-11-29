import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import { Box3 } from "three";
import { describe, expect, it } from "vitest";

import { GearModels } from "./gear-models";

/** The gear's files, as the game fetches them: the gear's and the pack's (#334). */
function gear(): GearModels {
  return GearModels.together(
    ["./gear/gear.bin", "./gear/pack.bin"].map((name) => {
      const file = readFileSync(fileURLToPath(new URL(name, import.meta.url)));
      return GearModels.parse(
        file.buffer.slice(file.byteOffset, file.byteOffset + file.byteLength),
      );
    }),
  );
}

/** A piece's box and triangles, all its parts together. */
function measure(name: (typeof GearModels.PIECES)[number]): { box: Box3; triangles: number } {
  const box = new Box3();
  let triangles = 0;
  for (const { geometry } of gear().piece(name)) {
    geometry.computeBoundingBox();
    if (geometry.boundingBox !== null) {
      box.union(geometry.boundingBox);
    }
    triangles += (geometry.getIndex()?.count ?? 0) / 3;
  }
  return { box, triangles };
}

describe("the climbers' gear, from real models", () => {
  it("has each piece, thinned to a game's share of triangles", () => {
    for (const name of GearModels.PIECES) {
      const { triangles } = measure(name);
      expect(triangles).toBeGreaterThan(1000);
      expect(triangles).toBeLessThan(3500);
    }
    const roles = gear()
      .piece("helmet")
      .map(({ role }) => role);
    expect(roles).toContain("shell");
    expect(() => gear().piece("rope" as "axe")).toThrow(RangeError);
  });

  it("comes in its bone's frame, at a climber's size", () => {
    // A helmet: as wide as a head and a bit, its front towards -z, hung from its cradle's top.
    const helmet = measure("helmet").box;
    expect(helmet.max.x - helmet.min.x).toBeGreaterThan(0.2);
    expect(helmet.max.x - helmet.min.x).toBeLessThan(0.25);
    expect(helmet.max.z - helmet.min.z).toBeGreaterThan(0.26);
    expect(helmet.max.y).toBeLessThan(0.04);
    // A crampon: under the boot's sole, its points down, its front points past the toe.
    const crampon = measure("crampon").box;
    expect(crampon.max.y).toBeLessThan(-0.0);
    expect(crampon.min.y).toBeLessThan(-0.12);
    expect(crampon.min.z).toBeLessThan(-0.2);
    // Goggles: their lens's front at the origin, the band going back round the head.
    const goggles = measure("goggles").box;
    expect(goggles.min.z).toBeGreaterThan(-0.02);
    expect(goggles.max.z).toBeGreaterThan(0.15);
    // A boot a foot long, its sole on the crampons' frame, coloured as it was scanned.
    const boot = measure("boot").box;
    expect(boot.max.z - boot.min.z).toBeGreaterThan(0.28);
    expect(boot.min.y).toBeCloseTo(-0.1, 2);
    expect(
      gear()
        .piece("boot")
        .every(({ geometry }) => geometry.hasAttribute("color")),
    ).toBe(true);
    // A pack as the tent's, 78 cm tall on its origin, its front towards +z, cut off behind its
    // back panel (the jacket draws its straps); its bag and trim a brightness to dye, its fittings
    // in their own colours (#334).
    const pack = measure("pack").box;
    expect(pack.min.y).toBeCloseTo(0, 2);
    expect(pack.max.y).toBeCloseTo(0.78, 1);
    expect(pack.min.z).toBeGreaterThan(-0.12);
    expect(pack.max.z).toBeGreaterThan(0.24);
    expect(pack.max.x - pack.min.x).toBeLessThan(0.45);
    const parts = gear().piece("pack");
    expect(parts.map(({ role }) => role)).toEqual(["bag", "trim", "fittings"]);
    expect(parts.every(({ geometry }) => geometry.hasAttribute("color"))).toBe(true);
    const bag = parts[0]?.geometry.getAttribute("color");
    const greys = Array.from({ length: bag?.count ?? 0 }, (_, point) => [
      bag?.getX(point) ?? 0,
      bag?.getY(point) ?? 0,
      bag?.getZ(point) ?? 0,
    ]);
    expect(greys.every(([r, g, b]) => r === g && g === b)).toBe(true);
    // An axe half a metre long, head down, upright on the pack.
    const axe = measure("axe").box;
    expect(axe.max.y - axe.min.y).toBeGreaterThan(0.45);
    expect(axe.max.y - axe.min.y).toBeLessThan(0.6);
  });
});
