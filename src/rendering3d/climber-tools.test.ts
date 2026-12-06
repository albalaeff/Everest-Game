import { BoxGeometry, Group, MeshBasicMaterial, Quaternion, Vector3 } from "three";
import type { Mesh } from "three";
import { describe, expect, it } from "vitest";

import type { Hand } from "../simulation";
import { ClimberTools } from "./climber-tools";
import type { StrikeSink, ToolBody, ToolPick, ToolsFrame } from "./climber-tools";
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

describe("ClimberTools: the hands on the tools, and the ice they strike", () => {
  it("tells the ice once where each pick strikes, the way it goes in, and where one comes out", () => {
    const struck: Vector3[] = [];
    const pulled: Vector3[] = [];
    const ways: Vector3[] = [];
    const drawn = climber(false, {
      struck: (at, into, poor, own) => {
        struck.push(at.clone());
        ways.push(into.clone());
        expect([poor, own]).toEqual([false, false]);
      },
      pulled: (at) => pulled.push(at.clone()),
    });
    run(drawn, [pick("right", 1.9)]);
    run(drawn, [pick("right", 2.2)]);

    expect(struck.map((at) => at.toArray().map((value) => Number(value.toFixed(6))))).toEqual([
      [0.2, 1.9, -0.34],
      [0.2, 2.2, -0.34],
    ]);
    expect(ways[0]?.toArray()).toEqual([0, 0, -1]);
    expect(pulled).toHaveLength(1);
    expect(pulled[0]?.distanceTo(new Vector3(0.2, 1.9, -0.34))).toBeLessThan(1e-6);
  });

  it("comes out of a pick where it is in the ice, however far the climber has gone up since", () => {
    const pulled: Vector3[] = [];
    const drawn = climber(false, {
      struck: () => undefined,
      pulled: (at) => pulled.push(at.clone()),
    });
    run(drawn, [pick("right", 1.9)]);
    drawn.root.position.y = 0.1;
    drawn.root.updateMatrixWorld();
    run(drawn, [pick("right", 2.2)]);

    expect(pulled[0]?.distanceTo(new Vector3(0.2, 1.9, -0.34))).toBeLessThan(1e-6);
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
