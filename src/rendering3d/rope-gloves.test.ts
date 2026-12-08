import { MeshBasicMaterial, Vector3 } from "three";
import type { BufferGeometry } from "three";
import { describe, expect, it } from "vitest";

import { HandGrip } from "./hand-grip";
import { RopeGloves } from "./rope-gloves";
import type { RopeGrip } from "./rope-gloves";
import { handModel } from "./testing/hand-model";
import { ToolHands } from "./tool-hand";

const material = new MeshBasicMaterial();
const GLOVES = new RopeGloves({ ...handModel(), material }, material);
/** How thick each device is where the hand closes on it: its grip, its spine. */
const SHAFTS = {
  jumar: { middle: 0, width: 0.023, depth: 0.027 },
  carabiner: { middle: 0, width: 0.02, depth: 0.012 },
} as const;

/** How far a point of a shaft's frame is outside it, its edges rounded: negative inside it. */
function outside(grip: RopeGrip, at: Vector3): number {
  // The shaft's frame is `HandGrip`'s turned half round its length (`ToolHands`).
  return HandGrip.distance(ToolHands.shape(SHAFTS[grip]), new Vector3(-at.x, at.y, -at.z));
}

/** The glove's points round the grip, a hand's breadth up and down it. */
function round(glove: BufferGeometry): Vector3[] {
  const position = glove.getAttribute("position");
  const points: Vector3[] = [];
  for (let point = 0; point < position.count; point += 1) {
    const at = new Vector3().fromBufferAttribute(position, point);
    if (Math.abs(at.y) < 0.05) {
      points.push(at);
    }
  }
  return points;
}

describe("the player's hands on their rope work", () => {
  it("closes the right glove round the jumar's grip and the left round the carabiner's spine: touching, and nowhere in them", () => {
    for (const [grip, side] of [
      ["jumar", 1],
      ["carabiner", 0],
    ] as const) {
      const points = round(GLOVES.glove(grip, side).glove);
      const gaps = points.map((at) => outside(grip, at));

      // Pressed in no deeper than a glove's lining gives.
      expect(Math.min(...gaps)).toBeGreaterThan(-0.0025);
      expect(gaps.filter((gap) => gap < 0.004).length).toBeGreaterThan(50);
    }
  });

  it("holds the jumar by its rubber grip, the fingers through the window towards the rope, the wrist below", () => {
    const shaft = RopeGloves.SHAFTS.jumar;
    const middle = new Vector3().setFromMatrixPosition(shaft);
    // On the handle, below the channel the rope runs up through at the jumar's origin.
    expect(middle.x).toBeGreaterThan(0.05);
    expect(middle.x).toBeLessThan(0.075);
    expect(middle.y).toBeLessThan(-0.06);
    expect(middle.y).toBeGreaterThan(-0.12);
    const fingers = new Vector3().setFromMatrixColumn(shaft, 0);
    expect(fingers.x).toBeLessThan(-0.95);
    // The wrist below the grip and out from it, the side away from the rope.
    const wrist = GLOVES.glove("jumar", 1).wrist.clone().applyMatrix4(shaft);
    expect(wrist.y).toBeLessThan(middle.y);
    expect(wrist.x).toBeGreaterThan(middle.x);
  });

  it("holds the carabiner by its spine below its middle, the fingers round it into the loop and the gate free", () => {
    const shaft = RopeGloves.SHAFTS.carabiner;
    const middle = new Vector3().setFromMatrixPosition(shaft);
    expect(middle.x).toBeLessThan(-0.015);
    expect(middle.y).toBeLessThan(-0.036);
    const fingers = new Vector3().setFromMatrixColumn(shaft, 0);
    expect(fingers.x).toBeGreaterThan(0.95);
  });

  it("draws a hand only once it holds its device", () => {
    const hand = GLOVES.hand("jumar", 1);
    expect(hand.visible).toBe(false);
    expect(hand.matrixAutoUpdate).toBe(false);
    expect(GLOVES.hands.jumar.triangles).toBeLessThan(20_000);
  });
});
