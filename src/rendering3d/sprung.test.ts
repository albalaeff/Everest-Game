import { describe, expect, it } from "vitest";

import { Sprung } from "./sprung";

describe("Sprung", () => {
  it("sets off from still, speeds up and slows down again, and comes to rest where it's wanted without passing it", () => {
    const spring = new Sprung(12);
    const at = [spring.value];
    for (let frame = 0; frame < 90; frame += 1) {
      at.push(spring.go(1, 1 / 60));
    }
    const moves = at.slice(1).map((value, frame) => value - (at[frame] ?? 0));

    // A first step smaller than the next: it sets off rather than jumping to speed.
    expect(moves[0]).toBeGreaterThan(0);
    expect(moves[0]).toBeLessThan((moves[1] ?? 0) * 0.75);
    // Always towards it, and never past it.
    expect(Math.min(...moves)).toBeGreaterThanOrEqual(0);
    expect(Math.max(...at)).toBeLessThanOrEqual(1);
    expect(at[at.length - 1]).toBeCloseTo(1, 4);
  });

  it("goes the same way at any frame rate", () => {
    const fine = new Sprung(10);
    const coarse = new Sprung(10);
    for (let frame = 0; frame < 120; frame += 1) {
      fine.go(frame < 60 ? 1 : 0.25, 1 / 120);
    }
    for (let frame = 0; frame < 30; frame += 1) {
      coarse.go(frame < 15 ? 1 : 0.25, 1 / 30);
    }

    expect(coarse.value).toBeCloseTo(fine.value, 9);
  });

  it("lags a steady move by twice its time", () => {
    const spring = new Sprung(8);
    let wanted = 0;
    for (let frame = 0; frame < 600; frame += 1) {
      wanted += 0.5 / 60;
      spring.go(wanted, 1 / 60);
    }

    expect(spring.lag).toBeCloseTo(0.25, 9);
    expect(wanted - spring.value).toBeCloseTo(0.5 * spring.lag, 2);
  });

  it("is put somewhere at once, still, and sets off from there as from rest (#373)", () => {
    const spring = new Sprung(10);
    for (let frame = 0; frame < 20; frame += 1) {
      spring.go(1, 1 / 60);
    }
    spring.put(0.25);
    expect(spring.value).toBe(0.25);
    // Still: it stays where it's put while that's where it's wanted.
    expect(spring.go(0.25, 1 / 60)).toBe(0.25);
    const fresh = new Sprung(10);
    fresh.put(0.25);
    fresh.go(0.25, 1 / 60);
    // And goes on from there as one that was there all along.
    expect(spring.go(0, 1 / 60)).toBeCloseTo(fresh.go(0, 1 / 60), 12);
  });
});
