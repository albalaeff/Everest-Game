import { BufferAttribute, BufferGeometry, Color, Mesh, Vector3 } from "three";
import type { Material } from "three";

/** A point of a rope's line, in the world. */
export interface StrandPoint {
  readonly x: number;
  readonly y: number;
  readonly z: number;
}

/**
 * A rope as a tube along a line of points (#329): a fixed line, a cowstail, an old rope in the
 * snow. Each ring of the tube is the rope's centre with the way out to each of its sides, the
 * way along, how far along and how far round, for `RopeMaterial` to put the radius and the braid
 * on. The way out is carried from ring to ring, turned only as much as the rope turns, so the
 * braid never spins round a rope as it swings. It holds up to `capacity` points and draws as many
 * as it's given.
 */
export class RopeStrand {
  /** How many sides a ring has. */
  static readonly SIDES = 6;
  /** What changes as the rope moves: the rest of each point stays as it was made. */
  private static readonly MOVING = ["position", "aAcross", "aAhead", "aAlong"] as const;

  readonly mesh: Mesh;
  private readonly centres: Float32Array;
  private readonly acrosses: Float32Array;
  private readonly aheads: Float32Array;
  private readonly alongs: Float32Array;
  private readonly ahead = new Vector3();
  private readonly out = new Vector3();
  private readonly over = new Vector3();
  private readonly turned = new Vector3();
  private count = 0;

  /** `radius` in metres, `colour` the rope's own; `capacity` the most points it's drawn along. */
  constructor(
    readonly capacity: number,
    radius: number,
    colour: number,
    material: Material,
  ) {
    const { SIDES } = RopeStrand;
    const ring = SIDES + 1;
    const points = capacity * ring;
    this.centres = new Float32Array(points * 3);
    this.acrosses = new Float32Array(points * 3);
    this.aheads = new Float32Array(points * 3);
    this.alongs = new Float32Array(points);
    const rounds = new Float32Array(points);
    const radii = new Float32Array(points).fill(radius);
    const colours = new Float32Array(points * 3);
    const { r, g, b } = new Color(colour);
    for (let point = 0; point < points; point += 1) {
      rounds[point] = (point % ring) / SIDES;
      colours.set([r, g, b], 3 * point);
    }
    const indices: number[] = [];
    for (let at = 0; at < capacity - 1; at += 1) {
      for (let side = 0; side < SIDES; side += 1) {
        const a = at * ring + side;
        const c = a + ring;
        indices.push(a, a + 1, c, a + 1, c + 1, c);
      }
    }
    const geometry = new BufferGeometry();
    geometry.setAttribute("position", new BufferAttribute(this.centres, 3));
    geometry.setAttribute("aAcross", new BufferAttribute(this.acrosses, 3));
    geometry.setAttribute("aAhead", new BufferAttribute(this.aheads, 3));
    geometry.setAttribute("aAlong", new BufferAttribute(this.alongs, 1));
    geometry.setAttribute("aRound", new BufferAttribute(rounds, 1));
    geometry.setAttribute("aRadius", new BufferAttribute(radii, 1));
    geometry.setAttribute("aColor", new BufferAttribute(colours, 3));
    geometry.setIndex(indices);
    geometry.setDrawRange(0, 0);
    this.mesh = new Mesh(geometry, material);
    this.mesh.frustumCulled = false;
    this.mesh.matrixAutoUpdate = false;
  }

  /** How many points it's drawn along now. */
  get length(): number {
    return this.count;
  }

  /** The tube along `count` of `points` (all of them, if not said), as far along the rope as
   * `start` metres at the first. */
  along(points: readonly StrandPoint[], count = points.length, start = 0): void {
    const { SIDES } = RopeStrand;
    const ring = SIDES + 1;
    const used = Math.min(count, points.length, this.capacity);
    const { ahead, out, over, turned, centres, acrosses, aheads, alongs } = this;
    let along = start;
    for (let at = 0; at < used; at += 1) {
      const here = points[at];
      if (here === undefined) {
        break;
      }
      const before = points[Math.max(at - 1, 0)] ?? here;
      const after = points[Math.min(at + 1, used - 1)] ?? here;
      ahead.set(after.x - before.x, after.y - before.y, after.z - before.z);
      if (ahead.lengthSq() < 1e-12) {
        ahead.set(0, 0, -1);
      }
      ahead.normalize();
      if (at === 0) {
        // The first ring's sides start from the horizontal across the rope.
        out.set(-ahead.z, 0, ahead.x);
        if (out.lengthSq() < 1e-8) {
          out.set(1, 0, 0);
        }
      } else {
        along += Math.hypot(here.x - before.x, here.y - before.y, here.z - before.z);
      }
      // Carried on: the last ring's way out, less what lies along the rope now.
      out.addScaledVector(ahead, -out.dot(ahead));
      if (out.lengthSq() < 1e-10) {
        out.set(-ahead.z, 0, ahead.x);
      }
      out.normalize();
      over.crossVectors(ahead, out);
      for (let side = 0; side < ring; side += 1) {
        const angle = (side / SIDES) * 2 * Math.PI;
        turned.copy(out).multiplyScalar(Math.cos(angle)).addScaledVector(over, Math.sin(angle));
        const index = at * ring + side;
        const three = 3 * index;
        centres[three] = here.x;
        centres[three + 1] = here.y;
        centres[three + 2] = here.z;
        acrosses[three] = turned.x;
        acrosses[three + 1] = turned.y;
        acrosses[three + 2] = turned.z;
        aheads[three] = ahead.x;
        aheads[three + 1] = ahead.y;
        aheads[three + 2] = ahead.z;
        alongs[index] = along;
      }
    }
    this.count = used;
    const { geometry } = this.mesh;
    geometry.setDrawRange(0, Math.max(used - 1, 0) * SIDES * 6);
    // Only the points it's drawn along go to the graphics card again.
    for (const name of RopeStrand.MOVING) {
      const attribute = geometry.getAttribute(name);
      if (attribute instanceof BufferAttribute) {
        attribute.clearUpdateRanges();
        attribute.addUpdateRange(0, used * ring * attribute.itemSize);
        attribute.needsUpdate = true;
      }
    }
  }

  /** How many triangles it draws now. */
  get triangles(): number {
    return Math.max(this.count - 1, 0) * RopeStrand.SIDES * 2;
  }
}
