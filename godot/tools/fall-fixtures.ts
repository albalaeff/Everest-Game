/**
 * Records what today's 3D game makes of a falling body (#375), for the Godot port to be checked
 * against (#455): the body's shape as it's measured off the skeleton, and falls as today's tests
 * have them (tumbling, coming to rest on the ground, off a ladder past its rungs, onto its rungs,
 * caught by a cowstail, caught head down holding on, sliding down a slope, kept on its leash, and
 * into a crevasse of the real Icefall), frame by frame, with the skeleton posed from the body; and
 * the Icefall's ground as a falling body meets it (`FallTerrain`), probed round a wall and a
 * crevasse. Every fourth frame is kept, and the last. The C# tests (`godot/tests/Ropework/FallTests.cs`) read
 * `godot/tests/Ropework/falls.json` and compare.
 *
 * From the repository's root:
 *   npx esbuild godot/tools/fall-fixtures.ts --bundle --platform=node --format=esm \
 *     --outfile=/tmp/fall-fixtures.mjs && node /tmp/fall-fixtures.mjs
 */
import { writeFileSync } from "node:fs";
import { resolve } from "node:path";

import { Object3D, Quaternion, Vector3 } from "three";

import { KnowledgeBase } from "../../src/content/knowledge-base";
import { KNOWLEDGE_FILES } from "../../src/content/knowledge-files";
import { Mountain } from "../../src/content/mountain";
import { ClimberRig } from "../../src/rendering3d/climber-rig";
import { FallTerrain } from "../../src/rendering3d/fall-ground";
import { FallingBody } from "../../src/rendering3d/falling-body";
import type {
  FallAnchor,
  FallBar,
  FallEffort,
  FallGround,
  FallLeash,
  FallStart,
} from "../../src/rendering3d/falling-body";
import { Trail } from "../../src/rendering3d/trail";
import { Expedition } from "../../src/simulation";

const ROOT = resolve(process.cwd());
const OUT = resolve(ROOT, "godot/tests/Ropework/falls.json");

/** A number kept to ten figures: far finer than the twin check asks. */
function d(value: number): number {
  return Number.isFinite(value) ? Number(value.toPrecision(10)) : value;
}

function v(at: { x: number; y: number; z: number }): number[] {
  return [at.x, at.y, at.z];
}

/** The seconds of each frame: about a 60th, a little more or less each frame (as `Today.SecondsOf`). */
function secondsOf(frame: number): number {
  return 1 / 60 + 0.003 * Math.sin(frame * 0.7);
}

/** Level ground `height` high, gripping as `grip` says. */
class Flat implements FallGround {
  constructor(
    readonly height: number,
    readonly gripping = 0.35,
  ) {}

  depth(at: Vector3, out: Vector3): number {
    out.set(0, 1, 0);
    return at.y - this.height;
  }

  grip(): number {
    return this.gripping;
  }
}

/** Ground that falls away `angle` from level towards +z, through the origin. */
class Tilted implements FallGround {
  private readonly normal: Vector3;

  constructor(
    readonly angle: number,
    readonly gripping: number,
  ) {
    this.normal = new Vector3(0, Math.cos(angle), Math.sin(angle));
  }

  depth(at: Vector3, out: Vector3): number {
    out.copy(this.normal);
    return at.dot(this.normal);
  }

  grip(): number {
    return this.gripping;
  }
}

/** A ladder laid level along z at `height`, `long` metres, its middle at the origin. */
function ladder(height: number, long: number): FallBar[] {
  const bars: FallBar[] = [];
  for (const side of [-1, 1]) {
    bars.push({
      from: new Vector3(side * 0.18, height, -long / 2 - 0.25),
      to: new Vector3(side * 0.18, height, long / 2 + 0.25),
      radius: 0.035,
    });
  }
  for (let rung = 0.14; rung < long; rung += 0.28) {
    bars.push({
      from: new Vector3(-0.18, height, rung - long / 2),
      to: new Vector3(0.18, height, rung - long / 2),
      radius: 0.014,
    });
  }
  return bars;
}

/** The body's points as the skeleton stands at rest, its soles `feet` high, as `turn` turns it. */
function standing(feet: number, turn: Object3D | null = null, x = 0, z = 0): Vector3[] {
  const rig = ClimberRig.rest();
  return FallingBody.POINTS.map(({ bone, at }) => {
    const point = rig.from(bone, at[0], at[1], at[2], new Vector3());
    if (turn !== null) {
      turn.updateMatrixWorld(true);
      point.applyMatrix4(turn.matrixWorld);
    }
    point.x += x;
    point.y += feet;
    point.z += z;
    return point;
  });
}

function turned(x: number): Object3D {
  const turn = new Object3D();
  turn.rotation.set(x, 0, 0);
  return turn;
}

interface Fall {
  readonly name: string;
  readonly points: Vector3[];
  readonly start: FallStart;
  readonly ground: FallGround;
  readonly groundJson: unknown;
  readonly bars: FallBar[];
  readonly anchors: FallAnchor[];
  readonly leash: FallLeash | null;
  readonly effort: FallEffort;
  readonly strength: number;
  readonly grip: number;
  readonly frames: number;
  /** Before each frame, for the real ground: where the body is. */
  readonly around?: (middle: Vector3) => void;
}

const still: FallStart = { speed: new Vector3(), feet: new Vector3(), head: new Vector3() };
const flat = (height: number, grip = 0.35): { ground: FallGround; groundJson: unknown } => ({
  ground: new Flat(height, grip),
  groundJson: { kind: "flat", height, grip },
});

// The Icefall as the game sets off on it, seed 1, no training.
const mountain = new Mountain(new KnowledgeBase(KNOWLEDGE_FILES));
const rules = mountain.rules();
Expedition.start(mountain.scenario(1, undefined, undefined, false), rules.all);
const physics = rules.physics;
const trail = new Trail(physics.terrain.points.at(-1)?.[0] ?? 0);
const terrain = new FallTerrain(physics.terrain, trail);

// The first ladder laid across a crevasse, and a body stood on its middle.
const across = physics.ladders
  .map((id) => ({ id, ends: physics.ladder(id) }))
  .find(({ ends }) => {
    const [a, b] = ends;
    return a !== undefined && b !== undefined && Math.abs(b.y - a.y) < Math.abs(b.x - a.x) * 0.3;
  });
if (across === undefined) {
  throw new Error("The Icefall has no ladder across a crevasse");
}
const [lowEnd, highEnd] = across.ends;
const crevasse = { x: ((lowEnd?.x ?? 0) + (highEnd?.x ?? 0)) / 2, y: ((lowEnd?.y ?? 0) + (highEnd?.y ?? 0)) / 2 };
const overCrevasse = trail.place(crevasse, 0);

const falls: Fall[] = [
  {
    name: "tumble",
    points: standing(3),
    start: { speed: new Vector3(0, 0, -1), feet: new Vector3(0, 0, -3), head: new Vector3(1, 0, 2) },
    ...flat(0),
    bars: [],
    anchors: [],
    leash: null,
    effort: "flail",
    strength: 0.3,
    grip: 0,
    frames: 180,
  },
  {
    name: "rest",
    points: standing(0.02),
    start: { ...still, feet: new Vector3(0, 0, -2.5) },
    ...flat(0),
    bars: [],
    anchors: [],
    leash: null,
    effort: "limp",
    strength: 0.04,
    grip: 0,
    frames: 300,
  },
  {
    name: "ladder",
    points: standing(0.03),
    start: { speed: new Vector3(), feet: new Vector3(1.8, 0, 0), head: new Vector3(0.3, 0, 0) },
    ...flat(-8),
    bars: ladder(0, 4),
    anchors: [],
    leash: null,
    effort: "flail",
    strength: 0.3,
    grip: 0,
    frames: 120,
  },
  {
    name: "rungs",
    points: standing(1 + 0.35, turned(-Math.PI / 2)),
    start: still,
    ...flat(-8),
    bars: ladder(0, 4),
    anchors: [],
    leash: null,
    effort: "limp",
    strength: 0.1,
    grip: 0,
    frames: 120,
  },
  {
    name: "caught",
    points: standing(0.9),
    start: { ...still, feet: new Vector3(0, 0, -1) },
    ...flat(-20),
    bars: [],
    anchors: [{ at: new Vector3(0.4, 2, 0), reach: 0.6 }],
    leash: null,
    effort: "hang",
    strength: 0.7,
    grip: 0,
    frames: 300,
  },
  {
    name: "head-down",
    points: standing(2.6 + 0.9, turned(Math.PI)),
    start: still,
    ...flat(-20),
    bars: [],
    anchors: [{ at: new Vector3(0, 2.2, 0), reach: 0.6 }],
    leash: null,
    effort: "hang",
    strength: 0.6,
    grip: 1,
    frames: 360,
  },
  {
    name: "slide",
    points: standing(0.3, turned(-Math.PI / 2 + 0.7)),
    start: still,
    ground: new Tilted(0.7, 0.35),
    groundJson: { kind: "tilted", angle: 0.7, grip: 0.35 },
    bars: [],
    anchors: [],
    leash: null,
    effort: "limp",
    strength: 0.1,
    grip: 0,
    frames: 120,
  },
  {
    name: "leash",
    points: standing(0.02),
    start: still,
    ...flat(0),
    bars: [],
    anchors: [],
    leash: { at: new Vector3(3, 0.5, 0), reach: 1 },
    effort: "limp",
    strength: 0.1,
    grip: 0,
    frames: 180,
  },
  {
    name: "crevasse",
    points: standing(overCrevasse.y + 0.1, null, overCrevasse.x, overCrevasse.z),
    start: { speed: new Vector3(), feet: new Vector3(1.7, 0, 0), head: new Vector3(0.9, 0, 0) },
    ground: terrain,
    groundJson: { kind: "terrain" },
    bars: [],
    anchors: [],
    leash: {
      at: new Vector3(overCrevasse.x, physics.terrain.height(crevasse.x) + 0.45, overCrevasse.z),
      reach: 1.2,
    },
    effort: "flail",
    strength: 0.3,
    grip: 0,
    frames: 150,
    around: (middle) => terrain.around(middle),
  },
];

/** The skeleton posed from the body, as numbers: its root's place and turn, the stance, the look. */
function placed(body: FallingBody): number[] {
  const root = { position: new Vector3(), quaternion: new Quaternion() };
  const { stance, look } = body.place(root);
  const knees = stance.knees ?? [
    { x: 0, y: 0, z: 0 },
    { x: 0, y: 0, z: 0 },
  ];
  return [
    ...v(root.position),
    root.quaternion.x,
    root.quaternion.y,
    root.quaternion.z,
    root.quaternion.w,
    stance.lean,
    stance.twist,
    ...v(stance.ankles[0]),
    ...v(stance.ankles[1]),
    ...stance.toes,
    ...v(stance.wrists[0]),
    ...v(stance.wrists[0].elbow ?? { x: 0, y: 0, z: 0 }),
    ...v(stance.wrists[1]),
    ...v(stance.wrists[1].elbow ?? { x: 0, y: 0, z: 0 }),
    ...v(knees[0]),
    ...v(knees[1]),
    look.pitch,
    look.roll,
  ].map(d);
}

const recorded = falls.map((fall) => {
  const body = new FallingBody();
  body.start(fall.points, fall.start);
  const rows: number[][] = [];
  for (let frame = 0; frame < fall.frames; frame += 1) {
    fall.around?.(body.middle(new Vector3()));
    body.step({
      seconds: secondsOf(frame),
      ground: fall.ground,
      bars: fall.bars,
      anchors: fall.anchors,
      leash: fall.leash,
      effort: fall.effort,
      strength: fall.strength,
      grip: fall.grip,
    });
    if (frame % 4 !== 3 && frame !== fall.frames - 1) {
      continue;
    }
    const points = FallingBody.POINTS.flatMap((_, index) => v(body.point(index, new Vector3())));
    rows.push([
      frame,
      body.atRest ? 1 : 0,
      body.lying ? 1 : 0,
      d(body.impact),
      ...points.map(d),
      ...placed(body),
    ]);
  }
  return {
    name: fall.name,
    points: fall.points.map(v),
    start: [v(fall.start.speed), v(fall.start.feet), v(fall.start.head)],
    ground: fall.groundJson,
    bars: fall.bars.map(({ from, to, radius }) => [...v(from), ...v(to), radius]),
    anchors: fall.anchors.map(({ at, reach }) => [...v(at), reach]),
    leash: fall.leash === null ? null : [...v(fall.leash.at), fall.leash.reach],
    effort: fall.effort,
    strength: fall.strength,
    grip: fall.grip,
    rows,
  };
});

// The Icefall's ground round the crevasse and round the first wall a ladder climbs, probed on a
// grid: how far each point is out of it, which way out, and how it grips.
const up = physics.ladders
  .map((id) => physics.ladder(id))
  .find(([a, b]) => a !== undefined && b !== undefined && Math.abs(b.y - a.y) > Math.abs(b.x - a.x));
const wall = up === undefined ? crevasse : { x: ((up[0]?.x ?? 0) + (up[1]?.x ?? 0)) / 2, y: ((up[0]?.y ?? 0) + (up[1]?.y ?? 0)) / 2 };
const probes: number[][] = [];
const out = new Vector3();
for (const place of [crevasse, wall]) {
  for (let i = -12; i <= 12; i += 1) {
    for (let j = -10; j <= 10; j += 1) {
      for (const side of [0, 0.9, -2.3]) {
        const x = place.x + i * 0.23;
        const at = trail.place({ x, y: place.y + j * 0.31 }, side);
        const point = new Vector3(at.x, at.y, at.z);
        terrain.around(point);
        const depth = terrain.depth(point, out);
        probes.push([...v(point), depth, ...v(out), terrain.grip(point, out)]);
      }
    }
  }
}

const shape = (
  FallingBody as unknown as {
    shaped(): {
      links: readonly (readonly number[])[];
      limits: readonly (readonly number[])[];
      poses: Readonly<Record<FallEffort, readonly number[]>>;
      nod: Vector3;
    };
  }
).shaped();

const json = {
  shape: {
    links: shape.links,
    limits: shape.limits,
    poses: [shape.poses.flail, shape.poses.hang, shape.poses.limp],
    nod: v(shape.nod),
  },
  falls: recorded,
  probes,
};
writeFileSync(
  OUT,
  `{\n${Object.entries(json)
    .map(([key, value]) =>
      Array.isArray(value)
        ? `"${key}": [\n${value.map((row) => JSON.stringify(row)).join(",\n")}\n]`
        : `"${key}": ${JSON.stringify(value)}`,
    )
    .join(",\n")}\n}\n`,
);
console.log(`Wrote ${OUT}: ${recorded.length} falls, ${probes.length} probes`);
