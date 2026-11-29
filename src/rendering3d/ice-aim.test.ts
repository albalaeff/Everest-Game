import { describe, expect, it } from "vitest";

import { Terrain } from "../physics";
import { IceAim } from "./ice-aim";

/** Flat ground to a wall of ice 6 m high at x = 20, its foot 20 m along the ground, and flat
 * above it from its lip, 26 m along. */
const WALL = new IceAim(
  new Terrain([
    [0, 0],
    [20, 0],
    [20, 6],
    [40, 6],
  ]),
);

/** A look `pitch` radians above the level, up the valley or back down it: its direction in the
 * plane, a metre long. */
const look = (pitch: number, way: 1 | -1 = 1): { x: number; y: number } => ({
  x: way * Math.cos(pitch),
  y: Math.sin(pitch),
});

describe("IceAim", () => {
  it("finds the ice a climber at the wall's foot looks at, as high as they look", () => {
    // Eyes 1.6 m up, a body's depth back from the ice.
    const eye = { x: 19.6, y: 1.6 };

    const level = WALL.gaze(19.6, eye, look(0));
    const up = WALL.gaze(19.6, eye, look(Math.atan(0.5 / 0.4)));

    expect(level).toMatchObject({ x: 20, along: 21.6 });
    expect(level?.y).toBeCloseTo(1.6, 9);
    expect(level?.distance).toBeCloseTo(0.4, 9);
    expect(up?.y).toBeCloseTo(2.1, 9);
    expect(up?.along).toBeCloseTo(22.1, 9);
  });

  it("finds the ground they look down at, in front of the ice", () => {
    const atTheFoot = WALL.gaze(19.6, { x: 19.6, y: 1.6 }, look(-Math.PI / 2));

    expect(atTheFoot).toMatchObject({ x: 19.6, y: 0, along: 19.6 });
  });

  it("finds nothing past an arm's reach with a tool, and nothing behind the eyes", () => {
    const far = WALL.gaze(15, { x: 15, y: 1.6 }, look(0));
    const away = WALL.gaze(19.6, { x: 19.6, y: 1.6 }, look(0.2, -1));

    expect(far).toBeNull();
    expect(away).toBeNull();
  });

  it("finds the ice just under the lip, and nothing once the look goes over it", () => {
    const under = WALL.gaze(19.6, { x: 19.6, y: 5.5 }, look(0.6));
    const over = WALL.gaze(19.6, { x: 19.6, y: 5.8 }, look(0.6));

    expect(under?.x).toBe(20);
    expect(under?.y).toBeCloseTo(5.5 + 0.4 * Math.tan(0.6), 9);
    expect(over).toBeNull();
  });

  it("says a look goes over the lip within reach, where the pick is swung over it", () => {
    const lip = { x: 20, y: 6 };

    expect(WALL.over({ x: 19.6, y: 5.8 }, look(0.6), lip)).toBe(true);
    expect(WALL.over({ x: 19.6, y: 5.5 }, look(0.6), lip)).toBe(false);
    expect(WALL.over({ x: 15, y: 1.6 }, look(1), lip)).toBe(false);
    expect(WALL.over({ x: 19.6, y: 5.8 }, look(0.6, -1), lip)).toBe(false);
  });
});
