import { Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { SteadyEyes } from "./steady-eyes";

describe("the player's eyes as the camera carries them", () => {
  it("are where the body has them, the first frame", () => {
    const steady = new SteadyEyes();
    const into = steady.follow(0, new Vector3(1, 2, 3), new Vector3(1, 3.6, 3), new Vector3());
    expect(into.toArray()).toEqual([1, 3.6, 3]);
  });

  it("follow the feet at once, so they never trail a climber who moves", () => {
    const steady = new SteadyEyes();
    steady.follow(0, new Vector3(0, 0, 0), new Vector3(0, 1.6, 0), new Vector3());
    const into = steady.follow(
      1 / 60,
      new Vector3(0.1, 0, -0.2),
      new Vector3(0.1, 1.6, -0.2),
      new Vector3(),
    );
    expect(into.x).toBeCloseTo(0.1, 12);
    expect(into.y).toBeCloseTo(1.6, 12);
    expect(into.z).toBeCloseTo(-0.2, 12);
  });

  it("are carried over a moment to a stance that changes at once, as far in a second however many frames it takes", () => {
    const feet = new Vector3();
    const standing = new Vector3(0, 1.6, 0);
    // On a ladder: a little lower and further back.
    const onALadder = new Vector3(0, 1.3, 0.3);
    const fast = new SteadyEyes();
    const slow = new SteadyEyes();
    const into = new Vector3();
    fast.follow(0, feet, standing, into);
    slow.follow(0, feet, standing, into);
    const first = fast.follow(1 / 120, feet, onALadder, new Vector3());
    // Not there in a frame.
    expect(first.y).toBeGreaterThan(1.45);
    for (let frame = 1; frame < 12; frame += 1) {
      fast.follow(1 / 120, feet, onALadder, into);
    }
    const quick = into.y;
    for (let frame = 0; frame < 4; frame += 1) {
      slow.follow(1 / 40, feet, onALadder, into);
    }
    // A tenth of a second, in 12 frames or in 4: as far.
    expect(into.y).toBeCloseTo(quick, 9);
    expect(quick).toBeLessThan(1.45);
    for (let frame = 0; frame < 60; frame += 1) {
      fast.follow(1 / 120, feet, onALadder, into);
    }
    expect(into.distanceTo(onALadder)).toBeLessThan(1e-3);
  });

  it("go at once where a climber is put, further than a body reaches", () => {
    const steady = new SteadyEyes();
    const feet = new Vector3();
    steady.follow(0, feet, new Vector3(0, 1.6, 0), new Vector3());
    const into = steady.follow(1 / 60, feet, new Vector3(0, 1.6, 3), new Vector3());
    expect(into.toArray()).toEqual([0, 1.6, 3]);
  });

  it("may be followed into the vector they're read from", () => {
    const steady = new SteadyEyes();
    const eyes = new Vector3(0, 1.6, 0);
    steady.follow(0, new Vector3(), eyes, eyes);
    eyes.set(0, 1.4, 0);
    steady.follow(1 / 60, new Vector3(), eyes, eyes);
    expect(eyes.y).toBeGreaterThan(1.4);
    expect(eyes.y).toBeLessThan(1.6);
  });
});
