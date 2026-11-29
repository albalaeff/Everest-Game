import { BufferAttribute, BufferGeometry, Color } from "three";
import type { Quaternion } from "three";

const KINDS = [
  "nylon",
  "softshell",
  "webbing",
  "plastic",
  "metal",
  "lens",
  "skin",
  "rubber",
  "rope",
  "cordura",
  "leather",
] as const;

/** What a surface is made of, for the light: a down suit's nylon, a softshell's cloth, webbing,
 * a helmet's plastic, steel, a lens, skin, a sole's rubber, a rope, a pack's cordura, a glove's
 * leather. */
export type Kind = (typeof KINDS)[number];

/** How a surface looks: its colour and what it's made of. */
export interface Look {
  readonly colour: number;
  readonly kind: Kind;
}

/** A point in the sculpt, in metres. */
export type Point = readonly [number, number, number];

/** The bones a shape moves with: one, or several, each with its share. */
export type Moves = number | readonly (readonly [bone: number, share: number])[];

/** A slab of space: the points within `half` of the plane through `at` square to `normal`. */
export interface Slab {
  readonly at: Point;
  readonly normal: Point;
  readonly half: number;
}

/** A down suit's quilting: seams `pitch` apart along `axis` (the shape's own length, or up),
 * pinched `depth` in, the down puffing out between them. */
export interface Quilt {
  readonly pitch: number;
  readonly depth: number;
  readonly axis?: Point;
}

/** How a shape is set: turned, quilted, or cut out of its part rather than added to it. */
export interface Setting {
  readonly turn?: Quaternion;
  readonly quilt?: Quilt;
  readonly carve?: boolean;
}

/** A sculpt made into a mesh: its geometry, with each point's two nearest looks, their colours
 * (`aColor`, `aColor2`) and stuffs (`aKind`, `aKind2`, indices of `Sculpt.KINDS`), how far the
 * point is to the second's side of where they meet (`aSide`, negative on the first's), how open it
 * is to the light round it (`aOcclusion`), and the bones it moves with (`skinIndex`,
 * `skinWeight`). */
export interface Sculpted {
  readonly geometry: BufferGeometry;
  readonly triangles: number;
}

/** How the mesh is made: the parts to make (all, unless it says) and how far round a shape its
 * bones still pull. */
export interface Making {
  readonly parts?: readonly string[];
  readonly soft?: number;
}

/** One shape of a sculpt: where it is, its part and look, the bones it moves with, and its
 * distance from a point, negative inside. */
abstract class Shape {
  /** How wide a quilting seam is pinched, in metres. */
  private static readonly SEAM = 0.006;
  readonly min: [number, number, number] = [0, 0, 0];
  readonly max: [number, number, number] = [0, 0, 0];
  private quilt: {
    fx: number;
    fy: number;
    fz: number;
    ax: number;
    ay: number;
    az: number;
    pitch: number;
    depth: number;
  } | null = null;

  constructor(
    readonly part: number,
    readonly look: number,
    readonly bones: readonly (readonly [number, number])[],
    readonly carve: boolean,
  ) {}

  abstract distance(x: number, y: number, z: number, field: Field): number;

  /** Its quilting, seams along `axis` from `from`; its bounds grow by the down's puff. */
  quilted(quilt: Quilt | undefined, from: Point, axis: Point): this {
    if (quilt !== undefined) {
      const [ax, ay, az] = quilt.axis ?? axis;
      const length = Math.hypot(ax, ay, az) || 1;
      this.quilt = {
        fx: from[0],
        fy: from[1],
        fz: from[2],
        ax: ax / length,
        ay: ay / length,
        az: az / length,
        pitch: quilt.pitch,
        depth: quilt.depth,
      };
      this.grow(quilt.depth);
    }
    return this;
  }

  /** Its bounds, as a box round `centre` reaching `reach` each way. */
  protected bound(centre: Point, reach: Point): void {
    for (let axis = 0; axis < 3; axis += 1) {
      this.min[axis] = (centre[axis] ?? 0) - (reach[axis] ?? 0);
      this.max[axis] = (centre[axis] ?? 0) + (reach[axis] ?? 0);
    }
  }

  protected grow(by: number): void {
    for (let axis = 0; axis < 3; axis += 1) {
      this.min[axis] = (this.min[axis] ?? 0) - by;
      this.max[axis] = (this.max[axis] ?? 0) + by;
    }
  }

  /** A distance with the quilting's seams and puffs on it. */
  protected seamed(distance: number, x: number, y: number, z: number): number {
    const { quilt } = this;
    if (quilt === null) {
      return distance;
    }
    const along = (x - quilt.fx) * quilt.ax + (y - quilt.fy) * quilt.ay + (z - quilt.fz) * quilt.az;
    const share = along / quilt.pitch - Math.floor(along / quilt.pitch);
    const off = (Math.min(share, 1 - share) * quilt.pitch) / Shape.SEAM;
    return distance + quilt.depth * (Math.exp(-off * off) - 0.45 * Math.sin(Math.PI * share));
  }
}

/** A turned shape's frame: the world's offsets from its centre, in its own axes. */
class Frame {
  readonly m: number[];

  constructor(
    readonly cx: number,
    readonly cy: number,
    readonly cz: number,
    turn: Quaternion | undefined,
  ) {
    // The inverse of the turn, as a matrix: rows are the shape's own axes in the world.
    const { x = 0, y = 0, z = 0, w = 1 } = turn ?? {};
    this.m = [
      1 - 2 * (y * y + z * z),
      2 * (x * y + z * w),
      2 * (x * z - y * w),
      2 * (x * y - z * w),
      1 - 2 * (x * x + z * z),
      2 * (y * z + x * w),
      2 * (x * z + y * w),
      2 * (y * z - x * w),
      1 - 2 * (x * x + y * y),
    ];
  }

  /** How far a box of half-sizes `half` in the shape's axes reaches along the world's. */
  reach(half: Point): Point {
    const { m } = this;
    const across = (row: number): number =>
      Math.abs(m[row] ?? 0) * half[0] +
      Math.abs(m[row + 3] ?? 0) * half[1] +
      Math.abs(m[row + 6] ?? 0) * half[2];
    return [across(0), across(1), across(2)];
  }
}

class Ball extends Shape {
  constructor(
    part: number,
    look: number,
    bones: readonly (readonly [number, number])[],
    carve: boolean,
    private readonly at: Point,
    private readonly radius: number,
  ) {
    super(part, look, bones, carve);
    this.bound(at, [radius, radius, radius]);
  }

  distance(x: number, y: number, z: number): number {
    const [cx, cy, cz] = this.at;
    return this.seamed(Math.hypot(x - cx, y - cy, z - cz) - this.radius, x, y, z);
  }
}

/** A tapered capsule: two balls and the cone that wraps them (Inigo Quilez's round cone). */
class Cone extends Shape {
  private readonly bx: number;
  private readonly by: number;
  private readonly bz: number;
  private readonly l2: number;
  private readonly rr: number;
  private readonly a2: number;
  private readonly il2: number;

  constructor(
    part: number,
    look: number,
    bones: readonly (readonly [number, number])[],
    carve: boolean,
    private readonly a: Point,
    b: Point,
    private readonly ra: number,
    private readonly rb: number,
  ) {
    super(part, look, bones, carve);
    this.bx = b[0] - a[0];
    this.by = b[1] - a[1];
    this.bz = b[2] - a[2];
    this.l2 = this.bx * this.bx + this.by * this.by + this.bz * this.bz;
    this.rr = ra - rb;
    this.a2 = this.l2 - this.rr * this.rr;
    this.il2 = 1 / this.l2;
    const big = Math.max(ra, rb);
    for (let axis = 0; axis < 3; axis += 1) {
      this.min[axis] = Math.min(a[axis] ?? 0, b[axis] ?? 0) - big;
      this.max[axis] = Math.max(a[axis] ?? 0, b[axis] ?? 0) + big;
    }
  }

  get axis(): Point {
    return [this.bx, this.by, this.bz];
  }

  distance(x: number, y: number, z: number): number {
    const { a, bx, by, bz, l2, rr, a2, il2 } = this;
    const px = x - a[0];
    const py = y - a[1];
    const pz = z - a[2];
    const along = px * bx + py * by + pz * bz;
    const past = along - l2;
    const qx = px * l2 - bx * along;
    const qy = py * l2 - by * along;
    const qz = pz * l2 - bz * along;
    const x2 = qx * qx + qy * qy + qz * qz;
    const y2 = along * along * l2;
    const z2 = past * past * l2;
    const k = Math.sign(rr) * rr * rr * x2;
    let distance: number;
    if (Math.sign(past) * a2 * z2 > k) {
      distance = Math.sqrt(x2 + z2) * il2 - this.rb;
    } else if (Math.sign(along) * a2 * y2 < k) {
      distance = Math.sqrt(x2 + y2) * il2 - this.ra;
    } else {
      distance = (Math.sqrt(x2 * a2 * il2) + along * rr) * il2 - this.ra;
    }
    return this.seamed(distance, x, y, z);
  }
}

/** An ellipsoid, turned (Inigo Quilez's close bound of its distance). */
class Ellipsoid extends Shape {
  private readonly frame: Frame;

  constructor(
    part: number,
    look: number,
    bones: readonly (readonly [number, number])[],
    carve: boolean,
    at: Point,
    private readonly radii: Point,
    turn: Quaternion | undefined,
  ) {
    super(part, look, bones, carve);
    this.frame = new Frame(at[0], at[1], at[2], turn);
    this.bound(at, this.frame.reach(radii));
  }

  distance(x: number, y: number, z: number): number {
    const { frame, radii } = this;
    const { m } = frame;
    const dx = x - frame.cx;
    const dy = y - frame.cy;
    const dz = z - frame.cz;
    const lx = (m[0] ?? 0) * dx + (m[1] ?? 0) * dy + (m[2] ?? 0) * dz;
    const ly = (m[3] ?? 0) * dx + (m[4] ?? 0) * dy + (m[5] ?? 0) * dz;
    const lz = (m[6] ?? 0) * dx + (m[7] ?? 0) * dy + (m[8] ?? 0) * dz;
    const k0 = Math.hypot(lx / radii[0], ly / radii[1], lz / radii[2]);
    const k1 = Math.hypot(lx / radii[0] ** 2, ly / radii[1] ** 2, lz / radii[2] ** 2);
    const distance = k1 < 1e-9 ? -Math.min(...radii) : (k0 * (k0 - 1)) / k1;
    return this.seamed(distance, x, y, z);
  }
}

/** A box with rounded edges, turned. */
class Box extends Shape {
  private readonly frame: Frame;

  constructor(
    part: number,
    look: number,
    bones: readonly (readonly [number, number])[],
    carve: boolean,
    at: Point,
    private readonly half: Point,
    private readonly round: number,
    turn: Quaternion | undefined,
  ) {
    super(part, look, bones, carve);
    this.frame = new Frame(at[0], at[1], at[2], turn);
    this.bound(at, this.frame.reach(half));
  }

  distance(x: number, y: number, z: number): number {
    const { frame, half, round } = this;
    const { m } = frame;
    const dx = x - frame.cx;
    const dy = y - frame.cy;
    const dz = z - frame.cz;
    const qx = Math.abs((m[0] ?? 0) * dx + (m[1] ?? 0) * dy + (m[2] ?? 0) * dz) - half[0] + round;
    const qy = Math.abs((m[3] ?? 0) * dx + (m[4] ?? 0) * dy + (m[5] ?? 0) * dz) - half[1] + round;
    const qz = Math.abs((m[6] ?? 0) * dx + (m[7] ?? 0) * dy + (m[8] ?? 0) * dz) - half[2] + round;
    const outside = Math.hypot(Math.max(qx, 0), Math.max(qy, 0), Math.max(qz, 0));
    const distance = outside + Math.min(Math.max(qx, qy, qz), 0) - round;
    return this.seamed(distance, x, y, z);
  }
}

/** A ring, its axis the turn's up: a carabiner, a coil of rope, a cuff. */
class Ring extends Shape {
  private readonly frame: Frame;

  constructor(
    part: number,
    look: number,
    bones: readonly (readonly [number, number])[],
    carve: boolean,
    at: Point,
    private readonly major: number,
    private readonly minor: number,
    turn: Quaternion | undefined,
  ) {
    super(part, look, bones, carve);
    this.frame = new Frame(at[0], at[1], at[2], turn);
    const reach = major + minor;
    this.bound(at, this.frame.reach([reach, minor, reach]));
  }

  distance(x: number, y: number, z: number): number {
    const { frame } = this;
    const { m } = frame;
    const dx = x - frame.cx;
    const dy = y - frame.cy;
    const dz = z - frame.cz;
    const lx = (m[0] ?? 0) * dx + (m[1] ?? 0) * dy + (m[2] ?? 0) * dz;
    const ly = (m[3] ?? 0) * dx + (m[4] ?? 0) * dy + (m[5] ?? 0) * dz;
    const lz = (m[6] ?? 0) * dx + (m[7] ?? 0) * dy + (m[8] ?? 0) * dz;
    const distance = Math.hypot(Math.hypot(lx, lz) - this.major, ly) - this.minor;
    return this.seamed(distance, x, y, z);
  }
}

/** A band laid on another part: its surface raised by `thick` within the slabs, falling away
 * over `edge` at their sides, as a padded strap's or a hem's edge does: a belt, a strap over a
 * shoulder, a cuff, a patch. With no thickness it is the part cut off at the slabs instead, its
 * edge rounded `edge`: a helmet's rim. */
class Band extends Shape {
  constructor(
    part: number,
    look: number,
    bones: readonly (readonly [number, number])[],
    carve: boolean,
    private readonly base: number,
    private readonly thick: number,
    private readonly slabs: readonly Slab[],
    bounds: { readonly min: Point; readonly max: Point },
    private readonly edge: number,
  ) {
    super(part, look, bones, carve);
    for (let axis = 0; axis < 3; axis += 1) {
      this.min[axis] = (bounds.min[axis] ?? 0) - thick;
      this.max[axis] = (bounds.max[axis] ?? 0) + thick;
    }
  }

  distance(x: number, y: number, z: number, field: Field): number {
    if (this.thick <= 0) {
      let distance = field.part(this.base);
      for (const { at, normal, half } of this.slabs) {
        const off = Math.abs(
          (x - at[0]) * normal[0] + (y - at[1]) * normal[1] + (z - at[2]) * normal[2],
        );
        distance = -blended(-distance, half - off, this.edge);
      }
      return distance;
    }
    // Raised, not cut: a smooth rise a mesh follows without steps, however fine the band.
    let raised = 1;
    let beyond = 0;
    for (const { at, normal, half } of this.slabs) {
      const off = Math.abs(
        (x - at[0]) * normal[0] + (y - at[1]) * normal[1] + (z - at[2]) * normal[2],
      );
      const share = Math.min(Math.max((half - off) / this.edge + 0.5, 0), 1);
      raised *= share * share * (3 - 2 * share);
      beyond = Math.max(beyond, off - half - this.edge / 2);
    }
    // Beyond its sides, as far off as it is from them: the part under it is nearer.
    return field.part(this.base) - this.thick * raised + Math.max(beyond, 0);
  }
}

/** A cylinder from `a` to `b`, tapering from `ra` to `rb`, its ends flat and its rims rounded
 * `round`: a cuff, a gaiter's top, a collar. */
class Cylinder extends Shape {
  private readonly ux: number;
  private readonly uy: number;
  private readonly uz: number;
  private readonly cx: number;
  private readonly cy: number;
  private readonly cz: number;
  private readonly half: number;

  constructor(
    part: number,
    look: number,
    bones: readonly (readonly [number, number])[],
    carve: boolean,
    a: Point,
    b: Point,
    private readonly ra: number,
    private readonly rb: number,
    private readonly round: number,
  ) {
    super(part, look, bones, carve);
    const length = Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]) || 1;
    this.ux = (b[0] - a[0]) / length;
    this.uy = (b[1] - a[1]) / length;
    this.uz = (b[2] - a[2]) / length;
    this.cx = (a[0] + b[0]) / 2;
    this.cy = (a[1] + b[1]) / 2;
    this.cz = (a[2] + b[2]) / 2;
    this.half = length / 2;
    const big = Math.max(ra, rb);
    for (let axis = 0; axis < 3; axis += 1) {
      this.min[axis] = Math.min(a[axis] ?? 0, b[axis] ?? 0) - big;
      this.max[axis] = Math.max(a[axis] ?? 0, b[axis] ?? 0) + big;
    }
  }

  get axis(): Point {
    return [this.ux, this.uy, this.uz];
  }

  distance(x: number, y: number, z: number): number {
    const px = x - this.cx;
    const py = y - this.cy;
    const pz = z - this.cz;
    const along = px * this.ux + py * this.uy + pz * this.uz;
    const radial = Math.hypot(px - along * this.ux, py - along * this.uy, pz - along * this.uz);
    const share = Math.min(Math.max((along + this.half) / (2 * this.half), 0), 1);
    const across = radial - (this.ra + (this.rb - this.ra) * share) + this.round;
    const up = Math.abs(along) - this.half + this.round;
    const distance =
      Math.min(Math.max(across, up), 0) +
      Math.hypot(Math.max(across, 0), Math.max(up, 0)) -
      this.round;
    return this.seamed(distance, x, y, z);
  }
}

/** A part of a sculpt: its shapes melt together within `blend` metres of each other. */
interface PartOf {
  readonly name: string;
  readonly blend: number;
  readonly hidden: boolean;
  readonly min: [number, number, number];
  readonly max: [number, number, number];
}

/** Two parts melted together round a point: fully at it, not at all `reach` from it. */
interface Joint {
  readonly a: number;
  readonly b: number;
  readonly at: Point;
  readonly reach: number;
  readonly blend: number;
}

/** The shapes of one part near a cell of space. */
interface Near {
  readonly part: number;
  readonly shapes: number[];
  readonly carves: number[];
}

/** A smooth union of two distances, melted within `blend` of each other. */
function blended(a: number, b: number, blend: number): number {
  if (blend <= 0) {
    return Math.min(a, b);
  }
  const share = Math.max(blend - Math.abs(a - b), 0) / blend;
  return Math.min(a, b) - share * share * blend * 0.25;
}

/**
 * The sculpt's distance at a point, quickly: space cut into cells, each with the shapes near
 * enough to it to matter. A distance is exact up to `margin`; further out, it is only known to
 * be further.
 */
class Field {
  private static readonly CELL = 0.06;
  private readonly origin: [number, number, number];
  private readonly counts: [number, number, number];
  private readonly cells: (Near[] | undefined)[];
  private readonly cellJoints: (number[] | undefined)[];
  private readonly partStamp: Int32Array;
  private readonly partValue: Float64Array;
  private readonly nearStamp: Int32Array;
  private readonly nearOf: (Near | null)[];
  private stamp = 0;
  private depth = 0;
  private readonly boxes: Float64Array[] = [];
  private near: Near[] | undefined = undefined;
  private joints: number[] | undefined = undefined;
  private x = 0;
  private y = 0;
  private z = 0;

  constructor(
    readonly shapes: readonly Shape[],
    readonly parts: readonly PartOf[],
    readonly jointList: readonly Joint[],
    readonly margin: number,
  ) {
    const min: [number, number, number] = [Infinity, Infinity, Infinity];
    const max: [number, number, number] = [-Infinity, -Infinity, -Infinity];
    for (const shape of shapes) {
      for (let axis = 0; axis < 3; axis += 1) {
        min[axis] = Math.min(min[axis] ?? 0, shape.min[axis] ?? 0);
        max[axis] = Math.max(max[axis] ?? 0, shape.max[axis] ?? 0);
      }
    }
    const reach = margin + Math.max(0, ...parts.map(({ blend }) => blend));
    this.origin = [min[0] - reach, min[1] - reach, min[2] - reach];
    this.counts = [0, 1, 2].map((axis) =>
      Math.max(Math.ceil(((max[axis] ?? 0) - (min[axis] ?? 0) + 2 * reach) / Field.CELL), 1),
    ) as [number, number, number];
    const [nx, ny, nz] = this.counts;
    this.cells = new Array<Near[] | undefined>(nx * ny * nz);
    this.cellJoints = new Array<number[] | undefined>(nx * ny * nz);
    for (const [index, shape] of shapes.entries()) {
      const grow = reach;
      this.each(shape.min, shape.max, grow, (cell) => {
        const list = (this.cells[cell] ??= []);
        let near = list.find(({ part }) => part === shape.part);
        if (near === undefined) {
          near = { part: shape.part, shapes: [], carves: [] };
          list.push(near);
        }
        (shape.carve ? near.carves : near.shapes).push(index);
      });
    }
    for (const [index, { at, reach: far }] of jointList.entries()) {
      this.each(at, at, far + margin, (cell) => {
        (this.cellJoints[cell] ??= []).push(index);
      });
    }
    this.partStamp = new Int32Array(parts.length).fill(-1);
    this.partValue = new Float64Array(parts.length);
    this.nearStamp = new Int32Array(parts.length).fill(-1);
    this.nearOf = new Array<Near | null>(parts.length).fill(null);
  }

  /** Calls `visit` for each cell of the box from `min` to `max` grown by `grow`. */
  private each(min: Point, max: Point, grow: number, visit: (cell: number) => void): void {
    const [nx, ny, nz] = this.counts;
    const span = (axis: 0 | 1 | 2, count: number): [number, number] => [
      Math.max(Math.floor((min[axis] - grow - this.origin[axis]) / Field.CELL), 0),
      Math.min(Math.floor((max[axis] + grow - this.origin[axis]) / Field.CELL), count - 1),
    ];
    const [x0, x1] = span(0, nx);
    const [y0, y1] = span(1, ny);
    const [z0, z1] = span(2, nz);
    for (let k = z0; k <= z1; k += 1) {
      for (let j = y0; j <= y1; j += 1) {
        for (let i = x0; i <= x1; i += 1) {
          visit(i + nx * (j + ny * k));
        }
      }
    }
  }

  /** Makes `(x, y, z)` the point asked about. Whether anything is near it. */
  at(x: number, y: number, z: number): boolean {
    this.stamp += 1;
    this.x = x;
    this.y = y;
    this.z = z;
    const [nx, ny, nz] = this.counts;
    const i = Math.floor((x - this.origin[0]) / Field.CELL);
    const j = Math.floor((y - this.origin[1]) / Field.CELL);
    const k = Math.floor((z - this.origin[2]) / Field.CELL);
    if (i < 0 || j < 0 || k < 0 || i >= nx || j >= ny || k >= nz) {
      this.near = undefined;
      this.joints = undefined;
      return false;
    }
    const cell = i + nx * (j + ny * k);
    this.near = this.cells[cell];
    this.joints = this.cellJoints[cell];
    for (const near of this.near ?? []) {
      this.nearStamp[near.part] = this.stamp;
      this.nearOf[near.part] = near;
    }
    return this.near !== undefined;
  }

  /** How far the point asked about is from a box: no nearer than to anything inside it. */
  outside(min: readonly number[], max: readonly number[]): number {
    const dx = Math.max((min[0] ?? 0) - this.x, 0, this.x - (max[0] ?? 0));
    const dy = Math.max((min[1] ?? 0) - this.y, 0, this.y - (max[1] ?? 0));
    const dz = Math.max((min[2] ?? 0) - this.z, 0, this.z - (max[2] ?? 0));
    return Math.sqrt(dx * dx + dy * dy + dz * dz);
  }

  /** A part's distance at the point asked about. A shape whose box is further than the part's
   * nearest shape by more than the part's blend can't change it, and isn't worked out. */
  part(index: number): number {
    if (this.partStamp[index] === this.stamp) {
      return this.partValue[index] ?? 0;
    }
    const near = this.nearStamp[index] === this.stamp ? this.nearOf[index] : null;
    let distance = this.margin;
    if (near !== null && near !== undefined) {
      const { blend } = this.parts[index] ?? { blend: 0 };
      const { shapes } = near;
      // The shape whose box is nearest first: the others are measured against it. A band
      // measures the part it lies on in the middle of this, so each depth has its own boxes.
      let first = -1;
      let firstBox = Number.POSITIVE_INFINITY;
      const boxes = (this.boxes[this.depth] ??= new Float64Array(256));
      this.depth += 1;
      for (let at = 0; at < shapes.length; at += 1) {
        const shape = this.shapes[shapes[at] ?? 0];
        const box =
          shape === undefined ? Number.POSITIVE_INFINITY : this.outside(shape.min, shape.max);
        boxes[at] = box;
        if (box < firstBox) {
          firstBox = box;
          first = at;
        }
      }
      distance = Number.POSITIVE_INFINITY;
      if (first >= 0) {
        distance = this.shapes[shapes[first] ?? 0]?.distance(this.x, this.y, this.z, this) ?? 1;
      }
      for (let at = 0; at < shapes.length; at += 1) {
        if (at === first || (boxes[at] ?? 0) >= distance + blend) {
          continue;
        }
        distance = blended(
          distance,
          this.shapes[shapes[at] ?? 0]?.distance(this.x, this.y, this.z, this) ?? 1,
          blend,
        );
      }
      for (const carve of near.carves) {
        const shape = this.shapes[carve];
        if (
          shape !== undefined &&
          this.outside(shape.min, shape.max) < Math.abs(distance) + Sculpt.EDGE
        ) {
          distance = -blended(-distance, shape.distance(this.x, this.y, this.z, this), Sculpt.EDGE);
        }
      }
      this.depth -= 1;
      if (!Number.isFinite(distance)) {
        distance = this.margin;
      }
    }
    this.partStamp[index] = this.stamp;
    this.partValue[index] = distance;
    return distance;
  }

  /** The distance at a point from the surface of the parts `chosen` marks. */
  distance(x: number, y: number, z: number, chosen: Uint8Array): number {
    if (!this.at(x, y, z)) {
      return this.margin;
    }
    let distance = this.margin;
    for (const { part } of this.near ?? []) {
      const of = this.parts[part];
      if (chosen[part] === 1 && of !== undefined && this.outside(of.min, of.max) < distance) {
        distance = Math.min(distance, this.part(part));
      }
    }
    for (const index of this.joints ?? []) {
      const joint = this.jointList[index];
      if (joint === undefined || chosen[joint.a] !== 1 || chosen[joint.b] !== 1) {
        continue;
      }
      const far = Math.hypot(x - joint.at[0], y - joint.at[1], z - joint.at[2]);
      if (far < joint.reach) {
        const share = 1 - far / joint.reach;
        distance = Math.min(
          distance,
          blended(this.part(joint.a), this.part(joint.b), joint.blend * share * share),
        );
      }
    }
    return distance;
  }

  /** The shapes of the chosen parts whose boxes are within `within` of the point last asked
   * about, each with its distance. */
  nearShapes(
    chosen: Uint8Array,
    within: number,
    visit: (shape: Shape, distance: number) => void,
  ): void {
    for (const near of this.near ?? []) {
      if (chosen[near.part] !== 1) {
        continue;
      }
      for (const index of near.shapes) {
        const shape = this.shapes[index];
        if (shape !== undefined && this.outside(shape.min, shape.max) < within) {
          visit(shape, shape.distance(this.x, this.y, this.z, this));
        }
      }
    }
  }
}

/** A part of a sculpt, to add shapes to. */
export class SculptPart {
  constructor(
    private readonly add: (
      shape: (
        part: number,
        look: number,
        bones: readonly (readonly [number, number])[],
        carve: boolean,
      ) => Shape,
      look: Look,
      moves: Moves,
      carve: boolean,
    ) => void,
    private readonly bounds: (name: string) => { readonly min: Point; readonly max: Point },
    private readonly partOf: (name: string) => number,
  ) {}

  /** A ball. */
  ball(at: Point, radius: number, look: Look, moves: Moves, setting: Setting = {}): this {
    this.add(
      (part, index, bones, carve) =>
        new Ball(part, index, bones, carve, at, radius).quilted(setting.quilt, at, [0, 1, 0]),
      look,
      moves,
      setting.carve ?? false,
    );
    return this;
  }

  /** A tapered capsule from `a`, `ra` thick, to `b`, `rb` thick: a limb, a finger, a pole. */
  cone(
    a: Point,
    b: Point,
    ra: number,
    rb: number,
    look: Look,
    moves: Moves,
    setting: Setting = {},
  ): this {
    this.add(
      (part, index, bones, carve) => {
        const cone = new Cone(part, index, bones, carve, a, b, ra, rb);
        return cone.quilted(setting.quilt, a, cone.axis);
      },
      look,
      moves,
      setting.carve ?? false,
    );
    return this;
  }

  /** A cylinder from `a`, `ra` across, to `b`, `rb` across, its ends flat and its rims rounded
   * `round`: a cuff, a gaiter's top, a collar. */
  cylinder(
    a: Point,
    b: Point,
    ra: number,
    rb: number,
    round: number,
    look: Look,
    moves: Moves,
    setting: Setting = {},
  ): this {
    this.add(
      (part, index, bones, carve) => {
        const cylinder = new Cylinder(part, index, bones, carve, a, b, ra, rb, round);
        return cylinder.quilted(setting.quilt, a, cylinder.axis);
      },
      look,
      moves,
      setting.carve ?? false,
    );
    return this;
  }

  /** An ellipsoid of half-sizes `radii`, turned by the setting's turn. */
  ellipsoid(at: Point, radii: Point, look: Look, moves: Moves, setting: Setting = {}): this {
    this.add(
      (part, index, bones, carve) =>
        new Ellipsoid(part, index, bones, carve, at, radii, setting.turn).quilted(
          setting.quilt,
          at,
          [0, 1, 0],
        ),
      look,
      moves,
      setting.carve ?? false,
    );
    return this;
  }

  /** A box of half-sizes `half`, its edges rounded `round`, turned by the setting's turn. */
  box(
    at: Point,
    half: Point,
    round: number,
    look: Look,
    moves: Moves,
    setting: Setting = {},
  ): this {
    this.add(
      (part, index, bones, carve) =>
        new Box(part, index, bones, carve, at, half, round, setting.turn).quilted(
          setting.quilt,
          at,
          [0, 1, 0],
        ),
      look,
      moves,
      setting.carve ?? false,
    );
    return this;
  }

  /** A ring `major` across from its centre to its cord's, the cord `minor` thick, lying square
   * to the setting's turned up. */
  ring(
    at: Point,
    major: number,
    minor: number,
    look: Look,
    moves: Moves,
    setting: Setting = {},
  ): this {
    this.add(
      (part, index, bones, carve) =>
        new Ring(part, index, bones, carve, at, major, minor, setting.turn),
      look,
      moves,
      setting.carve ?? false,
    );
    return this;
  }

  /** A band laid on the part `of`, `thick` proud of it, within the slabs. */
  band(
    of: string,
    thick: number,
    slabs: readonly Slab[],
    look: Look,
    moves: Moves,
    edge = Sculpt.EDGE,
  ): this {
    const base = this.partOf(of);
    const bounds = this.bounds(of);
    this.add(
      (part, index, bones, carve) =>
        new Band(part, index, bones, carve, base, thick, slabs, bounds, edge),
      look,
      moves,
      false,
    );
    return this;
  }
}

/**
 * A thing sculpted from smooth shapes and made into one mesh: a climber in their clothes, with
 * what they carry. Its shapes are put in parts; a part's shapes melt into each other, as a sleeve
 * runs into a cuff, and two parts melt together only round a joint they're given, so an arm
 * hanging by the ribs is never webbed to them. The mesh is the surface where the distance to the
 * nearest shape is nought (surface nets), worked out once; each of its points carries its own
 * shape's colour and stuff, the bones it moves with, and how much of the light round it its
 * neighbours leave it.
 */
export class Sculpt {
  /** What a surface can be made of, in the order of `aKind`. */
  static readonly KINDS: readonly Kind[] = KINDS;
  /** How round the edges a band or a cut leaves are, in metres. */
  static readonly EDGE = 0.012;
  /** How far to one side of where two looks meet a point is told, at the most, in metres. */
  static readonly SIDE = 0.05;
  /** How far out from a surface its shade looks, in metres, and in how many steps. */
  private static readonly SHADE = { step: 0.014, steps: 5, strength: 3.2 };
  /** How far a point still feels a shape's bones beyond the nearest shape's, at the most. */
  private static readonly PULL = 3;
  /** How many cells a block of the coarse first look is, each way. */
  private static readonly BLOCK = 4;

  private readonly shapes: Shape[] = [];
  private readonly parts: PartOf[] = [];
  private readonly joints: Joint[] = [];
  private readonly looks: Look[] = [];
  private whole: Field | null = null;

  /** The part called `name`, made if it isn't yet; its shapes melt within `blend` metres. */
  /** A part made hidden is a form for others to lay bands on, never made into the mesh. */
  part(name: string, blend = 0, hidden = false): SculptPart {
    if (!this.parts.some((part) => part.name === name)) {
      this.parts.push({
        name,
        blend,
        hidden,
        min: [Infinity, Infinity, Infinity],
        max: [-Infinity, -Infinity, -Infinity],
      });
    }
    const part = this.index(name);
    return new SculptPart(
      (make, look, moves, carve) => {
        const shape = make(part, this.lookIndex(look), Sculpt.bones(moves), carve);
        this.shapes.push(shape);
        const of = this.parts[part];
        if (of !== undefined && !carve) {
          for (let axis = 0; axis < 3; axis += 1) {
            of.min[axis] = Math.min(of.min[axis] ?? 0, shape.min[axis] ?? 0);
            of.max[axis] = Math.max(of.max[axis] ?? 0, shape.max[axis] ?? 0);
          }
        }
        this.whole = null;
      },
      (of) => {
        const found = this.parts[this.index(of)];
        return { min: found?.min ?? [0, 0, 0], max: found?.max ?? [0, 0, 0] };
      },
      (of) => this.index(of),
    );
  }

  /** The names of its parts, in the order they were made. */
  get names(): readonly string[] {
    return this.parts.filter(({ hidden }) => !hidden).map(({ name }) => name);
  }

  /** The parts the mesh is made of, marked: all but the hidden ones. */
  private shown(): Uint8Array {
    return Uint8Array.from(this.parts, ({ hidden }) => (hidden ? 0 : 1));
  }

  /** Melts parts `a` and `b` together round `at`: fully there, within `blend`; not at all
   * `reach` from it. */
  join(a: string, b: string, at: Point, reach: number, blend: number): this {
    this.joints.push({ a: this.index(a), b: this.index(b), at, reach, blend });
    this.whole = null;
    return this;
  }

  /** The distance from a point to the sculpt's surface, negative inside. */
  distance(x: number, y: number, z: number): number {
    this.whole ??= new Field(this.shapes, this.parts, this.joints, 0.1);
    return this.whole.distance(x, y, z, this.shown());
  }

  /** The sculpt made into a mesh of cells `cell` metres across. */
  mesh(cell: number, { parts, soft = 0.01 }: Making = {}): Sculpted {
    const chosen = new Uint8Array(this.parts.length);
    for (const [index, { name, hidden }] of this.parts.entries()) {
      chosen[index] = !hidden && (parts === undefined || parts.includes(name)) ? 1 : 0;
    }
    const all = this.shown();
    const blend = Math.max(0, ...this.parts.map((part) => part.blend));
    const margin = Math.max(6 * cell + blend, Sculpt.SHADE.step * Sculpt.SHADE.steps + 2 * cell);
    const field = new Field(this.shapes, this.parts, this.joints, margin);
    const distance = (x: number, y: number, z: number): number => field.distance(x, y, z, chosen);

    const { BLOCK } = Sculpt;
    const min = [Infinity, Infinity, Infinity];
    const max = [-Infinity, -Infinity, -Infinity];
    for (const [index, part] of this.parts.entries()) {
      if (chosen[index] === 1) {
        for (let axis = 0; axis < 3; axis += 1) {
          min[axis] = Math.min(min[axis] ?? 0, (part.min[axis] ?? 0) - 2 * cell - part.blend);
          max[axis] = Math.max(max[axis] ?? 0, (part.max[axis] ?? 0) + 2 * cell + part.blend);
        }
      }
    }
    const [ox = 0, oy = 0, oz = 0] = min;
    const [nx, ny, nz] = [0, 1, 2].map(
      (axis) => Math.ceil(((max[axis] ?? 0) - (min[axis] ?? 0)) / cell / BLOCK) * BLOCK,
    ) as [number, number, number];
    const sx = nx + 1;
    const sy = ny + 1;
    const corner = (i: number, j: number, k: number): number => i + sx * (j + sy * k);
    const values = new Float32Array(sx * sy * (nz + 1)).fill(Number.NaN);

    // A coarse first look, a block at a time, then each corner of the blocks the surface may
    // cross: only near the surface is the distance worked out finely.
    const [bx, by, bz] = [nx / BLOCK, ny / BLOCK, nz / BLOCK];
    const active: number[] = [];
    const within = (BLOCK * cell * Math.sqrt(3)) / 2 + cell;
    for (let k = 0; k < bz; k += 1) {
      for (let j = 0; j < by; j += 1) {
        for (let i = 0; i < bx; i += 1) {
          const centre = distance(
            ox + (i + 0.5) * BLOCK * cell,
            oy + (j + 0.5) * BLOCK * cell,
            oz + (k + 0.5) * BLOCK * cell,
          );
          if (Math.abs(centre) <= within) {
            active.push(i, j, k);
          }
        }
      }
    }
    for (let block = 0; block < active.length; block += 3) {
      const [i0, j0, k0] = [
        (active[block] ?? 0) * BLOCK,
        (active[block + 1] ?? 0) * BLOCK,
        (active[block + 2] ?? 0) * BLOCK,
      ];
      for (let k = k0; k <= k0 + BLOCK; k += 1) {
        for (let j = j0; j <= j0 + BLOCK; j += 1) {
          for (let i = i0; i <= i0 + BLOCK; i += 1) {
            const at = corner(i, j, k);
            if (Number.isNaN(values[at])) {
              values[at] = distance(ox + i * cell, oy + j * cell, oz + k * cell);
            }
          }
        }
      }
    }

    // A point in each cell the surface crosses, where its edges' crossings average.
    const vertexOf = new Int32Array(nx * ny * nz).fill(-1);
    const crossed: number[] = [];
    const places: number[] = [];
    const sample = new Float64Array(8);
    for (let block = 0; block < active.length; block += 3) {
      const [i0, j0, k0] = [
        (active[block] ?? 0) * BLOCK,
        (active[block + 1] ?? 0) * BLOCK,
        (active[block + 2] ?? 0) * BLOCK,
      ];
      for (let k = k0; k < k0 + BLOCK; k += 1) {
        for (let j = j0; j < j0 + BLOCK; j += 1) {
          for (let i = i0; i < i0 + BLOCK; i += 1) {
            let inside = 0;
            for (let bit = 0; bit < 8; bit += 1) {
              const value =
                values[corner(i + (bit & 1), j + ((bit >> 1) & 1), k + ((bit >> 2) & 1))] ?? 1;
              sample[bit] = value;
              if (value < 0) {
                inside |= 1 << bit;
              }
            }
            if (inside === 0 || inside === 255) {
              continue;
            }
            let sumX = 0;
            let sumY = 0;
            let sumZ = 0;
            let count = 0;
            for (let bit = 0; bit < 8; bit += 1) {
              for (const axis of [1, 2, 4]) {
                if ((bit & axis) !== 0) {
                  continue;
                }
                const other = bit | axis;
                const a = sample[bit] ?? 0;
                const b = sample[other] ?? 0;
                if (a < 0 === b < 0) {
                  continue;
                }
                const share = a / (a - b);
                sumX += (bit & 1) + (axis === 1 ? share : 0);
                sumY += ((bit >> 1) & 1) + (axis === 2 ? share : 0);
                sumZ += ((bit >> 2) & 1) + (axis === 4 ? share : 0);
                count += 1;
              }
            }
            vertexOf[i + nx * (j + ny * k)] = places.length / 3;
            crossed.push(i, j, k);
            places.push(
              ox + (i + sumX / count) * cell,
              oy + (j + sumY / count) * cell,
              oz + (k + sumZ / count) * cell,
            );
          }
        }
      }
    }

    // Each edge the surface crosses joins the points of its four cells.
    const faces: number[] = [];
    const cellAt = (i: number, j: number, k: number): number =>
      vertexOf[i + nx * (j + ny * k)] ?? -1;
    for (let at = 0; at < crossed.length; at += 3) {
      const i = crossed[at] ?? 0;
      const j = crossed[at + 1] ?? 0;
      const k = crossed[at + 2] ?? 0;
      const here = values[corner(i, j, k)] ?? 1;
      for (let axis = 0; axis < 3; axis += 1) {
        const there =
          values[
            corner(i + (axis === 0 ? 1 : 0), j + (axis === 1 ? 1 : 0), k + (axis === 2 ? 1 : 0))
          ] ?? 1;
        if (here < 0 === there < 0) {
          continue;
        }
        // The two other axes, in turn: y and z round x, z and x round y, x and y round z.
        const [ui, uj, uk] = axis === 0 ? [0, 1, 0] : axis === 1 ? [0, 0, 1] : [1, 0, 0];
        const [vi, vj, vk] = axis === 0 ? [0, 0, 1] : axis === 1 ? [1, 0, 0] : [0, 1, 0];
        if (i - ui - vi < 0 || j - uj - vj < 0 || k - uk - vk < 0) {
          continue;
        }
        const a = cellAt(i, j, k);
        const b = cellAt(i - ui, j - uj, k - uk);
        const c = cellAt(i - ui - vi, j - uj - vj, k - uk - vk);
        const d = cellAt(i - vi, j - vj, k - vk);
        if (a < 0 || b < 0 || c < 0 || d < 0) {
          continue;
        }
        if (here < 0) {
          faces.push(a, b, c, a, c, d);
        } else {
          faces.push(a, c, b, a, d, c);
        }
      }
    }

    // Each point moved onto the surface, and lit by the way the surface faces there.
    const count = places.length / 3;
    const positions = new Float32Array(places);
    const normals = new Float32Array(count * 3);
    const step = Math.max(cell * 0.25, 0.0015);
    const gradient = (x: number, y: number, z: number, into: Float64Array): void => {
      into[0] = distance(x + step, y, z) - distance(x - step, y, z);
      into[1] = distance(x, y + step, z) - distance(x, y - step, z);
      into[2] = distance(x, y, z + step) - distance(x, y, z - step);
    };
    const slope = new Float64Array(3);
    for (let point = 0; point < count; point += 1) {
      const startX = places[3 * point] ?? 0;
      const startY = places[3 * point + 1] ?? 0;
      const startZ = places[3 * point + 2] ?? 0;
      let x = startX;
      let y = startY;
      let z = startZ;
      // Two Newton steps onto the surface; the last one's slope is the way the surface faces.
      for (let pass = 0; pass < 2; pass += 1) {
        const here = distance(x, y, z);
        gradient(x, y, z, slope);
        const [gx = 0, gy = 0, gz = 0] = slope;
        const squared = (gx * gx + gy * gy + gz * gz) / (4 * step * step);
        if (squared < 1e-8) {
          break;
        }
        const by = here / squared / (2 * step);
        x -= gx * by;
        y -= gy * by;
        z -= gz * by;
        const moved = Math.hypot(x - startX, y - startY, z - startZ);
        if (moved > cell) {
          const back = cell / moved;
          x = startX + (x - startX) * back;
          y = startY + (y - startY) * back;
          z = startZ + (z - startZ) * back;
        }
      }
      const length = Math.hypot(slope[0] ?? 0, slope[1] ?? 0, slope[2] ?? 0) || 1;
      positions.set([x, y, z], 3 * point);
      normals.set(
        [(slope[0] ?? 0) / length, (slope[1] ?? 1) / length, (slope[2] ?? 0) / length],
        3 * point,
      );
    }

    // Each point's look, its bones and its shade.
    const colours = new Float32Array(count * 3);
    const others = new Float32Array(count * 3);
    const kinds = new Float32Array(count);
    const otherKinds = new Float32Array(count);
    const sides = new Float32Array(count);
    const open = new Float32Array(count);
    const boneIndex = new Uint16Array(count * 4);
    const boneShare = new Float32Array(count * 4);
    const colour = new Color();
    const pulls = new Map<number, number>();
    for (let point = 0; point < count; point += 1) {
      const x = positions[3 * point] ?? 0;
      const y = positions[3 * point + 1] ?? 0;
      const z = positions[3 * point + 2] ?? 0;
      field.at(x, y, z);
      let nearest = Number.POSITIVE_INFINITY;
      let owner: Shape | null = null;
      const found: { shape: Shape; distance: number }[] = [];
      field.nearShapes(chosen, Sculpt.PULL * soft + blend + cell, (shape, distance) => {
        found.push({ shape, distance });
        if (distance < nearest) {
          nearest = distance;
          owner = shape;
        }
      });
      // The two looks that meet nearest the point, in a fixed order, and how far the point is
      // to one side of where they meet: the shader draws that edge straight through each
      // triangle, not along the mesh's own edges. Parts are weighed against parts, whole: a band
      // and the part it lies on meet exactly where the band ends, which their shapes, one by one,
      // don't say near a blend.
      const nearestOfPart = new Map<number, { distance: number; look: number }>();
      for (const { shape, distance: away } of found) {
        const best = nearestOfPart.get(shape.part);
        if (best === undefined || away < best.distance) {
          nearestOfPart.set(shape.part, { distance: away, look: shape.look });
        }
      }
      let ownerPart = -1;
      let ownerAway = Number.POSITIVE_INFINITY;
      const partAway = new Map<number, number>();
      for (const part of nearestOfPart.keys()) {
        const away = field.part(part);
        partAway.set(part, away);
        if (away < ownerAway) {
          ownerAway = away;
          ownerPart = part;
        }
      }
      const ownerLook = nearestOfPart.get(ownerPart)?.look ?? (owner as Shape | null)?.look ?? 0;
      let second = ownerLook;
      let secondAway = Number.POSITIVE_INFINITY;
      for (const [part, { look }] of nearestOfPart) {
        const away = partAway.get(part) ?? Number.POSITIVE_INFINITY;
        if (part !== ownerPart && look !== ownerLook && away < secondAway) {
          second = look;
          secondAway = away;
        }
      }
      // Within the owning part, a shape of another look: a sole under a boot, a palm on a glove.
      for (const { shape, distance: away } of found) {
        if (shape.part === ownerPart && shape.look !== ownerLook && away < secondAway) {
          second = shape.look;
          secondAway = away;
        }
      }
      nearest = Number.isFinite(ownerAway) ? Math.min(ownerAway, nearest) : nearest;
      const low = Math.min(ownerLook, second);
      const high = Math.max(ownerLook, second);
      const side =
        second === ownerLook
          ? -Sculpt.SIDE
          : Math.min(
              Math.max(
                ownerLook === low ? nearest - secondAway : secondAway - nearest,
                -Sculpt.SIDE,
              ),
              Sculpt.SIDE,
            );
      const lowLook = this.looks[low];
      const highLook = this.looks[high];
      colour.setHex(lowLook?.colour ?? 0xffffff);
      colours.set([colour.r, colour.g, colour.b], 3 * point);
      colour.setHex(highLook?.colour ?? 0xffffff);
      others.set([colour.r, colour.g, colour.b], 3 * point);
      kinds[point] = KINDS.indexOf(lowLook?.kind ?? "nylon");
      otherKinds[point] = KINDS.indexOf(highLook?.kind ?? "nylon");
      sides[point] = side;
      pulls.clear();
      for (const { shape, distance: away } of found) {
        const behind = away - nearest;
        if (behind > Sculpt.PULL * soft) {
          continue;
        }
        const pull = Math.exp(-behind / soft);
        for (const [bone, share] of shape.bones) {
          pulls.set(bone, (pulls.get(bone) ?? 0) + pull * share);
        }
      }
      const strongest = [...pulls.entries()].sort((a, b) => b[1] - a[1]).slice(0, 4);
      const total = strongest.reduce((sum, [, pull]) => sum + pull, 0) || 1;
      for (const [slot, [bone, pull]] of strongest.entries()) {
        boneIndex[4 * point + slot] = bone;
        boneShare[4 * point + slot] = pull / total;
      }
      if (strongest.length === 0) {
        boneShare[4 * point] = 1;
      }
      open[point] = Sculpt.shade(
        field,
        all,
        x,
        y,
        z,
        normals[3 * point] ?? 0,
        normals[3 * point + 1] ?? 0,
        normals[3 * point + 2] ?? 0,
      );
    }

    const geometry = new BufferGeometry();
    geometry.setAttribute("position", new BufferAttribute(positions, 3));
    geometry.setAttribute("normal", new BufferAttribute(normals, 3));
    geometry.setAttribute("aColor", new BufferAttribute(colours, 3));
    geometry.setAttribute("aColor2", new BufferAttribute(others, 3));
    geometry.setAttribute("aKind", new BufferAttribute(kinds, 1));
    geometry.setAttribute("aKind2", new BufferAttribute(otherKinds, 1));
    geometry.setAttribute("aSide", new BufferAttribute(sides, 1));
    geometry.setAttribute("aOcclusion", new BufferAttribute(open, 1));
    geometry.setAttribute("skinIndex", new BufferAttribute(boneIndex, 4));
    geometry.setAttribute("skinWeight", new BufferAttribute(boneShare, 4));
    geometry.setIndex(
      new BufferAttribute(count > 65535 ? new Uint32Array(faces) : new Uint16Array(faces), 1),
    );
    return { geometry, triangles: faces.length / 3 };
  }

  /** How open a point facing `(nx, ny, nz)` is to the light round it, 0 to 1: how near the
   * sculpt comes in front of it, a few steps out (a distance field's shade). */
  openness(x: number, y: number, z: number, nx: number, ny: number, nz: number): number {
    this.whole ??= new Field(this.shapes, this.parts, this.joints, 0.1);
    const all = this.shown();
    return Sculpt.shade(this.whole, all, x, y, z, nx, ny, nz);
  }

  private static shade(
    field: Field,
    all: Uint8Array,
    x: number,
    y: number,
    z: number,
    nx: number,
    ny: number,
    nz: number,
  ): number {
    const { step, steps, strength } = Sculpt.SHADE;
    let shut = 0;
    let weight = 1;
    for (let out = 1; out <= steps; out += 1) {
      const far = out * step;
      shut += (far - field.distance(x + nx * far, y + ny * far, z + nz * far, all)) * weight;
      weight *= 0.75;
    }
    return Math.min(Math.max(1 - strength * shut, 0), 1);
  }

  private index(name: string): number {
    const index = this.parts.findIndex((part) => part.name === name);
    if (index < 0) {
      throw new RangeError(`No part ${name} in the sculpt`);
    }
    return index;
  }

  private lookIndex(look: Look): number {
    const found = this.looks.findIndex(
      ({ colour, kind }) => colour === look.colour && kind === look.kind,
    );
    if (found >= 0) {
      return found;
    }
    this.looks.push(look);
    return this.looks.length - 1;
  }

  private static bones(moves: Moves): readonly (readonly [number, number])[] {
    return typeof moves === "number" ? [[moves, 1]] : moves;
  }
}
