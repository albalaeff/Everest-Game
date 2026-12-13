/**
 * Records what today's 3D game makes of the Icefall's place, for the Godot port to be checked against
 * (#452): the noise the ground is shaped by and the valley's plan, sampled at points spread over the
 * glacier and the walls round it. The C# tests (`godot/tests/Level`) read
 * `godot/tests/Level/level.json` and compare.
 *
 * From the repository's root:
 *   npx esbuild godot/tools/level-fixtures.ts --bundle --platform=node --format=esm \
 *     --outfile=/tmp/level-fixtures.mjs && node /tmp/level-fixtures.mjs
 */
import { writeFileSync } from "node:fs";
import { resolve } from "node:path";

import { FieldNoise } from "../../src/rendering3d/field-noise";
import { IcefallForTests } from "../../src/rendering3d/testing/icefall";
import type { Valley } from "../../src/rendering3d/valley";

const ROOT = resolve(process.cwd());
const OUT = resolve(ROOT, "godot/tests/Level/level.json");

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

const fixtures: Record<string, unknown> = {};

// The noise: corners of the grid, lumps, fractals, ridges and cells, by several seeds and layers.
{
  const draw = random(452);
  const between = (low: number, high: number): number => low + (high - low) * draw();
  const samples: unknown[] = [];
  for (const seed of [311, 388, 811, 411]) {
    const noise = new FieldNoise(seed);
    for (let sample = 0; sample < 120; sample += 1) {
      const x = exact(between(-600, 600));
      const z = exact(between(-600, 600));
      const layer = [0, 3, 13, 41, 61][sample % 5] ?? 0;
      const octaves = 1 + (sample % 4);
      const size = [2.4, 3.2, 8, 14][sample % 4] ?? 1;
      const whole = [Math.floor(x), Math.floor(z)] as const;
      const cell = noise.cell(x, z, size, layer);
      samples.push([
        seed,
        x,
        z,
        layer,
        octaves,
        size,
        n(noise.corner(whole[0], whole[1], layer)),
        n(noise.at(x / 7, z / 7, layer)),
        n(noise.fractal(x / 26, z / 26, octaves, layer)),
        n(noise.ridged(x / 9, z / 9, octaves, layer)),
        [n(cell.nearest), n(cell.next), n(cell.id), n(cell.towardX), n(cell.towardZ)],
      ]);
    }
  }
  fixtures.noise = samples;
  fixtures.smooth = [
    [0, 1, 0.3],
    [0.1, 0.02, 0.05],
    [5, 2, 7],
    [-8, 8, 3.25],
    [1.2, 5, 0.6],
  ].map(([from, to, value]) => [from, to, value, n(FieldNoise.smooth(from ?? 0, to ?? 0, value ?? 0))]);
}

const icefall = new IcefallForTests();
const shape = icefall.shape;

// The valley's plan: where its ice is and how high its sides stand, near the glacier and far out.
{
  const valley = shape.valley as unknown as Valley & { foot: number; lip: number; span: number };
  const draw = random(366);
  const between = (low: number, high: number): number => low + (high - low) * draw();
  const points: unknown[] = [];
  for (let sample = 0; sample < 1600; sample += 1) {
    const near = sample < 800;
    const x = exact(near ? between(-260, 260) : between(-3600, 3600));
    const upValley = exact(near ? between(-220, 480) : between(-3200, 4200));
    points.push([
      x,
      upValley,
      n(valley.axis(upValley)),
      n(valley.half(upValley)),
      n(valley.across(x, upValley)),
      n(valley.outside(x, upValley)),
      n(valley.sides(x, upValley)),
    ]);
  }
  fixtures.valley = { foot: valley.foot, lip: valley.lip, span: valley.span, seed: IcefallForTests.SEED, points };
}

writeFileSync(
  OUT,
  `{\n${Object.entries(fixtures)
    .map(([key, value]) => `${JSON.stringify(key)}: ${JSON.stringify(value)}`)
    .join(",\n")}\n}\n`,
);
console.log(`Wrote ${OUT}`);
