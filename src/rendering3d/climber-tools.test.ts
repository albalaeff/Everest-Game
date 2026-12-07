import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import { BoxGeometry, Group, MeshBasicMaterial, Quaternion, Vector3 } from "three";
import type { Mesh } from "three";
import { describe, expect, it } from "vitest";

import type { Hand } from "../simulation";
import { ClimberBody } from "./climber-body";
import { ClimberTools } from "./climber-tools";
import type { Blade, StrikeSink, ToolBody, ToolPick, ToolsFrame } from "./climber-tools";
import { GearModels } from "./gear-models";
import { handModel } from "./testing/hand-model";
import { ToolHands } from "./tool-hand";

/** A tool's look: a stick, its spike at its foot. */
const STICK = new BoxGeometry(0.02, 0.5, 0.02).translate(0, 0.25, 0);
const MATERIAL = new MeshBasicMaterial();

/** The climber's frame, which the tools hang in, and their hands, a little in front of the
 * chest, wherever the tools are; the player's, held in the scanned gloves, with `own`; the ice
 * told of their picks with `ice`. Which of the figure's own hands are hidden, the left and the
 * right. */
function climber(
  own = false,
  ice: StrikeSink | null = null,
): {
  readonly root: Group;
  readonly tools: ClimberTools;
  readonly body: ToolBody;
  readonly hidden: [boolean, boolean];
} {
  const root = new Group();
  const hands = (grip: number): ToolHands | null =>
    own
      ? new ToolHands(
          { ...handModel(), material: MATERIAL },
          grip,
          ToolHands.shaft(STICK, grip),
          MATERIAL,
        )
      : null;
  const tools = new ClimberTools(
    {
      axe: { geometry: STICK, material: MATERIAL, hands: hands(ClimberTools.SHAPES.axe.grip) },
      tool: { geometry: STICK, material: MATERIAL, hands: hands(ClimberTools.SHAPES.tool.grip) },
    },
    root,
    own,
    ice,
  );
  const hidden: [boolean, boolean] = [false, false];
  const body: ToolBody = {
    root,
    hand: (side, into) => into.set(side === 0 ? -0.25 : 0.25, 1.2, -0.2),
    forearm: (side, elbow, wrist) => {
      elbow.set(side === 0 ? -0.3 : 0.3, 1.1, 0);
      wrist.set(side === 0 ? -0.25 : 0.25, 1.2, -0.12);
    },
    hideHand: (side, hide) => {
      hidden[side] = hide;
    },
  };
  return { root, tools, body, hidden };
}

/** A pick of a hand's in the ice down the climber's middle, `y` metres up, the ice square to
 * them. */
const pick = (hand: Hand, y: number, x = 10): ToolPick => ({
  plane: { x, y },
  at: new Vector3(0, y, -0.34),
  across: new Vector3(1, 0, 0),
  into: new Vector3(0, 0, -1),
  hand,
});

/** A blade as the ice was told of it, kept. */
const kept = ({ from, point, flat }: Blade): Blade => ({
  from: from.clone(),
  point: point.clone(),
  flat: flat.clone(),
});

/** Where a blade's line crosses the plane through `on` square to `normal`. */
function crossing({ from, point }: Blade, on: Vector3, normal: Vector3): Vector3 {
  const along = point.clone().sub(from);
  const share = on.clone().sub(from).dot(normal) / along.dot(normal);
  return from.clone().addScaledVector(along, share);
}

/** The points of a mesh in a tool's own frame, the real axe's or the technical tool's. */
function toolPoints(kind: "axe" | "tool"): Vector3[] {
  if (kind === "axe") {
    const file = readFileSync(fileURLToPath(new URL("./gear/gear.bin", import.meta.url)));
    const gear = GearModels.parse(
      file.buffer.slice(file.byteOffset, file.byteOffset + file.byteLength),
    );
    const position = ClimberBody.tool("axe", gear).getAttribute("position");
    return Array.from({ length: position.count }, (_, index) =>
      new Vector3().fromBufferAttribute(position, index),
    );
  }
  const file = readFileSync(new URL("../../public/models/gear/ice-tool.glb", import.meta.url));
  const length = file.readUInt32LE(12);
  const gltf = JSON.parse(file.subarray(20, 20 + length).toString("utf8")) as {
    meshes: { primitives: { attributes: { POSITION: number } }[] }[];
    accessors: { bufferView: number; byteOffset?: number; count: number }[];
    bufferViews: { byteOffset?: number; byteStride?: number }[];
  };
  const bin = file.subarray(20 + length + 8);
  const accessor = gltf.accessors[gltf.meshes[0]?.primitives[0]?.attributes.POSITION ?? 0];
  const view = gltf.bufferViews[accessor?.bufferView ?? 0];
  const start = (view?.byteOffset ?? 0) + (accessor?.byteOffset ?? 0);
  const stride = view?.byteStride ?? 12;
  return Array.from(
    { length: accessor?.count ?? 0 },
    (_, index) =>
      new Vector3(
        bin.readFloatLE(start + index * stride),
        bin.readFloatLE(start + index * stride + 4),
        bin.readFloatLE(start + index * stride + 8),
      ),
  );
}

/** Runs the tools a second on, a frame at a time, with these picks in the ice. */
function run(
  { tools, body }: ReturnType<typeof climber>,
  picks: readonly ToolPick[],
  carried = 2,
): void {
  const frame: ToolsFrame = { picks, poor: false, carried, ready: true };
  for (let time = 0; time < 1; time += 1 / 60) {
    tools.update(1 / 60, frame);
    tools.place(body);
  }
}

/** Where each tool's pick's point is: the axe's, and the second tool's, in the climber's frame. */
function points({ root }: ReturnType<typeof climber>): readonly Vector3[] {
  const meshes = root.children as Mesh[];
  return meshes.map((mesh, index) => {
    const { tip } = index === 0 ? ClimberTools.SHAPES.axe : ClimberTools.SHAPES.tool;
    return new Vector3(tip.x, tip.y, 0).applyQuaternion(mesh.quaternion).add(mesh.position);
  });
}

describe("ClimberTools: each pick where the player looked (#344)", () => {
  it("puts a hand's pick to its own side of the middle, where nothing was aimed", () => {
    const drawn = climber();
    run(drawn, [pick("right", 1.9), pick("left", 1.6)]);
    const [axe, tool] = points(drawn);

    expect(axe?.x).toBeCloseTo(0.2, 3);
    expect(tool?.x).toBeCloseTo(-0.2, 3);
    expect(axe?.y).toBeCloseTo(1.9, 3);
  });

  it("puts it where the player looked as the hand swung, and the next one where they look then", () => {
    const drawn = climber();
    drawn.tools.aimFor("right", 0.32);
    run(drawn, [pick("right", 1.9)]);
    const first = points(drawn)[0]?.x;
    drawn.tools.aimFor("right", 0.05);
    run(drawn, [pick("right", 2.2)]);

    expect(first).toBeCloseTo(0.32, 3);
    expect(points(drawn)[0]?.x).toBeCloseTo(0.05, 3);
  });

  it("reaches only so far across the body, and so far out to the side", () => {
    expect(ClimberTools.reach("left", 0.4)).toBeLessThan(0.15);
    expect(ClimberTools.reach("right", -0.4)).toBeGreaterThan(-0.15);
    expect(ClimberTools.reach("right", 2)).toBeLessThan(0.5);
    expect(ClimberTools.reach(null, -2)).toBe(-ClimberTools.reach(null, 2));
    expect(ClimberTools.reach(null, 0.12)).toBe(0.12);
  });

  it("keeps two picks at one height side by side, the hands' own way round", () => {
    const drawn = climber();
    drawn.tools.aimFor("right", 0);
    run(drawn, [pick("right", 1.9)]);
    drawn.tools.aimFor("left", 0.02);
    run(drawn, [pick("left", 1.95), pick("right", 1.9)]);
    const [axe, tool] = points(drawn);

    expect((axe?.x ?? 0) - (tool?.x ?? 0)).toBeGreaterThan(0.085);
    expect(axe?.x).toBeCloseTo(0, 3);
  });

  it("keeps a pick to the side on the ice, where the climber stands turned to it", () => {
    const drawn = climber();
    const turned = new Vector3(Math.cos(0.3), 0, Math.sin(0.3));
    drawn.tools.aimFor("right", 0.3);
    run(drawn, [{ ...pick("right", 1.9), across: turned }]);
    const [axe] = points(drawn);

    expect(axe?.x).toBeCloseTo(0.3 * Math.cos(0.3), 3);
    expect(axe?.z).toBeCloseTo(-0.34 + 0.3 * Math.sin(0.3), 1);
  });

  it("puts the axe alone in whichever hand swung it, where the player looked", () => {
    const drawn = climber();
    drawn.tools.aimFor("left", -0.3);
    run(drawn, [pick("left", 1.9)], 1);

    expect(points(drawn)[0]?.x).toBeCloseTo(-0.3, 3);
  });
});

describe("ClimberTools: the hands on the tools, and the ice they strike", () => {
  it("tells the ice once along each blade that strikes it, which crosses the ice where the blade goes in, a little above the pick's point; and along one that comes out", () => {
    const struck: Blade[] = [];
    const pulled: Blade[] = [];
    const drawn = climber(false, {
      struck: (blade, poor, own) => {
        struck.push(kept(blade));
        expect([poor, own]).toEqual([false, false]);
      },
      pulled: (blade) => pulled.push(kept(blade)),
    });
    run(drawn, [pick("right", 1.9)]);
    run(drawn, [pick("right", 2.2)]);
    const FACE = new Vector3(0, 0, 1);
    const [first, second] = struck.map((blade) => crossing(blade, new Vector3(0, 0, -0.34), FACE));

    expect(struck).toHaveLength(2);
    expect(first?.x).toBeCloseTo(0.2, 6);
    expect(first?.y).toBeGreaterThan(1.9 + 0.005);
    expect(first?.y).toBeLessThan(1.9 + 0.035);
    expect(second?.y).toBeCloseTo((first?.y ?? 0) + 0.3, 6);
    // The blade's point in the ice, coming down into it, its flat square across the face.
    expect(struck[0]?.point.z).toBeLessThan(-0.34);
    expect(struck[0]?.from.z).toBeGreaterThan(-0.34);
    expect(struck[0]?.from.y).toBeGreaterThan(struck[0]?.point.y ?? 0);
    expect(Math.abs(struck[0]?.flat.x ?? 0)).toBeCloseTo(1, 6);
    // Out of the ice where it went in.
    expect(pulled).toHaveLength(1);
    const out = crossing(pulled[0] as Blade, new Vector3(0, 0, -0.34), FACE);
    expect(out.distanceTo(first ?? new Vector3())).toBeLessThan(1e-6);
  });

  it("comes out of a pick where it is in the ice, however far the climber has gone up since", () => {
    const struck: Blade[] = [];
    const pulled: Blade[] = [];
    const drawn = climber(false, {
      struck: (blade) => struck.push(kept(blade)),
      pulled: (blade) => pulled.push(kept(blade)),
    });
    run(drawn, [pick("right", 1.9)]);
    drawn.root.position.y = 0.1;
    drawn.root.updateMatrixWorld();
    run(drawn, [pick("right", 2.2)]);
    const FACE = new Vector3(0, 0, 1);
    const went = crossing(struck[0] as Blade, new Vector3(0, 0, -0.34), FACE);
    const came = crossing(pulled[0] as Blade, new Vector3(0, 0, -0.34), FACE);

    expect(came.distanceTo(went)).toBeLessThan(1e-6);
  });

  it("plants a pick over a face's lip down into the ground there, and tells the ice so", () => {
    const struck: Blade[] = [];
    const drawn = climber(false, {
      struck: (blade) => struck.push(kept(blade)),
      pulled: () => undefined,
    });
    const overTheLip: ToolPick = {
      ...pick("right", 1.6),
      at: new Vector3(0, 1.6, -0.75),
      into: new Vector3(0, -1, 0),
    };
    run(drawn, [overTheLip]);
    const blade = struck[0] as Blade;
    const went = crossing(blade, new Vector3(0, 1.6, 0), new Vector3(0, 1, 0));
    const [axe] = points(drawn);

    expect(struck).toHaveLength(1);
    expect(blade.from.y).toBeGreaterThan(1.6);
    expect(blade.point.y).toBeLessThan(1.6);
    expect(went.x).toBeCloseTo(0.2, 6);
    expect(went.distanceTo(new Vector3(0.2, 1.6, -0.75))).toBeLessThan(0.04);
    expect(axe?.y).toBeLessThan(1.6);
  });

  it("finds the way into the ice at a pick: into a face, the way the ground rises past it; down into the ground over its lip; square into a slope", () => {
    const wall = (x: number): number => (x < 20 ? 0 : 6);
    const down = (x: number): number => (x < 20 ? 6 : 0);
    const slope = (x: number): number => 0.5 * x;

    expect(ClimberTools.intoIce(wall, { x: 20, y: 3 })).toEqual({ x: 1, y: 0 });
    expect(ClimberTools.intoIce(down, { x: 20, y: 3 })).toEqual({ x: -1, y: 0 });
    expect(ClimberTools.intoIce(wall, { x: 20.4, y: 6 })).toEqual({ x: 0, y: -1 });
    const into = ClimberTools.intoIce(slope, { x: 4, y: 2 });
    expect(into.x).toBeCloseTo(1 / Math.sqrt(5), 6);
    expect(into.y).toBeCloseTo(-2 / Math.sqrt(5), 6);
  });

  it("knows each tool's blade off its mesh: its point the pick's furthest out, and the blade's middle five centimetres back", () => {
    for (const kind of ["axe", "tool"] as const) {
      const { tip, blade } = ClimberTools.SHAPES[kind];
      const all = toolPoints(kind);
      const furthest = all.reduce((best, point) => (point.x > best.x ? point : best));
      const across = all.filter(
        (point) => Math.abs(point.x - blade.x) < 0.004 && Math.abs(point.y - blade.y) < 0.03,
      );
      const low = Math.min(...across.map(({ y }) => y));
      const high = Math.max(...across.map(({ y }) => y));

      expect(furthest.x).toBeCloseTo(tip.x, 2);
      expect(furthest.y).toBeCloseTo(tip.y, 2);
      expect(Math.hypot(tip.x - blade.x, tip.y - blade.y)).toBeCloseTo(0.055, 2);
      expect(low).toBeLessThan(blade.y);
      expect(high).toBeGreaterThan(blade.y);
      expect(Math.abs((low + high) / 2 - blade.y)).toBeLessThan(0.004);
    }
  });

  it("holds the player's tools in the scanned gloves, the figure's own hands hidden till they're put away", () => {
    const drawn = climber(true);
    run(drawn, [pick("right", 1.9), pick("left", 1.6)]);
    const gloved = drawn.hidden.slice();
    drawn.tools.stowed();

    expect(gloved).toEqual([true, true]);
    expect(drawn.hidden).toEqual([false, false]);
  });

  it("brings the player's wrist to where the glove's is on the tool, the elbow down its forearm", () => {
    const drawn = climber(true);
    run(drawn, [pick("right", 1.9)]);
    const [, right] = drawn.tools.update(1 / 60, {
      picks: [pick("right", 1.9)],
      poor: false,
      carried: 2,
      ready: true,
    });
    const axe = (drawn.root.children as Mesh[])[0];
    const grip = new Vector3(0, ClimberTools.SHAPES.axe.grip, 0)
      .applyQuaternion(axe?.quaternion ?? new Quaternion())
      .add(axe?.position ?? new Vector3());

    expect(right?.elbow?.y).toBeLessThan(0);
    expect(right?.y).toBeLessThan(grip.y);
    expect(new Vector3(right?.x, right?.y, right?.z).distanceTo(grip)).toBeLessThan(0.15);
    expect(right?.share).toBe(1);
  });
});
