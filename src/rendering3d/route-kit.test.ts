import { Box3, MeshBasicMaterial, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import type { LadderCondition, Point } from "../physics";
import { FixedLines } from "./fixed-lines";
import { RopeWorld } from "./rope-world";
import { RouteKit } from "./route-kit";
import type { KitLadders } from "./route-kit";
import { SunShadows } from "./sun-shadows";
import { Trail } from "./trail";
import type { FallBar } from "./falling-body";

/** One ladder laid level across a crevasse, 4 m from 10 m to 14 m along the physics' plane, 5 m
 * up: whole, or broken, one end torn free, as the test says. */
class Crossing implements KitLadders {
  condition: LadderCondition = "whole";
  torn: "start" | "finish" | null = null;
  readonly ladders = ["across"];

  ladder(): readonly Point[] {
    return [
      { x: 10, y: 5 },
      { x: 14, y: 5 },
    ];
  }

  ladderCondition(): LadderCondition {
    return this.condition;
  }

  ladderTorn(): "start" | "finish" | null {
    return this.condition === "broken" ? this.torn : null;
  }

  ladderRaised(): number {
    return 0;
  }
}

const material = new MeshBasicMaterial();

/** The kit of the crossing, no fixed lines in it. */
function kit(crossing: Crossing): RouteKit {
  const trail = new Trail(40);
  const lines = new FixedLines(
    {
      ropes: [],
      rope: () => [],
      ropeLength: () => 0,
      ice: [],
      terrain: {
        points: [
          [0, 5],
          [40, 5],
        ],
        nearest: (point: Point) => ({ along: point.x }),
        point: (along: number): Point => ({ x: along, y: 5 }),
      },
    },
    trail,
    RopeWorld.open(),
    material,
    material,
  );
  return new RouteKit(crossing, trail, material, lines);
}

/** The lowest and the highest any of `bars` reaches, in metres up the world. */
function heights(bars: readonly FallBar[]): { readonly low: number; readonly high: number } {
  const ys = bars.flatMap(({ from, to }) => [from.y, to.y]);
  return { low: Math.min(...ys), high: Math.max(...ys) };
}

describe("RouteKit", () => {
  const near = new Vector3(0, 5, -12);

  it("lays a ladder's rails and rungs where a falling body meets them", () => {
    const route = kit(new Crossing());
    const bars = route.bars(near, 1, []);
    // Two rails, and a rung every 28 cm of it.
    const rails = bars.filter(({ from, to }) => from.distanceTo(to) > 4);
    const rungs = bars.filter(({ from, to }) => from.distanceTo(to) < 0.5);
    expect(rails).toHaveLength(2);
    expect(rungs.length).toBeGreaterThan(13);
    const middle = ({ from, to }: FallBar): Vector3 => from.clone().lerp(to, 0.5);
    for (const [index, rung] of rungs.slice(1).entries()) {
      const before = rungs[index];
      expect(before === undefined ? 0 : middle(rung).distanceTo(middle(before))).toBeCloseTo(
        0.28,
        3,
      );
    }
    const { low, high } = heights(bars);
    expect(low).toBeGreaterThan(5);
    expect(high).toBeLessThan(5.1);
    expect(route.bars(new Vector3(0, 5, 30), 1, [])).toHaveLength(0);
  });

  it("swings a broken ladder down into its crevasse from the end that holds, and lays it back", () => {
    const crossing = new Crossing();
    const route = kit(crossing);
    const ladder = route.ladders.children[0];
    if (ladder === undefined) {
      throw new Error("The kit laid no ladder");
    }
    expect(route.update(near, 1 / 60)).toBe(false);
    crossing.condition = "broken";
    crossing.torn = "finish";
    expect(route.update(near, 1 / 60)).toBe(true);
    // Its shadow is drawn with the climbers' from now on, every frame, and a falling body goes
    // past it.
    expect(ladder.layers.isEnabled(SunShadows.CLIMBERS)).toBe(true);
    expect(route.bars(near, 1, [])).toHaveLength(0);
    for (let frame = 0; frame < 4 * 60; frame += 1) {
      route.update(near, 1 / 60);
    }
    // Hanging from its start, 10 m along, the rest of it straight down under that end.
    ladder.updateMatrixWorld(true);
    const box = new Box3().setFromObject(ladder);
    expect(box.min.y).toBeLessThan(5 - 3.9);
    expect(box.max.y).toBeGreaterThan(5);
    expect(box.min.z).toBeGreaterThan(-10.4);
    expect(box.max.z).toBeLessThan(-9.6);
    crossing.condition = "whole";
    expect(route.update(near, 1 / 60)).toBe(true);
    expect(heights(route.bars(near, 1, [])).low).toBeGreaterThan(5);
    expect(ladder.layers.isEnabled(SunShadows.GROUND)).toBe(true);
  });

  it("hangs a ladder torn free at its start from its other end", () => {
    const crossing = new Crossing();
    const route = kit(crossing);
    const ladder = route.ladders.children[0];
    crossing.condition = "broken";
    crossing.torn = "start";
    for (let frame = 0; frame < 4 * 60; frame += 1) {
      route.update(near, 1 / 60);
    }
    ladder?.updateMatrixWorld(true);
    const box = new Box3().setFromObject(route.ladders);
    expect(box.min.y).toBeLessThan(5 - 3.9);
    expect(box.min.z).toBeGreaterThan(-14.4);
    expect(box.max.z).toBeLessThan(-13.6);
  });
});
