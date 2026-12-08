import type { Vector3 } from "three";

import type { Pair } from "../physics";

/** Where a straight piece of rope goes round a lip of the ground (`RopeGround.lip`): how far
 * into it it goes, past a rope's thickness from its edge; how far along the piece, 0 at its
 * first end to 1 at its last, it's nearest the edge; where the edge is (`y` up, at `z`); and the
 * way from the edge the piece goes round it. */
export interface LipTouch {
  lift: number;
  share: number;
  y: number;
  z: number;
  readonly out: Vector3;
}

/**
 * The ground the ropes lie on (#329): the route's line in the physics' plane (`Terrain`), carried
 * level across the trail, as the 3D ground beside the trail is (`GlacierShape`): a point `x`
 * metres up the route and `y` up is under the world's `z = −x`, whatever its `x`. Up a face, the
 * ground is the face; over a crevasse, its floor far below. It says how far a point is above it
 * and which way is out of it, for a rope to be pushed back out of it, and gripped on it as snow
 * and ice grip a rope: cheap enough for a rope's every point each step. Its lips, where the
 * ground turns down over an edge, it knows apart, so a rope's pieces go over them and not
 * through them (`lip`).
 */
export class RopeGround {
  /** How far either side of a point along the route the line is looked at for the nearest of
   * it, in metres: a rope's point is pushed out of the ground by no more than a rope's thickness,
   * so the ground near it is all that matters. */
  private static readonly LOOK = 0.5;

  /** The line's points, up the route and up; and each piece's way out of the ground, the left
   * of the way along it. */
  private readonly us: Float64Array;
  private readonly vs: Float64Array;
  private readonly outU: Float64Array;
  private readonly outV: Float64Array;
  /** Its lips: the corners where it turns down, more than a little, over an edge, up the route
   * and up, and the way out of each, between its two pieces'; and the ways out of the piece
   * before it and the piece after it, the faces whose ice meets there. */
  private readonly lipU: Float64Array;
  private readonly lipV: Float64Array;
  private readonly lipOutU: Float64Array;
  private readonly lipOutV: Float64Array;
  private readonly lipFaces: Float64Array;

  /** How sharply the ground must turn down at a corner for it to be a lip: the sine of the
   * turn. */
  private static readonly LIP = 0.17;

  constructor(line: readonly Pair[]) {
    const count = line.length;
    this.us = new Float64Array(count);
    this.vs = new Float64Array(count);
    for (const [index, [u, v]] of line.entries()) {
      this.us[index] = u;
      this.vs[index] = v;
    }
    this.outU = new Float64Array(Math.max(count - 1, 0));
    this.outV = new Float64Array(Math.max(count - 1, 0));
    for (let index = 0; index < count - 1; index += 1) {
      const du = (this.us[index + 1] ?? 0) - (this.us[index] ?? 0);
      const dv = (this.vs[index + 1] ?? 0) - (this.vs[index] ?? 0);
      const length = Math.hypot(du, dv) || 1;
      this.outU[index] = -dv / length;
      this.outV[index] = du / length;
    }
    const lips: number[] = [];
    for (let index = 1; index < count - 1; index += 1) {
      // Turning down: from the way along the piece before to the way along the next, clockwise.
      const beforeU = this.outV[index - 1] ?? 0;
      const beforeV = -(this.outU[index - 1] ?? 0);
      const afterU = this.outV[index] ?? 0;
      const afterV = -(this.outU[index] ?? 0);
      if (beforeU * afterV - beforeV * afterU < -RopeGround.LIP) {
        lips.push(index);
      }
    }
    this.lipU = new Float64Array(lips.map((index) => this.us[index] ?? 0));
    this.lipV = new Float64Array(lips.map((index) => this.vs[index] ?? 0));
    this.lipOutU = new Float64Array(lips.length);
    this.lipOutV = new Float64Array(lips.length);
    this.lipFaces = new Float64Array(lips.length * 4);
    for (const [at, index] of lips.entries()) {
      const u = (this.outU[index - 1] ?? 0) + (this.outU[index] ?? 0);
      const v = (this.outV[index - 1] ?? 0) + (this.outV[index] ?? 0);
      const length = Math.hypot(u, v) || 1;
      this.lipOutU[at] = u / length;
      this.lipOutV[at] = v / length;
      this.lipFaces[4 * at] = this.outU[index - 1] ?? 0;
      this.lipFaces[4 * at + 1] = this.outV[index - 1] ?? 1;
      this.lipFaces[4 * at + 2] = this.outU[index] ?? 0;
      this.lipFaces[4 * at + 3] = this.outV[index] ?? 1;
    }
  }

  /**
   * How far a point of the world `y` up and at `z` is above the ground, in metres, below it less
   * than nothing, wherever across the trail it is; and the way out of the ground nearest it,
   * into `out`. Off the line's ends, the ground runs on level.
   */
  above(y: number, z: number, out: Vector3): number {
    const u = -z;
    const { us, vs, outU, outV } = this;
    const pieces = us.length - 1;
    if (pieces < 1) {
      out.set(0, 1, 0);
      return y - (vs[0] ?? Number.NEGATIVE_INFINITY);
    }
    const first = Math.max(this.indexAt(u - RopeGround.LOOK) - 1, 0);
    const last = Math.min(this.indexAt(u + RopeGround.LOOK) + 1, pieces - 1);
    let nearest = Infinity;
    let height = 0;
    for (let piece = first; piece <= last; piece += 1) {
      const au = us[piece] ?? 0;
      const av = vs[piece] ?? 0;
      const du = (us[piece + 1] ?? 0) - au;
      const dv = (vs[piece + 1] ?? 0) - av;
      const long = du * du + dv * dv;
      const share =
        long < 1e-12 ? 0 : Math.min(Math.max(((u - au) * du + (y - av) * dv) / long, 0), 1);
      const offU = u - (au + du * share);
      const offV = y - (av + dv * share);
      const far = offU * offU + offV * offV;
      if (far >= nearest) {
        continue;
      }
      nearest = far;
      // The way out: the piece's own, or at a corner between two, the two's together.
      let wayU = outU[piece] ?? 0;
      let wayV = outV[piece] ?? 1;
      const corner = share <= 0 ? piece - 1 : share >= 1 ? piece + 1 : -1;
      if (corner >= 0 && corner < pieces) {
        wayU += outU[corner] ?? 0;
        wayV += outV[corner] ?? 0;
        const length = Math.hypot(wayU, wayV) || 1;
        wayU /= length;
        wayV /= length;
      }
      const distance = Math.sqrt(far);
      height = offU * wayU + offV * wayV >= 0 ? distance : -distance;
      out.set(0, wayV, -wayU);
    }
    return height;
  }

  /**
   * Whether a straight piece of rope from `a` to `b` (each `y` up, at `z`, wherever across the
   * trail) goes round a lip of the ground, as a rope's piece between two of its points on either
   * side of an edge does: nearer the edge than `radius`, the rope's thickness, or into it. And,
   * into `touch`, the lip it goes into most, how far, where its edge is, where along the piece it
   * comes nearest it, and which way from the edge the piece goes round it: towards where it would
   * have gone, if it clears the ice, so a piece only grazing the edge goes round it no further than
   * it would have; or out of the edge, between its two sides, if it cuts into the ice.
   *
   * The ice under an edge is what's behind both its faces, the one up to it and the one on from
   * it: a piece lying on the snow at the foot of a face, or hanging in front of it, is outside it,
   * however far under the edge it is (#391). And a piece cuts into the ice under an edge no deeper
   * than it's long: a piece in the ice further from the edge than that, at the foot of the face or
   * behind it, is the ground's to push out (`above`), and bent round an edge metres away its
   * length would go there and back, flinging the rope across the glacier.
   */
  lip(ay: number, az: number, by: number, bz: number, radius: number, touch: LipTouch): boolean {
    const { lipU, lipV, lipOutU, lipOutV, lipFaces } = this;
    const au = -az;
    const bu = -bz;
    const du = bu - au;
    const dv = by - ay;
    const long = du * du + dv * dv;
    if (lipU.length === 0 || long < 1e-12) {
      return false;
    }
    const reach = radius + Math.sqrt(long) / 2;
    const from = Math.min(au, bu) - reach;
    const till = Math.max(au, bu) + reach;
    let low = 0;
    let high = lipU.length;
    while (low < high) {
      const middle = (low + high) >> 1;
      if ((lipU[middle] ?? 0) < from) {
        low = middle + 1;
      } else {
        high = middle;
      }
    }
    touch.lift = 0;
    for (let at = low; at < lipU.length && (lipU[at] ?? 0) <= till; at += 1) {
      const cu = lipU[at] ?? 0;
      const cv = lipV[at] ?? 0;
      const share = ((cu - au) * du + (cv - ay) * dv) / long;
      if (share <= 0 || share >= 1) {
        continue;
      }
      // From the edge to the nearest point of the piece: out of the ice, or into it.
      const offU = au + du * share - cu;
      const offV = ay + dv * share - cv;
      const wayU = lipOutU[at] ?? 0;
      const wayV = lipOutV[at] ?? 1;
      const far = Math.hypot(offU, offV);
      const f = 4 * at;
      const outside =
        offU * (lipFaces[f] ?? 0) + offV * (lipFaces[f + 1] ?? 1) > 0 ||
        offU * (lipFaces[f + 2] ?? 0) + offV * (lipFaces[f + 3] ?? 1) > 0;
      if (!outside && far * far > long) {
        continue;
      }
      const lift = outside ? radius - far : radius + far;
      if (lift <= touch.lift) {
        continue;
      }
      touch.lift = lift;
      touch.share = share;
      touch.y = cv;
      touch.z = -cu;
      if (outside && far > 1e-9) {
        touch.out.set(0, offV / far, -offU / far);
      } else {
        touch.out.set(0, wayV, -wayU);
      }
    }
    return touch.lift > 0;
  }

  /** The piece of the line `u` metres up the route is over: the last whose start is at or
   * before it. */
  private indexAt(u: number): number {
    const { us } = this;
    let low = 0;
    let high = us.length - 1;
    while (high - low > 1) {
      const middle = (low + high) >> 1;
      if ((us[middle] ?? 0) <= u) {
        low = middle;
      } else {
        high = middle;
      }
    }
    return low;
  }
}
