import { MeshBasicMaterial } from "three";
import { describe, expect, it } from "vitest";

import type { Point } from "../physics";
import { RopeAnchors } from "./rope-anchors";
import type { AnchoredSlope } from "./rope-anchors";
import { Trail } from "./trail";

/** Flat snow to x = 20, a wall of ice 4 m up to x = 20.5, and flat snow on: two ropes in a line
 * that share the anchor at x = 10, the second going on up the wall. */
function slope(ice: readonly { from: number; to: number }[] = []): AnchoredSlope {
  const ground = (x: number): number => (x < 20 ? 0 : x < 20.5 ? (x - 20) * 8 : 4);
  const line = (from: number, to: number): Point[] =>
    Array.from({ length: 11 }, (_, index) => {
      const x = from + ((to - from) * index) / 10;
      return { x, y: ground(x) };
    });
  const ropes: Record<string, Point[]> = { low: line(2, 10), high: line(10, 22) };
  return {
    ropes: Object.keys(ropes),
    rope: (id) => ropes[id] ?? [],
    ice,
    terrain: {
      // Along the ground is near enough x here: the wall's half metre is all that's steep.
      nearest: (point) => ({ along: point.x }),
      point: (along) => ({ x: along, y: ground(along) }),
    },
  };
}

function anchors(ice: readonly { from: number; to: number }[] = []): RopeAnchors {
  const material = new MeshBasicMaterial();
  return new RopeAnchors(slope(ice), new Trail(100), 0.55, () => 0xff0000, material, material);
}

describe("RopeAnchors", () => {
  it("ties both ropes of a line to the anchor they share, and each other end to its own", () => {
    const { placed } = anchors();
    expect(placed.map(({ at, ropes }) => [at.x, ropes])).toEqual([
      [2, 1],
      [10, 2],
      [22, 1],
    ]);
  });

  it("drives a picket into snow, and an ice screw into the route's bare ice", () => {
    expect(anchors().placed.map(({ ice }) => ice)).toEqual([false, false, false]);
    expect(anchors([{ from: 9, to: 11 }]).placed.map(({ ice }) => ice)).toEqual([
      false,
      true,
      false,
    ]);
  });

  it("draws a knot for each rope's end, beside the anchors' metal", () => {
    const built = anchors();
    // The metal in one mesh, and a knot for each of the four ends.
    expect(built.group.children).toHaveLength(5);
    expect(built.triangles).toBeGreaterThan(0);
  });
});
