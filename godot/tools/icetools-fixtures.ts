/**
 * Records what today's 3D game makes of the ice tools, for the Godot port to be checked against
 * (#456): each tool's moves frame by frame (`HandTool`), both tools on a climber told of their picks
 * (`ClimberTools`: the hands' holds, where each tool is drawn, the strikes on the ice), where a look
 * meets the ground (`IceAim`), how high up a face a pick goes for how far up the climber looks
 * (`IceReach`), the eyes' jolt (`StrikeKick`), and the ways into the ice and the hands' reach. The C#
 * tests (`godot/tests/IceTools`) read `godot/tests/IceTools/icetools.json` and compare.
 *
 * From the repository's root:
 *   npx esbuild godot/tools/icetools-fixtures.ts --bundle --platform=node --format=esm \
 *     --outfile=/tmp/icetools-fixtures.mjs && node /tmp/icetools-fixtures.mjs
 */
import { readFileSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";

import { BufferAttribute, BufferGeometry, Group, MeshBasicMaterial, Object3D, Quaternion, Vector3 } from "three";

import { Terrain } from "../../src/physics";
import type { Point } from "../../src/physics";
import type { Hand } from "../../src/simulation";
import { ClimberBody } from "../../src/rendering3d/climber-body";
import { ClimberTools } from "../../src/rendering3d/climber-tools";
import type { Blade, ToolBody, ToolPick } from "../../src/rendering3d/climber-tools";
import { HandTool } from "../../src/rendering3d/hand-tools";
import type { PickSeen, ToolKind, ToolPose } from "../../src/rendering3d/hand-tools";
import { IceAim } from "../../src/rendering3d/ice-aim";
import { IceReach } from "../../src/rendering3d/ice-reach";
import type { Bite } from "../../src/rendering3d/ice-reach";
import { GearModels } from "../../src/rendering3d/gear-models";
import { StrikeKick } from "../../src/rendering3d/ice-strikes";
import { ToolHands } from "../../src/rendering3d/tool-hand";

const OUT = resolve(process.cwd(), "godot/tests/IceTools/icetools.json");

/** A number kept to nine figures: enough to check to a millionth. */
function n(value: number): number {
  return Number.isFinite(value) ? Number(value.toPrecision(9)) : value;
}

function v(at: { x: number; y: number; z: number }): number[] {
  return [n(at.x), n(at.y), n(at.z)];
}

function q(turn: Quaternion): number[] {
  return [n(turn.x), n(turn.y), n(turn.z), n(turn.w)];
}

const FRAME = 1 / 60;
const WALL = new Vector3(0, 0, -1);

/** A tool's state this frame, as the C# test reads it back. */
function toolState(tool: HandTool): unknown {
  const pose: ToolPose = { grip: new Vector3(), turn: new Quaternion() };
  const posed = tool.pose(WALL, pose);
  const settled = tool.settled(WALL, { grip: new Vector3(), turn: new Quaternion() });
  return {
    where: tool.where,
    shown: tool.shown,
    moving: tool.moving,
    hit: tool.hit,
    out: tool.pulledOut === null ? null : v(tool.pulledOut.at),
    holding: n(tool.holding),
    pinned: n(tool.pinned),
    swinging: n(tool.swinging),
    loading: n(tool.loading),
    grip: posed === null ? null : v(posed.grip),
    turn: posed === null ? null : q(posed.turn),
    settled: settled === null ? null : [...v(settled.grip), ...q(settled.turn)],
  };
}

/** One of the scripted runs of a tool: what's done to it at which frame, and its state each frame. */
type Act =
  | { at: number; do: "draw" | "stow" | "release" }
  | { at: number; do: "swing" | "stay"; pick: { at: number[]; poor: boolean; into?: number[] } }
  | { at: number; do: "leave"; to: number[]; into?: number[] };

function pickOf(seen: { at: number[]; poor: boolean; into?: number[] }): PickSeen {
  const [x = 0, y = 0, z = 0] = seen.at;
  const into = seen.into;
  return into === undefined
    ? { at: new Vector3(x, y, z), poor: seen.poor }
    : { at: new Vector3(x, y, z), poor: seen.poor, into: new Vector3(into[0], into[1], into[2]) };
}

function runTool(kind: ToolKind, side: 1 | -1, frames: number, acts: readonly Act[]): unknown {
  const tool = new HandTool(kind, side, ClimberTools.SHAPES[kind]);
  const states: unknown[] = [];
  for (let frame = 0; frame < frames; frame += 1) {
    for (const act of acts.filter(({ at }) => at === frame)) {
      switch (act.do) {
        case "draw":
          tool.draw();
          break;
        case "stow":
          tool.stow();
          break;
        case "release":
          tool.release();
          break;
        case "swing":
          tool.swingTo(pickOf(act.pick));
          break;
        case "stay":
          tool.stayIn(pickOf(act.pick));
          break;
        case "leave": {
          const [x = 0, y = 0, z = 0] = act.to;
          const into = act.into;
          tool.leaveFrom(
            new Vector3(x, y, z),
            into === undefined ? undefined : new Vector3(into[0], into[1], into[2]),
          );
          break;
        }
      }
    }
    tool.advance(FRAME);
    states.push(toolState(tool));
  }
  return { kind, side, frames, acts, states };
}

const toolRuns = [
  // Off the pack straight into the ice, a second pick higher, then levered out and stowed.
  runTool("axe", 1, 150, [
    { at: 0, do: "swing", pick: { at: [0.2, 1.9, -0.34], poor: false } },
    { at: 50, do: "stay", pick: { at: [0.2, 1.88, -0.34], poor: false } },
    { at: 60, do: "swing", pick: { at: [0.18, 2.2, -0.36], poor: true } },
    { at: 62, do: "leave", to: [0.2, 1.7, -0.34] },
    { at: 105, do: "release" },
    { at: 140, do: "stow" },
  ]),
  // Drawn into the hand, then swung from it into a pick over a lip, down into the ground.
  runTool("tool", -1, 120, [
    { at: 0, do: "draw" },
    { at: 40, do: "swing", pick: { at: [-0.22, 1.6, -0.6], poor: false, into: [0, -1, 0] } },
    { at: 50, do: "swing", pick: { at: [-0.25, 1.65, -0.62], poor: false, into: [0, -0.8, -0.6] } },
    { at: 95, do: "release" },
    { at: 100, do: "leave", to: [-0.25, 1.5, -0.5], into: [0, -1, 0] },
  ]),
];

/** A body for the tools, its arms where today's figure has them standing on a face. */
class Body implements ToolBody {
  readonly root = new Object3D();
  private readonly hands: [Vector3, Vector3] = [
    new Vector3(-0.28, 1.6, -0.25),
    new Vector3(0.28, 1.6, -0.25),
  ];
  hidden: [boolean, boolean] = [false, false];

  hand(side: 0 | 1, into: Vector3): Vector3 {
    return this.root.localToWorld(into.copy(this.hands[side]));
  }

  forearm(side: 0 | 1, elbow: Vector3, wrist: Vector3): void {
    const sign = side === 0 ? -1 : 1;
    elbow.set(0.3 * sign, 1.35, -0.1);
    wrist.set(0.27 * sign, 1.56, -0.22);
  }

  shoulder(side: 0 | 1, into: Vector3): Vector3 {
    return into.set((side === 0 ? -1 : 1) * 0.19, 1.43, 0.03);
  }

  hideHand(side: 0 | 1, hidden: boolean): void {
    this.hidden[side] = hidden;
  }
}

/** Gloves of today's shape on a tool, the wrist and the forearm's way as given: the scan itself
 * isn't needed to check where the tools put the hands. */
function gloves(wrist: number[], forearm: number[]): ToolHands {
  const [wx = 0, wy = 0, wz = 0] = wrist;
  const [fx = 0, fy = 0, fz = 0] = forearm;
  const right = { wrist: new Vector3(wx, wy, wz), forearm: new Vector3(fx, fy, fz).normalize() };
  const left = {
    wrist: new Vector3(wx, wy, -wz),
    forearm: new Vector3(fx, fy, -fz).normalize(),
  };
  return {
    gloves: [left, right],
    hand: () => new Group(),
  } as unknown as ToolHands;
}

const GLOVES = {
  axe: { wrist: [-0.012, 0.1, 0.02], forearm: [0.55, -0.8, 0.1] },
  tool: { wrist: [-0.01, 0.13, 0.018], forearm: [0.6, -0.75, 0.12] },
};

/** A climber's tools told a run of frames: their picks, poor or not, carried, ready; and what they
 * did each frame. */
function runClimber(own: boolean): unknown {
  const parent = new Object3D();
  parent.position.set(2, 3, -40);
  parent.quaternion.setFromAxisAngle(new Vector3(0, 1, 0), 0.3);
  parent.updateMatrixWorld();
  const look = { geometry: new BufferGeometry(), material: new MeshBasicMaterial() };
  const struck: unknown[] = [];
  const sink = {
    struck(blade: Blade, poor: boolean): void {
      struck.push({ struck: true, poor, ...bladeOf(blade) });
    },
    pulled(blade: Blade): void {
      struck.push({ struck: false, poor: false, ...bladeOf(blade) });
    },
  };
  const looks = {
    axe: { ...look, hands: gloves(GLOVES.axe.wrist, GLOVES.axe.forearm) },
    tool: { ...look, hands: gloves(GLOVES.tool.wrist, GLOVES.tool.forearm) },
  };
  const tools = new ClimberTools(looks, parent, own, sink);
  const body = new Body();
  body.root.position.copy(parent.position);
  body.root.quaternion.copy(parent.quaternion);
  body.root.updateMatrixWorld();
  const pick = (
    x: number,
    y: number,
    hand: Hand,
    at: number[],
    into: number[] = [0, 0, -1],
  ): ToolPick => ({
    plane: { x, y },
    at: new Vector3(at[0], at[1], at[2]),
    across: new Vector3(1, 0, 0),
    into: new Vector3(into[0], into[1], into[2]).normalize(),
    hand,
  });
  const script: { from: number; picks: ToolPick[]; poor: boolean; ready: boolean; aim?: [Hand, number] }[] = [
    { from: 0, picks: [], poor: false, ready: true },
    { from: 30, picks: [pick(64, 1.9, "right", [0, 1.9, -0.34])], poor: false, ready: true, aim: ["right", 0.3] },
    {
      from: 80,
      picks: [pick(64, 2.1, "left", [0, 2.1, -0.34]), pick(64, 1.9, "right", [0, 1.9, -0.34])],
      poor: true,
      ready: true,
      aim: ["left", -0.05],
    },
    {
      from: 140,
      picks: [pick(64, 2.4, "right", [0, 1.95, -0.34]), pick(64, 2.1, "left", [0, 1.75, -0.34])],
      poor: false,
      ready: true,
    },
    // Climbed up past the lower pick: it's out of the arm's reach below the shoulder.
    {
      from: 200,
      picks: [pick(64, 2.4, "right", [0, 1.6, -0.34]), pick(64, 2.1, "left", [0, 0.5, -0.34])],
      poor: false,
      ready: true,
    },
    // Over the lip, into the ground at the top.
    {
      from: 240,
      picks: [pick(64.3, 3, "right", [0, 1.4, -0.6], [0, -1, 0])],
      poor: false,
      ready: true,
    },
    { from: 300, picks: [], poor: false, ready: false },
  ];
  const frames: unknown[] = [];
  for (let frame = 0; frame < 420; frame += 1) {
    const step = [...script].reverse().find(({ from }) => from <= frame);
    if (step === undefined) {
      continue;
    }
    if (step.from === frame && step.aim !== undefined) {
      tools.aimFor(step.aim[0], step.aim[1]);
    }
    struck.length = 0;
    const holds = tools.update(FRAME, {
      picks: step.picks,
      poor: step.poor,
      carried: 2,
      ready: step.ready,
    });
    tools.place(body);
    const meshes = (parent.children as Object3D[]).slice(0, 2).map((mesh) => ({
      shown: mesh.visible,
      at: v(mesh.position),
      turn: q(mesh.quaternion),
    }));
    frames.push({
      holds: holds.map((hold) =>
        hold === null
          ? null
          : {
              at: v(hold),
              elbow: hold.elbow === undefined ? null : v(hold.elbow),
              share: hold.share === undefined ? null : n(hold.share),
            },
      ),
      swinging: n(tools.swinging),
      axeOut: tools.axeOut,
      meshes,
      hidden: [...body.hidden],
      strikes: [...struck],
    });
  }
  return {
    own,
    root: { at: v(parent.position), turn: q(parent.quaternion) },
    gloves: GLOVES,
    body: {
      hands: [
        [-0.28, 1.6, -0.25],
        [0.28, 1.6, -0.25],
      ],
    },
    script: script.map(({ from, picks, poor, ready, aim }) => ({
      from,
      poor,
      ready,
      aim: aim ?? null,
      picks: picks.map((one) => ({
        plane: [one.plane.x, one.plane.y],
        at: v(one.at),
        across: v(one.across),
        into: v(one.into),
        hand: one.hand,
      })),
    })),
    frames,
  };
}

function bladeOf(blade: Blade): unknown {
  return { from: v(blade.from), point: v(blade.point), flat: v(blade.flat) };
}

// A ground with a face of ice: flat, a 3 m wall, a slope back, a second wall down.
const GROUND: [number, number][] = [
  [0, 0],
  [10, 0.5],
  [10.4, 1.5],
  [10.6, 3.5],
  [11, 3.6],
  [16, 4],
  [16.3, 2.2],
  [16.5, 0.4],
  [22, 0],
];
const terrain = new Terrain(GROUND);

const aims: unknown[] = [];
const aim = new IceAim(terrain);
for (const [near, ex, ey, angle] of [
  [9.5, 9.6, 1.7, 0.2],
  [9.5, 9.6, 1.7, 0.6],
  [9.5, 9.6, 1.7, 1.2],
  [9.5, 9.6, 1.7, -0.6],
  [10.2, 10.0, 2.6, 0.9],
  [16, 15.7, 5.6, -1.2],
  [3, 3, 1.6, 0.1],
]) {
  const look: Point = { x: Math.cos(angle ?? 0), y: Math.sin(angle ?? 0) };
  const eye: Point = { x: ex ?? 0, y: ey ?? 0 };
  const gazed = aim.gaze(near ?? 0, eye, look);
  aims.push({
    near,
    eye: [eye.x, eye.y],
    look: [n(look.x), n(look.y)],
    gazed:
      gazed === null ? null : [n(gazed.x), n(gazed.y), n(gazed.along), n(gazed.distance)],
    over: aim.over(eye, look, terrain.point(terrain.corners[3] ?? 0)),
  });
}

// A pick bites soundly up to 2.4 m over the feet, poorly above that (full stretch), and poorly in a
// brittle band between 1.9 m and 2.1 m high on the face; over the lip soundly.
function biteAt(at: Point, feet: number): Bite {
  const rise = at.y - feet;
  if (rise < 0.85 || rise > 2.65) {
    return null;
  }
  if (at.y > 3.55) {
    return "sound";
  }
  if (rise > 2.4 || (at.y > 1.9 && at.y < 2.1)) {
    return "poor";
  }
  return "sound";
}

const reaches: unknown[] = [];
const face = { foot: terrain.corners[1] ?? 0, top: terrain.corners[3] ?? 0 };
for (const feet of [0.5, 1.0, 1.6]) {
  const reach = new IceReach({ point: (along) => terrain.point(along), bite: (at) => biteAt(at, feet) });
  for (const pitch of [-0.6, -0.35, 0, 0.2, 0.3, 0.5, 0.8, 0.95, 1.1, 1.3]) {
    const spot = reach.spot(face, feet, pitch);
    reaches.push({
      feet,
      pitch,
      spot:
        spot === null
          ? null
          : { at: [n(spot.at.x), n(spot.at.y)], along: n(spot.along), bite: spot.bite, over: spot.over },
    });
  }
}

const kicks: unknown[] = [];
{
  const kick = new StrikeKick();
  for (let frame = 0; frame < 40; frame += 1) {
    if (frame === 0) {
      kick.strike(false);
    }
    if (frame === 20) {
      kick.strike(true);
    }
    kick.advance(FRAME);
    kicks.push([n(kick.pitch), n(kick.roll), n(kick.push)]);
  }
}

const intos = [9.99, 10.2, 10.5, 10.8, 13, 16.2, 16.4].map((x) => {
  const ground = terrain.height(x);
  const points = [ground - 0.3, ground, ground + 0.001].map((y) => {
    const way = ClimberTools.intoIce((at) => terrain.height(at), { x, y });
    return [n(y), n(way.x), n(way.y)];
  });
  return { x, points };
});

const reachesOfHands = [-0.6, -0.2, 0, 0.05, 0.2, 0.6].map((aside) => [
  aside,
  n(ClimberTools.reach("left", aside)),
  n(ClimberTools.reach("right", aside)),
  n(ClimberTools.reach(null, aside)),
]);

// The tools' meshes in the hand: the real axe off the pack, summed, and each shaft where the hand
// closes on it, the technical tool's measured on its own model.
function bytesOf(path: string): ArrayBuffer {
  const bytes = readFileSync(resolve(process.cwd(), path));
  return bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength);
}
function sums(geometry: BufferGeometry): Record<string, unknown> {
  const out: Record<string, unknown> = {
    points: geometry.getAttribute("position").count,
    triangles: (geometry.getIndex()?.count ?? geometry.getAttribute("position").count) / 3,
  };
  for (const name of ["position", "normal", "aColor"]) {
    const attribute = geometry.getAttribute(name);
    const total = new Array<number>(attribute.itemSize).fill(0);
    for (let index = 0; index < attribute.count; index += 1) {
      for (let item = 0; item < attribute.itemSize; item += 1) {
        total[item] = (total[item] ?? 0) + attribute.getComponent(index, item);
      }
    }
    out[name] = total.map(n);
  }
  return out;
}
/** The technical tool's model as its GLB has it: its one mesh's places and corners. */
function glbGeometry(path: string): BufferGeometry {
  const bytes = readFileSync(resolve(process.cwd(), path));
  const length = bytes.readUInt32LE(12);
  const json = JSON.parse(bytes.subarray(20, 20 + length).toString("utf8")) as {
    meshes: { primitives: { attributes: { POSITION: number }; indices: number }[] }[];
    accessors: { bufferView: number; count: number; byteOffset?: number }[];
    bufferViews: { byteOffset?: number }[];
  };
  const bin = 20 + length + 8;
  const read = (accessor: number): { offset: number; count: number } => {
    const { bufferView, count, byteOffset } = json.accessors[accessor]!;
    return { offset: bin + (json.bufferViews[bufferView]!.byteOffset ?? 0) + (byteOffset ?? 0), count };
  };
  const primitive = json.meshes[0]!.primitives[0]!;
  const places = read(primitive.attributes.POSITION);
  const corners = read(primitive.indices);
  const position = new Float32Array(places.count * 3);
  for (let at = 0; at < position.length; at += 1) {
    position[at] = bytes.readFloatLE(places.offset + 4 * at);
  }
  const index = new Uint16Array(corners.count);
  for (let at = 0; at < index.length; at += 1) {
    index[at] = bytes.readUInt16LE(corners.offset + 2 * at);
  }
  const geometry = new BufferGeometry();
  geometry.setAttribute("position", new BufferAttribute(position, 3));
  geometry.setIndex(new BufferAttribute(index, 1));
  return geometry;
}
const gearFile = GearModels.together(
  ["src/rendering3d/gear/gear.bin", "src/rendering3d/gear/pack.bin"].map((path) =>
    GearModels.parse(bytesOf(path)),
  ),
);
const axeGeometry = ClimberBody.tool("axe", gearFile);
const toolGeometry = glbGeometry("public/models/gear/ice-tool.glb");
const shaftOf = (geometry: BufferGeometry, kind: ToolKind): number[] => {
  const { middle, width, depth } = ToolHands.shaft(geometry, ClimberTools.SHAPES[kind].grip);
  return [n(middle), n(width), n(depth)];
};
const models = {
  axe: sums(axeGeometry),
  axeShaft: shaftOf(axeGeometry, "axe"),
  toolPoints: toolGeometry.getAttribute("position").count,
  toolShaft: shaftOf(toolGeometry, "tool"),
};

writeFileSync(
  OUT,
  `${JSON.stringify(
    {
      ground: GROUND,
      face,
      tools: toolRuns,
      climbers: [runClimber(true), runClimber(false)],
      aims,
      reaches,
      kicks,
      intos,
      handReach: reachesOfHands,
      models,
    },
    null,
    0,
  )}\n`,
);
console.log(`Wrote ${OUT}`);
