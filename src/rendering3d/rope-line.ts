import { Vector3 } from "three";
import type { Material } from "three";

import type { Point } from "../physics";
import { RopeCurve } from "../rendering/rope-curve";
import type { Chain, Held } from "../rendering/rope-curve";
import { RopeSides } from "./rope-sides";
import type { SideHold } from "./rope-sides";
import { RopeStrand } from "./rope-strand";
import type { StrandPoint } from "./rope-strand";
import type { Trail } from "./trail";

/** Where a climber's gear holds a fixed line this frame, as the 3D picture draws it (#329): the
 * place on it the physics has its carabiner (`on`, in the slope's plane), where it's drawn in
 * the world, the share of a climber's weight it bears, whether hands pull the rope tight from
 * it, and how far across itself the rope quivers as it comes taut. */
export interface RopeHold {
  readonly on: Point;
  readonly at: StrandPoint;
  readonly load: number;
  readonly pulled: boolean;
  readonly quiver: number;
}

/**
 * A fixed line in 3D (#329): the 2D picture's rope (`RopeCurve`), with all it does there, a
 * smooth curve through the physics' chain that lies on the snow, sags and sways in the gust,
 * lifts to a hand on the jumar and runs taut to the anchor above a climber whose weight it
 * bears, bent into the world beside the trail (`Trail.place`, `side` metres to the right) and
 * out to the hands and carabiners where they are in the world (`RopeSides`). It keeps only the
 * picture's own: the curve, the sides and the tube.
 */
export class RopeLine {
  /** How far above the snow the rope's centre lies, in metres: a little under its thickness, as
   * a rope sinks into the surface. */
  static readonly ON_THE_SNOW = 0.004;
  /** The fixed line's radius: 9 mm static rope. */
  static readonly RADIUS = 0.0045;
  /** How the drawn rope is thinned where it runs straight: the turn, in radians, at which a
   * point is kept, the longest and the shortest piece between two kept, and how near what holds
   * it every point is kept, in metres. */
  private static readonly TURN = 0.05;
  private static readonly LONGEST_PIECE = 0.9;
  private static readonly SHORTEST_PIECE = 0.02;
  private static readonly NEAR_A_HOLD = 0.6;

  readonly strand: RopeStrand;
  private readonly curve = new RopeCurve();
  private readonly sides = new RopeSides();
  private readonly chain: { points: readonly Point[] } & Chain = {
    points: [],
    get length(): number {
      return this.points.length;
    },
    x(index: number): number {
      return this.points[index]?.x ?? Number.NaN;
    },
    y(index: number): number {
      return this.points[index]?.y ?? Number.NaN;
    },
  };
  private readonly held: Held[] = [];
  private readonly sideHolds: SideHold[] = [];
  /** What the rope was last drawn from: how many held it, whether it hung free of the snow
   * anywhere (it sways), and where the physics had it, summed. */
  private lastHeld = -1;
  private free = true;
  private lies = Number.NaN;
  private xs = new Float64Array(0);
  private ys = new Float64Array(0);
  private side = new Float64Array(0);
  private readonly points: Vector3[] = [];

  /** `links` is how many of the physics' points it has. */
  constructor(
    links: number,
    colour: number,
    material: Material,
    private readonly trail: Trail,
    private readonly beside: number,
  ) {
    // The curve puts in a few pieces a link, and a point for each hold.
    this.strand = new RopeStrand((links + 8) * 8, RopeLine.RADIUS, colour, material);
  }

  /** Where the rope is drawn now, in the world: its points, as many as `length`. */
  get drawn(): readonly Vector3[] {
    return this.points;
  }

  get length(): number {
    return this.strand.length;
  }

  /** The rope this frame: along the physics' `chain`, held by `holds`, over the ground whose
   * height `ground` gives in the slope's plane, on a gust of `gust`, 0 to 1, at `elapsed`
   * seconds of picture. */
  shape(
    chain: readonly Point[],
    holds: readonly RopeHold[],
    ground: (x: number) => number,
    gust: number,
    elapsed: number,
  ): void {
    // A rope nobody holds, lying on the snow where it lay, is drawn as it was.
    const lies = RopeLine.signature(chain);
    if (holds.length === 0 && this.lastHeld === 0 && !this.free && lies === this.lies) {
      return;
    }
    this.lies = lies;
    this.lastHeld = holds.length;
    const { trail, beside } = this;
    this.chain.points = chain;
    this.held.length = 0;
    this.sideHolds.length = 0;
    for (const hold of holds) {
      const x = -hold.at.z;
      const y = hold.at.y - RopeLine.ON_THE_SNOW;
      this.held.push({
        on: hold.on,
        drawn: { x, y },
        load: hold.load,
        pulled: hold.pulled,
        quiver: hold.quiver,
      });
      this.sideHolds.push({
        x,
        y,
        side: hold.at.x - trail.aside(x),
        load: hold.load,
        pulled: hold.pulled,
      });
    }
    this.free = this.curve.shape(this.chain, this.held, ground, gust, elapsed);
    const { curve } = this;
    const count = Math.min(curve.length, this.strand.capacity);
    if (this.xs.length < count) {
      this.xs = new Float64Array(count);
      this.ys = new Float64Array(count);
      this.side = new Float64Array(count);
    }
    for (let index = 0; index < count; index += 1) {
      this.xs[index] = curve.x(index);
      this.ys[index] = curve.y(index);
    }
    this.sides.fill(this.xs, this.ys, count, beside, this.sideHolds, this.side);
    while (this.points.length < count) {
      this.points.push(new Vector3());
    }
    // Where the rope runs straight, a point every so often is enough: a ring of the tube is
    // kept where it turns, near what holds it, and at its ends.
    let kept = 0;
    for (let index = 0; index < count; index += 1) {
      const x = this.xs[index] ?? 0;
      const point = this.points[kept];
      point?.set(
        trail.aside(x) + (this.side[index] ?? beside),
        (this.ys[index] ?? 0) + RopeLine.ON_THE_SNOW,
        -x,
      );
      if (point !== undefined && this.keeps(index, count, kept, holds)) {
        kept += 1;
      }
    }
    this.strand.along(this.points, kept);
  }

  /** A sum of where the physics has a rope's points: it changes as any of them moves. */
  private static signature(chain: readonly Point[]): number {
    let sum = 0;
    for (const [index, { x, y }] of chain.entries()) {
      sum += (x * 1.618 + y * 2.718) * (index + 1);
    }
    return sum;
  }

  /** Whether the curve's point `index`, just set as the drawn one `kept`, is kept: an end; near a
   * hold; or where the rope turns from the last kept, or has gone far enough from it. */
  private keeps(index: number, count: number, kept: number, holds: readonly RopeHold[]): boolean {
    const { points } = this;
    const here = points[kept];
    const last = points[kept - 1];
    const before = points[kept - 2];
    if (index === 0 || index === count - 1 || here === undefined || last === undefined) {
      return true;
    }
    for (const { at } of holds) {
      const near = (here.x - at.x) ** 2 + (here.y - at.y) ** 2 + (here.z - at.z) ** 2;
      if (near < RopeLine.NEAR_A_HOLD ** 2) {
        return true;
      }
    }
    const far = here.distanceTo(last);
    if (far > RopeLine.LONGEST_PIECE) {
      return true;
    }
    if (before === undefined) {
      return far > RopeLine.SHORTEST_PIECE;
    }
    const ax = last.x - before.x;
    const ay = last.y - before.y;
    const az = last.z - before.z;
    const bx = here.x - last.x;
    const by = here.y - last.y;
    const bz = here.z - last.z;
    const cos =
      (ax * bx + ay * by + az * bz) / (Math.hypot(ax, ay, az) * Math.hypot(bx, by, bz) || 1);
    return cos < Math.cos(RopeLine.TURN) && far > RopeLine.SHORTEST_PIECE;
  }

  /** The point of the rope as drawn nearest a point of the world, into `into`. */
  nearest(to: StrandPoint, into: Vector3): Vector3 {
    let best = Infinity;
    for (let index = 0; index < this.length; index += 1) {
      const point = this.points[index];
      if (point === undefined) {
        continue;
      }
      const far = (point.x - to.x) ** 2 + (point.y - to.y) ** 2 + (point.z - to.z) ** 2;
      if (far < best) {
        best = far;
        into.copy(point);
      }
    }
    return into;
  }

  /** The way along the rope as drawn at its point nearest `to`, toward its second anchor, into
   * `into`: a carabiner on it lies along it. */
  way(to: StrandPoint, into: Vector3): Vector3 {
    let best = Infinity;
    let at = 0;
    for (let index = 0; index < this.length; index += 1) {
      const point = this.points[index];
      if (point === undefined) {
        continue;
      }
      const far = (point.x - to.x) ** 2 + (point.y - to.y) ** 2 + (point.z - to.z) ** 2;
      if (far < best) {
        best = far;
        at = index;
      }
    }
    const before = this.points[Math.max(at - 1, 0)];
    const after = this.points[Math.min(at + 1, this.length - 1)];
    if (before === undefined || after === undefined) {
      return into.set(0, 0, -1);
    }
    into.copy(after).sub(before);
    return into.lengthSq() > 1e-12 ? into.normalize() : into.set(0, 0, -1);
  }
}
