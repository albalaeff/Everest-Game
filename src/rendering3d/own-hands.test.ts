import { Group, Matrix4, MeshBasicMaterial, Vector3 } from "three";
import type { BufferGeometry, Mesh } from "three";
import { describe, expect, it } from "vitest";

import { ClimberFigure } from "./climber-figure";
import { HandGrip } from "./hand-grip";
import { HandRig } from "./hand-rig";
import { OwnHands } from "./own-hands";
import type { OwnBody } from "./own-hands";
import { handModel } from "./testing/hand-model";
import { ToolHands } from "./tool-hand";

const material = new MeshBasicMaterial();
const HANDS = new OwnHands({ ...handModel(), material }, material);
/** What a closed hand closes round: a rung, or the rope with the fingers round it. */
const BAR = ToolHands.shape({ middle: 0, width: 0.026, depth: 0.026 });

/** A figure whose hands' frames are its own, the right as `turned` turns it; `hidden` says which
 * hands another glove is drawn in place of. */
function figure(
  hidden: readonly [boolean, boolean] = [false, false],
  turned = new Matrix4(),
): OwnBody & { readonly swapped: [boolean, boolean] } {
  const swapped: [boolean, boolean] = [false, false];
  return {
    root: new Group(),
    swapped,
    handFrame: (side, into) => (side === 0 ? into.identity() : into.copy(turned)),
    handHidden: (side) => hidden[side],
    swapHand: (side, swapping) => {
      swapped[side] = swapping;
    },
  };
}

/** The hands drawn now: each a group of the glove and its cuff. */
function shown(): Group[] {
  return HANDS.group.children.filter(
    (hand): hand is Group => hand.visible && hand instanceof Group,
  );
}

/** A hand's glove, in its own frame. */
function glove(hand: Group): BufferGeometry {
  return (hand.children[0] as Mesh).geometry;
}

describe("the player's own hands, as they see them", () => {
  it("draws the scanned glove where the figure's own hands would be, open as one hangs and closed as one grips, the figure's own hidden", () => {
    const body = figure();
    HANDS.place(body, [0, 1]);

    const hands = shown();
    expect(hands).toHaveLength(2);
    expect(body.swapped).toEqual([true, true]);
    // One open, one closed: different gloves.
    expect(glove(hands[0] as Group)).not.toBe(glove(hands[1] as Group));
    expect(HANDS.triangles).toBeGreaterThan(2 * 15_000);
    expect(HANDS.triangles).toBeLessThan(2 * 20_000);
  });

  it("draws none in place of a hand on a tool or a device, which has its own glove", () => {
    const body = figure([true, false]);
    HANDS.place(body, [0, 0]);

    expect(shown()).toHaveLength(1);
    expect(body.swapped).toEqual([false, true]);
  });

  it("closes a hand only as it comes to grip, the end of its reach", () => {
    const body = figure();
    HANDS.place(body, [0.5, 0.5]);
    const reaching = shown().map(glove);
    HANDS.place(body, [0, 0]);

    expect(shown().map(glove)).toEqual(reaching);
  });

  it("hangs an open hand from the figure's wrist, a little down it, its fingers down the hand and its palm to the body's middle", () => {
    const { geometry, bones } = handModel();
    const rig = new HandRig(geometry, bones);
    HANDS.place(figure(), [0, 0]);

    for (const [side, hand] of shown().entries()) {
      const wrist = new Vector3().applyMatrix4(hand.matrix);
      expect(wrist.distanceTo(new Vector3(0, -0.035, 0))).toBeLessThan(1e-6);
      const along = rig.along.clone();
      const palm = rig.palmar.clone();
      if (side === 0) {
        // The left, mirrored from the scan's right.
        along.x = -along.x;
        palm.x = -palm.x;
      }
      expect(along.transformDirection(hand.matrix).y).toBeLessThan(-0.99);
      expect(palm.transformDirection(hand.matrix).x * (side === 0 ? 1 : -1)).toBeGreaterThan(0.99);
    }
  });

  it("closes a gripping hand round a bar through the figure's fist, across the palm, the glove touching it and nowhere in it", () => {
    HANDS.place(figure(), [1, 1]);
    const { palm, down } = ClimberFigure.FIST;

    for (const [side, hand] of shown().entries()) {
      const middle = new Vector3().applyMatrix4(hand.matrix);
      expect(middle.distanceTo(new Vector3(side === 0 ? palm : -palm, -down, 0))).toBeLessThan(
        1e-6,
      );
      // Across the hand: neither down it nor out of the palm.
      const bar = new Vector3(0, 1, 0).transformDirection(hand.matrix);
      expect(Math.abs(bar.z)).toBeGreaterThan(0.99);
      const position = glove(hand).getAttribute("position");
      const gaps: number[] = [];
      for (let point = 0; point < position.count; point += 1) {
        const at = new Vector3().fromBufferAttribute(position, point);
        if (Math.abs(at.y) < 0.05) {
          // The bar's frame is `HandGrip`'s turned half round its length (`ToolHands`).
          gaps.push(HandGrip.distance(BAR, new Vector3(-at.x, at.y, -at.z)));
        }
      }
      expect(Math.min(...gaps)).toBeGreaterThan(-0.0025);
      expect(gaps.filter((gap) => gap < 0.004).length).toBeGreaterThan(50);
    }
  });

  it("goes with the figure's hand as it turns", () => {
    const turned = new Matrix4().makeRotationZ(0.7).setPosition(0.2, 1.1, -0.1);
    HANDS.place(figure([true, false], turned), [0, 0]);

    const [hand] = shown();
    const wrist = new Vector3().applyMatrix4((hand as Group).matrix);
    expect(wrist.distanceTo(new Vector3(0, -0.035, 0).applyMatrix4(turned))).toBeLessThan(1e-6);
  });
});
