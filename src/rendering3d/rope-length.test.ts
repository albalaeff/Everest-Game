import { describe, expect, it } from "vitest";

import { RopeLength } from "./rope-length";

/** Each piece's length, point to point, of `count` points x, y and z each. */
function pieces(points: Float64Array, count: number): number[] {
  return Array.from({ length: count - 1 }, (_, index) =>
    Math.hypot(
      (points[3 * index + 3] ?? 0) - (points[3 * index] ?? 0),
      (points[3 * index + 4] ?? 0) - (points[3 * index + 1] ?? 0),
      (points[3 * index + 5] ?? 0) - (points[3 * index + 2] ?? 0),
    ),
  );
}

/** `count` points evenly round half a circle a metre across, hanging from (−1, 0, 0) to (1, 0, 0),
 * wobbling a little across it. */
function hanging(count: number): Float64Array {
  const points = new Float64Array(count * 3);
  for (let index = 0; index < count; index += 1) {
    const angle = Math.PI * (1 + index / (count - 1));
    points[3 * index] = Math.cos(angle);
    points[3 * index + 1] = Math.sin(angle);
    points[3 * index + 2] = 0.02 * Math.sin(6 * angle);
  }
  return points;
}

/** Each point's share of a pull: 0 those `held`, 1 the rest. */
function giving(count: number, held: (point: number) => boolean): Float64Array {
  return Float64Array.from({ length: count }, (_, point) => (held(point) ? 0 : 1));
}

/** Each piece `length` long. */
function rest(count: number, length: number): Float64Array {
  return new Float64Array(count - 1).fill(length);
}

/** A rope as long as `points` are, all told, `stretch` times over: its pieces as long. */
function spacingFor(points: Float64Array, count: number, stretch: number): number {
  return pieces(points, count).reduce((sum, piece) => sum + piece, 0) / stretch / (count - 1);
}

describe("RopeLength", () => {
  it("brings a stretched rope's pieces back to its length at once, its held ends still", () => {
    const count = 31;
    const points = hanging(count);
    const ends = [points[0], points[3 * (count - 1)]];
    // A few hundredths too long, as a step of the ropes' leaves one.
    const spacing = spacingFor(points, count, 1.03);
    const held = (point: number): boolean => point === 0 || point === count - 1;
    const length = new RopeLength(count);
    // Each solve's passes take most of it out; a few more, all of it.
    length.solve(points, giving(count, held), rest(count, spacing), count);
    for (const piece of pieces(points, count)) {
      expect(Math.abs(piece / spacing - 1)).toBeLessThan(0.01);
    }
    length.solve(points, giving(count, held), rest(count, spacing), count, 4);
    for (const piece of pieces(points, count)) {
      expect(piece).toBeCloseTo(spacing, 5);
    }
    expect([points[0], points[3 * (count - 1)]]).toEqual(ends);
  });

  it("leaves a piece between two held points as it is, and brings the rest to their length", () => {
    const count = 21;
    const points = hanging(count);
    const spacing = spacingFor(points, count, 1.02);
    const held = new Set([0, 10, 11, count - 1]);
    const before = points.slice();
    new RopeLength(count).solve(
      points,
      giving(count, (point) => held.has(point)),
      rest(count, spacing),
      count,
    );
    for (const point of held) {
      expect(points.slice(3 * point, 3 * point + 3)).toEqual(
        before.slice(3 * point, 3 * point + 3),
      );
    }
    for (const [piece, long] of pieces(points, count).entries()) {
      if (piece !== 10) {
        expect(long).toBeCloseTo(spacing, 3);
      }
    }
  });

  it("holds each piece to its own length, both ways: a rope pushed together doesn't shrink", () => {
    const count = 4;
    // Pieces 0.1, 0.3 and 0.25 long, the rope's 0.2, 0.2 and 0.3.
    const points = new Float64Array([0, 0, 0, 0.1, 0, 0, 0.4, 0, 0, 0.65, 0, 0]);
    const lengths = new Float64Array([0.2, 0.2, 0.3]);
    new RopeLength(count).solve(
      points,
      giving(count, (point) => point === 0),
      lengths,
      count,
    );
    const [first, second, third] = pieces(points, count);
    expect(first).toBeCloseTo(0.2, 6);
    expect(second).toBeCloseTo(0.2, 6);
    expect(third).toBeCloseTo(0.3, 6);
  });

  it("pulls a loose end in to its length, the rope hanging from the held end", () => {
    const count = 6;
    const points = new Float64Array([
      0, 0, 0, 0, -0.21, 0, 0, -0.42, 0, 0, -0.63, 0, 0, -0.84, 0, 0, -1.05, 0,
    ]);
    new RopeLength(count).solve(
      points,
      giving(count, (point) => point === 0),
      rest(count, 0.2),
      count,
    );
    for (const piece of pieces(points, count)) {
      expect(piece).toBeCloseTo(0.2, 6);
    }
    expect(points[3 * 5 + 1]).toBeCloseTo(-1, 6);
  });

  it("moves a point weighed on less than a bare one", () => {
    const count = 3;
    // Two pieces 0.3 long, the rope's 0.2: the middle point bare, the last weighed on.
    const points = new Float64Array([0, 0, 0, 0.3, 0, 0, 0.6, 0, 0]);
    const shares = new Float64Array([0, 1, 0.25]);
    new RopeLength(count).solve(points, shares, rest(count, 0.2), count);
    expect(points[3]).toBeCloseTo(0.2, 6);
    expect(points[6]).toBeCloseTo(0.4, 6);
    // Pulled in all the way, from 0.6 to 0.4, it went the further of the two.
    expect(0.6 - (points[6] ?? 0)).toBeGreaterThan(0.3 - (points[3] ?? 0));
  });

  it("goes round the edge a bent piece goes over, as long as the others", () => {
    // Up a face to its edge at (0, 1, 0) and back along the top: as long as the rope's four
    // pieces, the edge in the third, which is bent there.
    const points = new Float64Array([
      0, 0.35, 0.01, 0, 0.6, 0.01, 0, 0.9, 0.01, 0, 1, -0.3, 0, 1, -0.55,
    ]);
    const length = new RopeLength(5);
    length.bend(2, 0, 1, 0);
    length.solve(
      points,
      giving(5, (point) => point === 0 || point === 4),
      rest(5, 0.3),
      5,
    );
    const bend = { x: 0, y: 0, z: 0 };
    expect(length.bentAt(2, bend)).toBe(true);
    const round =
      Math.hypot(0 - (points[6] ?? 0), 1 - (points[7] ?? 0), 0 - (points[8] ?? 0)) +
      Math.hypot((points[9] ?? 0) - 0, (points[10] ?? 0) - 1, (points[11] ?? 0) - 0);
    expect(round).toBeCloseTo(0.3, 3);
    for (const [piece, long] of pieces(points, 5).entries()) {
      if (piece !== 2) {
        expect(long).toBeCloseTo(0.3, 3);
      }
    }
    // Over the edge, not through it: the point after it on the top.
    expect(points[10]).toBeCloseTo(1, 3);
    length.straighten();
    expect(length.bentAt(2, bend)).toBe(false);
  });
});
