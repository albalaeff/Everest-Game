import { describe, expect, it } from "vitest";

import { FreeFlight } from "./free-flight";

/** Flat ground at 100 m, or a slope rising 1 m for each metre up the valley (towards −z). */
const flat = (): number => 100;
const rising = (_x: number, z: number): number => 100 - z;

const still = { forward: 0, right: 0, up: 0, fast: false };

describe("FreeFlight", () => {
  it("isn't flying until it's started, from where the eyes are", () => {
    const flight = new FreeFlight(flat);

    expect(flight.flying).toBe(false);

    flight.start({ x: 2, y: 102, z: -5 });

    expect(flight.flying).toBe(true);
    expect(flight.at.toArray()).toEqual([2, 102, -5]);

    flight.stop();

    expect(flight.flying).toBe(false);
  });

  it("flies the way it looks: up the valley at a yaw of 0, to the left as the yaw grows, and up as the head tips up", () => {
    const flight = new FreeFlight(flat);
    flight.start({ x: 0, y: 150, z: 0 });

    flight.move(1, 0, 0, { ...still, forward: 1 });

    expect(flight.at.z).toBeCloseTo(-FreeFlight.SPEED);
    expect(flight.at.x).toBeCloseTo(0);
    expect(flight.at.y).toBeCloseTo(150);

    flight.start({ x: 0, y: 150, z: 0 });
    flight.move(1, Math.PI / 2, 0, { ...still, forward: 1 });

    expect(flight.at.x).toBeCloseTo(-FreeFlight.SPEED);
    expect(flight.at.z).toBeCloseTo(0);

    flight.start({ x: 0, y: 150, z: 0 });
    flight.move(1, 0, Math.PI / 6, { ...still, forward: 1 });

    expect(flight.at.y).toBeCloseTo(150 + FreeFlight.SPEED / 2);
    expect(flight.at.z).toBeCloseTo((-FreeFlight.SPEED * Math.sqrt(3)) / 2);
  });

  it("goes to the right, straight up and back, and five times as fast with the fast pace", () => {
    const flight = new FreeFlight(flat);
    flight.start({ x: 0, y: 150, z: 0 });

    flight.move(0.5, 0, -0.4, { ...still, right: 1 });

    expect(flight.at.x).toBeCloseTo(FreeFlight.SPEED / 2);
    expect(flight.at.y).toBeCloseTo(150);

    flight.move(1, 0, -0.4, { ...still, up: 1, fast: true });

    expect(flight.at.y).toBeCloseTo(150 + FreeFlight.SPEED * FreeFlight.FAST);

    flight.move(1, 0, 0, { ...still, forward: -1 });

    expect(flight.at.z).toBeCloseTo(FreeFlight.SPEED);
  });

  it("moves by so many metres the way it looks, for a script", () => {
    const flight = new FreeFlight(flat);
    flight.start({ x: 0, y: 150, z: 0 });

    flight.nudge(10, 3, 2, Math.PI, 0);

    expect(flight.at.z).toBeCloseTo(10);
    expect(flight.at.x).toBeCloseTo(-3);
    expect(flight.at.y).toBeCloseTo(152);
  });

  it("never goes under the ground: it stays a metre over it, flying down or up a slope", () => {
    const flight = new FreeFlight(rising);
    flight.start({ x: 0, y: 103, z: 0 });

    flight.move(10, 0, 0, { ...still, up: -1 });

    expect(flight.at.y).toBeCloseTo(100 + FreeFlight.CLEARANCE);

    flight.move(1, 0, 0, { ...still, forward: 1 });

    expect(flight.at.y).toBeCloseTo(100 + FreeFlight.SPEED + FreeFlight.CLEARANCE);

    flight.place({ x: 0, y: 0, z: -50 });

    expect(flight.at.y).toBeCloseTo(150 + FreeFlight.CLEARANCE);
    expect(flight.flying).toBe(true);
  });

  it("doesn't move while it isn't flying", () => {
    const flight = new FreeFlight(flat);

    flight.move(1, 0, 0, { ...still, forward: 1 });

    expect(flight.at.toArray()).toEqual([0, 0, 0]);
  });
});
