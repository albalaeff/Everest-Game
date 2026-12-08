import { Quaternion, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { HandTool } from "./hand-tools";
import type { ToolPose, ToolShape } from "./hand-tools";

/** A tool half a metre long, gripped 8 cm up its shaft, its pick's point 14 cm out and 37 cm up,
 * its blade dropping to it. */
const SHAPE: ToolShape = { grip: 0.08, tip: { x: 0.14, y: 0.37 }, blade: { x: 0.09, y: 0.395 } };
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

  it("goes down into the ground over a face's lip, its shaft lying back over it towards the climber", () => {
    const tool = inHand();
    const DOWN = new Vector3(0, -1, 0);
    tool.swingTo({ at: new Vector3(0.2, 1.6, -0.75), poor: false, into: DOWN });
    const hits = run(tool, 1);
    const held = tool.pose(WALL, pose()) ?? pose();
    const tip = placed(held, SHAPE.tip.x, SHAPE.tip.y);
    const blade = placed(held, SHAPE.blade.x, SHAPE.blade.y);
    const head = placed(held, 0, 0.5);

    expect(hits).toBe(1);
    // Its point a little down in the ground, the blade above it, coming down into it.
    expect(tip.x).toBeCloseTo(0.2, 6);
    expect(tip.z).toBeCloseTo(-0.75, 6);
    expect(tip.y).toBeLessThan(1.6);
    expect(tip.y).toBeGreaterThan(1.55);
    expect(blade.y).toBeGreaterThan(1.6);
    // The shaft out over the ground behind the head, towards the climber, the grip a little
    // above the head.
    expect(held.grip.z).toBeGreaterThan(head.z + 0.2);
    expect(held.grip.y).toBeGreaterThan(head.y);
    expect(held.grip.y).toBeLessThan(head.y + 0.15);
  });

  it("is pulled back up out of the ground over a lip, the way its pick went in", () => {
    const tool = inHand();
    const DOWN = new Vector3(0, -1, 0);
    tool.swingTo({ at: new Vector3(0.2, 1.6, -0.75), poor: false, into: DOWN });
    run(tool, 1);
    const planted = (tool.pose(WALL, pose()) ?? pose()).grip.clone();
    tool.swingTo({ at: new Vector3(0.2, 2.3, -0.34), poor: false });
    // Levered and rocked, then pulled.
    run(tool, 0.07 + 0.12 + 0.09);
    const pulled = (tool.pose(WALL, pose()) ?? pose()).grip;

    expect(pulled.y - planted.y).toBeGreaterThan(0.05);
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

  it("has the climber up on their front points for its swing: rising as it's drawn back, all the way as it strikes, sinking back as it bites, and none at rest (#372)", () => {
    const tool = inHand();
    const resting = tool.swinging;
    tool.swingTo(PICK);
    const through: number[] = [];
    let struckAt = -1;
    for (let frame = 0; frame < 60; frame += 1) {
      tool.advance(1 / 60);
      tool.pose(WALL, pose());
      through.push(tool.swinging);
      if (tool.hit && struckAt < 0) {
        struckAt = frame;
      }
    }

    expect(resting).toBe(0);
    expect(struckAt).toBeGreaterThan(0);
    // Up all the way by the strike, from nothing, never jumping.
    expect(through[struckAt]).toBeGreaterThan(0.9);
    expect(through[0]).toBeLessThan(0.3);
    for (let frame = 1; frame < through.length; frame += 1) {
      expect(Math.abs((through[frame] ?? 0) - (through[frame - 1] ?? 0))).toBeLessThan(0.25);
    }
    // Back down once the pick has bitten and settled.
    expect(tool.swinging).toBe(0);
  });

  it("comes out of the pick it's in, there, not at the next: lifted and rocked about its point, backing out", () => {
    const tool = inHand();
    tool.swingTo(PICK);
    run(tool, 1);
    const planted = placed(tool.pose(WALL, pose()) ?? pose(), SHAPE.tip.x, SHAPE.tip.y);
    tool.swingTo({ at: new Vector3(0.2, 2.3, -0.34), poor: false });
    const tips: Vector3[] = [];
    for (let time = 0; time < 0.18; time += 1 / 60) {
      tool.advance(1 / 60);
      tips.push(placed(tool.pose(WALL, pose()) ?? pose(), SHAPE.tip.x, SHAPE.tip.y));
    }

    for (const tip of tips) {
      expect(tip.distanceTo(planted)).toBeLessThan(0.015);
    }
    // Backing out of the ice as it's rocked.
    expect(tips.at(-1)?.z).toBeGreaterThan(planted.z + 0.005);
  });

  it("keeps to the pick it's coming out of as the body moves on", () => {
    const tool = inHand();
    tool.swingTo(PICK);
    run(tool, 1);
    tool.swingTo({ at: new Vector3(0.2, 2.3, -0.34), poor: false });
    // The climber gone up 5 cm: the pick 5 cm lower, in their frame.
    tool.leaveFrom(new Vector3(0.2, 1.85, -0.34));
    tool.advance(0.1);
    const tip = placed(tool.pose(WALL, pose()) ?? pose(), SHAPE.tip.x, SHAPE.tip.y);

    expect(tip.y).toBeCloseTo(1.85, 6);
  });

  it("tells once that its pick came out of the ice, and which pick, rocked loose", () => {
    const tool = inHand();
    tool.swingTo(PICK);
    run(tool, 1);
    tool.swingTo({ at: new Vector3(0.2, 2.3, -0.34), poor: false });
    const out: Vector3[] = [];
    for (let time = 0; time < 1; time += 1 / 60) {
      tool.advance(1 / 60);
      tool.pose(WALL, pose());
      const pulled = tool.pulledOut;
      if (pulled !== null) {
        out.push(pulled.at.clone());
      }
    }

    expect(out).toHaveLength(1);
    expect(out[0]?.toArray()).toEqual([0.2, 1.9, -0.34]);
  });

  it("beds in as the climber's weight comes onto it: its point a little deeper in the ice", () => {
    const tool = inHand();
    tool.swingTo(PICK);
    let struck: Vector3 | null = null;
    for (let time = 0; time < 1 && struck === null; time += 1 / 60) {
      tool.advance(1 / 60);
      const held = tool.pose(WALL, pose()) ?? pose();
      struck = tool.hit ? placed(held, SHAPE.tip.x, SHAPE.tip.y) : null;
    }
    run(tool, 1);
    const settled = placed(tool.pose(WALL, pose()) ?? pose(), SHAPE.tip.x, SHAPE.tip.y);

    expect(settled.z).toBeLessThan((struck?.z ?? 0) - 0.002);
    expect(settled.z).toBeGreaterThan((struck?.z ?? 0) - 0.01);
  });

  it("rests bedded in at its pick, as it is once the weight is on it; and at the pick it's coming out of", () => {
    const tool = inHand();
    expect(tool.settled(WALL, pose())).toBeNull();
    tool.swingTo(PICK);
    const ahead = tool.settled(WALL, pose()) ?? pose();
    run(tool, 1);
    const resting = tool.pose(WALL, pose()) ?? pose();
    tool.swingTo({ at: new Vector3(0.2, 2.3, -0.34), poor: false });
    const leaving = tool.settled(WALL, pose(), true) ?? pose();

    expect(ahead.grip.distanceTo(resting.grip)).toBeLessThan(1e-9);
    expect(ahead.turn.angleTo(resting.turn)).toBeLessThan(1e-9);
    expect(leaving.grip.distanceTo(resting.grip)).toBeLessThan(1e-9);
    expect(placed(tool.settled(WALL, pose()) ?? pose(), SHAPE.tip.x, SHAPE.tip.y).y).toBeCloseTo(
      2.3,
      6,
    );
  });

  it("is taken by the hand as it reaches for it on the pack, and let go of once strapped on again", () => {
    const tool = new HandTool("axe", 1, SHAPE);
    const drawing: number[] = [];
    tool.draw();
    for (let time = 0; time < 1; time += 1 / 60) {
      tool.advance(1 / 60);
      drawing.push(tool.holding);
    }
    tool.stow();
    const stowing: number[] = [];
    for (let time = 0; time < 1; time += 1 / 60) {
      tool.advance(1 / 60);
      stowing.push(tool.holding);
    }

    expect(new HandTool("axe", 1, SHAPE).holding).toBe(0);
    expect(drawing[0]).toBeLessThan(0.1);
    expect(drawing.at(-1)).toBe(1);
    expect(drawing.every((share, frame) => share >= (drawing[frame - 1] ?? 0))).toBe(true);
    expect(stowing[0]).toBe(1);
    expect(stowing.at(-1)).toBe(0);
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
