/**
 * Records what today's 3D game makes of its ropes, ladders and anchors, for the Godot port to be
 * checked against (#453): the ropes' length solver on chains of every kind, the ground the ropes
 * lie on along the real route, ropes laid, settled, held, tethered, weighed and blown in scenes of
 * their own, every fixed line of the Icefall laid and settled and then pulled about and blown on,
 * the strands drawn along them, the anchors and the ladders as the route has them, a broken
 * ladder's swing, and the hardware's meshes. The C# tests (`godot/tests/Ropes`, `godot/tests/Kit`)
 * read `ropes.json` and `kit.json` beside them and compare.
 *
 * From the repository's root:
 *   npx esbuild godot/tools/rope-fixtures.ts --bundle --platform=node --format=esm \
 *     --outfile=/tmp/rope-fixtures.mjs && node /tmp/rope-fixtures.mjs
 */
import { writeFileSync } from "node:fs";
import { resolve } from "node:path";

import { Matrix4, MeshBasicMaterial, Vector3 } from "three";
import type { BufferGeometry } from "three";

import { KnowledgeBase } from "../../src/content/knowledge-base";
import { KNOWLEDGE_FILES } from "../../src/content/knowledge-files";
import { Mountain } from "../../src/content/mountain";
import type { Pair, Point } from "../../src/physics";
import { BrokenLadder } from "../../src/rendering/broken-ladder";
import { FixedLines } from "../../src/rendering3d/fixed-lines";
import type { LinedSlope } from "../../src/rendering3d/fixed-lines";
import { RopeGround } from "../../src/rendering3d/rope-ground";
import type { LipTouch } from "../../src/rendering3d/rope-ground";
import { RopeHardware } from "../../src/rendering3d/rope-hardware";
import { RopeLength } from "../../src/rendering3d/rope-length";
import { RopeStrand } from "../../src/rendering3d/rope-strand";
import { RopeWorld } from "../../src/rendering3d/rope-world";
import { RouteKit } from "../../src/rendering3d/route-kit";
import type { KitLadders } from "../../src/rendering3d/route-kit";
import { SoftRope } from "../../src/rendering3d/soft-rope";
import type { RopeMake } from "../../src/rendering3d/soft-rope";
import { Trail } from "../../src/rendering3d/trail";
import type { Spot } from "../../src/rendering3d/trail";
import { Expedition } from "../../src/simulation";

const ROOT = resolve(process.cwd());
const ROPES = resolve(ROOT, "godot/tests/Ropes/ropes.json");
const KIT = resolve(ROOT, "godot/tests/Kit/kit.json");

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

/** A number kept to nine figures: a 32-bit float's every digit. */
function f(value: number): number {
  return Number.isFinite(value) ? Number(value.toPrecision(9)) : value;
}

function v(at: { x: number; y: number; z: number }): number[] {
  return [at.x, at.y, at.z];
}

function floats(values: ArrayLike<number>, count = values.length): number[] {
  return Array.from({ length: count }, (_, index) => f(values[index] ?? 0));
}

/** One file, a part a line, each as compact as JSON goes. */
function write(path: string, parts: Record<string, unknown>): void {
  writeFileSync(
    path,
    `{\n${Object.entries(parts)
      .map(([key, value]) => `${JSON.stringify(key)}: ${JSON.stringify(value)}`)
      .join(",\n")}\n}\n`,
  );
  console.log(`Wrote ${path}`);
}

// The Icefall as the game sets off on it: the physics' ground, ropes and ladders, and the trail.
const mountain = new Mountain(new KnowledgeBase(KNOWLEDGE_FILES));
const rules = mountain.rules();
Expedition.start(mountain.scenario(1, undefined, undefined, false), rules.all);
const physics = rules.physics;
const trail = new Trail(physics.terrain.points.at(-1)?.[0] ?? 0);
const material = new MeshBasicMaterial();

// ---------------------------------------------------------------------------------------------
// The length solver: chains of every kind brought to their pieces' lengths.
const draw = random(453);
const between = (low: number, high: number): number => low + (high - low) * draw();
const lengths: unknown[] = [];
for (let chain = 0; chain < 24; chain += 1) {
  const count = 2 + Math.floor(draw() * 18);
  const points = new Float64Array(count * 3);
  const giving = new Float64Array(count);
  const rest = new Float64Array(Math.max(count - 1, 0));
  let x = 0;
  for (let point = 0; point < count; point += 1) {
    x += between(0.1, 0.4);
    points[3 * point] = x;
    points[3 * point + 1] = between(-0.2, 0.2) + (chain % 3 === 0 ? 0.3 * Math.sin(point) : 0);
    points[3 * point + 2] = between(-0.2, 0.2);
    const kind = draw();
    giving[point] = kind < 0.15 ? 0 : kind < 0.3 ? 0.1 : kind < 0.45 ? between(0.2, 0.9) : 1;
  }
  if (chain % 4 === 1) {
    giving[0] = 0;
    giving[count - 1] = 0;
  }
  for (let piece = 0; piece < count - 1; piece += 1) {
    rest[piece] = between(0.15, 0.45) * (chain % 5 === 2 ? 0.3 : 1);
  }
  const solver = new RopeLength(count + 2);
  const bends: number[][] = [];
  if (chain % 3 === 2) {
    for (let piece = 0; piece < count - 1; piece += 3) {
      const a = 3 * piece;
      const bend = [
        piece,
        ((points[a] ?? 0) + (points[a + 3] ?? 0)) / 2,
        ((points[a + 1] ?? 0) + (points[a + 4] ?? 0)) / 2 + between(0.02, 0.15),
        ((points[a + 2] ?? 0) + (points[a + 5] ?? 0)) / 2,
      ];
      bends.push(bend);
      solver.bend(bend[0] ?? 0, bend[1] ?? 0, bend[2] ?? 0, bend[3] ?? 0);
    }
  }
  const before = Array.from(points);
  const passes = chain % 6 === 5 ? 5 : RopeLength.PASSES;
  const offBefore = solver.off(points, giving, rest, count);
  solver.solve(points, giving, rest, count, passes);
  lengths.push({
    count,
    points: before,
    giving: Array.from(giving),
    rest: Array.from(rest),
    bends,
    passes,
    offBefore,
    off: solver.off(points, giving, rest, count),
    out: Array.from(points),
  });
}

// ---------------------------------------------------------------------------------------------
// The ground the ropes lie on: the route's own line, its heights and ways out, and its lips.
const line: readonly Pair[] = physics.terrain.points;
const ground = new RopeGround(line);
const heightAt = (u: number): number => {
  if (u <= (line[0]?.[0] ?? 0)) {
    return line[0]?.[1] ?? 0;
  }
  for (let index = 1; index < line.length; index += 1) {
    const [au = 0, av = 0] = line[index - 1] ?? [];
    const [bu = 0, bv = 0] = line[index] ?? [];
    if (u <= bu) {
      return bu - au > 1e-9 ? av + ((bv - av) * (u - au)) / (bu - au) : bv;
    }
  }
  return line.at(-1)?.[1] ?? 0;
};
const out = new Vector3();
const above: number[][] = [];
const span = line.at(-1)?.[0] ?? 0;
for (let u = -2; u < span + 2; u += 1.13) {
  for (const off of [-0.3, -0.01, 0, 0.004, 0.02, 0.5, 3]) {
    const y = heightAt(u) + off;
    const height = ground.above(y, -u, out);
    above.push([y, -u, height, out.y, out.z]);
  }
}
const corners = (ground as unknown as { lipU: Float64Array; lipV: Float64Array }).lipU.length;
const lipU = (ground as unknown as { lipU: Float64Array }).lipU;
const lipV = (ground as unknown as { lipV: Float64Array }).lipV;
const touch: LipTouch = { lift: 0, share: 0, y: 0, z: 0, out: new Vector3() };
const lips: number[][] = [];
for (let corner = 0; corner < corners; corner += 1) {
  const cu = lipU[corner] ?? 0;
  const cv = lipV[corner] ?? 0;
  for (let piece = 0; piece < 4; piece += 1) {
    const reach = piece < 2 ? 0.3 : 1.2;
    const au = cu + between(-reach, 0);
    const av = cv + between(-reach * 0.5, reach);
    const bu = cu + between(0, reach);
    const bv = cv + between(-reach, reach * 0.5);
    const radius = piece % 2 === 0 ? 0.005 : 0.012;
    const hit = ground.lip(av, -au, bv, -bu, radius, touch);
    lips.push([
      av,
      -au,
      bv,
      -bu,
      radius,
      hit ? 1 : 0,
      touch.lift,
      touch.share,
      touch.y,
      touch.z,
      touch.out.y,
      touch.out.z,
    ]);
  }
}

// ---------------------------------------------------------------------------------------------
// Ropes in scenes of their own: each a rope made as `make` says, on its ground, and what was
// done to it frame by frame, and how it lay after.
interface Op {
  readonly op: "rest" | "frame";
  readonly seconds: number;
  readonly each?: number;
  readonly kept?: number;
  readonly steps?: number;
  readonly wind?: readonly number[];
  readonly time?: number;
  readonly ends?: readonly (readonly number[] | null)[];
  readonly holds?: readonly { param: number; at: readonly number[]; owner: number }[];
  readonly tethers?: readonly {
    param: number;
    from: readonly number[];
    reach: number;
    kilos: number;
    owner: number;
  }[];
  readonly weighs?: readonly { param: number; kilos: number }[];
  readonly wake?: boolean;
  readonly live?: boolean;
  readonly record?: boolean;
}

interface Scene {
  readonly name: string;
  readonly ground: readonly Pair[] | null;
  readonly make: RopeMake;
  readonly ops: Op[];
  readonly params: readonly number[];
  readonly targets: readonly number[][];
}

const flatGround: Pair[] = [
  [-20, 0],
  [40, 0],
];
const slopeGround: Pair[] = [
  [-5, 0],
  [2, 0],
  [6, 1.5],
  [12, 1.5],
  [12.4, -6],
  [13.4, -6],
  [13.6, 1.4],
  [20, 1.4],
];
const faceGround: Pair[] = [
  [-5, 0],
  [4, 0],
  [4.01, 3],
  [14, 3],
];
const make = (over: Partial<RopeMake> & Pick<RopeMake, "laid" | "length">): RopeMake => ({
  spacing: 0.24,
  kilos: 0.065,
  radius: 0.005,
  bend: 0,
  damping: 1,
  held: [true, true],
  touches: true,
  ...over,
});
const spot = (x: number, y: number, z: number): Spot => ({ x, y, z });
const calm = [0, 0, 0];
const scenes: Scene[] = [];

// Hanging between two anchors in the air, then blown on, then still till it dozes.
{
  const ops: Op[] = [{ op: "rest", seconds: 2.5, each: 1 / 120, kept: 0.88, record: true }];
  for (let frame = 0; frame < 150; frame += 1) {
    const blowing = frame < 90;
    ops.push({
      op: "frame",
      seconds: 1 / 60,
      steps: 4,
      wind: blowing ? [0.2 * 0.6, 0, -0.1] : calm,
      time: frame / 60,
      record: frame % 15 === 14,
    });
  }
  scenes.push({
    name: "hang",
    ground: null,
    make: make({ laid: [spot(0, 2, 0), spot(3, 2, 0)], length: 4, touches: false }),
    ops,
    params: [0, 0.5, 1.37, 2, 3.99, 4],
    targets: [
      [1.5, 1, 0],
      [0, 2, 0],
      [3, 0, 1],
    ],
  });
}

// Over a slope, a lip and a crevasse, held by a hand that pulls it about, and let go.
{
  const laid = [
    spot(0.55, 0.006, 0),
    spot(0.55, 0.006, -2),
    spot(0.55, 1.506, -6),
    spot(0.55, 1.506, -12.2),
    spot(0.55, 1.406, -13.8),
    spot(0.55, 1.406, -18),
  ];
  const ops: Op[] = [{ op: "rest", seconds: 2.5, each: 1 / 120, kept: 0.88, record: true }];
  for (let frame = 0; frame < 80; frame += 1) {
    const t = frame / 40;
    const holding = frame < 40;
    ops.push({
      op: "frame",
      seconds: 1 / 60 + 0.003 * Math.sin(frame),
      steps: 4,
      wind: [0.05, 0, -0.1],
      time: 3 + frame / 60,
      holds: holding
        ? [
            {
              param: 9,
              at: [0.55 + 0.6 * Math.sin(3 * t), 1.7 + 0.5 * t, -8.5 + 0.4 * Math.sin(5 * t)],
              owner: 0,
            },
          ]
        : [],
      record: frame % 10 === 9,
    });
  }
  scenes.push({
    name: "slope",
    ground: slopeGround,
    make: make({ laid, length: 19.5 }),
    ops,
    params: [0, 3, 9, 12.7, 15, 19.5],
    targets: [
      [0.55, 1.5, -8],
      [0.55, -3, -13],
    ],
  });
}

// Down a face from its anchor above, its slack at the foot; a device tethered on it from a
// harness that climbs, then a hand; and a gust.
{
  const laid = [
    spot(0.55, 0.01, -1),
    spot(0.55, 0.01, -3.99),
    spot(0.55, 3.01, -4.02),
    spot(0.55, 3.01, -7),
  ];
  const ops: Op[] = [{ op: "rest", seconds: 2.5, each: 1 / 120, kept: 0.88, record: true }];
  for (let frame = 0; frame < 120; frame += 1) {
    const climbed = Math.min(frame / 100, 1);
    const harness = [0.2, 0.9 + 2.4 * climbed, -3.4 - 0.3 * climbed];
    ops.push({
      op: "frame",
      seconds: 1 / 60,
      steps: frame % 7 === 0 ? 8 : 4,
      wind: frame > 80 ? [0.3, 0, -0.5] : calm,
      time: 5 + frame / 60,
      tethers: [{ param: 3.2 + 2.6 * climbed, from: harness, reach: 0.6, kilos: 0.27, owner: 0 }],
      holds: frame > 60 ? [{ param: 7, at: [0.4, 3.3, -4.6], owner: 0 }] : [],
      weighs: [{ param: 1.5, kilos: 0.08 }],
      record: frame % 12 === 11,
    });
  }
  scenes.push({
    name: "face",
    ground: faceGround,
    make: make({ laid, length: 9.8 }),
    ops,
    params: [0.5, 3.2, 5.8, 7, 9.5],
    targets: [
      [0.2, 3, -3.5],
      [0.55, 3.2, -6],
    ],
  });
}

// Two climbers on one line on the flat: each a device on a cowstail, passing each other along
// it; one's hand on it beside their own device; a weight hung on it.
{
  const ops: Op[] = [{ op: "rest", seconds: 1.5, each: 1 / 120, kept: 0.88, record: true }];
  for (let frame = 0; frame < 120; frame += 1) {
    const t = frame / 119;
    const first = 2 + 5 * t;
    const second = 7 - 5 * t;
    ops.push({
      op: "frame",
      seconds: 1 / 60,
      steps: 4,
      wind: [0.02, 0, 0.01],
      time: frame / 60,
      tethers: [
        { param: first, from: [0.1, 0.9, -first], reach: 0.7, kilos: 0.27, owner: 0 },
        { param: second, from: [0.2, 0.95, -second], reach: 0.5, kilos: 0.08, owner: 1 },
      ],
      holds:
        frame > 30 && frame < 90
          ? [{ param: first + 0.004, at: [0.4, 1.1, -first], owner: 0 }]
          : [],
      weighs: [{ param: 4.5, kilos: 0.2 }],
      record: frame % 12 === 11,
    });
  }
  scenes.push({
    name: "climbers",
    ground: flatGround,
    make: make({ laid: [spot(0.55, 0.006, 0), spot(0.55, 0.006, -9)], length: 9.3 }),
    ops,
    params: [1, 2, 4.5, 7, 9.2],
    targets: [
      [0.1, 0.9, -4],
      [0.55, 0, -8],
    ],
  });
}

// A cowstail: both ends held where its harness and its device go, a stiff rope, swung round,
// then its climber put somewhere else, metres off, and laid afresh.
{
  const ops: Op[] = [];
  for (let frame = 0; frame < 90; frame += 1) {
    const turn = frame * 0.09;
    const moved = frame >= 60 ? 2.5 : 0;
    ops.push({
      op: "frame",
      seconds: 1 / 60,
      steps: 4,
      wind: [0.1, 0, 0],
      time: frame / 60,
      ends: [
        [0.1 + moved, 0.95, -1],
        [
          0.1 + moved + 0.5 * Math.cos(turn),
          0.95 + 0.3 * Math.sin(turn),
          -1 - 0.4 * Math.sin(turn),
        ],
      ],
      record: frame % 10 === 9 || frame === 60,
    });
  }
  scenes.push({
    name: "cowstail",
    ground: flatGround,
    make: make({
      laid: [spot(0.1, 0.95, -1), spot(0.6, 0.95, -1)],
      length: 0.75,
      spacing: 0.1,
      kilos: 0.05,
      radius: 0.0055,
      bend: 15,
      damping: 4,
    }),
    ops,
    params: [0, 0.3, 0.75],
    targets: [[0.3, 0.6, -1]],
  });
}

// Held at one end only, falling from where it was laid onto the snow; and the other way round,
// put somewhere else; and switched off, then on.
for (const held of [
  [true, false],
  [false, true],
] as const) {
  const ops: Op[] = [];
  for (let frame = 0; frame < 70; frame += 1) {
    ops.push({
      op: "frame",
      seconds: 1 / 60,
      steps: 2,
      wind: calm,
      time: frame / 60,
      ends:
        frame === 40
          ? [
              [3, 2.5, -2],
              [3, 2.5, -2],
            ]
          : undefined,
      live: frame >= 50 && frame < 55 ? false : undefined,
      record: frame % 10 === 9 || frame === 40,
    });
  }
  scenes.push({
    name: held[0] ? "dangle-first" : "dangle-last",
    ground: flatGround,
    make: make({ laid: [spot(0, 2, 0), spot(0, 2, -2.5)], length: 2.5, held: [...held] }),
    ops,
    params: [0, 1, 2.5],
    targets: [[0, 0, -1]],
  });
}

const sceneResults: unknown[] = [];
for (const scene of scenes) {
  const rope = new SoftRope(scene.make);
  const under = scene.ground === null ? null : new RopeGround(scene.ground);
  const records: unknown[] = [];
  const into = new Vector3();
  const bends: Vector3[] = [];
  const recordNow = (index: number, held: number[][]): void => {
    const pieces: unknown[] = [];
    for (let piece = 0; piece < rope.count - 1; piece += 1) {
      const made = rope.bentAt(piece, bends);
      if (made > 0) {
        pieces.push([piece, ...bends.slice(0, made).flatMap((bend) => v(bend))]);
      }
    }
    records.push({
      op: index,
      points: floats(rope.points),
      asleep: rope.asleep,
      mends: rope.mends,
      held,
      point: scene.params.map((param) => v(rope.point(param, into))),
      ahead: scene.params.map((param) => v(rope.ahead(param, into))),
      nearest: scene.targets.map((target) => [
        rope.nearest({ x: target[0] ?? 0, y: target[1] ?? 0, z: target[2] ?? 0 }),
        rope.nearest(
          { x: target[0] ?? 0, y: target[1] ?? 0, z: target[2] ?? 0 },
          1,
          rope.length - 1,
        ),
      ]),
      bent: pieces,
    });
  };
  for (const [index, op] of scene.ops.entries()) {
    const held: number[][] = [];
    if (op.op === "rest") {
      rope.rest(op.seconds, op.each ?? 1 / 120, op.kept ?? 0.88, under);
    } else {
      if (op.live !== undefined) {
        rope.live = op.live;
      }
      op.ends?.forEach((end, which) => {
        if (end !== null) {
          rope.end(which as 0 | 1, { x: end[0] ?? 0, y: end[1] ?? 0, z: end[2] ?? 0 });
        }
      });
      for (const hold of op.holds ?? []) {
        const at = rope.hold(
          hold.param,
          { x: hold.at[0] ?? 0, y: hold.at[1] ?? 0, z: hold.at[2] ?? 0 },
          new Vector3(),
          hold.owner,
        );
        held.push(v(at));
      }
      for (const tether of op.tethers ?? []) {
        rope.tether(
          tether.param,
          { x: tether.from[0] ?? 0, y: tether.from[1] ?? 0, z: tether.from[2] ?? 0 },
          tether.reach,
          tether.kilos,
          tether.owner,
        );
      }
      for (const weigh of op.weighs ?? []) {
        rope.weigh(weigh.param, weigh.kilos);
      }
      if (op.wake === true) {
        rope.wake();
      }
      const wind = op.wind ?? calm;
      rope.frame(
        op.seconds,
        op.steps ?? 4,
        new Vector3(wind[0] ?? 0, wind[1] ?? 0, wind[2] ?? 0),
        op.time ?? 0,
        under,
      );
    }
    if (op.record === true) {
      recordNow(index, held);
    }
  }
  sceneResults.push({
    name: scene.name,
    ground: scene.ground,
    make: { ...scene.make, laid: scene.make.laid.map(v) },
    count: rope.count,
    spacing: rope.spacing,
    ops: scene.ops,
    params: scene.params,
    targets: scene.targets,
    records,
  });
}

// ---------------------------------------------------------------------------------------------
// Strands: the tube's rings along a line, and the smooth and thinned lines through a rope.
const strandLine = Array.from({ length: 23 }, (_, index) => ({
  x: Math.sin(index * 0.4) * 0.6,
  y: 0.2 * index - (index > 12 ? 0.35 * (index - 12) : 0),
  z: -0.3 * index + (index === 7 || index === 8 ? 0 : 0.05 * Math.cos(index)),
}));
strandLine[16] = { ...(strandLine[15] ?? { x: 0, y: 0, z: 0 }) };
const strand = new RopeStrand(30, 0.0045, 0xff6f3c, material);
strand.along(strandLine, strandLine.length, 1.25);
const strandAttributes = (name: string): number[] =>
  floats(
    strand.mesh.geometry.getAttribute(name).array,
    strandLine.length * (RopeStrand.SIDES + 1) * strand.mesh.geometry.getAttribute(name).itemSize,
  );
const strandShape = {
  points: strandLine.map(v),
  start: 1.25,
  capacity: 30,
  position: strandAttributes("position"),
  across: strandAttributes("aAcross"),
  ahead: strandAttributes("aAhead"),
  along: strandAttributes("aAlong"),
  round: floats(strand.mesh.geometry.getAttribute("aRound").array),
  colour: floats(strand.mesh.geometry.getAttribute("aColor").array, 3),
  index: Array.from(strand.mesh.geometry.getIndex()?.array ?? []),
  drawn: strand.mesh.geometry.drawRange.count,
  triangles: strand.triangles,
};

// ---------------------------------------------------------------------------------------------
// The fixed lines: the tests' own two slopes, and every line of the Icefall, laid and settled,
// then pulled about by a hand and blown on.

/** A ropes' world that records each rope's line as laid and its points before it settled. */
class Recording extends RopeWorld {
  readonly laid: Spot[][] = [];
  readonly before: number[][] = [];
  readonly made: SoftRope[] = [];

  override rope(made: RopeMake, tied = false): SoftRope {
    const rope = super.rope(made, tied);
    this.laid.push(made.laid.map((point) => ({ x: point.x, y: point.y, z: point.z })));
    this.made.push(rope);
    return rope;
  }

  override rest(seconds: number): void {
    for (const rope of this.made) {
      this.before.push(floats(rope.points));
    }
    super.rest(seconds);
  }
}

function faceSlope(slack: number): LinedSlope {
  const points: Pair[] = faceGround;
  const chain: Point[] = [
    { x: 1, y: 0 },
    { x: 2.5, y: 0 },
    { x: 4, y: 0 },
    { x: 4, y: 1.5 },
    { x: 4, y: 3 },
    { x: 5.5, y: 3 },
    { x: 7, y: 3 },
  ];
  return {
    ropes: ["face"],
    rope: () => chain,
    ropeLength: () => 9 + slack,
    ice: [],
    terrain: {
      points,
      nearest: (point: Point) => ({
        along: point.x < 4 ? point.x : 4 + Math.min(point.y, 3) + (point.x - 4),
      }),
      point: (along: number): Point =>
        along < 4
          ? { x: along, y: 0 }
          : along < 7
            ? { x: 4, y: along - 4 }
            : { x: along - 3, y: 3 },
    },
  };
}

function flatSlope(slack: number): LinedSlope {
  const chain: Point[] = Array.from({ length: 11 }, (_, index) => ({ x: 2 + index, y: 0 }));
  return {
    ropes: ["flat"],
    rope: () => chain,
    ropeLength: () => 10 + slack,
    ice: [],
    terrain: {
      points: [
        [-5, 0],
        [30, 0],
      ],
      nearest: (point: Point) => ({ along: point.x }),
      point: (along: number): Point => ({ x: along, y: 0 }),
    },
  };
}

interface LineInside {
  readonly along: Float64Array;
}

/** Each line as laid and settled; past the first `whole`, its laid line only by its sums, to keep
 * the file small. */
function linesOf(
  world: Recording,
  fixed: FixedLines,
  slope: LinedSlope,
  whole = Infinity,
): unknown[] {
  const inside = (fixed as unknown as { lines: Map<string, LineInside> }).lines;
  return slope.ropes.map((id, line) => {
    const rope = fixed.rope(id);
    const index = rope === null ? -1 : world.made.indexOf(rope);
    if (rope === null || index < 0) {
      return { id, missing: true };
    }
    const from = fixed.anchor(id, 0);
    const to = fixed.anchor(id, 1);
    return {
      id,
      count: rope.count,
      length: rope.length,
      spacing: rope.spacing,
      ...(line < whole
        ? { laid: (world.laid[index] ?? []).map(v) }
        : {
            laidSums: (world.laid[index] ?? []).reduce(
              (sum, at) => [sum[0] + 1, sum[1] + at.x, sum[2] + at.y, sum[3] + at.z],
              [0, 0, 0, 0],
            ),
          }),
      before: world.before[index],
      settled: floats(rope.points),
      along: Array.from(inside.get(id)?.along ?? []),
      from: from === null ? null : v(from),
      to: to === null ? null : v(to),
      upper: fixed.upper(id),
    };
  });
}

const smallSlopes: unknown[] = [];
for (const [name, slope] of [
  ["flat", flatSlope(0.8)],
  ["face", faceSlope(0.9)],
] as const) {
  const world = new Recording();
  const fixed = new FixedLines(slope, new Trail(40), world, material, material);
  const id = slope.ropes[0] ?? "";
  const rope = fixed.rope(id);
  const queries: unknown[] = [];
  for (const x of [0.5, 1, 2.5, 3.9, 4, 4.5, 6, 7.5]) {
    for (const y of [0, 1.5, 3]) {
      const point = { x, y };
      const along = fixed.along(id, point, null);
      queries.push({
        point: [x, y],
        along,
        near: fixed.along(id, { x: x + 0.1, y }, along),
        param: fixed.param(id, point),
        reference: v(fixed.reference(id, fixed.param(id, point), new Vector3())),
      });
    }
  }
  const drawn: unknown[] = [];
  for (const eye of [
    [0, 1.6, 0],
    [0, 1.6, 60],
    [0, 1.6, 100],
    [0, 1.6, 300],
  ]) {
    fixed.draw(new Vector3(eye[0], eye[1], eye[2]));
    drawn.push({ eye, triangles: fixed.triangles });
  }
  smallSlopes.push({
    name,
    ground: slope.terrain.points,
    chain: slope.rope(id).map((point) => [point.x, point.y]),
    ropeLength: slope.ropeLength(id),
    lines: linesOf(world, fixed, slope),
    queries,
    drawn,
    rope: rope === null ? null : rope.count,
  });
}

// The Icefall.
const icefallWorld = new Recording();
const icefallLines = new FixedLines(physics, trail, icefallWorld, material, material);
const icefall = {
  span: trail.span,
  ground: line,
  ropes: physics.ropes.map((id) => ({
    id,
    chain: physics.rope(id).map((point) => [point.x, point.y]),
    length: physics.ropeLength(id),
  })),
  ice: physics.ice,
  lines: linesOf(icefallWorld, icefallLines, physics, 3),
};

// Where devices ride the Icefall's lines, how far along the picture's rope a point of the
// physics' chain is, and back.
const icefallQueries: unknown[] = [];
for (const id of physics.ropes) {
  const chain = physics.rope(id);
  for (let index = 0; index < chain.length; index += Math.max(Math.floor(chain.length / 5), 1)) {
    const point = chain[index] ?? { x: 0, y: 0 };
    const along = icefallLines.along(id, point, null);
    const param = icefallLines.param(id, point);
    icefallQueries.push({
      id,
      point: [point.x, point.y],
      along,
      near: icefallLines.along(id, { x: point.x + 0.05, y: point.y + 0.02 }, along),
      param,
      reference: v(icefallLines.reference(id, param, new Vector3())),
    });
  }
}

// Then a climb's worth of frames on them: the lines near a player live, a hand pulling each of a
// few lines about and letting go, the wind gusting; the strands drawn as finely as they're near.
const WIND = new Vector3(0.45, 0, -0.9);
const pulled = physics.ropes.slice(0, 6);
const frames: unknown[] = [];
const player = new Vector3();
let frameCount = 0;
const smoothed: Vector3[] = [];
for (const id of pulled) {
  const rope = icefallLines.rope(id);
  const anchor = icefallLines.anchor(id, 0);
  if (rope === null || anchor === null) {
    continue;
  }
  player.copy(anchor);
  const param = rope.length * 0.4;
  const start = rope.point(param, new Vector3());
  for (let frame = 0; frame < 75; frame += 1) {
    const t = frame / 40;
    const seconds = 1 / 60 + 0.004 * Math.sin(frameCount * 0.7);
    const gust = 0.35 + 0.3 * Math.sin(frameCount * 0.05);
    icefallLines.live(player);
    if (frame < 40) {
      const wanted = new Vector3(0.6 * Math.sin(3 * t), 0.5 * t, 0.4 * Math.sin(5 * t)).add(start);
      rope.hold(param, wanted, new Vector3());
    }
    icefallWorld.step(seconds, WIND, gust);
    frameCount += 1;
  }
  icefallLines.draw(player);
  const count = RopeStrand.smoothed(rope.points, rope.count, 3, smoothed, rope.bentAt);
  frames.push({
    id,
    player: v(player),
    live: physics.ropes.filter((other) => icefallLines.rope(other)?.live === true),
    asleep: physics.ropes.filter((other) => icefallLines.rope(other)?.asleep === true),
    points: floats(rope.points),
    mends: rope.mends,
    smoothed: smoothed.slice(0, count).flatMap((point) => floats([point.x, point.y, point.z])),
    thinned: (() => {
      const into: Vector3[] = [];
      const made = RopeStrand.thinned(rope.points, rope.count, 2, into);
      return into.slice(0, made).flatMap((point) => floats([point.x, point.y, point.z]));
    })(),
    triangles: icefallLines.triangles,
  });
}
// Far from every line: they lie as they were, drawn coarsely or not at all.
icefallLines.live(new Vector3(500, 0, 500));
icefallWorld.step(1 / 60, WIND, 0.2);
icefallLines.draw(new Vector3(0, 6000, 0));
const farTriangles = icefallLines.triangles;

write(ROPES, {
  about: "Made by godot/tools/rope-fixtures.ts from today's 3D game (#453).",
  lengths,
  ground: { line, above, lips },
  scenes: sceneResults,
  strand: strandShape,
  slopes: smallSlopes,
  icefall,
  icefallQueries,
  frames,
  farTriangles,
});

// ---------------------------------------------------------------------------------------------
// The kit: the anchors and their knots, the ladders, a broken ladder's swing, the hardware.

function geometry(made: BufferGeometry): Record<string, unknown> {
  const parts: Record<string, unknown> = {};
  for (const [name, attribute] of Object.entries(made.attributes)) {
    parts[name] = floats(attribute.array, attribute.count * attribute.itemSize);
  }
  parts["index"] = made.getIndex() === null ? null : Array.from(made.getIndex()?.array ?? []);
  return parts;
}

function sums(made: BufferGeometry): Record<string, unknown> {
  const parts: Record<string, unknown> = {
    points: made.getAttribute("position").count,
    indices: made.getIndex()?.count ?? 0,
  };
  for (const [name, attribute] of Object.entries(made.attributes)) {
    const total = new Array<number>(attribute.itemSize).fill(0);
    for (let index = 0; index < attribute.count; index += 1) {
      for (let item = 0; item < attribute.itemSize; item += 1) {
        total[item] = (total[item] ?? 0) + attribute.getComponent(index, item);
      }
    }
    parts[name] = total;
  }
  const index = made.getIndex();
  let indexSum = 0;
  for (let at = 0; index !== null && at < index.count; at += 1) {
    indexSum += index.getX(at) * ((at % 7) + 1);
  }
  parts["indexSum"] = indexSum;
  return parts;
}

/** A big geometry by its sums, and every `every`th point whole. */
function sampled(made: BufferGeometry, every: number): Record<string, unknown> {
  const sample: Record<string, number[]> = {};
  for (const [name, attribute] of Object.entries(made.attributes)) {
    const values: number[] = [];
    for (let index = 0; index < attribute.count; index += every) {
      for (let item = 0; item < attribute.itemSize; item += 1) {
        values.push(f(attribute.getComponent(index, item)));
      }
    }
    sample[name] = values;
  }
  return { ...sums(made), sample: { every, ...sample } };
}

interface AnchorsInside {
  readonly knots: Map<string, Vector3>;
  readonly stretches: {
    hardware: { geometry: BufferGeometry };
    knots: { geometry: BufferGeometry } | null;
    centre: Vector3;
    radius: number;
  }[];
}

const anchors = (icefallLines as unknown as { anchors: AnchorsInside }).anchors;
const anchorsShown: unknown[] = [];
for (const eye of [
  [0.5, 1.6, -30],
  [2, 3, -120],
  [0, 1.6, -260],
]) {
  anchors.show(new Vector3(eye[0], eye[1], eye[2]));
  anchorsShown.push({ eye, triangles: anchors.triangles });
}
const anchorsRecord = {
  knots: [...anchors.knots.entries()].map(([key, at]) => [key, ...v(at)]),
  stretches: anchors.stretches.map((stretch, index) => ({
    centre: v(stretch.centre),
    radius: stretch.radius,
    hardware:
      index === 1
        ? geometry(stretch.hardware.geometry)
        : index === 0
          ? sampled(stretch.hardware.geometry, 9)
          : sums(stretch.hardware.geometry),
    knots:
      stretch.knots === null
        ? null
        : index === 1
          ? geometry(stretch.knots.geometry)
          : index === 0
            ? sampled(stretch.knots.geometry, 9)
            : sums(stretch.knots.geometry),
  })),
  shown: anchorsShown,
};

interface LadderInside {
  readonly id: string;
  readonly mesh: { geometry: BufferGeometry; matrix: Matrix4 };
  readonly laid: Matrix4;
  readonly ends: readonly [Vector3, Vector3];
  readonly right: Vector3;
  readonly length: number;
  readonly bars: readonly { from: Vector3; to: Vector3; radius: number }[];
  readonly middle: Vector3;
  since: number;
  raised: number;
}

const kit = new RouteKit(physics, trail, material, icefallLines);
const laidOut = (kit as unknown as { laidOut: LadderInside[] }).laidOut;
const ladders = laidOut.map((ladder, index) => {
  const [from, to] = physics.ladder(ladder.id);
  const a = from ?? { x: 0, y: 0 };
  const b = to ?? a;
  const ats = [0, 0.13, 0.5, 0.87, 1, 1.2].map((share) => ({
    x: a.x + (b.x - a.x) * share,
    y: a.y + (b.y - a.y) * share + 0.01,
  }));
  return {
    id: ladder.id,
    from: [a.x, a.y],
    to: [b.x, b.y],
    laid: Array.from(ladder.laid.elements),
    ends: ladder.ends.map(v),
    right: v(ladder.right),
    length: ladder.length,
    bars: ladder.bars.map((bar) => [...v(bar.from), ...v(bar.to), bar.radius]),
    middle: v(ladder.middle),
    since: ladder.since,
    raised: ladder.raised,
    geometry: index === 0 ? geometry(ladder.mesh.geometry) : sums(ladder.mesh.geometry),
    rungs: ats.map((at) => {
      const rungs = kit.rungs(a, b, at);
      return [at.x, at.y, rungs.lowest, rungs.highest, rungs.up];
    }),
    onLadder: [0, 0.4, 1.7, 3].map((up) => [up, ...v(kit.onLadder(a, b, up, new Vector3()))]),
  };
});
const nearBars = [
  v(laidOut[0]?.middle ?? new Vector3()),
  v((laidOut[5]?.middle ?? new Vector3()).clone().add(new Vector3(0.4, 1.1, -0.3))),
  v((laidOut[9]?.middle ?? new Vector3()).clone().add(new Vector3(0, 4, 0))),
  [5, 20, -150],
].map((near) => {
  const into: { from: Vector3; to: Vector3; radius: number }[] = [];
  kit.bars(new Vector3(near[0], near[1], near[2]), 1.5, into);
  return { near, bars: into.length };
});

// A ladder broken: the physics says so, its torn end, its hauling back; the picture swings it.
const brokenId = physics.ladders[1] ?? physics.ladders[0] ?? "";
const breaks: { condition: string; torn: "start" | "end" | null; raised: number }[] = [];
const staged: KitLadders = {
  ladders: physics.ladders,
  ladder: (id) => physics.ladder(id),
  ladderCondition: (id) =>
    id === brokenId
      ? ((breaks.at(-1)?.condition ?? "whole") as ReturnType<KitLadders["ladderCondition"]>)
      : physics.ladderCondition(id),
  ladderTorn: (id) => (id === brokenId ? (breaks.at(-1)?.torn ?? null) : physics.ladderTorn(id)),
  ladderRaised: (id) => (id === brokenId ? (breaks.at(-1)?.raised ?? 0) : physics.ladderRaised(id)),
};
const swingKit = new RouteKit(staged, trail, material, icefallLines);
const swinging = (swingKit as unknown as { laidOut: LadderInside[] }).laidOut.find(
  (ladder) => ladder.id === brokenId,
);
const swing: unknown[] = [];
for (let frame = 0; frame < 300; frame += 1) {
  const condition = frame < 10 ? "whole" : frame < 20 ? "creaking" : "broken";
  const torn = frame < 20 ? null : frame < 200 ? "end" : "start";
  const raised = frame < 120 ? 0 : Math.min((frame - 120) / 100, 1);
  breaks.push({ condition, torn: torn as "start" | "end" | null, raised });
  const seconds = 1 / 60 + 0.002 * Math.sin(frame);
  const changed = swingKit.update(new Vector3(0, 0, 500), seconds);
  if (frame % 10 === 0 || changed) {
    swing.push({
      frame,
      seconds,
      condition,
      torn,
      raised,
      changed,
      matrix: Array.from(swinging?.mesh.matrix.elements ?? []),
      since: swinging?.since ?? 0,
      shownRaised: swinging?.raised ?? 0,
    });
  }
}

const broken = new BrokenLadder(4.3);
const hanging: number[][] = [];
for (const since of [0, 0.2, 0.55, 0.7, 0.9, 1.5, 3, 8]) {
  for (const raised of [0, 0.3, 1]) {
    for (const elapsed of [0, 1.1, 7.3]) {
      const { round, sway } = broken.hanging(since, raised, elapsed);
      hanging.push([since, raised, elapsed, round, sway]);
    }
  }
}

// The hardware, each piece as made in its own frame.
const parts = RopeHardware.carabinerParts();
const hardware = {
  jumar: sampled(RopeHardware.jumar().build(), 7),
  carabiner: geometry(RopeHardware.carabiner().build()),
  coarse: geometry(RopeHardware.carabiner(false).build()),
  hanging: geometry(RopeHardware.carabiner(true, 0.6, 0xb9c2cf, 0x9aa3ae).build()),
  body: geometry(parts.body.build()),
  gate: geometry(parts.gate.build()),
  eight: sampled(RopeHardware.figureEight().build(), 5),
  picket: geometry(RopeHardware.picket().build()),
  screw: geometry(RopeHardware.iceScrew().build()),
  sling: geometry(RopeHardware.sling(new Vector3(0.1, 0.2, -0.3), new Vector3(0.14, 0.21, -0.34))),
  upright: geometry(RopeHardware.sling(new Vector3(0, 0, 0), new Vector3(0, 0.1, 0))),
  knot: RopeHardware.eightKnot(0.05, 30).map(v),
  knotFine: RopeHardware.eightKnot(0.07).map(v),
  frames: [
    [
      [0.1, 0.2, 0.3],
      [0, 1, 0],
      [1, 0, 0],
    ],
    [
      [0, 0, 0],
      [0.3, 0.9, -0.2],
      [0, 0, -1],
    ],
    [
      [1, 2, 3],
      [0, 1, 0],
      [0, 1, 0],
    ],
    [
      [1, 2, 3],
      [1, 0, 0],
      [1, 0, 0],
    ],
  ].map(([at = [], up = [], toward = []]) => ({
    at,
    up,
    toward,
    matrix: Array.from(
      RopeHardware.frame(
        new Vector3(at[0], at[1], at[2]),
        new Vector3(up[0], up[1], up[2]),
        new Vector3(toward[0], toward[1], toward[2]),
        new Matrix4(),
      ).elements,
    ),
  })),
};

write(KIT, {
  about: "Made by godot/tools/rope-fixtures.ts from today's 3D game (#453).",
  anchors: anchorsRecord,
  ladders,
  nearBars,
  brokenId,
  swing,
  hanging,
  hardware,
});
