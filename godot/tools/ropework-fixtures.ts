/**
 * Records what today's 3D game makes of a climber's rope work, for the Godot port to be checked
 * against (#455): the hands' jobs through a scripted climb of clips, unclips, the jumar slid, a tug,
 * hanging, lowering, hauling and going down (`RopeWork`); and the same climb on a real fixed line of
 * the Icefall drawn by `ClimberRopes` on a skeleton posed as the Godot climbers pose it: where each
 * hand goes, how far the body bends and turns, where the devices are, the gloves on them, what's
 * heard, and the cowstails as they swing. The C# tests (`godot/tests/Ropework`) read
 * `godot/tests/Ropework/ropework.json` and compare.
 *
 * From the repository's root:
 *   npx esbuild godot/tools/ropework-fixtures.ts --bundle --platform=node --format=esm \
 *     --outfile=/tmp/ropework-fixtures.mjs && node /tmp/ropework-fixtures.mjs
 */
import { readFileSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";

import {
  BufferAttribute,
  BufferGeometry,
  Matrix4,
  MeshBasicMaterial,
  Object3D,
  Vector3,
} from "three";

import { KnowledgeBase } from "../../src/content/knowledge-base";
import { KNOWLEDGE_FILES } from "../../src/content/knowledge-files";
import { Mountain } from "../../src/content/mountain";
import type { ClimberView, Point } from "../../src/physics";
import type { Hold, Stance } from "../../src/rendering3d/climber-gait";
import { ClimberRig } from "../../src/rendering3d/climber-rig";
import { ClimberRopes } from "../../src/rendering3d/climber-ropes";
import type { RopeBody } from "../../src/rendering3d/climber-ropes";
import { FixedLines } from "../../src/rendering3d/fixed-lines";
import { LadderHolds } from "../../src/rendering3d/ladder-holds";
import type { HandModel } from "../../src/rendering3d/glove-hand";
import type { HandBone } from "../../src/rendering3d/hand-rig";
import { RopeGloves } from "../../src/rendering3d/rope-gloves";
import { RopeHardware } from "../../src/rendering3d/rope-hardware";
import { RopeWork } from "../../src/rendering3d/rope-work";
import type { RopeMoment } from "../../src/rendering3d/rope-work";
import { RopeWorld } from "../../src/rendering3d/rope-world";
import { Trail } from "../../src/rendering3d/trail";
import { Expedition } from "../../src/simulation";

const ROOT = resolve(process.cwd());
const OUT = resolve(ROOT, "godot/tests/Ropework/ropework.json");

/** A number kept to nine figures: a 32-bit float's every digit. */
function f(value: number): number {
  return Number.isFinite(value) ? Number(value.toPrecision(9)) : value;
}

/** A number kept to twelve figures: far finer than the twin check asks, a third shorter. */
function d(value: number): number {
  return Number.isFinite(value) ? Number(value.toPrecision(12)) : value;
}

function v(at: { x: number; y: number; z: number }): number[] {
  return [d(at.x), d(at.y), d(at.z)];
}

function m(matrix: Matrix4): number[] {
  // Its three axes and its place, as the C# Affine keeps them.
  const e = matrix.elements;
  return [e[0], e[1], e[2], e[4], e[5], e[6], e[8], e[9], e[10], e[12], e[13], e[14]].map((n) =>
    d(n ?? 0),
  );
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

/** The seconds of each frame: about a 60th, a little more or less each frame. */
function secondsOf(frame: number): number {
  return 1 / 60 + 0.003 * Math.sin(frame * 0.7);
}

/** What the climber does at a moment of a scripted climb: on a rope with each cowstail or not,
 * clipping, sliding the jumar, held back, hanging, lowering, hauling, which way they face and how
 * fast they go along the route, metres a second. */
interface Scripted {
  readonly first: boolean;
  readonly second: boolean;
  readonly clipping: "first" | "second" | null;
  readonly jumarHeld: boolean;
  readonly heldBack: boolean;
  readonly falling: boolean;
  readonly hanging: boolean;
  readonly lowering: boolean;
  readonly hauling: boolean;
  readonly way: 1 | -1;
  readonly speed: number;
}

/** Spells of seconds, from and to. */
type Spells = readonly (readonly [number, number])[];

/** A scripted climb, written into the fixtures for the C# to play the same: how long it goes on,
 * how far past the line's lower anchor it starts, and the spells of each thing the climber does. */
interface Script {
  readonly seconds: number;
  readonly past: number;
  readonly first: Spells;
  readonly second: Spells;
  readonly clippingFirst: Spells;
  readonly clippingSecond: Spells;
  readonly jumarHeld: Spells;
  readonly heldBack: Spells;
  readonly falling: Spells;
  readonly hanging: Spells;
  readonly lowering: Spells;
  readonly hauling: Spells;
  readonly back: Spells;
  /** Spells of going along the route: from, to, metres a second. */
  readonly speeds: readonly (readonly [number, number, number])[];
}

const ALWAYS = 99;

function scripted(script: Script, t: number): Scripted {
  const during = (spells: Spells): boolean => spells.some(([from, to]) => t >= from && t < to);
  return {
    first: during(script.first),
    second: during(script.second),
    clipping: during(script.clippingSecond) ? "second" : during(script.clippingFirst) ? "first" : null,
    jumarHeld: during(script.jumarHeld),
    heldBack: during(script.heldBack),
    falling: during(script.falling),
    hanging: during(script.hanging),
    lowering: during(script.lowering),
    hauling: during(script.hauling),
    way: during(script.back) ? -1 : 1,
    speed: script.speeds.find(([from, to]) => t >= from && t < to)?.[2] ?? 0,
  };
}

const NOTHING: Script = {
  seconds: 0,
  past: 1.0,
  first: [],
  second: [],
  clippingFirst: [],
  clippingSecond: [],
  jumarHeld: [],
  heldBack: [],
  falling: [],
  hanging: [],
  lowering: [],
  hauling: [],
  back: [],
  speeds: [],
};

/** The whole climb, for the hands' jobs alone: clipped on with the carabiner and then the jumar,
 * the jumar slid up the rope, a tug, the carabiner off and on again, a slip and a hang, a lower, a
 * haul, back down, both off. */
const WHOLE: Script = {
  ...NOTHING,
  seconds: 23,
  first: [[2.6, 20.0]],
  second: [
    [1.0, 9.0],
    [10.5, 21.5],
  ],
  clippingFirst: [[2.2, 2.6]],
  clippingSecond: [[0.6, 1.0]],
  jumarHeld: [[3.8, 7.8]],
  heldBack: [[8.4, 8.6]],
  falling: [[12.0, 13.2]],
  hanging: [[12.0, 13.2]],
  lowering: [[13.6, 15.2]],
  hauling: [[15.6, 17.2]],
  back: [[17.6, ALWAYS]],
  speeds: [
    [3.8, 7.8, 0.45],
    [17.6, 19.6, -0.4],
  ],
};

/** The climb on a real line, in short climbs, each from fresh, since a carabiner sliding on a line
 * swings as chaotically in today's game as anywhere: a nudge of 1e-15 of a radian grows to
 * centimetres within a second of it sliding. Clipping on and the jumar slid up; the carabiner off
 * and on again, a tug and a hang; a lower and a haul; sliding down; both off, facing down. */
const CLIMBS: Record<string, Script> = {
  on: { ...WHOLE, seconds: 8.4 },
  again: {
    ...NOTHING,
    seconds: 6,
    past: 1.5,
    first: [[0, ALWAYS]],
    second: [
      [0, 1.0],
      [2.9, ALWAYS],
    ],
    clippingSecond: [[2.5, 2.9]],
    heldBack: [[0.3, 0.5]],
    falling: [[4.0, 5.2]],
    hanging: [[4.0, 5.2]],
  },
  lowered: {
    ...NOTHING,
    seconds: 5,
    past: 1.5,
    first: [[0, ALWAYS]],
    second: [[0, ALWAYS]],
    lowering: [[0.5, 2.1]],
    hauling: [[2.6, 4.2]],
  },
  down: {
    ...NOTHING,
    seconds: 3,
    past: 2.5,
    first: [[0, ALWAYS]],
    second: [[0, ALWAYS]],
    back: [[0, ALWAYS]],
    speeds: [[0.5, 2.5, -0.4]],
  },
  off: {
    ...NOTHING,
    seconds: 4,
    past: 2.0,
    first: [[0, 0.5]],
    second: [[0, 2.0]],
    back: [[0, ALWAYS]],
  },
};

/** Every how many frames of a climb are written down (the sounds are, every one). */
const EVERY = 4;

// ---------------------------------------------------------------------------------------------
// The hands' jobs alone.
const work = new RopeWork();
const workFrames: unknown[] = [];
{
  let t = 0;
  for (let frame = 0; t < WHOLE.seconds; frame += 1) {
    const seconds = secondsOf(frame);
    t += seconds;
    const s = scripted(WHOLE, t);
    const moment: RopeMoment = {
      seconds,
      first: s.first,
      second: s.second,
      clipping: s.clipping,
      jumarHeld: s.jumarHeld,
      lowering: s.lowering,
      hanging: s.hanging,
      hauling: s.hauling,
      downhill: s.way < 0 && !s.falling,
      heldBack: s.heldBack,
      able: true,
    };
    work.advance(moment);
    const [left, right] = work.both;
    workFrames.push({
      moment: [
        seconds,
        moment.first,
        moment.second,
        moment.clipping,
        moment.jumarHeld,
        moment.lowering,
        moment.hanging,
        moment.hauling,
        moment.downhill,
        moment.heldBack,
      ],
      hands: [left.job, d(left.progress), d(left.out), right.job, d(right.progress), d(right.out)],
      jumar: work.jumar,
      carabiner: work.carabiner,
      eight: work.eight,
      gate: d(work.gate),
      tug: d(work.tug),
      haul: d(work.haul),
      sounds: work.sounds.map(({ hand, kind }) => `${hand}${kind}`),
    });
  }
}

// ---------------------------------------------------------------------------------------------
// The scanned hand in its liner glove, read from its glTF as three.js's loader reads it (as the
// climbers' fixtures read it).
function handModel(): HandModel {
  const bytes = readFileSync(resolve(ROOT, "public/models/gear/hand.glb"));
  const jsonLength = bytes.readUInt32LE(12);
  const gltf = JSON.parse(bytes.subarray(20, 20 + jsonLength).toString("utf8")) as {
    nodes: { name: string; children?: number[]; translation?: number[] }[];
    skins: { joints: number[] }[];
    meshes: { primitives: { attributes: Record<string, number>; indices: number }[] }[];
    accessors: {
      bufferView: number;
      count: number;
      type: string;
      componentType: number;
      byteOffset?: number;
    }[];
    bufferViews: { byteOffset?: number; byteLength: number }[];
  };
  const binStart = 20 + jsonLength + 8;
  const sizes: Record<string, number> = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4 };
  const read = (accessor: number): Float32Array | Uint16Array => {
    const { bufferView, count, type, componentType, byteOffset } = gltf.accessors[accessor]!;
    const view = gltf.bufferViews[bufferView]!;
    const start = binStart + (view.byteOffset ?? 0) + (byteOffset ?? 0);
    const length = count * (sizes[type] ?? 1);
    const copy = bytes.buffer.slice(
      bytes.byteOffset + start,
      bytes.byteOffset + start + length * (componentType === 5126 ? 4 : 2),
    );
    return componentType === 5126 ? new Float32Array(copy) : new Uint16Array(copy);
  };
  const primitive = gltf.meshes[0]!.primitives[0]!;
  const geometry = new BufferGeometry();
  geometry.setAttribute(
    "position",
    new BufferAttribute(read(primitive.attributes["POSITION"]!), 3),
  );
  geometry.setAttribute("normal", new BufferAttribute(read(primitive.attributes["NORMAL"]!), 3));
  geometry.setAttribute("uv", new BufferAttribute(read(primitive.attributes["TEXCOORD_0"]!), 2));
  geometry.setAttribute(
    "skinIndex",
    new BufferAttribute(read(primitive.attributes["JOINTS_0"]!), 4),
  );
  const weights = new BufferAttribute(read(primitive.attributes["WEIGHTS_0"]!), 4);
  for (let point = 0; point < weights.count; point += 1) {
    const [x, y, z, w] = [
      weights.getX(point),
      weights.getY(point),
      weights.getZ(point),
      weights.getW(point),
    ];
    const scale = 1 / (Math.abs(x) + Math.abs(y) + Math.abs(z) + Math.abs(w));
    if (scale !== Infinity) {
      weights.setXYZW(point, x * scale, y * scale, z * scale, w * scale);
    } else {
      weights.setXYZW(point, 1, 0, 0, 0);
    }
  }
  geometry.setAttribute("skinWeight", weights);
  geometry.setIndex(new BufferAttribute(read(primitive.indices), 1));
  geometry.applyMatrix4(new Matrix4());
  const joints = gltf.skins[0]!.joints;
  const parentOf = (node: number): number =>
    gltf.nodes.findIndex((each) => each.children?.includes(node) ?? false);
  const at = (node: number): Vector3 => {
    const own = new Vector3(
      ...((gltf.nodes[node]!.translation ?? [0, 0, 0]) as [number, number, number]),
    );
    const parent = parentOf(node);
    return parent < 0 ? own : at(parent).add(own);
  };
  const bones: HandBone[] = joints.map((node) => ({
    name: gltf.nodes[node]!.name,
    parent: joints.indexOf(parentOf(node)),
    joint: at(node),
  }));
  return { geometry, bones, material: new MeshBasicMaterial() };
}

// ---------------------------------------------------------------------------------------------
// The climb on a real line: the Icefall as the game sets off on it, seed 1, no training.
const mountain = new Mountain(new KnowledgeBase(KNOWLEDGE_FILES));
const rules = mountain.rules();
Expedition.start(mountain.scenario(1, undefined, undefined, false), rules.all);
const physics = rules.physics;
const trail = new Trail(physics.terrain.points.at(-1)?.[0] ?? 0);
const material = new MeshBasicMaterial();
const WIND = new Vector3(0.45, 0, -0.9);

/** A climber's skeleton as the Godot climbers pose it: placed at a spot facing a heading, the rig
 * posed from a stance, the harness and the hands where `ClimberFigure` has them. */
class RigBody implements RopeBody {
  readonly root = new Object3D();
  readonly rig = new ClimberRig();

  place(at: Vector3, heading: number): void {
    this.root.position.copy(at);
    this.root.rotation.set(0, heading, 0, "YXZ");
    this.root.updateMatrixWorld(true);
  }

  hand(side: 0 | 1, into: Vector3): Vector3 {
    const { BONES } = ClimberRig;
    return this.root.localToWorld(
      this.rig.from(side === 0 ? BONES.handL : BONES.handR, 0, -0.085, 0, into),
    );
  }

  fist(side: 0 | 1, into: Vector3): Vector3 {
    const { BONES } = ClimberRig;
    return side === 0
      ? this.rig.from(BONES.handL, 0.038, -0.104, 0, into)
      : this.rig.from(BONES.handR, -0.038, -0.104, 0, into);
  }

  belayLoop(into: Vector3): Vector3 {
    return this.root.localToWorld(this.rig.from(ClimberRig.BONES.pelvis, 0, -0.085, -0.17, into));
  }

  gearLoop(side: 0 | 1, into: Vector3): Vector3 {
    return this.root.localToWorld(
      this.rig.from(ClimberRig.BONES.pelvis, (side * 2 - 1) * 0.165, -0.095, -0.05, into),
    );
  }

  forearm(side: 0 | 1, elbow: Vector3, wrist: Vector3): void {
    const { BONES } = ClimberRig;
    elbow.copy(this.rig.places[side === 0 ? BONES.forearmL : BONES.forearmR] ?? elbow);
    wrist.copy(this.rig.places[side === 0 ? BONES.handL : BONES.handR] ?? wrist);
  }
}

/** Where a wrist goes for a hold: all the way, or the share of the way it says from `free`
 * (`ClimberGait`'s own). */
function held(hold: Hold | null, free: Hold): Hold {
  if (hold === null) {
    return free;
  }
  const share = hold.share ?? 1;
  if (share >= 1) {
    return hold;
  }
  return {
    x: free.x + (hold.x - free.x) * share,
    y: free.y + (hold.y - free.y) * share,
    z: free.z + (hold.z - free.z) * share,
    ...(hold.elbow === undefined ? {} : { elbow: hold.elbow }),
  };
}

/** Where on the rope's chain the physics has a device beside a climber `x` metres along: the
 * chain at that x. */
function onChain(chain: readonly Point[], x: number): Point {
  for (let index = 0; index + 1 < chain.length; index += 1) {
    const a = chain[index]!;
    const b = chain[index + 1]!;
    if ((x >= a.x && x <= b.x) || (x <= a.x && x >= b.x)) {
      const share = Math.abs(b.x - a.x) < 1e-9 ? 0 : (x - a.x) / (b.x - a.x);
      return { x, y: a.y + (b.y - a.y) * share };
    }
  }
  const last = chain.at(-1)!;
  return { x: last.x, y: last.y };
}

/** A scripted climb on line `id`, by a climber with gloves or not, each frame's record and the
 * sounds heard; its heading nudged by `nudge` radians. */
function played(id: string, script: Script, gloved: boolean, nudge: number): { frames: Record<string, unknown>[]; heard: [number, string][] } {
  const world = new RopeWorld();
  const lines = new FixedLines(physics, trail, world, material, material);
  const gloves = gloved ? new RopeGloves(handModel(), material) : null;
  const ropes = new ClimberRopes(
    { hardware: new RopeHardware(), metal: material, rope: material, world, lines, gloves },
    ClimberRopes.COLOURS.player,
    gloved,
  );
  const body = new RigBody();
  const chain = physics.rope(id);
  const frames: Record<string, unknown>[] = [];
  const heard: [number, string][] = [];
  let x = (chain[0]?.x ?? 0) + script.past;
  let t = 0;
  for (let frame = 0; t < script.seconds; frame += 1) {
    const seconds = secondsOf(frame);
    t += seconds;
    const s = scripted(script, t);
    x += s.speed * seconds;
    const y = physics.terrain.height(x);
    const device = onChain(chain, x);
    const view = {
      x,
      y,
      first: s.first ? id : null,
      second: s.second ? id : null,
      firstAt: s.first ? device : null,
      secondAt: s.second ? device : null,
      clipping: s.clipping,
      jumarHeld: s.jumarHeld,
      lowering: s.lowering,
      hanging: s.hanging,
      falling: s.falling,
      hauling: s.hauling,
      haulHeld: s.hauling,
      ladder: null,
      heldBack: s.heldBack ? "jumar" : null,
      dead: false,
      down: false,
      onIce: false,
      carriedBy: null,
      carrying: null,
    } as unknown as ClimberView;
    const spot = trail.place({ x, y }, 0);
    const heading = trail.heading(x) + (s.way > 0 ? 0 : Math.PI) + nudge;
    const at = new Vector3(spot.x, spot.y, spot.z);
    body.place(at, heading + ropes.turn);
    const bending = !s.hanging && !s.lowering;
    const hands = ropes.reach(view, body, seconds, s.way, [null, null], [view.secondAt, view.firstAt], bending);
    const rest = ClimberRig.REST;
    const posed: Stance = ClimberRopes.stooped(
      {
        ...rest,
        wrists: [held(hands.holds[0], rest.wrists[0]), held(hands.holds[1], rest.wrists[1])],
      },
      hands.stoop,
      [hands.holds[0]?.share ?? (hands.holds[0] === null ? 0 : 1), hands.holds[1]?.share ?? (hands.holds[1] === null ? 0 : 1)],
    );
    body.rig.pose(posed, { breath: 0, look: null, sag: 0, grips: hands.grips });
    ropes.hold(view, body);
    lines.live(at);
    world.step(seconds, WIND, 0.3, () => ropes.tie());
    ropes.draw();
    const inside = ropes as unknown as {
      devices: { place: Matrix4; param: number; rope: string | null }[];
      meshes: { gate: Matrix4 & { matrix: Matrix4 }; eight: { matrix: Matrix4; visible: boolean } };
      gloveMeshes: { matrix: Matrix4 }[] | null;
      cowstails: { points: Float32Array }[];
    };
    const meshes = ropes.group.children as unknown as { matrix: Matrix4; visible: boolean }[];
    const gate = meshes[3]!.matrix;
    const eight = meshes[5]!;
    const hold = (h: Hold | null): unknown =>
      h === null
        ? null
        : [d(h.x), d(h.y), d(h.z), h.share === undefined ? null : d(h.share), h.elbow === undefined ? null : v(h.elbow)];
    for (const { hand, kind } of ropes.sounds) {
      heard.push([frame, `${hand}${kind}`]);
    }
    const record: Record<string, unknown> = {
      frame,
      t: d(t),
      x: d(x),
      at: v(at),
      heading: d(heading),
      holds: [hold(hands.holds[0]), hold(hands.holds[1])],
      grips: [d(hands.grips[0]), d(hands.grips[1])],
      stoop: d(hands.stoop),
      turn: d(ropes.turn),
      jobs: ropes.jobs,
      places: ropes.places,
      devices: inside.devices.map((each) => [each.rope, d(each.param), ...m(each.place)]),
      gate: m(gate),
      eight: eight.visible ? m(eight.matrix) : null,
      gloved: [ropes.gloved(0), ropes.gloved(1)],
      gloves: inside.gloveMeshes === null ? null : inside.gloveMeshes.map((glove, side) => (ropes.gloved(side as 0 | 1) ? m(glove.matrix) : null)),
    };
    record["cowstails"] = inside.cowstails.map((cowstail) => floats(cowstail.points));
    frames.push(record);
  }
  return { frames, heard };
}

/** Whether two records of a frame part: a number by more than `within` (a cowstail's 32-bit
 * points by more than a micrometre, past a last bit's flip), anything else at all. */
function parted(a: unknown, b: unknown, within: number): boolean {
  if (typeof a === "number" && typeof b === "number") {
    return Math.abs(a - b) > within;
  }
  if (Array.isArray(a) && Array.isArray(b)) {
    return a.length !== b.length || a.some((each, index) => parted(each, b[index], within));
  }
  return a !== b;
}

/** A scripted climb on line `id`, by a climber with gloves or not, as written down: its script,
 * every `EVERY`th frame's record (each fifth of those with the cowstails' points), every sound
 * heard, and how many frames it keeps to itself within a nanometre when its heading is nudged by
 * 1e-15 of a radian (`steady`): past those, the line it slides on swings it chaotically, and the
 * port can only be checked by what doesn't swing, the hands' jobs and the devices' places. */
function climb(id: string, script: Script, gloved: boolean): Record<string, unknown> {
  const plain = played(id, script, gloved, 0);
  const nudged = played(id, script, gloved, 1e-15);
  let steady = plain.frames.findIndex((record, frame) =>
    Object.keys(record).some((key) =>
      parted(record[key], nudged.frames[frame]?.[key], key === "cowstails" ? 1e-6 : 1e-9),
    ),
  );
  steady = steady < 0 ? plain.frames.length : steady;
  const heardBy = (heard: [number, string][], frame: number): string => JSON.stringify(heard.filter(([at]) => at < frame));
  if (heardBy(plain.heard, steady) !== heardBy(nudged.heard, steady)) {
    throw new Error(`${id}: the sounds part before frame ${steady}`);
  }
  const frames = plain.frames
    .filter((_, frame) => frame % EVERY === 0)
    .map((record, index) => {
      if (index % 5 === 0) {
        return record;
      }
      const { cowstails: _, ...rest } = record;
      return rest;
    });
  console.log(`${gloved ? "gloved" : "bare"} ${JSON.stringify(Object.keys(CLIMBS).find((key) => CLIMBS[key] === script))}: ${plain.frames.length} frames, steady for ${steady}`);
  return { id, gloved, script, every: EVERY, steady, heard: plain.heard, frames };
}

// The first line, on the ground: Pemba, with no gloves of his own drawn, and the player, gloved.
const firstLine = physics.ropes[0]!;
const climbs: Record<string, unknown> = {};
for (const [name, script] of Object.entries(CLIMBS)) {
  climbs[`${name}-bare`] = climb(firstLine, script, false);
  climbs[`${name}-gloved`] = climb(firstLine, script, true);
}

// The hands and feet on a ladder 6 m up a wall, a rung every 28 cm from 14 cm up (#455): from
// below its foot to over its top, each [up, then each limb's up and moving].
const holds = new LadderHolds({ lowest: 0.14, highest: 0.14 + 20 * LadderHolds.SPACING });
const ladder: number[][] = [];
for (let step = 0; step <= 220; step += 1) {
  const up = -0.6 + step * 0.0337;
  ladder.push([d(up), ...holds.limbs(up).flatMap((limb) => [d(limb.up), d(limb.moving)])]);
}

write(OUT, { whole: WHOLE, work: workFrames, ...climbs, ladder });
