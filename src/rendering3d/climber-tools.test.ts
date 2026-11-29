import { BoxGeometry, Group, MeshBasicMaterial, Vector3 } from "three";
import type { Mesh } from "three";
import { describe, expect, it } from "vitest";

import type { Hand } from "../simulation";
import { ClimberTools } from "./climber-tools";
import type { ToolBody, ToolPick, ToolsFrame } from "./climber-tools";

/** The climber's frame, which the tools hang in, and their hands, a little in front of the
 * chest, wherever the tools are. */
function climber(): {
  readonly root: Group;
  readonly tools: ClimberTools;
  readonly body: ToolBody;
} {
  const root = new Group();
  const look = { geometry: new BoxGeometry(0.02, 0.5, 0.02), material: new MeshBasicMaterial() };
  const tools = new ClimberTools({ axe: look, tool: look }, root);
  const body: ToolBody = {
    root,
    hand: (side, into) => into.set(side === 0 ? -0.25 : 0.25, 1.2, -0.2),
  };
  return { root, tools, body };
}

/** A pick of a hand's in the ice down the climber's middle, `y` metres up, the ice square to
 * them. */
const pick = (hand: Hand, y: number, x = 10): ToolPick => ({
  plane: { x, y },
  at: new Vector3(0, y, -0.34),
  across: new Vector3(1, 0, 0),
  hand,
});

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
