import { MeshBasicMaterial, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import type { Point } from "../physics";
import { RopeLine } from "./rope-line";
import { Trail } from "./trail";

/** A rope 10 m long lying on flat ground from x = 100 to 110, a point a metre. */
const CHAIN: readonly Point[] = Array.from({ length: 11 }, (_, index) => ({
  x: 100 + index,
  y: 0,
}));
const FLAT = (): number => 0;
const SIDE = 0.55;

function line(): { line: RopeLine; trail: Trail } {
  const trail = new Trail(300);
  return {
    line: new RopeLine(CHAIN.length, 0xff0000, new MeshBasicMaterial(), trail, SIDE),
    trail,
  };
}

describe("RopeLine", () => {
  it("lies on the snow beside the trail, from one anchor to the other, where nobody holds it", () => {
    const { line: rope, trail } = line();
    rope.shape(CHAIN, [], FLAT, 0, 0);
    const first = rope.drawn[0];
    const last = rope.drawn[rope.length - 1];
    expect(first?.x).toBeCloseTo(trail.aside(100) + SIDE, 6);
    expect(first?.z).toBeCloseTo(-100, 6);
    expect(last?.z).toBeCloseTo(-110, 6);
    for (const point of rope.drawn.slice(0, rope.length)) {
      expect(point.y).toBeCloseTo(RopeLine.ON_THE_SNOW, 6);
      expect(point.x - trail.aside(-point.z)).toBeCloseTo(SIDE, 6);
    }
  });

  it("runs through a jumar held up in the hand, where the hand has it in the world", () => {
    const { line: rope, trail } = line();
    const hand = new Vector3(trail.aside(105) + 0.2, 0.9, -105);
    rope.shape(
      CHAIN,
      [{ on: { x: 105, y: 0 }, at: hand, load: 0, pulled: false, quiver: 0 }],
      FLAT,
      0,
      0,
    );
    const nearest = rope.nearest(hand, new Vector3());
    expect(nearest.distanceTo(hand)).toBeLessThan(0.02);
    // The anchors stay where they are, beside the trail on the snow.
    expect(rope.drawn[0]?.y).toBeCloseTo(RopeLine.ON_THE_SNOW, 6);
    expect((rope.drawn[0]?.x ?? 0) - trail.aside(100)).toBeCloseTo(SIDE, 6);
  });

  it("says which way it runs at a point, along it toward its second anchor", () => {
    const { line: rope } = line();
    rope.shape(CHAIN, [], FLAT, 0, 0);
    const way = rope.way(rope.drawn[3] ?? new Vector3(), new Vector3());
    expect(way.z).toBeLessThan(-0.9);
  });
});
