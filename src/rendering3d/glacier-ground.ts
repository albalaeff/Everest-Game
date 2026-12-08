import { BufferAttribute, BufferGeometry, Group, Mesh, Sphere, Vector3 } from "three";
import type { Material } from "three";

import { GlacierShape } from "./glacier-shape";
import type { GroundPoint } from "./glacier-shape";
import { SkyShare } from "./sky-share";

/** A sheet of ground: points in rows and columns, as the meshes are cut from. */
interface Sheet {
  readonly rows: number;
  readonly columns: number;
  readonly positions: Float32Array;
  readonly depths: Float32Array;
  readonly kinds: Float32Array;
  /** How much of each point is stone: the moraine's rubble, and the walls' rock
   * (`GlacierShape.rubble`). */
  readonly stones: Float32Array;
  /** How far to the side of the trail's middle each point is, in metres: the boots' tracks
   * are drawn by it. Far off, away from the trail. */
  readonly sides: Float32Array;
  /** How far each point is sunk under the ground it stands for, in metres: the field's edges,
   * tucked under the corridor and under the valley's far sides. */
  readonly sunk: Float32Array;
}

/**
 * The glacier's ground as meshes, built once when the level loads. A corridor along the trail,
 * a row for every point of the route's line and finer the nearer the trail, so the walls and
 * the crevasses the climber meets are there to the centimetre; and a field to each side of it,
 * coarser with distance, out to the valley's walls. Each is cut into pieces up the valley, so
 * the graphics card is handed only those in view.
 */
export class GlacierGround {
  /** The corridor's columns: how far apart the first two are, and how much wider each next
   * gap is, out to the shape's reach. */
  private static readonly COLUMN = { first: 0.3, wider: 1.085 };
  /** The field's: how far apart its rows are up the valley, its first columns, and how much
   * wider each next gap is; and how far it starts inside the corridor's edge, and under it. */
  private static readonly FIELD = { rows: 1, first: 1, wider: 1.035, overlap: 2, under: 0.25 };
  /** The flap the field ends in at its outer edge: how far out it goes on and how far under the
   * ground it dips by there, in metres, so that no sky shows between the field and the far
   * walls' coarser mesh, which is cut from the same ground and lies over the flap; and how far
   * the field's two ends hang down. */
  private static readonly FLAP = { out: 22, under: 16, ends: 30 };
  /** What a point away from the trail has for its distance to the side of it, in metres. */
  private static readonly OFF_THE_TRAIL = 99;
  /** How many rows a piece of the corridor has, and of the field. */
  private static readonly PIECE = { corridor: 64, field: 48 };

  readonly group = new Group();
  /** How many triangles the ground has in all. */
  readonly triangles: number;
  /** The ground as its meshes draw it, for what stands on it and where the eyes go. */
  readonly drawn: DrawnGround;

  /** `sky` knows what stands on the ground and keeps the sky off it (`SkyShare`). */
  constructor(shape: GlacierShape, material: Material, sky: SkyShare = new SkyShare([])) {
    this.drawn = GlacierGround.cut(shape);
    const [corridor, left, right] = this.drawn.sheets;
    let triangles = 0;
    for (const [sheet, piece] of [
      [corridor, GlacierGround.PIECE.corridor],
      [left, GlacierGround.PIECE.field],
      [right, GlacierGround.PIECE.field],
    ] as const) {
      if (sheet === undefined) {
        continue;
      }
      for (const mesh of GlacierGround.meshes(sheet, piece, material, sky)) {
        this.group.add(mesh);
        triangles += (mesh.geometry.index?.count ?? 0) / 3;
      }
    }
    this.triangles = triangles;
  }

  /** The ground cut into the sheets of points its meshes are made of, the corridor and the two
   * fields, without the meshes: as it will be drawn, for whatever has to stand on it. */
  static cut(shape: GlacierShape): DrawnGround {
    return new DrawnGround([
      GlacierGround.corridor(shape),
      GlacierGround.field(shape, -1),
      GlacierGround.field(shape, 1),
    ]);
  }

  /** How far to the side each of the corridor's columns is, left to right. */
  static sides(): readonly number[] {
    const { first, wider } = GlacierGround.COLUMN;
    const right: number[] = [];
    let gap = first;
    for (let side = first; side < GlacierShape.REACH; side += gap) {
      right.push(side);
      gap *= wider;
    }
    right.push(GlacierShape.REACH);
    return [...right.map((side) => -side).reverse(), 0, ...right];
  }

  /** The corridor: the route's rows, carried out to each side. No point of a column lies
   * further down the valley than the one before it, so no wall folds back through itself. */
  private static corridor(shape: GlacierShape): Sheet {
    const sides = GlacierGround.sides();
    const sheet = GlacierGround.sheet(shape.rows.length, sides.length);
    const furthest = new Float64Array(sides.length).fill(Number.POSITIVE_INFINITY);
    for (const [r, row] of shape.rows.entries()) {
      for (const [c, side] of sides.entries()) {
        const point = shape.across(row, side);
        const z = Math.min(point.z, furthest[c] ?? point.z);
        furthest[c] = z;
        const stone = shape.rubble(row.x, point.x);
        GlacierGround.put(sheet, r, c, { ...point, z }, shape.kind(row, side), stone, side);
      }
    }
    return sheet;
  }

  /** The field on one side: a grid over the glacier's own ground, its columns further apart
   * the further from the trail, from just inside the corridor's edge, and just under it there. */
  private static field(shape: GlacierShape, way: 1 | -1): Sheet {
    const { rows: step, first, wider, overlap, under } = GlacierGround.FIELD;
    const sides: number[] = [];
    let gap = first;
    for (let side = GlacierShape.REACH - overlap; side < GlacierShape.HALF_WIDTH; side += gap) {
      sides.push(side);
      gap *= wider;
    }
    const [firstRow] = shape.rows;
    const lastRow = shape.rows.at(-1);
    const from = firstRow?.x ?? 0;
    const to = lastRow?.x ?? 0;
    const count = Math.floor((to - from) / step) + 1;
    sides.push(GlacierShape.HALF_WIDTH, GlacierShape.HALF_WIDTH + GlacierGround.FLAP.out);
    const sheet = GlacierGround.sheet(count, sides.length);
    for (let r = 0; r < count; r += 1) {
      const upValley = from + r * step;
      for (const [c, side] of sides.entries()) {
        // The same winding as the corridor's, so the two lie on one another where they meet.
        const x = shape.asideOf(upValley) + way * side;
        const point = shape.floor(x, -upValley);
        const { FLAP } = GlacierGround;
        const flap = c === sides.length - 1 ? FLAP.under : 0;
        const sunk = c === 0 ? under : r === 0 || r === count - 1 ? FLAP.ends : flap;
        const column = way > 0 ? c : sides.length - 1 - c;
        GlacierGround.put(
          sheet,
          r,
          column,
          { ...point, y: point.y - sunk },
          shape.bare(upValley, x),
          shape.rubble(upValley, x),
        );
        sheet.sunk[r * sheet.columns + column] = sunk;
      }
    }
    return sheet;
  }

  private static sheet(rows: number, columns: number): Sheet {
    return {
      rows,
      columns,
      positions: new Float32Array(rows * columns * 3),
      depths: new Float32Array(rows * columns),
      kinds: new Float32Array(rows * columns),
      stones: new Float32Array(rows * columns),
      sides: new Float32Array(rows * columns).fill(GlacierGround.OFF_THE_TRAIL),
      sunk: new Float32Array(rows * columns),
    };
  }

  private static put(
    sheet: Sheet,
    row: number,
    column: number,
    point: GroundPoint,
    kind: number,
    stone: number,
    side = GlacierGround.OFF_THE_TRAIL,
  ): void {
    const index = row * sheet.columns + column;
    sheet.positions[3 * index] = point.x;
    sheet.positions[3 * index + 1] = point.y;
    sheet.positions[3 * index + 2] = point.z;
    sheet.depths[index] = point.depth;
    sheet.kinds[index] = kind;
    sheet.stones[index] = stone;
    sheet.sides[index] = side;
  }

  /** A sheet's meshes: its points shared by them all, lit as one surface, and each piece's own
   * triangles, a band of rows across it. */
  private static meshes(
    sheet: Sheet,
    piece: number,
    material: Material,
    sky: SkyShare,
  ): readonly Mesh[] {
    const { rows, columns, positions } = sheet;
    const position = new BufferAttribute(positions, 3);
    const normal = new BufferAttribute(GlacierGround.normals(sheet), 3);
    const depth = new BufferAttribute(sheet.depths, 1);
    const kind = new BufferAttribute(sheet.kinds, 1);
    const stone = new BufferAttribute(sheet.stones, 1);
    const side = new BufferAttribute(sheet.sides, 1);
    const open = new BufferAttribute(sky.over(positions, rows, columns), 1);
    const meshes: Mesh[] = [];
    const corner = new Vector3();
    for (let from = 0; from < rows - 1; from += piece) {
      const to = Math.min(from + piece, rows - 1);
      const indices = new Uint32Array((to - from) * (columns - 1) * 6);
      let next = 0;
      for (let r = from; r < to; r += 1) {
        for (let c = 0; c < columns - 1; c += 1) {
          const a = r * columns + c;
          const b = a + columns;
          indices.set([a, a + 1, b, b, a + 1, b + 1], next);
          next += 6;
        }
      }
      const geometry = new BufferGeometry();
      geometry.setAttribute("position", position);
      geometry.setAttribute("normal", normal);
      geometry.setAttribute("aDepth", depth);
      geometry.setAttribute("aKind", kind);
      geometry.setAttribute("aStone", stone);
      geometry.setAttribute("aSide", side);
      geometry.setAttribute("aOpen", open);
      geometry.setIndex(new BufferAttribute(indices, 1));
      const sphere = new Sphere();
      const points: Vector3[] = [];
      for (let r = from; r <= to; r += 4) {
        for (let c = 0; c < columns; c += 4) {
          points.push(corner.fromArray(positions, 3 * (r * columns + c)).clone());
        }
      }
      sphere.setFromPoints(points);
      sphere.radius += 6;
      geometry.boundingSphere = sphere;
      const mesh = new Mesh(geometry, material);
      mesh.matrixAutoUpdate = false;
      meshes.push(mesh);
    }
    return meshes;
  }

  /** Each point's normal: the mean of its triangles', weighted by their size. Of the ground
   * the points stand for, not of the edges sunk under their neighbours: an edge lit as the
   * fold it is would draw a dark line along the valley's side. */
  private static normals(sheet: Sheet): Float32Array {
    const { rows, columns, positions, sunk } = sheet;
    const normals = new Float32Array(positions.length);
    const height = (index: number): number => (positions[3 * index + 1] ?? 0) + (sunk[index] ?? 0);
    const add = (a: number, b: number, c: number): void => {
      const ax = positions[3 * a] ?? 0;
      const ay = height(a);
      const az = positions[3 * a + 2] ?? 0;
      const ux = (positions[3 * b] ?? 0) - ax;
      const uy = height(b) - ay;
      const uz = (positions[3 * b + 2] ?? 0) - az;
      const vx = (positions[3 * c] ?? 0) - ax;
      const vy = height(c) - ay;
      const vz = (positions[3 * c + 2] ?? 0) - az;
      const nx = uy * vz - uz * vy;
      const ny = uz * vx - ux * vz;
      const nz = ux * vy - uy * vx;
      for (const index of [a, b, c]) {
        normals[3 * index] = (normals[3 * index] ?? 0) + nx;
        normals[3 * index + 1] = (normals[3 * index + 1] ?? 0) + ny;
        normals[3 * index + 2] = (normals[3 * index + 2] ?? 0) + nz;
      }
    };
    for (let r = 0; r < rows - 1; r += 1) {
      for (let c = 0; c < columns - 1; c += 1) {
        const a = r * columns + c;
        const b = a + columns;
        add(a, a + 1, b);
        add(b, a + 1, b + 1);
      }
    }
    for (let index = 0; index < normals.length; index += 3) {
      const x = normals[index] ?? 0;
      const y = normals[index + 1] ?? 0;
      const z = normals[index + 2] ?? 0;
      const length = Math.hypot(x, y, z) || 1;
      normals[index] = x / length;
      normals[index + 1] = y / length;
      normals[index + 2] = z / length;
    }
    return normals;
  }
}

/**
 * The glacier's ground as the graphics card draws it: the sheets' points, and between each four
 * of them the two triangles its meshes have there (`GlacierGround`). A body stands on that, and
 * the eyes must never go under it. The shape's own height (`GlacierShape.heightAt`) is only near
 * it: beside the route's walls and crevasses the corridor's rows are carried up and down the
 * valley (a face's facets, the flow's bow, a crevasse closing), and a slab's riser is drawn as a
 * slope from one point to the next, so the two are metres apart in places.
 */
export class DrawnGround {
  /** How many columns to each side of the one a point is found in are looked in: a row carried
   * along the valley stands its points a little across from the row's own, as the trail winds. */
  private static readonly AROUND = 2;
  /** How many times the row and the column a point is in are found again, each from the other. */
  private static readonly SETTLING = 3;

  /** The corridor along the trail, then the field to its left and the field to its right. */
  constructor(readonly sheets: readonly Sheet[]) {}

  /** How high the ground is drawn at a point of the world: the top of the triangles over it, of
   * every sheet; −∞ off them all. */
  heightAt(x: number, z: number): number {
    let top = Number.NEGATIVE_INFINITY;
    for (const sheet of this.sheets) {
      top = Math.max(top, DrawnGround.over(sheet, x, z));
    }
    return top;
  }

  /**
   * The top of a sheet's triangles over a point, −∞ if none is. A sheet's points go up the valley
   * row by row, and no point of a column lies further down it than the one before (−z), and
   * across it column by column within a row (+x): the point's row is found by halving a column,
   * its column by halving that row, each again from the other, and the triangles looked through
   * in the squares round there, as far as the rows are carried along the valley.
   */
  private static over(sheet: Sheet, x: number, z: number): number {
    const { rows, columns, positions } = sheet;
    if (rows < 2 || columns < 2) {
      return Number.NEGATIVE_INFINITY;
    }
    // The last row of a column whose point lies no further up the valley than `z`: −1 if every
    // one does.
    const rowIn = (column: number): number => {
      let low = -1;
      let high = rows;
      while (high - low > 1) {
        const middle = (low + high) >> 1;
        if ((positions[3 * (middle * columns + column) + 2] ?? 0) >= z) {
          low = middle;
        } else {
          high = middle;
        }
      }
      return low;
    };
    // The last column of a row whose point lies no further right than `x`: −1 if every one does.
    const columnIn = (row: number): number => {
      let low = -1;
      let high = columns;
      while (high - low > 1) {
        const middle = (low + high) >> 1;
        if ((positions[3 * (row * columns + middle)] ?? 0) <= x) {
          low = middle;
        } else {
          high = middle;
        }
      }
      return low;
    };
    const lastRow = rows - 2;
    const lastColumn = columns - 2;
    const clamp = (value: number, most: number): number => Math.min(Math.max(value, 0), most);
    let column = columns >> 1;
    for (let settling = 0; settling < DrawnGround.SETTLING; settling += 1) {
      column = clamp(columnIn(clamp(rowIn(column), lastRow)), lastColumn);
    }
    let top = Number.NEGATIVE_INFINITY;
    const { AROUND } = DrawnGround;
    for (let c = Math.max(column - AROUND, 0); c <= Math.min(column + AROUND, lastColumn); c += 1) {
      const left = rowIn(c);
      const right = rowIn(c + 1);
      const from = Math.max(Math.min(left, right) - 1, 0);
      const to = Math.min(Math.max(left, right) + 1, lastRow);
      for (let r = from; r <= to; r += 1) {
        const a = r * columns + c;
        const b = a + columns;
        // The square's two triangles, as `GlacierGround.meshes` cuts it.
        top = Math.max(
          top,
          DrawnGround.within(positions, a, a + 1, b, x, z),
          DrawnGround.within(positions, b, a + 1, b + 1, x, z),
        );
      }
    }
    return top;
  }

  /** How high a triangle of points is over a point, seen from above: −∞ if it isn't over it,
   * or stands on its edge. */
  private static within(
    positions: Float32Array,
    a: number,
    b: number,
    c: number,
    x: number,
    z: number,
  ): number {
    const ax = positions[3 * a] ?? 0;
    const az = positions[3 * a + 2] ?? 0;
    const bx = positions[3 * b] ?? 0;
    const bz = positions[3 * b + 2] ?? 0;
    const cx = positions[3 * c] ?? 0;
    const cz = positions[3 * c + 2] ?? 0;
    const area = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
    if (Math.abs(area) < 1e-9) {
      return Number.NEGATIVE_INFINITY;
    }
    const u = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / area;
    const v = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / area;
    const w = 1 - u - v;
    const EDGE = -1e-7;
    if (u < EDGE || v < EDGE || w < EDGE) {
      return Number.NEGATIVE_INFINITY;
    }
    return (
      u * (positions[3 * a + 1] ?? 0) +
      v * (positions[3 * b + 1] ?? 0) +
      w * (positions[3 * c + 1] ?? 0)
    );
  }
}
