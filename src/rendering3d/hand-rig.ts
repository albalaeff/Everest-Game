import { BufferAttribute, MathUtils, Matrix4, Quaternion, Vector3 } from "three";
import type { BufferGeometry } from "three";

/** A bone of the hand: its name, its parent's place in the list (none for the root), and where
 * the joint it turns about is, in the hand's own metres. */
export interface HandBone {
  readonly name: string;
  readonly parent: number;
  readonly joint: Vector3;
}

/** The fingers, the index first, and the thumb. */
export type Finger = "index" | "middle" | "ring" | "pinky";
export const FINGERS: readonly Finger[] = ["index", "middle", "ring", "pinky"];

/** How far each of a finger's joints bends, in radians from straight: its knuckle, its middle
 * joint and its last; back (a finger bent backwards) and forwards. A thumb's two outer joints
 * likewise. */
const BENDS = {
  finger: [
    [-0.3, 1.57],
    [0, 1.85],
    [-0.1, 1.4],
  ],
  thumb: [
    [-0.4, 1.0],
    [-0.35, 1.4],
  ],
} as const;

/**
 * A hand's skeleton and its skin (#342): the scanned hand of `public/models/gear/hand.glb`, its
 * points weighted to 17 bones (the arm; the hand, about the wrist; each finger's three from its
 * knuckle, and the thumb's from its root), posed by turning each bone about its joint, and its
 * skin laid over the bones on the CPU, so what the hand touches can be tested point by point.
 * Everything in the hand's own frame, in metres: its origin the wrist's joint, the fingers up
 * `y`, the palm facing `z`, the thumb towards `x` (a right hand; a left one is the same, mirrored).
 */
export class HandRig {
  readonly bones: readonly HandBone[];
  /** Each bone's turn about its joint, in the hand's frame as it rests; and where it has taken
   * the hand's points, from the root out. */
  readonly turns: Quaternion[];
  readonly matrices: Matrix4[];
  /** The palm's own directions as it rests: along it from the wrist to the middle finger's
   * knuckle, across it from the little finger to the index, and out of its face. */
  readonly along: Vector3;
  readonly across: Vector3;
  readonly palmar: Vector3;
  private readonly index = new Map<string, number>();
  private readonly rest: { positions: Float32Array; normals: Float32Array };
  private readonly skinIndex: ArrayLike<number>;
  private readonly skinWeight: ArrayLike<number>;
  /** Each bone's joint's bend axis as it rests (a finger's or the thumb's): turning about it by a
   * positive angle closes the finger. */
  private readonly bendAxes: Vector3[];
  /** How bent each joint is as the hand rests, radians from straight. */
  private readonly restBends: number[];
  private readonly scratch = {
    rest: new Vector3(),
    moved: new Vector3(),
    at: new Vector3(),
    normal: new Vector3(),
    sum: new Vector3(),
  };

  constructor(geometry: BufferGeometry, bones: readonly HandBone[]) {
    this.bones = bones;
    bones.forEach(({ name }, place) => this.index.set(name, place));
    this.turns = bones.map(() => new Quaternion());
    this.matrices = bones.map(() => new Matrix4());
    this.rest = {
      positions: Float32Array.from(geometry.getAttribute("position").array as ArrayLike<number>),
      normals: Float32Array.from(geometry.getAttribute("normal").array as ArrayLike<number>),
    };
    this.skinIndex = geometry.getAttribute("skinIndex").array;
    this.skinWeight = geometry.getAttribute("skinWeight").array;
    const wrist = this.joint("hand");
    this.along = this.joint("middle1").sub(wrist).normalize();
    this.across = this.joint("index1").sub(this.joint("pinky1"));
    this.palmar = new Vector3().crossVectors(this.across, this.along).normalize();
    // The palm faces the side the fingers curl to: the fingertips are that way of their knuckles.
    if (this.joint("middle3").sub(this.joint("middle1")).dot(this.palmar) < 0) {
      this.palmar.negate();
    }
    this.across.crossVectors(this.along, this.palmar).normalize();
    // The thumb closes across the palm, towards the middle finger's knuckle.
    const thumbPalmar = this.joint("middle1").sub(this.joint("thumb2"));
    this.bendAxes = bones.map(({ name }, place) => {
      const out = this.direction(place);
      const towards = name.startsWith("thumb") ? thumbPalmar : this.palmar;
      const axis = new Vector3().crossVectors(out, towards);
      return axis.lengthSq() < 1e-12 ? axis.copy(this.across) : axis.normalize();
    });
    this.restBends = bones.map(({ parent }, place) => {
      if (parent < 1) {
        return 0;
      }
      // A knuckle's bend is from the line of its bone in the palm, from the wrist.
      const before =
        this.bones[parent]?.name === "hand"
          ? this.joint(this.bones[place]?.name ?? "hand")
              .sub(wrist)
              .normalize()
          : this.direction(parent);
      const angle = before.angleTo(this.direction(place));
      const axis = this.bendAxes[place] ?? this.across;
      return new Vector3().crossVectors(before, this.direction(place)).dot(axis) < 0
        ? -angle
        : angle;
    });
    this.update();
  }

  /** How many points the skin has. */
  get count(): number {
    return this.rest.positions.length / 3;
  }

  /** A bone's place in the list, by its name. */
  bone(name: string): number {
    const place = this.index.get(name);
    if (place === undefined) {
      throw new Error(`The hand has no bone ${name}`);
    }
    return place;
  }

  /** Where a bone's joint is as the hand rests. */
  joint(name: string, into = new Vector3()): Vector3 {
    return into.copy(this.bones[this.bone(name)]?.joint ?? into);
  }

  /** Where a bone's joint is as the hand is posed. */
  posed(name: string, into = new Vector3()): Vector3 {
    const place = this.bone(name);
    return this.joint(name, into).applyMatrix4(this.matrices[place] ?? new Matrix4());
  }

  /** The way a bone runs as the hand rests, from its joint to the next one out; the last bone of
   * a finger runs the way the one before it does, towards the fingertip. */
  direction(place: number, into = new Vector3()): Vector3 {
    const bone = this.bones[place];
    if (bone === undefined) {
      return into.set(0, 1, 0);
    }
    if (bone.name === "hand" || bone.name === "arm") {
      return into.copy(this.along);
    }
    const next = this.bones.find((each) => each.parent === place);
    if (next !== undefined) {
      return into.copy(next.joint).sub(bone.joint).normalize();
    }
    return this.direction(bone.parent, into);
  }

  /** How far a finger is spread as the hand rests: its first bone's angle about the palm's
   * face from the palm's length, towards the thumb. */
  splay(finger: string): number {
    const way = this.direction(this.bone(`${finger}1`));
    return Math.atan2(way.dot(this.across), way.dot(this.along));
  }

  /** The axis a finger's or the thumb's joint bends about as the hand rests. */
  bendAxis(name: string): Vector3 {
    return this.bendAxes[this.bone(name)] ?? this.across;
  }

  /** How bent a joint is as the hand rests, from straight. */
  restBend(name: string): number {
    return this.restBends[this.bone(name)] ?? 0;
  }

  /** How far a joint may bend from the way it rests, back (negative) and forwards: a hand's
   * range, less what it's bent already. */
  range(name: string): readonly [number, number] {
    const thumb = name.startsWith("thumb");
    const joint = Number(name.at(-1)) - (thumb ? 2 : 1);
    const bends = thumb ? BENDS.thumb[joint] : BENDS.finger[joint];
    const rest = this.restBend(name);
    return bends === undefined ? [-Math.PI, Math.PI] : [bends[0] - rest, bends[1] - rest];
  }

  /** Bends a joint `angle` from the way it rests, within its range, and turns the knuckle
   * `spread` about the palm's face, towards the thumb; the bones' places want an `update`. */
  bend(name: string, angle: number, spread = 0): void {
    const place = this.bone(name);
    const [low, high] = this.range(name);
    const turn = this.turns[place];
    if (turn === undefined) {
      return;
    }
    turn.setFromAxisAngle(this.bendAxis(name), MathUtils.clamp(angle, low, high));
    if (spread !== 0) {
      turn.premultiply(new Quaternion().setFromAxisAngle(this.palmar, spread));
    }
  }

  /** How far a joint is bent now from the way it rests, about its bend axis. */
  bent(name: string): number {
    const turn = this.turns[this.bone(name)];
    if (turn === undefined) {
      return 0;
    }
    const sin = new Vector3(turn.x, turn.y, turn.z).dot(this.bendAxis(name));
    return 2 * Math.atan2(sin, turn.w);
  }

  /** Every bone where its parent's turn and its own take it: about its joint, from the root
   * out. */
  update(): void {
    const turn = new Matrix4();
    const to = new Matrix4();
    const back = new Matrix4();
    this.bones.forEach(({ parent, joint }, place) => {
      const matrix = this.matrices[place];
      const own = this.turns[place];
      if (matrix === undefined || own === undefined) {
        return;
      }
      to.makeTranslation(joint.x, joint.y, joint.z);
      back.makeTranslation(-joint.x, -joint.y, -joint.z);
      turn.makeRotationFromQuaternion(own);
      matrix.multiplyMatrices(to, turn).multiply(back);
      const above = this.matrices[parent];
      if (above !== undefined) {
        matrix.premultiply(above);
      }
    });
  }

  /** Where a point of the skin is as the hand is posed. */
  point(vertex: number, into = new Vector3()): Vector3 {
    const { positions } = this.rest;
    const { rest, moved } = this.scratch;
    rest.set(
      positions[vertex * 3] ?? 0,
      positions[vertex * 3 + 1] ?? 0,
      positions[vertex * 3 + 2] ?? 0,
    );
    into.set(0, 0, 0);
    for (let k = 0; k < 4; k += 1) {
      const weight = this.skinWeight[vertex * 4 + k] ?? 0;
      if (weight === 0) {
        continue;
      }
      const matrix = this.matrices[this.skinIndex[vertex * 4 + k] ?? 0];
      if (matrix !== undefined) {
        into.addScaledVector(moved.copy(rest).applyMatrix4(matrix), weight);
      }
    }
    return into;
  }

  /** Lays the skin over the bones as they're posed, into `geometry`'s points and normals: every
   * point, or those listed. */
  skin(geometry: BufferGeometry, only: ArrayLike<number> | null = null): void {
    const position = geometry.getAttribute("position") as BufferAttribute;
    const normal = geometry.getAttribute("normal") as BufferAttribute;
    const { normals } = this.rest;
    const { at, normal: facing, sum } = this.scratch;
    const count = only === null ? this.count : only.length;
    for (let k = 0; k < count; k += 1) {
      const vertex = only === null ? k : (only[k] ?? 0);
      this.point(vertex, at);
      position.setXYZ(vertex, at.x, at.y, at.z);
      sum.set(0, 0, 0);
      for (let n = 0; n < 4; n += 1) {
        const weight = this.skinWeight[vertex * 4 + n] ?? 0;
        const matrix = this.matrices[this.skinIndex[vertex * 4 + n] ?? 0];
        if (weight === 0 || matrix === undefined) {
          continue;
        }
        facing
          .set(normals[vertex * 3] ?? 0, normals[vertex * 3 + 1] ?? 0, normals[vertex * 3 + 2] ?? 0)
          .transformDirection(matrix);
        sum.addScaledVector(facing, weight);
      }
      sum.normalize();
      normal.setXYZ(vertex, sum.x, sum.y, sum.z);
    }
    position.needsUpdate = true;
    normal.needsUpdate = true;
  }

  /** The points a bone carries some of: its link of the finger, and where it joins the next. */
  link(name: string): Int32Array {
    const place = this.bone(name);
    const found: number[] = [];
    for (let vertex = 0; vertex < this.count; vertex += 1) {
      for (let k = 0; k < 4; k += 1) {
        if (
          this.skinIndex[vertex * 4 + k] === place &&
          (this.skinWeight[vertex * 4 + k] ?? 0) >= 0.05
        ) {
          found.push(vertex);
          break;
        }
      }
    }
    return Int32Array.from(found);
  }

  /** The points carried mostly by the bones named and those beyond them: a finger's, or the
   * thumb's. */
  pointsOf(names: readonly string[]): Int32Array {
    const places = new Set<number>();
    for (const name of names) {
      const start = this.bone(name);
      places.add(start);
      this.bones.forEach((each, place) => {
        let up = each.parent;
        while (up >= 0) {
          if (up === start) {
            places.add(place);
          }
          up = this.bones[up]?.parent ?? -1;
        }
      });
    }
    const found: number[] = [];
    for (let vertex = 0; vertex < this.count; vertex += 1) {
      let share = 0;
      for (let k = 0; k < 4; k += 1) {
        if (places.has(this.skinIndex[vertex * 4 + k] ?? -1)) {
          share += this.skinWeight[vertex * 4 + k] ?? 0;
        }
      }
      if (share > 0.02) {
        found.push(vertex);
      }
    }
    return Int32Array.from(found);
  }
}
