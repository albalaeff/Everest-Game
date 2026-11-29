import { Quaternion, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { HandTool } from "./hand-tools";
import type { ToolPose, ToolShape } from "./hand-tools";

/** A tool half a metre long, gripped 8 cm up its shaft, its pick's point 14 cm out and 37 cm up. */
const SHAPE: ToolShape = { grip: 0.08, tip: { x: 0.14, y: 0.37 } };
/** The ice in front of the climber, and a pick in it above their right shoulder. */
const WALL = new Vector3(0, 0, -1);
const PICK = { at: new Vector3(0.2, 1.9, -0.34), poor: false };

/** A pose to fill. */
const pose = (): ToolPose => ({ grip: new Vector3(), turn: new Quaternion() });

/** Where a point of the tool's own frame is in the climber's, for a pose. */
const placed = ({ grip, turn }: ToolPose, x: number, y: number): Vector3 =>
  new Vector3(x, y - SHAPE.grip, 0).applyQuaternion(turn).add(grip);

/** Runs a tool `seconds` on, a frame at a time: how many times its pick struck the ice. */
function run(tool: HandTool, seconds: number): number {
  let hits = 0;
  for (let time = 0; time < seconds; time += 1 / 60) {
    tool.advance(1 / 60);
    tool.pose(WALL, pose());
    hits += tool.hit ? 1 : 0;
  }
  return hits;
}

/** A tool in the right hand, drawn off the pack. */
function inHand(): HandTool {
  const tool = new HandTool("axe", 1, SHAPE);
  tool.draw();
  run(tool, 1);
  return tool;
}

describe("HandTool", () => {
  it("is on the pack, unseen, until it's drawn into the hand", () => {
    const tool = new HandTool("axe", 1, SHAPE);

    expect(tool.where).toBe("pack");
    expect(tool.pose(WALL, pose())).toBeNull();
    expect(inHand().pose(WALL, pose())).not.toBeNull();
    expect(inHand().where).toBe("hand");
  });

  it("swings into a pick once: its point a little into the ice there", () => {
    const tool = inHand();
    tool.swingTo(PICK);
    const hits = run(tool, 1);
    const held = tool.pose(WALL, pose());

    expect(hits).toBe(1);
    expect(tool.where).toBe("ice");
    expect(held).not.toBeNull();
    const tip = placed(held ?? pose(), SHAPE.tip.x, SHAPE.tip.y);
    expect(tip.x).toBeCloseTo(0.2, 6);
    expect(tip.y).toBeCloseTo(1.9, 6);
    expect(tip.z).toBeLessThan(-0.34);
    expect(tip.z).toBeGreaterThan(-0.4);
  });

  it("hangs its shaft under its head in the ice, the grip out from the ice and below the pick", () => {
    const tool = inHand();
    tool.swingTo(PICK);
    run(tool, 1);
    const held = tool.pose(WALL, pose()) ?? pose();
    const head = placed(held, 0, 0.5);

    expect(held.grip.y).toBeLessThan(1.9 - 0.2);
    expect(held.grip.z).toBeGreaterThan(head.z);
  });

  it("cocks behind the head before it strikes: its head back over the shoulder", () => {
    const tool = inHand();
    tool.swingTo(PICK);
    run(tool, 0.14);
    const cocked = tool.pose(WALL, pose()) ?? pose();
    const head = placed(cocked, 0, 0.5);

    expect(cocked.grip.y).toBeGreaterThan(1.6);
    expect(head.z).toBeGreaterThan(cocked.grip.z);
  });

  it("is drawn off the pack on its way into a pick swung from there", () => {
    const tool = new HandTool("tool", -1, SHAPE);
    tool.swingTo(PICK);
    const hits = run(tool, 1.2);

    expect(hits).toBe(1);
    expect(tool.where).toBe("ice");
  });

  it("levers out of the pick it's in and strikes the next once", () => {
    const tool = inHand();
    tool.swingTo(PICK);
    run(tool, 1);
    tool.swingTo({ at: new Vector3(0.2, 2.3, -0.34), poor: false });
    run(tool, 0.05);
    const levering = tool.where;
    const hits = run(tool, 1);
    const held = tool.pose(WALL, pose()) ?? pose();

    expect(levering).toBe("ice");
    expect(hits).toBe(1);
    expect(placed(held, SHAPE.tip.x, SHAPE.tip.y).y).toBeCloseTo(2.3, 6);
  });

  it("goes on to a new pick that comes before it has struck, striking once", () => {
    const tool = inHand();
    tool.swingTo(PICK);
    run(tool, 0.08);
    tool.swingTo({ at: new Vector3(0.2, 2, -0.34), poor: false });
    const hits = run(tool, 1);

    expect(hits).toBe(1);
    expect(placed(tool.pose(WALL, pose()) ?? pose(), SHAPE.tip.x, SHAPE.tip.y).y).toBeCloseTo(2, 6);
  });

  it("comes out into the hand when its pick goes from the ice with no swing, and onto the pack when stowed", () => {
    const tool = inHand();
    tool.swingTo(PICK);
    run(tool, 1);
    tool.release();
    run(tool, 1);
    const released = tool.where;
    tool.stow();
    run(tool, 1);

    expect(released).toBe("hand");
    expect(tool.where).toBe("pack");
    expect(tool.pose(WALL, pose())).toBeNull();
  });

  it("holds the left hand's the right's mirror", () => {
    const right = inHand();
    const left = new HandTool("tool", -1, SHAPE);
    left.draw();
    run(left, 1);

    expect(left.pose(WALL, pose())?.grip.x).toBeCloseTo(
      -(right.pose(WALL, pose())?.grip.x ?? 0),
      9,
    );
  });
});
