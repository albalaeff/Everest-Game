import { MeshBasicMaterial, Vector3 } from "three";
import type { BufferGeometry } from "three";
import { describe, expect, it } from "vitest";

import { ClimberBody } from "./climber-body";
import { ClimberTools } from "./climber-tools";
import { HandGrip } from "./hand-grip";
import { handModel } from "./testing/hand-model";
import { ToolHands } from "./tool-hand";
import type { Shaft } from "./tool-hand";

const material = new MeshBasicMaterial();
const HAND = { ...handModel(), material };
/** The axe drawn in code, and its shaft where the hand closes on it. */
const AXE = ClimberBody.tool("axe", null);
const GRIP = ClimberTools.SHAPES.axe.grip;
const SHAFT = ToolHands.shaft(AXE, GRIP);
const HANDS = new ToolHands(HAND, GRIP, SHAFT, material);

/** How far a point of the tool's frame is outside the shaft, its edges rounded as the hand
 * closes round them: negative inside it. */
function outside(shaft: Shaft, at: Vector3): number {
  return HandGrip.distance(
    ToolHands.shape(shaft),
    new Vector3(shaft.middle - at.x, at.y - GRIP, -at.z),
  );
}

/** The glove's points round the grip, a hand's breadth up and down the shaft. */
function round(glove: BufferGeometry): Vector3[] {
  const position = glove.getAttribute("position");
  const points: Vector3[] = [];
  for (let point = 0; point < position.count; point += 1) {
    const at = new Vector3().fromBufferAttribute(position, point);
    if (Math.abs(at.y - GRIP) < 0.05) {
      points.push(at);
    }
  }
  return points;
}

describe("the climber's hands on an ice tool", () => {
  it("measures the shaft where the hand closes on it", () => {
    expect(SHAFT.middle).toBeCloseTo(0, 3);
    expect(SHAFT.width).toBeCloseTo(0.0323, 3);
    expect(SHAFT.depth).toBeCloseTo(0.025, 3);
  });

  it("closes the glove round the shaft: touching it all round, and nowhere in it", () => {
    const [, right] = HANDS.gloves;
    const points = round(right.glove);
    const gaps = points.map((at) => outside(SHAFT, at));

    // Pressed into it no deeper than a glove's lining gives.
    expect(Math.min(...gaps)).toBeGreaterThan(-0.002);
    // On the palm's side, round the pick's edge, and the fingers' tips on the far side.
    const touching = points.filter((_, index) => (gaps[index] ?? 1) < 0.004);
    expect(touching.some((at) => at.z > SHAFT.depth / 2 - 0.002)).toBe(true);
    expect(touching.some((at) => at.x > SHAFT.middle + SHAFT.width / 2 - 0.002)).toBe(true);
    expect(touching.some((at) => at.z < -SHAFT.depth / 2 + 0.002)).toBe(true);
  });

  it("holds it with the wrist below the grip, back from the pick, the forearm going down and back", () => {
    const [, right] = HANDS.gloves;

    expect(right.wrist.y).toBeLessThan(GRIP);
    expect(right.wrist.x).toBeLessThan(SHAFT.middle);
    expect(right.forearm.y).toBeLessThan(-0.5);
    expect(right.forearm.x).toBeLessThan(0);
    expect(right.forearm.length()).toBeCloseTo(1, 6);
  });

  it("holds it in the right hand from the climber's right, and the left from their left, mirrored across the pick's plane", () => {
    const [left, right] = HANDS.gloves;
    const rightAt = right.glove.getAttribute("position");
    const leftAt = left.glove.getAttribute("position");

    // The tool's +z is the climber's right as it's held (`HandTool`).
    expect(right.wrist.z).toBeGreaterThan(0);
    expect(left.wrist.toArray()).toEqual([right.wrist.x, right.wrist.y, -right.wrist.z]);
    expect(left.forearm.z).toBeCloseTo(-right.forearm.z, 9);
    for (const point of [0, 1234, 5678]) {
      expect(leftAt.getX(point)).toBeCloseTo(rightAt.getX(point), 9);
      expect(leftAt.getZ(point)).toBeCloseTo(-rightAt.getZ(point), 9);
    }
  });

  it("costs the frame what the device's hand does: under twenty thousand triangles a hand", () => {
    expect(HANDS.triangles).toBeGreaterThan(10_000);
    expect(HANDS.triangles).toBeLessThan(20_000);
  });
});
