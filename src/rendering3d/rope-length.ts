/**
 * A rope's length, held (#329, #365): a chain of points, each piece between two of them as long
 * as the rope's piece there (`rest`), every piece at once, the points something holds left where
 * they are. Each piece's length is a sum each shares with the next, so they're solved together,
 * as one row of sums after another (Thomas's way, a pass along the chain and one back): a rope
 * comes to its length in a pass or two, where bringing its pieces to their length one at a time,
 * each undoing the last a little, takes as many passes as it has pieces, and leaves a long rope
 * stretchy. A piece is held to its length both ways: a rope pushed together bends, as a rope
 * does, rather than its pieces shrink.
 *
 * A piece that goes over an edge is bent there (`bend`): its length is the way from its first
 * point to the edge and on to its second, so the rope wraps the edge as long as it is, and lies
 * still on it, rather than be pulled straight through it and pushed back out each step.
 *
 * The chain is any the rope makes: its own points, or with points put in between them, where a
 * hand or a device holds it, its pieces cut there (`SoftRope`).
 */
export class RopeLength {
  /** How many times a solve works the pieces out afresh, each time from where the last left
   * them: their ways change as the points move, a little. */
  static readonly PASSES = 2;
  /** The least share of a pass's pulls tried, halving them, before it's left undone: a long way
   * from its length, as a rope just laid afresh is, the whole of a pass can overshoot. */
  private static readonly LEAST_SHARE = 1 / 8;
  /** How much each piece's sum gives, next to a free point's 1: a chain pulled straight has no
   * single answer to how hard each piece pulls, and this picks the least. */
  private static readonly GIVE = 1e-6;

  /** The way each piece leaves its first point and comes into its second, x, y and z each: the
   * same, but for a bent piece; and how much longer it is than its length, in metres. */
  private readonly leaving: Float64Array;
  private readonly coming: Float64Array;
  private readonly over: Float64Array;
  /** Where each bent piece is bent, x, y and z, and whether it is. */
  private readonly bends: Float64Array;
  private readonly bent: Uint8Array;
  /** The sums: each piece's own share (the diagonal) and the share it has with the next. */
  private readonly own: Float64Array;
  private readonly shared: Float64Array;
  /** How much each piece pulls its points together: the sums' answer, and the row's carried
   * along as it's worked out. */
  private readonly pulls: Float64Array;
  private readonly carried: Float64Array;
  /** The points as they were before a pass, to go back to. */
  private readonly kept: Float64Array;

  /** A solver for chains of at most `capacity` points. */
  constructor(readonly capacity: number) {
    const pieces = Math.max(capacity - 1, 0);
    this.leaving = new Float64Array(pieces * 3);
    this.coming = new Float64Array(pieces * 3);
    this.over = new Float64Array(pieces);
    this.bends = new Float64Array(pieces * 3);
    this.bent = new Uint8Array(pieces);
    this.own = new Float64Array(pieces);
    this.shared = new Float64Array(pieces);
    this.pulls = new Float64Array(pieces);
    this.carried = new Float64Array(pieces);
    this.kept = new Float64Array(capacity * 3);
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

  /** Brings the first `count` of `points` (x, y and z each) to their pieces' lengths, `rest`,
   * in `passes` passes: each point moved as much as its share of a pull (`giving`): 1 a bare
   * point's, less one weighed on, 0 one held where it is. */
  solve(
    points: Float64Array,
    giving: Float64Array,
    rest: Float64Array,
    count: number,
    passes = RopeLength.PASSES,
  ): void {
    for (let pass = 0; pass < passes; pass += 1) {
      this.pass(points, giving, rest, count);
    }
  }

  /** How much too long or too short its pieces are, all told: the sum of each one's, squared,
   * of those not held at both ends. */
  off(points: Float64Array, giving: Float64Array, rest: Float64Array, count: number): number {
    let sum = 0;
    for (let piece = 0; piece < count - 1; piece += 1) {
      if ((giving[piece] ?? 0) === 0 && (giving[piece + 1] ?? 0) === 0) {
        continue;
      }
      sum += (this.long(points, piece) - (rest[piece] ?? 0)) ** 2;
    }
    return sum;
  }

  private pass(
    points: Float64Array,
    giving: Float64Array,
    rest: Float64Array,
    count: number,
  ): void {
    if (count < 2) {
      return;
    }
    const was = this.ways(points, giving, rest, count);
    if (was < 1e-16) {
      return;
    }
    this.sums(giving, count);
    // Each piece's pull moves its free points, towards each other or apart: all of it, or,
    // where that leaves the chain further from its length than it was, half of it, or less.
    const { kept } = this;
    kept.set(points.subarray(0, 3 * count));
    for (let share = 1; share >= RopeLength.LEAST_SHARE; share /= 2) {
      if (share < 1) {
        points.set(kept.subarray(0, 3 * count));
      }
      this.pull(points, giving, count, share);
      if (this.off(points, giving, rest, count) < was) {
        return;
      }
    }
    points.set(kept.subarray(0, 3 * count));
  }

  /**
   * How much each piece must pull its points together (`pulls`, less than nothing) for each
   * piece's `over` to be taken out of it, every piece at once. Each piece's sum shares a point
   * with the next's, so the sums are worked out as one row after another, along the chain and
   * back.
   */
  private sums(giving: Float64Array, count: number): void {
    const { own, shared, pulls, carried, leaving, coming, over } = this;
    const pieces = count - 1;
    for (let piece = 0; piece < pieces; piece += 1) {
      const first = giving[piece] ?? 0;
      const second = giving[piece + 1] ?? 0;
      // A piece held at both ends is as it is: its sum says so, alone.
      own[piece] = first + second > 0 ? first + second + RopeLength.GIVE : 1;
      const a = 3 * piece;
      shared[piece] =
        piece < pieces - 1
          ? -second *
            ((coming[a] ?? 0) * (leaving[a + 3] ?? 0) +
              (coming[a + 1] ?? 0) * (leaving[a + 4] ?? 0) +
              (coming[a + 2] ?? 0) * (leaving[a + 5] ?? 0))
          : 0;
    }
    // Along the chain, each row's sum carried into the next; then back, each pull found.
    let before = 0;
    let pulledBefore = 0;
    for (let piece = 0; piece < pieces; piece += 1) {
      const above = piece > 0 ? (shared[piece - 1] ?? 0) : 0;
      const diagonal = (own[piece] ?? 1) - above * before;
      const safe = Math.abs(diagonal) > 1e-12 ? diagonal : 1e-12;
      before = (shared[piece] ?? 0) / safe;
      carried[piece] = before;
      pulledBefore = (-(over[piece] ?? 0) - above * pulledBefore) / safe;
      pulls[piece] = pulledBefore;
    }
    for (let piece = pieces - 2; piece >= 0; piece -= 1) {
      pulls[piece] = (pulls[piece] ?? 0) - (carried[piece] ?? 0) * (pulls[piece + 1] ?? 0);
    }
  }

  /** Each piece's pull, `share` of it, moving its points along it as much as each gives. */
  private pull(points: Float64Array, giving: Float64Array, count: number, share: number): void {
    const { leaving, coming, pulls } = this;
    for (let piece = 0; piece < count - 1; piece += 1) {
      const pull = (pulls[piece] ?? 0) * share;
      const a = 3 * piece;
      const first = (giving[piece] ?? 0) * pull;
      const second = (giving[piece + 1] ?? 0) * pull;
      points[a] = (points[a] ?? 0) - (leaving[a] ?? 0) * first;
      points[a + 1] = (points[a + 1] ?? 0) - (leaving[a + 1] ?? 0) * first;
      points[a + 2] = (points[a + 2] ?? 0) - (leaving[a + 2] ?? 0) * first;
      points[a + 3] = (points[a + 3] ?? 0) + (coming[a] ?? 0) * second;
      points[a + 4] = (points[a + 4] ?? 0) + (coming[a + 1] ?? 0) * second;
      points[a + 5] = (points[a + 5] ?? 0) + (coming[a + 2] ?? 0) * second;
    }
  }

  /** Each piece's ways, from its first point and into its second, straight or round its bend,
   * and how much too long it is (`over`); and how far off its pieces are, all told, as `off`. */
  private ways(
    points: Float64Array,
    giving: Float64Array,
    rest: Float64Array,
    count: number,
  ): number {
    const { leaving, coming, over, bends, bent } = this;
    let sum = 0;
    for (let piece = 0; piece < count - 1; piece += 1) {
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
        long =
          RopeLength.unit(cx - ax, cy - ay, cz - az, leaving, a) +
          RopeLength.unit(bx - cx, by - cy, bz - cz, coming, a);
      } else {
        long = RopeLength.unit(bx - ax, by - ay, bz - az, leaving, a);
        coming[a] = leaving[a] ?? 0;
        coming[a + 1] = leaving[a + 1] ?? 0;
        coming[a + 2] = leaving[a + 2] ?? 0;
      }
      const both = (giving[piece] ?? 0) === 0 && (giving[piece + 1] ?? 0) === 0;
      const off = both ? 0 : long - (rest[piece] ?? 0);
      over[piece] = off;
      sum += off * off;
    }
    return sum;
  }

  /** How long the piece `piece` of `points` is, straight or round its bend. */
  private long(points: Float64Array, piece: number): number {
    const a = 3 * piece;
    const ax = points[a] ?? 0;
    const ay = points[a + 1] ?? 0;
    const az = points[a + 2] ?? 0;
    const bx = points[a + 3] ?? 0;
    const by = points[a + 4] ?? 0;
    const bz = points[a + 5] ?? 0;
    if ((this.bent[piece] ?? 0) === 1) {
      const cx = this.bends[a] ?? 0;
      const cy = this.bends[a + 1] ?? 0;
      const cz = this.bends[a + 2] ?? 0;
      return Math.hypot(cx - ax, cy - ay, cz - az) + Math.hypot(bx - cx, by - cy, bz - cz);
    }
    return Math.hypot(bx - ax, by - ay, bz - az);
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
