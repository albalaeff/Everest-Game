/**
 * Records what today's 3D game makes of its climbers, for the Godot port to be checked against
 * (#403): the skeleton's rest pose and a dozen poses, the gait's steps through every way of moving,
 * the real gear's, garments' and heads' files as read, and the figures sculpted from them. The C#
 * tests (`godot/tests/Climbers`) read `godot/tests/Climbers/climbers.json` and compare.
 *
 * From the repository's root:
 *   npx esbuild godot/tools/climber-fixtures.ts --bundle --platform=node --format=esm \
 *     --outfile=/tmp/climber-fixtures.mjs && node /tmp/climber-fixtures.mjs
 */
import { readFileSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";

import { Matrix4, MeshBasicMaterial, Vector3 } from "three";
import type { BufferGeometry, SkinnedMesh } from "three";

import { ClimberBody } from "../../src/rendering3d/climber-body";
import type { Outfit } from "../../src/rendering3d/climber-body";
import { ClimberFigure } from "../../src/rendering3d/climber-figure";
import { ClimberGait } from "../../src/rendering3d/climber-gait";
import type { GaitFrame, GaitMode, Hold, Reach, Stance } from "../../src/rendering3d/climber-gait";
import { ClimberRig } from "../../src/rendering3d/climber-rig";
import type { Bearing } from "../../src/rendering3d/climber-rig";
import { GarmentModels } from "../../src/rendering3d/garment-models";
import { GearModels } from "../../src/rendering3d/gear-models";
import { HeadModel } from "../../src/rendering3d/head-model";
import { Sculpt } from "../../src/rendering3d/sculpt";

const ROOT = resolve(process.cwd());
const OUT = resolve(ROOT, "godot/tests/Climbers/climbers.json");

/** A number kept to nine figures: enough to check to a millionth. */
function n(value: number): number {
  return Number.isFinite(value) ? Number(value.toPrecision(9)) : value;
}

function v(at: Reach): number[] {
  return [n(at.x), n(at.y), n(at.z)];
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

function hold(hold: Hold): unknown {
  return {
    at: v(hold),
    elbow: hold.elbow === undefined ? null : v(hold.elbow),
    share: hold.share === undefined ? null : n(hold.share),
  };
}

function stance(stance: Stance): unknown {
  return {
    hips: v(stance.hips),
    lean: n(stance.lean),
    twist: n(stance.twist),
    ankles: stance.ankles.map(v),
    toes: stance.toes.map(n),
    wrists: stance.wrists.map(hold),
    phase: n(stance.phase),
    pace: n(stance.pace),
    knees: stance.knees === undefined ? null : stance.knees.map(v),
  };
}

function rig(rig: ClimberRig): unknown {
  return {
    places: rig.places.map((place) => v(place)),
    turns: rig.turns.map((turn) => [n(turn.x), n(turn.y), n(turn.z), n(turn.w)]),
  };
}

// The skeleton: its rest pose, then poses from stances and bearings of every kind.
const rest = ClimberRig.rest();
const draw = random(403);
const between = (low: number, high: number): number => low + (high - low) * draw();
const reach = (x: number, y: number, z: number, spread: number): Reach => ({
  x: x + between(-spread, spread),
  y: y + between(-spread, spread),
  z: z + between(-spread, spread),
});
const poses: unknown[] = [];
for (let pose = 0; pose < 14; pose += 1) {
  const wrist = (side: number): Hold => {
    const at = reach(side * 0.3, 0.9 + 0.4 * draw(), -0.2, 0.25);
    const kind = pose % 3;
    if (kind === 0) {
      return at;
    }
    if (kind === 1) {
      return { ...at, share: draw() };
    }
    return { ...at, elbow: reach(side * 0.35, 1.1, 0.05, 0.1), share: draw() };
  };
  const given: Stance = {
    hips: reach(0, 0.95, 0, 0.06),
    lean: between(-0.3, 0.5),
    twist: between(-0.3, 0.3),
    ankles: [reach(-0.11, 0.12, 0, 0.15), reach(0.11, 0.12, 0, 0.15)],
    toes: [between(-0.4, 0.6), between(-0.4, 0.6)],
    wrists: [wrist(-1), wrist(1)],
    phase: draw(),
    pace: draw(),
    ...(pose % 4 === 3 ? { knees: [reach(-0.3, 0.5, -0.2, 0.1), reach(0.3, 0.5, -0.2, 0.1)] } : {}),
  };
  const bearing: Bearing = {
    breath: between(-1, 1),
    look:
      pose % 5 === 0
        ? null
        : pose % 5 === 4
          ? { yaw: between(-1.4, 1.4), pitch: between(-1, 0.6), roll: between(-0.5, 0.5) }
          : { yaw: between(-1.4, 1.4), pitch: between(-1, 0.6) },
    sag: between(-0.03, 0.03),
    grips: [draw(), draw()],
  };
  const posed = new ClimberRig();
  posed.pose(given, bearing);
  const eyes = [
    [0, 0],
    [0.6, -0.9],
    [-1.2, 0.4],
  ].map(([yaw = 0, pitch = 0]) => ({
    yaw,
    pitch,
    at: v(posed.eyes(yaw, pitch, new Vector3())),
  }));
  poses.push({
    stance: stance(given),
    bearing: {
      breath: n(bearing.breath),
      look:
        bearing.look === null
          ? null
          : { yaw: n(bearing.look.yaw), pitch: n(bearing.look.pitch), roll: n(bearing.look.roll ?? 0) },
      sag: n(bearing.sag),
      grips: bearing.grips.map(n),
    },
    ...(rig(posed) as object),
    eyes,
  });
}
// The rest pose's own stance, posed with no bearing.
const still = new ClimberRig();
still.pose(ClimberRig.REST);

// The gait: frames of every way of moving, the grounds and sinks named, so C# makes the same.
const GROUNDS: Record<string, (ahead: number) => number> = {
  flat: () => 0,
  slope: (ahead) => 0.12 * ahead + 0.03 * Math.sin(3 * ahead),
  steps: (ahead) => (ahead > 0.2 ? 0.25 : ahead < -0.3 ? -0.1 : 0),
};
const SINKS: Record<string, (ahead: number) => number> = {
  none: () => 0,
  soft: (ahead) => 0.04 + 0.015 * Math.sin(5 * ahead),
};
interface Leg {
  readonly frames: number;
  readonly mode: GaitMode;
  readonly speed: number;
  readonly ground: string;
  readonly sink?: string;
  readonly holds?: readonly [Hold | null, Hold | null];
  readonly standing?: number;
}
const RUNGS: readonly [Hold, Hold] = [
  { x: -0.25, y: 1.25, z: -0.35 },
  { x: 0.25, y: 1.25, z: -0.35 },
];
const ROPED: readonly [Hold, Hold] = [
  { x: -0.2, y: 1.5, z: -0.3, elbow: { x: -0.35, y: 1.2, z: -0.1 }, share: 0.6 },
  { x: 0.2, y: 1.4, z: -0.3, share: 0.3 },
];
const SCENARIOS: Record<string, readonly Leg[]> = {
  walk: [
    { frames: 40, mode: "ground", speed: 0, ground: "flat" },
    { frames: 160, mode: "ground", speed: 1.1, ground: "slope" },
    { frames: 60, mode: "ground", speed: 0, ground: "slope" },
    { frames: 60, mode: "ground", speed: -0.6, ground: "steps" },
  ],
  snow: [{ frames: 200, mode: "ground", speed: 0.9, ground: "slope", sink: "soft" }],
  ladder: [
    { frames: 30, mode: "ground", speed: 0.8, ground: "flat" },
    { frames: 150, mode: "across", speed: 0.5, ground: "flat", holds: RUNGS },
    { frames: 120, mode: "upright", speed: 0.35, ground: "flat", holds: ROPED },
  ],
  ice: [
    { frames: 40, mode: "ground", speed: 0.4, ground: "slope" },
    { frames: 160, mode: "ice", speed: 0.12, ground: "flat", holds: ROPED, standing: 1 },
    { frames: 60, mode: "ice", speed: 0, ground: "flat", holds: ROPED, standing: 0 },
    { frames: 60, mode: "ground", speed: 0.6, ground: "flat" },
  ],
  hanging: [
    { frames: 80, mode: "hanging", speed: 0, ground: "flat", holds: [ROPED[0], null] },
    { frames: 40, mode: "hanging", speed: 0.2, ground: "flat" },
    { frames: 80, mode: "down", speed: 0, ground: "flat" },
  ],
};
const gait: unknown[] = [];
for (const [name, legs] of Object.entries(SCENARIOS)) {
  const climber = new ClimberGait();
  const frames: unknown[] = [];
  let count = 0;
  for (const leg of legs) {
    for (let frame = 0; frame < leg.frames; frame += 1) {
      // A frame's length wanders a little round 60 a second, as a real game's does.
      const seconds = 1 / 60 + 0.004 * Math.sin(count * 0.7);
      const given: GaitFrame = {
        metres: leg.speed * seconds,
        seconds,
        mode: leg.mode,
        ground: GROUNDS[leg.ground] ?? (() => 0),
        ...(leg.sink === undefined ? {} : { sink: SINKS[leg.sink] ?? (() => 0) }),
        ...(leg.holds === undefined ? {} : { holds: leg.holds }),
        ...(leg.standing === undefined ? {} : { standing: leg.standing }),
      };
      const made = climber.step(given);
      if (count % 5 === 0 || climber.landed.length > 0) {
        frames.push({ frame: count, stance: stance(made), landed: [...climber.landed] });
      }
      count += 1;
    }
  }
  gait.push({
    name,
    legs: legs.map((leg) => ({
      ...leg,
      holds: leg.holds?.map((held) => (held === null ? null : hold(held))) ?? null,
    })),
    frames,
  });
}

// The real gear's, garments' and heads' files, as read.
function file(path: string): ArrayBuffer {
  const bytes = readFileSync(resolve(ROOT, path));
  return bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength);
}
function sums(geometry: BufferGeometry): Record<string, unknown> {
  const out: Record<string, unknown> = {
    points: geometry.getAttribute("position").count,
    triangles: (geometry.getIndex()?.count ?? geometry.getAttribute("position").count) / 3,
  };
  for (const [name, attribute] of Object.entries(geometry.attributes)) {
    const total = new Array<number>(attribute.itemSize).fill(0);
    for (let index = 0; index < attribute.count; index += 1) {
      for (let item = 0; item < attribute.itemSize; item += 1) {
        total[item] = (total[item] ?? 0) + attribute.getComponent(index, item);
      }
    }
    out[name] = total.map(n);
  }
  geometry.computeBoundingBox();
  const box = geometry.boundingBox;
  if (box !== null) {
    out["min"] = v(box.min);
    out["max"] = v(box.max);
  }
  return out;
}
const gearFile = GearModels.together(
  ["src/rendering3d/gear/gear.bin", "src/rendering3d/gear/pack.bin"].map((path) =>
    GearModels.parse(file(path)),
  ),
);
const gear: Record<string, unknown> = {};
for (const piece of GearModels.PIECES) {
  gear[piece] = gearFile.piece(piece).map(({ role, geometry }) => ({ role, ...sums(geometry) }));
}
const garments = sums(GarmentModels.parse(file("src/rendering3d/garments/garments.bin")));
const heads: Record<string, unknown> = {};
for (const name of [HeadModel.PEMBA, HeadModel.CLIMBER]) {
  heads[name] = sums(HeadModel.parse(file(`src/rendering3d/heads/${name}.bin`)));
}

// A small sculpt, every point of its mesh, to check the surface nets point for point.
const small = new Sculpt();
small
  .part("arm", 0.02)
  .ball([0, 0.1, 0], 0.05, { colour: 0xc8321f, kind: "nylon" }, 0)
  .cone([0, 0.1, 0], [0.02, -0.12, 0.01], 0.045, 0.035, { colour: 0xc8321f, kind: "nylon" }, [
    [0, 0.6],
    [1, 0.4],
  ]);
small
  .part("cuff", 0.01)
  .cylinder([0.02, -0.1, 0.01], [0.022, -0.15, 0.012], 0.04, 0.038, 0.006, { colour: 0x23242a, kind: "softshell" }, 1);
small.part("strap").band("arm", 0.004, [{ at: [0, 0.02, 0], normal: [0, 1, 0], half: 0.012 }], {
  colour: 0x16171c,
  kind: "webbing",
}, 0);
small.join("arm", "cuff", [0.02, -0.11, 0.01], 0.05, 0.02);
const smallMesh = small.mesh(0.01).geometry;
const smallPoints: number[][] = [];
const position = smallMesh.getAttribute("position");
for (let index = 0; index < position.count; index += 37) {
  smallPoints.push([index, n(position.getX(index)), n(position.getY(index)), n(position.getZ(index))]);
}

// The figures as the game builds them: real heads, real gear, dressed near.
const bodies: unknown[] = [];
const figures: readonly {
  name: string;
  outfit: Outfit;
  head: string;
  own: boolean;
}[] = [
  { name: "sherpa", outfit: ClimberBody.SHERPA, head: HeadModel.PEMBA, own: false },
  { name: "player", outfit: ClimberBody.PLAYER, head: HeadModel.CLIMBER, own: true },
];
for (const { name, outfit, head, own } of figures) {
  const fit = HeadModel.FITS[head] ?? null;
  for (const detail of own ? (["near"] as const) : (["near", "far"] as const)) {
    const started = performance.now();
    const built = new ClimberBody(outfit, fit, gearFile, true).build(detail, own);
    bodies.push({
      name,
      detail,
      own,
      milliseconds: Math.round(performance.now() - started),
      triangles: built.triangles,
      body: sums(built.body),
      head: built.head === null ? null : sums(built.head),
      axe: built.axe === null ? null : sums(built.axe),
    });
  }
  // The same body sculpted with nothing real, as a cloud with no files makes it.
  const plain = new ClimberBody(outfit).build("far");
  bodies.push({ name: `${name}-sculpted`, detail: "far", own: false, triangles: plain.triangles, body: sums(plain.body) });
}

// The figure as it moves, placed and posed frame after frame as the game does: walking, standing,
// lifted and set down, lying, a hand hidden and swapped, glancing at a point that goes round it, so
// that its breath, the weight it shifts, its pack's sway and its glances are checked as well as the
// bones' bends its meshes are drawn with. C# replays the same frames (FigurePoseTests).
const figure = new ClimberFigure(ClimberBody.SHERPA, new MeshBasicMaterial());
const figureSkeleton = (figure as unknown as { near: SkinnedMesh }).near.skeleton;
const figureGait = new ClimberGait();
const figureFrames: unknown[] = [];
let walked = 0;
for (let frame = 0; frame < 420; frame += 1) {
  const seconds = 1 / 60 + 0.004 * Math.sin(frame * 0.7);
  const speed = frame < 150 || (frame >= 300 && frame < 360) ? 1.1 : 0;
  const made = figureGait.step({ metres: speed * seconds, seconds, mode: "ground", ground: () => 0 });
  walked += speed * seconds;
  const heading = 0.4 + 0.002 * frame;
  const x = 3 - Math.sin(heading) * walked;
  const z = -5 - Math.cos(heading) * walked;
  const y = frame >= 250 && frame < 252 ? 0.5 : 0.1 * Math.sin(frame * 0.01);
  const lying = frame >= 380 && frame < 390 ? 0.3 : 0;
  figure.place(x, y, z, heading, lying);
  figure.root.updateMatrixWorld(true);
  if (frame === 200) {
    figure.hideHand(0, true);
  }
  if (frame === 260) {
    figure.swapHand(1, true);
  }
  if (frame === 320) {
    figure.hideHand(0, false);
  }
  const lookAt =
    frame % 3 === 0
      ? null
      : new Vector3(x + 3 * Math.sin(frame * 0.05), 1.7, z - 4 * Math.cos(frame * 0.03));
  const look = frame % 7 === 0 ? { yaw: 0.3, pitch: -0.2 } : null;
  const grips: [number, number] = [0.5 + 0.5 * Math.sin(frame * 0.1), 0.2];
  figure.pose(made, seconds, lookAt, grips, look);
  if (frame % 15 === 0 || [200, 201, 251, 252, 260, 261, 320, 321, 385].includes(frame)) {
    figure.root.updateMatrixWorld(true);
    const undo = new Matrix4().copy(figure.root.matrixWorld).invert();
    const skin = figureSkeleton.bones.map((bone, index) => {
      const bent = new Matrix4()
        .multiplyMatrices(undo, bone.matrixWorld)
        .multiply(figureSkeleton.boneInverses[index] ?? new Matrix4());
      const e = bent.elements;
      return [0, 1, 2].flatMap((row) => [0, 1, 2, 3].map((column) => n(e[column * 4 + row] ?? 0)));
    });
    const hand = [0, 1].map((side) => {
      const e = figure.handFrame(side as 0 | 1, new Matrix4()).elements;
      return e.map(n);
    });
    figureFrames.push({
      frame,
      place: [x, y, z, heading, lying].map(n),
      eyes: [v(figure.eyes(0, 0, new Vector3())), v(figure.eyes(0.5, -0.8, new Vector3()))],
      hands: [v(figure.hand(0, new Vector3())), v(figure.hand(1, new Vector3()))],
      fists: [v(figure.fist(0, new Vector3())), v(figure.fist(1, new Vector3()))],
      handFrames: hand,
      skin,
    });
  }
}

// One line a part, each part as compact as JSON goes: the file stays small and a change shows
// where it is.
const fixtures: Record<string, unknown> = {
  about: "Made by godot/tools/climber-fixtures.ts from today's 3D game (#403).",
  rig: { rest: rig(rest), still: rig(still), poses },
  gait,
  gear,
  garments,
  heads,
  small: { sums: sums(smallMesh), points: smallPoints },
  bodies,
  figure: figureFrames,
};
writeFileSync(
  OUT,
  `{\n${Object.entries(fixtures)
    .map(([key, value]) => `${JSON.stringify(key)}: ${JSON.stringify(value)}`)
    .join(",\n")}\n}\n`,
);
console.log(`Wrote ${OUT}`);
