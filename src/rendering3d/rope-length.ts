/**
 * A rope's length, held (#329): its points moved, as little as they can be, so no piece between
 * two of them is longer than the rope's pieces are, every piece at once, the points something
 * holds left where they are; a piece shorter is slack, the rope between them lying loose, and is
 * let be. Each piece's length is a sum each shares with the next, so they're
 * solved together, as one row of sums after another (Thomas's way, a pass along the rope and one
 * back): a rope comes to its length in a pass or two, where bringing its pieces to their length
 * one at a time, each undoing the last a little, takes as many passes as it has pieces. Rapier's
 * steps leave a rope as stretchy as their passes are few; this holds it as a static rope is.
 *
 * A piece that goes over an edge is bent there (`bend`): its length is the way from its first
 * point to the edge and on to its second, so the rope wraps the edge as long as it is, and lies
 * still on it, rather than be pulled straight through it and pushed back out each step.
 */
export class RopeLength {
  /** How many times a solve works the pieces out afresh, each time from where the last left
   * them: their ways change as the points move, a little. */
  private static readonly PASSES = 4;
  /** The least share of a pass's pulls tried, halving them, before it's left undone: a long way
   * from its length, as a rope just laid afresh is, the whole of a pass can overshoot. */
  private static readonly LEAST_SHARE = 1 / 8;
  /** How much shorter than the rope's a piece may be, as a share of it, and still be taut. */
  private static readonly SLACK = 0.002;
  /** How fast a taut piece may lengthen or shorten, in metres a second, and be let be. */
  private static readonly CREEP = 1e-6;

  /** The way each piece leaves its first point and comes into its second, x, y and z each: the
   * same, but for a bent piece; how much longer it is than the rope's pieces, in metres, if it's
   * taut; and how fast it's lengthening, in metres a second, if it's taut. */
  private readonly leaving: Float64Array;
  private readonly coming: Float64Array;
  private readonly over: Float64Array;
  private readonly rates: Float64Array;
  /** Which pieces are taut, held to the rope's length, in a pass (1), and which aren't. */
  private readonly taut: Uint8Array;
  /** Where each bent piece is bent, x, y and z, and whether it is. */
  private readonly bends: Float32Array;
  private readonly bent: Uint8Array;
  /** The sums: each piece's own share (the diagonal) and the share it has with the next. */
  private readonly own: Float64Array;
  private readonly shared: Float64Array;
  /** How much each piece pulls its points together: the sums' answer, and the row's carried
   * along as it's worked out. */
  private readonly pulls: Float64Array;
  private readonly carried: Float64Array;
  /** The points as they were before a pass, to go back to. */
  private readonly kept: Float32Array;

  constructor(
    readonly count: number,
    readonly spacing: number,
  ) {
    const pieces = Math.max(count - 1, 0);
    this.leaving = new Float64Array(pieces * 3);
    this.coming = new Float64Array(pieces * 3);
    this.over = new Float64Array(pieces);
    this.rates = new Float64Array(pieces);
    this.taut = new Uint8Array(pieces);
    this.bends = new Float32Array(pieces * 3);
    this.bent = new Uint8Array(pieces);
    this.own = new Float64Array(pieces);
    this.shared = new Float64Array(pieces);
    this.pulls = new Float64Array(pieces);
    this.carried = new Float64Array(pieces);
    this.kept = new Float32Array(count * 3);
  }

  /** Bends the piece `piece` over an edge at (`x`, `y`, `z`): its length goes round it. */
  bend(piece: number, x: number, y: number, z: number): void {
    this.bends[3 * piece] = x;
    this.bends[3 * piece + 1] = y;
    this.bends[3 * piece + 2] = z;
    this.bent[piece] = 1;
  }

  /** Straightens every piece: none goes over an edge. */
  straighten(): void {
    this.bent.fill(0);
  }

  /** Whether the piece `piece` is bent over an edge, and where, into `into`. */
  bentAt(piece: number, into: { x: number; y: number; z: number }): boolean {
    if ((this.bent[piece] ?? 0) === 0) {
      return false;
    }
    into.x = this.bends[3 * piece] ?? 0;
    into.y = this.bends[3 * piece + 1] ?? 0;
    into.z = this.bends[3 * piece + 2] ?? 0;
    return true;
  }

  /** Brings `points` (x, y and z each, `count` of them) to the rope's length, but not those that
   * are `held`, in `passes` passes. */
  solve(points: Float32Array, held: (point: number) => boolean, passes = RopeLength.PASSES): void {
    for (let pass = 0; pass < passes; pass += 1) {
      this.pass(points, held);
    }
  }

  /**
   * Brings `velocities` (x, y and z each) to keep the rope's length, `points` brought to it: the
   * points of each taut piece going neither apart nor together along it, the free ones slowed or
   * sped as little as they can be, every taut piece at once; a slack piece let be. A rope's points
   * brought back to its length after each step go on from there along it: they don't spring back
   * from it, and it doesn't tremble.
   */
  steady(points: Float32Array, velocities: Float32Array, held: (point: number) => boolean): void {
    const pieces = this.count - 1;
    if (pieces < 1) {
      return;
    }
    this.ways(points, held);
    const { leaving, coming, rates, taut } = this;
    let any = false;
    for (let piece = 0; piece < pieces; piece += 1) {
      const a = 3 * piece;
      const rate =
        (coming[a] ?? 0) * (velocities[a + 3] ?? 0) +
        (coming[a + 1] ?? 0) * (velocities[a + 4] ?? 0) +
        (coming[a + 2] ?? 0) * (velocities[a + 5] ?? 0) -
        (leaving[a] ?? 0) * (velocities[a] ?? 0) -
        (leaving[a + 1] ?? 0) * (velocities[a + 1] ?? 0) -
        (leaving[a + 2] ?? 0) * (velocities[a + 2] ?? 0);
      rates[piece] = (taut[piece] ?? 0) === 1 ? rate : 0;
      any ||= Math.abs(rates[piece] ?? 0) > RopeLength.CREEP;
    }
    if (any) {
      this.sums(rates, held);
      this.pull(velocities, held, 1);
    }
  }

  private pass(points: Float32Array, held: (point: number) => boolean): void {
    if (this.count < 2) {
      return;
    }
    const was = this.ways(points, held);
    if (was < 1e-14) {
      return;
    }
    this.sums(this.over, held);
    // Each piece's pull moves its free points, towards each other or apart: all of it, or,
    // where that leaves the rope further from its length than it was, half of it, or less.
    const { kept } = this;
    kept.set(points);
    for (let share = 1; share >= RopeLength.LEAST_SHARE; share /= 2) {
      if (share < 1) {
        points.set(kept);
      }
      this.pull(points, held, share);
      if (this.far(points, held) < was) {
        return;
      }
    }
    points.set(kept);
  }

  /**
   * How much each piece must pull its points together (`pulls`, less than nothing), for each
   * taut piece's `off` (how much too long it is, or how fast it's lengthening) to be taken out of
   * it, every taut piece at once: the others are let be. Each piece's sum shares a point with the
   * next's, so the sums are worked out as one row after another, along the rope and back.
   */
  private sums(off: Float64Array, held: (point: number) => boolean): void {
    const { own, shared, pulls, carried, leaving, coming, taut } = this;
    const pieces = this.count - 1;
    for (let piece = 0; piece < pieces; piece += 1) {
      const first = held(piece) ? 0 : 1;
      const second = held(piece + 1) ? 0 : 1;
      // A piece with nothing to take out, or held at both ends, is as it is: its sum says so,
      // alone.
      const taking = (taut[piece] ?? 0) === 1;
      own[piece] = taking && first + second > 0 ? first + second : 1;
      const a = 3 * piece;
      shared[piece] =
        taking && piece < pieces - 1 && (taut[piece + 1] ?? 0) === 1
          ? -second *
            ((coming[a] ?? 0) * (leaving[a + 3] ?? 0) +
              (coming[a + 1] ?? 0) * (leaving[a + 4] ?? 0) +
              (coming[a + 2] ?? 0) * (leaving[a + 5] ?? 0))
          : 0;
    }
    // Along the rope, each row's sum carried into the next; then back, each pull found.
    let before = 0;
    let pulledBefore = 0;
    for (let piece = 0; piece < pieces; piece += 1) {
      const above = piece > 0 ? (shared[piece - 1] ?? 0) : 0;
      const diagonal = (own[piece] ?? 1) - above * before;
      const safe = Math.abs(diagonal) > 1e-12 ? diagonal : 1e-12;
      before = (shared[piece] ?? 0) / safe;
      carried[piece] = before;
      pulledBefore = (-(off[piece] ?? 0) - above * pulledBefore) / safe;
      pulls[piece] = pulledBefore;
    }
    for (let piece = pieces - 2; piece >= 0; piece -= 1) {
      pulls[piece] = (pulls[piece] ?? 0) - (carried[piece] ?? 0) * (pulls[piece + 1] ?? 0);
    }
  }

  /** Each piece's pull, `share` of it, moving its free points along it: `values`, their
   * places, or their ways. */
  private pull(values: Float32Array, held: (point: number) => boolean, share: number): void {
    const { leaving, coming, pulls } = this;
    for (let piece = 0; piece < this.count - 1; piece += 1) {
      const pull = (pulls[piece] ?? 0) * share;
      const a = 3 * piece;
      if (!held(piece)) {
        values[a] = (values[a] ?? 0) - (leaving[a] ?? 0) * pull;
        values[a + 1] = (values[a + 1] ?? 0) - (leaving[a + 1] ?? 0) * pull;
        values[a + 2] = (values[a + 2] ?? 0) - (leaving[a + 2] ?? 0) * pull;
      }
      if (!held(piece + 1)) {
        values[a + 3] = (values[a + 3] ?? 0) + (coming[a] ?? 0) * pull;
        values[a + 4] = (values[a + 4] ?? 0) + (coming[a + 1] ?? 0) * pull;
        values[a + 5] = (values[a + 5] ?? 0) + (coming[a + 2] ?? 0) * pull;
      }
    }
  }

  /**
   * Each piece's ways, from its first point and into its second, straight or round its bend, and
   * how much too long it is; and how much too long its pieces are, all told: the sum of each
   * one's, squared, of those not held at both ends.
   */
  private ways(points: Float32Array, held: (point: number) => boolean): number {
    const { leaving, coming, over, taut, bends, bent, spacing } = this;
    let sum = 0;
    for (let piece = 0; piece < this.count - 1; piece += 1) {
      const a = 3 * piece;
      const ax = points[a] ?? 0;
      const ay = points[a + 1] ?? 0;
      const az = points[a + 2] ?? 0;
      const bx = points[a + 3] ?? 0;
      const by = points[a + 4] ?? 0;
      const bz = points[a + 5] ?? 0;
      let long: number;
      if ((bent[piece] ?? 0) === 1) {
        const cx = bends[a] ?? 0;
        const cy = bends[a + 1] ?? 0;
        const cz = bends[a + 2] ?? 0;
        const first = RopeLength.unit(cx - ax, cy - ay, cz - az, leaving, a);
        const second = RopeLength.unit(bx - cx, by - cy, bz - cz, coming, a);
        long = first + second;
      } else {
        long = RopeLength.unit(bx - ax, by - ay, bz - az, leaving, a);
        coming[a] = leaving[a] ?? 0;
        coming[a + 1] = leaving[a + 1] ?? 0;
        coming[a + 2] = leaving[a + 2] ?? 0;
      }
      // Taut: as long as the rope's piece, or longer, or a hair shorter; and not held at both
      // ends, as it is then.
      const tight = long >= spacing * (1 - RopeLength.SLACK) && !(held(piece) && held(piece + 1));
      const off = tight ? long - spacing : 0;
      over[piece] = off;
      taut[piece] = tight ? 1 : 0;
      sum += off * off;
    }
    return sum;
  }

  /** How much too long its pieces are, all told, as `ways` says, its ways kept. */
  private far(points: Float32Array, held: (point: number) => boolean): number {
    const { bends, bent, spacing } = this;
    let sum = 0;
    for (let piece = 0; piece < this.count - 1; piece += 1) {
      if (held(piece) && held(piece + 1)) {
        continue;
      }
      const a = 3 * piece;
      const ax = points[a] ?? 0;
      const ay = points[a + 1] ?? 0;
      const az = points[a + 2] ?? 0;
      const bx = points[a + 3] ?? 0;
      const by = points[a + 4] ?? 0;
      const bz = points[a + 5] ?? 0;
      let long: number;
      if ((bent[piece] ?? 0) === 1) {
        const cx = bends[a] ?? 0;
        const cy = bends[a + 1] ?? 0;
        const cz = bends[a + 2] ?? 0;
        long = Math.hypot(cx - ax, cy - ay, cz - az) + Math.hypot(bx - cx, by - cy, bz - cz);
      } else {
        long = Math.hypot(bx - ax, by - ay, bz - az);
      }
      if (long >= spacing * (1 - RopeLength.SLACK)) {
        sum += (long - spacing) ** 2;
      }
    }
    return sum;
  }

  /** The way (`dx`, `dy`, `dz`), a metre long, into `into` at `at`; and how long it was. */
  private static unit(dx: number, dy: number, dz: number, into: Float64Array, at: number): number {
    const long = Math.hypot(dx, dy, dz);
    if (long > 1e-9) {
      into[at] = dx / long;
      into[at + 1] = dy / long;
      into[at + 2] = dz / long;
    } else {
      into[at] = 0;
      into[at + 1] = -1;
      into[at + 2] = 0;
    }
    return long;
  }
}
