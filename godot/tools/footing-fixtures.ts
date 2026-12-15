/**
 * Records what today's 3D game makes of the glacier's ground across the trail, as a body walks it
 * (`FreeFooting`, free movement, #338), for the Godot port (`src/Core/Level/FreeFooting.cs`) to be
 * checked against: where a climber at a point of the route's line, so many metres to the right of the
 * trail's middle, stands in the world, how far a walk across goes before something's in the way, and
 * whether a step along the route is clear, at points spread over the whole route from Base Camp to
 * Camp 1. The C# tests (`godot/tests/Level/FreeFootingTests.cs`) read `godot/tests/Level/footing.json`.
 *
 * From the repository's root:
 *   npx esbuild godot/tools/footing-fixtures.ts --bundle --platform=node --format=esm \
 *     --outfile=/tmp/footing-fixtures.mjs && node /tmp/footing-fixtures.mjs
 */
import { writeFileSync } from "node:fs";
import { resolve } from "node:path";

import { FreeFooting } from "../../src/rendering3d/free-footing";
import { GlacierGround } from "../../src/rendering3d/glacier-ground";
import { SeracField } from "../../src/rendering3d/serac-field";
import { IcefallForTests } from "../../src/rendering3d/testing/icefall";

const OUT = resolve(process.cwd(), "godot/tests/Level/footing.json");

/** A number kept to twelve figures: enough to check to a billionth of it. */
function n(value: number): number {
  return Number.isFinite(value) ? Number(value.toPrecision(12)) : value;
}

/** A number on a 1/256 grid, which the JSON writes exactly, so both games start from the same point. */
function exact(value: number): number {
  return Math.round(value * 256) / 256;
}

/** A seeded random number, 0 to 1 (mulberry32). */
function random(seed: number): () => number {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) >>> 0;
    let t = state;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const icefall = new IcefallForTests();
const { terrain } = icefall.physics;
const free = new FreeFooting(
  icefall.trail,
  GlacierGround.cut(icefall.shape),
  SeracField.stand(icefall.shape, IcefallForTests.SEED),
  icefall.pitch.pads,
);
const end = terrain.length;
const draw = random(338);
const between = (low: number, high: number): number => low + (high - low) * draw();

// Each sample: how far along the ground, how far to the right of the trail's middle, the way across;
// where they stand, how far a walk across goes in 4 m and in 12 m, and whether a step along each way is clear.
const samples: unknown[] = [];
for (let sample = 0; sample < 1500; sample += 1) {
  const along = exact(between(0, end));
  const side = exact(
    sample < 500 ? between(-2, 2) : sample < 1200 ? between(-8, 8) : between(-60, 60),
  );
  const way = draw() < 0.5 ? 1 : -1;
  const point = terrain.point(along);
  const spot = free.spot(point, side);
  samples.push([
    along,
    side,
    way,
    [n(spot.x), n(spot.y), n(spot.z)],
    n(free.reach(point, side, way, 4)),
    n(free.reach(point, side, way, 12)),
    free.clearAlong(point, terrain.point(along + 0.6), side),
    free.clearAlong(point, terrain.point(along - 0.6), side),
  ]);
}

writeFileSync(
  OUT,
  `{\n"samples": [\n${samples.map((row) => JSON.stringify(row)).join(",\n")}\n]\n}\n`,
);
console.log(`Wrote ${OUT}: ${samples.length} samples over ${end.toFixed(1)} m`);
