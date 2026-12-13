/**
 * Records what today's 3D game makes of the Icefall's place, for the Godot port to be checked against
 * (#452): the noise the ground is shaped by and the valley's plan, sampled at points spread over the
 * glacier and the walls round it; the glacier's shape on the route's line (its rows, the ground across
 * and off the trail, its crevasses and slabs), the camps' tents and their pads, the sheets the ground's
 * meshes are cut from with their normals and their share of the sky, the ground as drawn, and the
 * towers and their shapes. The C# tests (`godot/tests/Level`) read `godot/tests/Level/level.json` and
 * compare.
 *
 * From the repository's root:
 *   npx esbuild godot/tools/level-fixtures.ts --bundle --platform=node --format=esm \
 *     --outfile=/tmp/level-fixtures.mjs && node /tmp/level-fixtures.mjs
 */
import { writeFileSync } from "node:fs";
import { resolve } from "node:path";

import { Matrix4, Quaternion, Vector3, Euler } from "three";
import type { BufferGeometry } from "three";

import { FieldNoise } from "../../src/rendering3d/field-noise";
import { GlacierGround } from "../../src/rendering3d/glacier-ground";
import type { Row } from "../../src/rendering3d/glacier-shape";
import { SeracField } from "../../src/rendering3d/serac-field";
import { SkyShare } from "../../src/rendering3d/sky-share";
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
  ].map(([from, to, value]) => [
    from,
    to,
    value,
    n(FieldNoise.smooth(from ?? 0, to ?? 0, value ?? 0)),
  ]);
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
  fixtures.valley = {
    foot: valley.foot,
    lip: valley.lip,
    span: valley.span,
    seed: IcefallForTests.SEED,
    points,
  };
}

// The glacier's shape: the line's rows, its crevasses and blocks, its breaks, and the ground across the
// trail, off it and between.
{
  const { physics, trail } = icefall;
  const inside = shape as unknown as {
    features: readonly unknown[];
    breaks: readonly { at: number; gap: number; deep: number; open: number; long: number }[];
  };
  const row = (each: Row): unknown[] => [
    each.along,
    n(each.x),
    n(each.y),
    each.steep ? 1 : 0,
    n(each.wall),
    n(each.relief),
    each.feature,
  ];
  const sides = [-40, -19, -7.7, -2.2, -0.9, 0, 0.6, 1.4, 3.1, 12.3, 25, 40];
  const sampled = shape.rows.filter(
    (_, index) => index % 23 === 0 || shape.rows[index]?.wall === 1,
  );
  const across = sampled
    .filter((_, index) => index % 2 === 0)
    .map((each) => [
      shape.rows.indexOf(each),
      sides.map((side) => {
        const point = shape.across(each, side);
        return [n(point.x), n(point.y), n(point.z), n(point.depth), n(shape.kind(each, side))];
      }),
    ]);
  const draw = random(338);
  const between = (low: number, high: number): number => low + (high - low) * draw();
  const points: unknown[] = [];
  for (let sample = 0; sample < 1500; sample += 1) {
    const near = sample < 1000;
    const upValley = exact(between(-160, 440));
    const x = exact(trail.aside(upValley) + (near ? between(-45, 45) : between(-260, 260)));
    const z = -upValley;
    const floor = shape.floor(x, z);
    const slab = shape.slabAt(x, z);
    points.push([
      x,
      z,
      n(floor.y),
      n(floor.depth),
      n(shape.heightAt(x, z)),
      shape.crevassed(x, z, 0) ? 1 : 0,
      shape.crevassed(x, z, 3) ? 1 : 0,
      shape.crossed(x, z, 1) ? 1 : 0,
      shape.open(x, z, 2) ? 1 : 0,
      n(slab.below),
      n(slab.above),
      n(shape.rubble(upValley, x)),
      n(shape.bare(upValley, x)),
      n(shape.towers(upValley)),
      n(shape.surfaceAt(upValley)),
      n((shape as unknown as { baseAt(u: number): number }).baseAt(upValley)),
      n(shape.beyond(x, z)),
    ]);
  }
  fixtures.shape = {
    span: physics.terrain.points.at(-1)?.[0],
    length: physics.terrain.length,
    rows: shape.rows.length,
    sampled: sampled.map((each) => [shape.rows.indexOf(each), ...row(each)]),
    features: inside.features.length,
    breaks: inside.breaks.map(({ at, gap, deep, open, long }) => [
      n(at),
      n(gap),
      n(deep),
      n(open),
      n(long),
    ]),
    across,
    sides,
    points,
  };
}

// The camps' tents: their own, Base Camp's dome, the other expeditions', and the ground levelled for them.
{
  const { pitch } = icefall;
  const spot = (at: { x: number; y: number; z: number }): number[] => [n(at.x), n(at.y), n(at.z)];
  fixtures.pitch = {
    span: icefall.form.span,
    width: icefall.form.width,
    dome: icefall.sizes.dome.width,
    tents: pitch.tents.map((tent) => [
      tent.camp,
      tent.index,
      tent.door,
      spot(tent.trail),
      spot(tent.at),
      n(tent.heading),
      tent.rubble ? 1 : 0,
    ]),
    bigDome: pitch.dome === null ? null : [spot(pitch.dome.at), n(pitch.dome.heading)],
    far: pitch.far.map((tent) => [
      spot(tent.at),
      n(tent.heading),
      tent.colour,
      tent.lit ? 1 : 0,
      tent.big ? 1 : 0,
    ]),
    pads: pitch.pads.map((pad) => [
      n(pad.x),
      n(pad.z),
      n(pad.heading),
      n(pad.long),
      n(pad.wide),
      n(pad.y),
    ]),
  };
}

// The towers, and the sky they keep off the ground.
const seracs = SeracField.stand(shape, IcefallForTests.SEED);
const sky = new SkyShare(seracs);
{
  const matrix = new Matrix4();
  const turn = new Quaternion();
  const matrices = seracs.slice(0, 40).map((serac) => {
    turn.setFromEuler(new Euler(serac.lean * 0.6, serac.turn, serac.lean, "YXZ"));
    matrix.compose(
      new Vector3(serac.x, serac.y, serac.z),
      turn,
      new Vector3(serac.width, serac.height, serac.depth),
    );
    return [0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14].map((index) => n(matrix.elements[index] ?? 0));
  });
  const shapes = (cuts: readonly [number, number, number]): unknown[] =>
    (
      SeracField as unknown as {
        shapes(seed: number, cuts: readonly [number, number, number]): readonly BufferGeometry[];
      }
    )
      .shapes(IcefallForTests.SEED, cuts)
      .map((geometry) => {
        const position = geometry.getAttribute("position");
        const normal = geometry.getAttribute("normal");
        const open = geometry.getAttribute("aOpen");
        const index = geometry.index;
        const every: unknown[] = [];
        for (let at = 0; at < position.count; at += 5) {
          every.push([
            at,
            n(position.getX(at)),
            n(position.getY(at)),
            n(position.getZ(at)),
            n(normal.getX(at)),
            n(normal.getY(at)),
            n(normal.getZ(at)),
            n(open.getX(at)),
          ]);
        }
        const corners = index === null ? [] : Array.from(index.array);
        return {
          points: position.count,
          triangles: corners.length / 3,
          corners: corners.slice(0, 60),
          weighed: corners.reduce((sum, corner, at) => sum + corner * ((at % 13) + 1), 0),
          every,
        };
      });
  const draw = random(313);
  const between = (low: number, high: number): number => low + (high - low) * draw();
  const under: unknown[] = [];
  for (let sample = 0; sample < 400; sample += 1) {
    const upValley = exact(between(-140, 430));
    const x = exact(between(-120, 120));
    under.push([x, -upValley, n(sky.under(x, -upValley))]);
  }
  fixtures.seracs = {
    all: seracs.map((serac) => [
      n(serac.x),
      n(serac.y),
      n(serac.z),
      n(serac.width),
      n(serac.height),
      n(serac.depth),
      n(serac.turn),
      n(serac.lean),
      serac.shape,
      serac.near ? 1 : 0,
    ]),
    matrices,
    fine: shapes([6, 9, 6]),
    coarse: shapes([3, 4, 3]),
    under,
  };
}

// The sheets the ground's meshes are cut from: their points as the graphics card has them, the normals
// they're lit by and the sky each sees, every so many, and sums of all of them; and the ground as drawn.
{
  const drawn = GlacierGround.cut(shape);
  const normals = (
    GlacierGround as unknown as { normals(sheet: (typeof drawn.sheets)[number]): Float32Array }
  ).normals;
  const sum = (values: Float32Array): number => {
    let total = 0;
    for (const [at, value] of values.entries()) {
      total += value * ((at % 7) + 1);
    }
    return n(total);
  };
  fixtures.sheets = drawn.sheets.map((sheet) => {
    const lit = normals(sheet);
    const open = sky.over(sheet.positions, sheet.rows, sheet.columns);
    const every: unknown[] = [];
    const count = sheet.rows * sheet.columns;
    for (let at = 0; at < count; at += 97) {
      every.push([
        at,
        sheet.positions[3 * at],
        sheet.positions[3 * at + 1],
        sheet.positions[3 * at + 2],
        sheet.depths[at],
        sheet.kinds[at],
        sheet.stones[at],
        sheet.sides[at],
        sheet.sunk[at],
        lit[3 * at],
        lit[3 * at + 1],
        lit[3 * at + 2],
        open[at],
      ]);
    }
    return {
      rows: sheet.rows,
      columns: sheet.columns,
      sums: [
        sum(sheet.positions),
        sum(sheet.depths),
        sum(sheet.kinds),
        sum(sheet.stones),
        sum(sheet.sides),
        sum(sheet.sunk),
        sum(lit),
        sum(open),
      ],
      every,
    };
  });
  const draw = random(373);
  const between = (low: number, high: number): number => low + (high - low) * draw();
  const heights: unknown[] = [];
  for (let sample = 0; sample < 600; sample += 1) {
    const upValley = exact(between(-150, 430));
    const x = exact(
      icefall.trail.aside(upValley) + (sample < 400 ? between(-8, 8) : between(-240, 240)),
    );
    heights.push([x, -upValley, n(drawn.heightAt(x, -upValley))]);
  }
  fixtures.drawn = heights;
  fixtures.groundSides = GlacierGround.sides().map(n);
}

writeFileSync(
  OUT,
  `{\n${Object.entries(fixtures)
    .map(([key, value]) => `${JSON.stringify(key)}: ${JSON.stringify(value)}`)
    .join(",\n")}\n}\n`,
);
console.log(`Wrote ${OUT}`);
