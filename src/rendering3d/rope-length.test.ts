import { describe, expect, it } from "vitest";

import { RopeLength } from "./rope-length";

/** Each piece's length, point to point, of `count` points x, y and z each. */
function pieces(points: Float32Array, count: number): number[] {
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
function hanging(count: number): Float32Array {
  const points = new Float32Array(count * 3);
  for (let index = 0; index < count; index += 1) {
    const angle = Math.PI * (1 + index / (count - 1));
    points[3 * index] = Math.cos(angle);
    points[3 * index + 1] = Math.sin(angle);
    points[3 * index + 2] = 0.02 * Math.sin(6 * angle);
  }
  return points;
}

/** A rope as long as `points` are, all told, `stretch` times over: its pieces as long. */
function spacingFor(points: Float32Array, count: number, stretch: number): number {
  return pieces(points, count).reduce((sum, piece) => sum + piece, 0) / stretch / (count - 1);
}

describe("RopeLength", () => {
  it("brings a stretched rope's pieces back to its length at once, its held ends still", () => {
    const count = 31;
    const points = hanging(count);
    const ends = [points[0], points[3 * (count - 1)]];
    // As a step of Rapier's leaves a rope: a few hundredths too long.
    const spacing = spacingFor(points, count, 1.03);
    new RopeLength(count, spacing).solve(points, (point) => point === 0 || point === count - 1);
    // None longer than the rope's pieces; as long as the rope, all told, nearly.
    for (const piece of pieces(points, count)) {
      expect(piece).toBeLessThan(spacing * 1.001);
    }
    const total = pieces(points, count).reduce((sum, piece) => sum + piece, 0);
    expect(total).toBeGreaterThan(spacing * (count - 1) * 0.99);
    expect([points[0], points[3 * (count - 1)]]).toEqual(ends);
  });

  it("leaves a piece between two held points as it is, and the rest no longer than theirs", () => {
    const count = 21;
    const points = hanging(count);
    const spacing = spacingFor(points, count, 1.02);
    const held = new Set([0, 10, 11, count - 1]);
    const before = points.slice();
    new RopeLength(count, spacing).solve(points, (point) => held.has(point));
    for (const point of held) {
      expect(points.slice(3 * point, 3 * point + 3)).toEqual(
        before.slice(3 * point, 3 * point + 3),
      );
    }
    for (const [piece, long] of pieces(points, count).entries()) {
      if (piece !== 10) {
        expect(long).toBeLessThan(spacing * 1.001);
      }
    }
  });

  it("lets a slack piece be, and pulls a stretched one in to its length", () => {
    const count = 4;
    // Pieces 0.1, 0.3 and 0.25 long, the rope's 0.2: the first slack, the others stretched.
    const points = new Float32Array([0, 0, 0, 0.1, 0, 0, 0.4, 0, 0, 0.65, 0, 0]);
    new RopeLength(count, 0.2).solve(points, (point) => point === 0);
    const [first, second, third] = pieces(points, count);
    expect(first).toBeLessThan(0.2);
    expect(second).toBeCloseTo(0.2, 6);
    expect(third).toBeCloseTo(0.2, 6);
  });

  it("pulls a loose end in to its length, the rope hanging from the held end", () => {
    const count = 6;
    const points = new Float32Array([
      0, 0, 0, 0, -0.21, 0, 0, -0.42, 0, 0, -0.63, 0, 0, -0.84, 0, 0, -1.05, 0,
    ]);
    new RopeLength(count, 0.2).solve(points, (point) => point === 0);
    for (const piece of pieces(points, count)) {
      expect(piece).toBeCloseTo(0.2, 6);
    }
    expect(points[3 * 5 + 1]).toBeCloseTo(-1, 6);
  });

  it("goes round the edge a bent piece goes over, no longer than the others", () => {
    // Up a face to its edge at (0, 1, 0) and back along the top, the piece across it bent there.
    const points = new Float32Array([
      0, 0.4, 0.01, 0, 0.7, 0.01, 0, 1, -0.2, 0, 1, -0.45, 0, 1, -0.6,
    ]);
    const length = new RopeLength(5, 0.33);
    length.bend(1, 0, 1, 0);
    length.solve(points, (point) => point === 0 || point === 4);
    const bend = { x: 0, y: 0, z: 0 };
    expect(length.bentAt(1, bend)).toBe(true);
    const round =
      Math.hypot(0 - (points[3] ?? 0), 1 - (points[4] ?? 0), 0 - (points[5] ?? 0)) +
      Math.hypot((points[6] ?? 0) - 0, (points[7] ?? 0) - 1, (points[8] ?? 0) - 0);
    expect(round).toBeLessThan(0.33 * 1.001);
    expect(round).toBeGreaterThan(0.3);
    for (const [piece, long] of pieces(points, 5).entries()) {
      if (piece !== 1) {
        expect(long).toBeLessThan(0.33 * 1.001);
      }
    }
    length.straighten();
    expect(length.bentAt(1, bend)).toBe(false);
  });
});
