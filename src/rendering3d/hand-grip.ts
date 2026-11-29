import { MathUtils, Matrix4, Quaternion, Vector3 } from "three";

import type { HandRig } from "./hand-rig";
import { FINGERS } from "./hand-rig";

/** A device's case as the hand closes round it (#342): a box with rounded edges, its middle at
 * the origin, `x` across its face, `y` up it, `z` out of it, in metres. */
export interface CaseShape {
  readonly width: number;
  readonly height: number;
  readonly depth: number;
  readonly round: number;
}

/** How the right hand holds a device, in its frame, in metres: its case; where the index
 * finger's knuckle is behind it (across and up; how far behind, the palm finds), and which way
 * the knuckles run from it, down towards the little finger's; which way the forearm goes, to
 * the elbow; where the thumb's pad rests, and the caps it presses, the others being pressed by
 * the fingers round the side, or the other hand. */
export interface Grip extends CaseShape {
  readonly knuckle: Vector3;
  readonly knuckles: Vector3;
  readonly elbow: Vector3;
  readonly thumbRest: Vector3;
  readonly thumbed: readonly string[];
}

/** A point carried by a bone (where it is as the hand rests), where it's to go, and how much
 * that counts. */
type Aim = readonly [Vector3, Vector3, number];

/**
 * A hand holding a device (#342), as a hand does: its palm laid on the case's back, its knuckles
 * where the grip says; then each finger closed as a hand closes on a thing, its joints together,
 * each bone stopping where it touches the case; the wrist turned so the forearm goes off towards
 * the elbow; the thumb's pad on its rest, or a cap it presses, reached for by turning the thumb's
 * joints in turn (cyclic coordinate descent), each within its range, going round the case rather
 * than through it. All against the hand's own skin, point by point (`HandRig`), whose pose it
 * sets.
 */
export class HandGrip {
  /** How near the glove comes to the case, metres: it touches it. */
  static readonly TOUCH = 0.0006;
  /** The thumb's bones, from its root. */
  static readonly THUMB = ["thumb1", "thumb2", "thumb3"] as const;
  /** How far the fingers are brought together from their spread as the hand rests. */
  private static readonly GATHER = 0.7;
  /** How far the wrist bends towards the elbow at most, radians. */
  private static readonly WRIST = 0.95;
  /** How far a finger's knuckle closes a step, radians, and how much faster its other two
   * joints do, as a hand's fingers curl. */
  private static readonly STEP = 0.025;
  private static readonly RATES = [1, 1.25, 0.9];
  /** How far the thumb's root turns from the way it rests at most, radians. */
  private static readonly THUMB_CONE = 1.3;
  /** How far inside the thumb, straight back from its pad, the point is that keeps the pad
   * facing what it presses. */
  private static readonly PAD_DEPTH = 0.008;
  /** The thumb's two outer joints and its tip: how far each keeps from a case it reaches round
   * (the thumb's half-thickness there, in its glove), and the joints inside each that move it. */
  private static readonly THUMB_JOINTS: readonly (readonly [string, number, readonly string[]])[] =
    [
      ["thumb2", 0.0105, ["thumb1"]],
      ["thumb3", 0.0092, ["thumb2", "thumb1"]],
      ["thumb4", 0.0072, ["thumb3", "thumb2", "thumb1"]],
    ];

  /** Where the hand's frame is in the device's, and the other way. */
  readonly place: Matrix4;
  private readonly unplace: Matrix4;
  /** The thumb's pad as the hand rests (`HandRig`'s frame), carried by its last bone. */
  readonly pad: Vector3;

  /** Poses `rig` holding the device `grip` says. */
  constructor(
    private readonly rig: HandRig,
    private readonly grip: Grip,
  ) {
    for (const turn of rig.turns) {
      turn.identity();
    }
    rig.update();
    this.pad = this.padAtRest();
    this.open();
    rig.update();
    this.place = this.lay();
    this.unplace = this.place.clone().invert();
    this.aimWrist();
    rig.update();
    for (const finger of FINGERS) {
      this.close(finger);
    }
    this.reach(grip.thumbRest.clone().applyMatrix4(this.unplace), 40, true);
  }

  /** How far a point is from a case's surface: negative inside it. */
  static distance(shape: CaseShape, point: Vector3): number {
    const r = shape.round;
    const qx = Math.abs(point.x) - (shape.width / 2 - r);
    const qy = Math.abs(point.y) - (shape.height / 2 - r);
    const qz = Math.abs(point.z) - (shape.depth / 2 - r);
    const outside = Math.hypot(Math.max(qx, 0), Math.max(qy, 0), Math.max(qz, 0));
    return outside + Math.min(Math.max(qx, qy, qz), 0) - r;
  }

  /** The way out of a case's surface from a point: the way its distance grows fastest. */
  static outward(shape: CaseShape, point: Vector3, into = new Vector3()): Vector3 {
    const step = 1e-4;
    const at = new Vector3();
    const change = (axis: 0 | 1 | 2): number => {
      at.copy(point).setComponent(axis, point.getComponent(axis) + step);
      const ahead = HandGrip.distance(shape, at);
      at.setComponent(axis, point.getComponent(axis) - step);
      return ahead - HandGrip.distance(shape, at);
    };
    return into.set(change(0), change(1), change(2)).normalize();
  }

  /** The nearest the listed points of the hand's skin come to the case, as it's posed now. */
  nearest(points: ArrayLike<number>): number {
    const at = new Vector3();
    let nearest = Infinity;
    for (let k = 0; k < points.length; k += 1) {
      this.rig.point(points[k] ?? 0, at).applyMatrix4(this.place);
      nearest = Math.min(nearest, HandGrip.distance(this.grip, at));
    }
    return nearest;
  }

  /** Where the thumb's pad is now, in the device's frame. */
  thumbPad(into = new Vector3()): Vector3 {
    const last = this.rig.matrices[this.rig.bone("thumb3")] ?? new Matrix4();
    return into.copy(this.pad).applyMatrix4(last).applyMatrix4(this.place);
  }

  /** The thumb's pose with its pad on `to`, a point in the device's frame: its three bones'
   * turns. Reached for two ways, straight to it and round the case, and the one kept that ends
   * nearer, the glove's depth in the case counted as far as the pad is off. The rig is left as
   * it was. */
  thumbPose(to: Vector3): Quaternion[] {
    const { rig } = this;
    const saved = rig.turns.map((turn) => turn.clone());
    const target = to.clone().applyMatrix4(this.unplace);
    const thumb = Int32Array.from(new Set([...rig.link("thumb2"), ...rig.link("thumb3")]));
    const tries: { pose: Quaternion[]; cost: number }[] = [];
    for (const round of [false, true]) {
      for (const name of HandGrip.THUMB) {
        const bone = rig.bone(name);
        rig.turns[bone]?.copy(saved[bone] ?? new Quaternion());
      }
      this.reach(target, 30, false);
      if (round) {
        this.reach(target, 40, true);
      }
      const off = this.thumbPad().distanceTo(to);
      tries.push({
        pose: HandGrip.THUMB.map((name) => (rig.turns[rig.bone(name)] ?? new Quaternion()).clone()),
        cost: off + Math.max(-this.nearest(thumb), 0),
      });
    }
    rig.turns.forEach((turn, bone) => turn.copy(saved[bone] ?? turn));
    rig.update();
    tries.sort((one, other) => one.cost - other.cost);
    return tries[0]?.pose ?? HandGrip.THUMB.map(() => new Quaternion());
  }

  /** The fingers straight, as a hand opens to take something, and brought together. */
  private open(): void {
    const { rig } = this;
    const middle = rig.splay("middle");
    for (const finger of FINGERS) {
      const spread = -(rig.splay(finger) - middle) * HandGrip.GATHER;
      rig.bend(`${finger}1`, 0.12 - rig.restBend(`${finger}1`), spread);
      rig.bend(`${finger}2`, 0.1 - rig.restBend(`${finger}2`));
      rig.bend(`${finger}3`, 0.05 - rig.restBend(`${finger}3`));
    }
  }

  /** Where the hand is: its palm facing the case's back, the index finger's knuckle where the
   * grip puts it and the knuckles running the way it says, then brought up to the case until
   * the glove touches it. */
  private lay(): Matrix4 {
    const { rig, grip } = this;
    const index = rig.posed("index1");
    const knuckles = rig.posed("pinky1").sub(index);
    const handBasis = HandGrip.basis(knuckles, rig.palmar);
    const caseBasis = HandGrip.basis(grip.knuckles, new Vector3(0, 0, 1));
    const turn = caseBasis.multiply(handBasis.transpose());
    const place = new Matrix4().copy(turn);
    const behind = -grip.depth / 2 - 0.06;
    const moved = index.clone().applyMatrix4(turn);
    place.setPosition(grip.knuckle.x - moved.x, grip.knuckle.y - moved.y, behind - moved.z);
    // Closer by how far the nearest point is, until it's touching: a point can only be further
    // from the case along z than it is from the case at all. The thumb out of it: it rests in
    // front of the palm, and goes to the case's side once the palm is on its back.
    const thumb = new Set(rig.pointsOf(["thumb1"]));
    const points: Vector3[] = [];
    for (let vertex = 0; vertex < rig.count; vertex += 1) {
      if (!thumb.has(vertex)) {
        points.push(rig.point(vertex, new Vector3()));
      }
    }
    const at = new Vector3();
    for (let step = 0; step < 60; step += 1) {
      let nearest = Infinity;
      for (const point of points) {
        nearest = Math.min(nearest, HandGrip.distance(grip, at.copy(point).applyMatrix4(place)));
      }
      const gap = nearest - HandGrip.TOUCH;
      if (gap < 1e-5) {
        break;
      }
      place.elements[14] += gap;
    }
    return place;
  }

  /** A turn's matrix from a pair of directions: the first along x, the second along y as near
   * as it can be. */
  private static basis(first: Vector3, second: Vector3): Matrix4 {
    const y = second.clone().normalize();
    const x = first.clone().addScaledVector(y, -first.dot(y)).normalize();
    const z = new Vector3().crossVectors(x, y);
    return new Matrix4().makeBasis(x, y, z);
  }

  /** The wrist bent so the forearm goes off towards the elbow, as far as a wrist bends, the hand
   * staying where it is: the arm turned about the wrist, the hand turned back. */
  private aimWrist(): void {
    const { rig } = this;
    const want = this.grip.elbow.clone().transformDirection(this.unplace);
    const turn = new Quaternion().setFromUnitVectors(rig.along.clone().negate(), want);
    const angle = 2 * Math.acos(MathUtils.clamp(turn.w, -1, 1));
    if (angle > HandGrip.WRIST) {
      turn.slerp(new Quaternion(), 1 - HandGrip.WRIST / angle);
    }
    rig.turns[rig.bone("arm")]?.copy(turn);
    rig.turns[rig.bone("hand")]?.copy(turn).invert();
  }

  /** A finger closed as a hand closes on a thing: its three joints together, the outer ones
   * faster, until a bone touches the case; that bone's joint and those inside it stop there, and
   * the joints beyond go on until their bones touch it too, or can close no further. */
  private close(finger: string): void {
    const { rig } = this;
    const names = [1, 2, 3].map((joint) => `${finger}${joint}`);
    const links = names.map((name) => rig.link(name));
    const angles = names.map((name) => rig.bent(name));
    const most = names.map((name) => rig.range(name)[1]);
    const moving = names.map(() => true);
    const near = links.map((link) => this.nearest(link));
    const set = (): void => {
      names.forEach((name, joint) => {
        this.reBend(name, angles[joint] ?? 0);
      });
      rig.update();
    };
    for (let step = 0; step < 200 && moving.some(Boolean); step += 1) {
      const before = [...angles];
      moving.forEach((on, joint) => {
        if (on) {
          const next = (angles[joint] ?? 0) + HandGrip.STEP * (HandGrip.RATES[joint] ?? 1);
          angles[joint] = Math.min(next, most[joint] ?? next);
        }
      });
      set();
      // The outermost bone that has come up against the case: it and those inside it stop.
      let touched = -1;
      links.forEach((link, joint) => {
        const now = this.nearest(link);
        if (now < HandGrip.TOUCH && now < (near[joint] ?? Infinity) - 1e-6) {
          touched = joint;
        }
        near[joint] = now;
      });
      for (let joint = 0; joint <= touched; joint += 1) {
        if (moving[joint] === true) {
          angles[joint] = before[joint] ?? 0;
          moving[joint] = false;
        }
      }
      moving.forEach((on, joint) => {
        if (on && (angles[joint] ?? 0) >= (most[joint] ?? 0)) {
          moving[joint] = false;
        }
      });
      if (touched >= 0) {
        set();
        links.forEach((link, joint) => {
          near[joint] = this.nearest(link);
        });
      }
    }
  }

  /** A joint bent to `angle`, keeping the spread its knuckle has. */
  private reBend(name: string, angle: number): void {
    const { rig } = this;
    const turn = rig.turns[rig.bone(name)];
    if (turn === undefined) {
      return;
    }
    const bend = new Quaternion().setFromAxisAngle(rig.bendAxis(name), rig.bent(name));
    const spread = turn.clone().multiply(bend.invert());
    rig.bend(name, angle);
    turn.premultiply(spread);
  }

  /** The thumb turned, joint by joint from its tip in, so its pad goes towards `target`, in the
   * hand's frame, facing the case where it presses it: passes of cyclic coordinate descent, each
   * joint within its range, its root within a cone of the way it rests. Going `round` the case,
   * after each pass a joint that's come nearer it than the thumb is thick there is moved back
   * out by the joints inside it, so the thumb goes round the case to the target, not through
   * it. */
  private reach(target: Vector3, passes: number, round: boolean): void {
    const { rig } = this;
    const at = new Vector3();
    const out = new Vector3();
    // The way the pad presses, into the case where its target is on it; a point inside the
    // thumb straight back from its pad, and where it goes, straight back out from the target.
    const into = HandGrip.outward(this.grip, target.clone().applyMatrix4(this.place))
      .transformDirection(this.unplace)
      .negate();
    const pressing = new Vector3().crossVectors(
      rig.bendAxis("thumb3"),
      rig.direction(rig.bone("thumb3")),
    );
    const behind = this.pad.clone().addScaledVector(pressing, -HandGrip.PAD_DEPTH);
    // Straight to it, the pad alone; round the case, the pad facing the surface too.
    const aims: Aim[] = round
      ? [
          [this.pad, target, 1],
          [behind, target.clone().addScaledVector(into, -HandGrip.PAD_DEPTH), 0.6],
        ]
      : [[this.pad, target, 1]];
    for (let pass = 0; pass < passes; pass += 1) {
      this.turnTowards(["thumb3", "thumb2", "thumb1"], "thumb3", aims);
      if (!round) {
        continue;
      }
      for (const [joint, thick, inside] of HandGrip.THUMB_JOINTS) {
        rig.update();
        rig.posed(joint, at).applyMatrix4(this.place);
        const gap = HandGrip.distance(this.grip, at);
        if (gap >= thick) {
          continue;
        }
        HandGrip.outward(this.grip, at, out);
        at.addScaledVector(out, thick - gap).applyMatrix4(this.unplace);
        const carrier = rig.bones[rig.bone(joint)]?.parent ?? 0;
        this.turnTowards(inside, rig.bones[carrier]?.name ?? "hand", [[rig.joint(joint), at, 1]]);
      }
    }
    rig.update();
  }

  /** One pass of cyclic coordinate descent: each joint named, the outermost first, turned so the
   * points given (carried by the bone `carrier`) go towards their targets, the more the more each
   * counts; a bend about its axis for the thumb's outer joints, any turn for its root. */
  private turnTowards(joints: readonly string[], carrier: string, aims: readonly Aim[]): void {
    const { rig } = this;
    const pivot = new Vector3();
    const axis = new Vector3();
    const parentTurn = new Quaternion();
    for (const name of joints) {
      rig.update();
      const bone = rig.bone(name);
      const carried = rig.matrices[rig.bone(carrier)] ?? new Matrix4();
      rig.posed(name, pivot);
      const pairs = aims.map(([end, target, weight]) => ({
        from: end.clone().applyMatrix4(carried).sub(pivot),
        to: target.clone().sub(pivot),
        weight,
      }));
      parentTurn.setFromRotationMatrix(
        rig.matrices[rig.bones[bone]?.parent ?? -1] ?? new Matrix4(),
      );
      if (name === "thumb1") {
        this.turnRoot(bone, parentTurn, pairs);
        continue;
      }
      axis.copy(rig.bendAxis(name)).applyQuaternion(parentTurn);
      let sin = 0;
      let cos = 0;
      for (const { from, to, weight } of pairs) {
        from.addScaledVector(axis, -from.dot(axis));
        to.addScaledVector(axis, -to.dot(axis));
        sin += weight * new Vector3().crossVectors(from, to).dot(axis);
        cos += weight * from.dot(to);
      }
      if (sin !== 0 || cos !== 0) {
        rig.bend(name, rig.bent(name) + Math.atan2(sin, cos));
      }
    }
  }

  /** The thumb's root turned: the first point brought round to its target, then turned about
   * that line to bring the others nearest; no further from the way it rests than its cone. */
  private turnRoot(
    bone: number,
    parentTurn: Quaternion,
    pairs: readonly { from: Vector3; to: Vector3; weight: number }[],
  ): void {
    const [first, ...others] = pairs;
    const own = this.rig.turns[bone];
    if (
      own === undefined ||
      first === undefined ||
      first.from.lengthSq() < 1e-10 ||
      first.to.lengthSq() < 1e-10
    ) {
      return;
    }
    const turn = new Quaternion().setFromUnitVectors(
      first.from.clone().normalize(),
      first.to.clone().normalize(),
    );
    const line = first.to.clone().normalize();
    let sin = 0;
    let cos = 0;
    for (const { from, to, weight } of others) {
      const moved = from.clone().applyQuaternion(turn);
      moved.addScaledVector(line, -moved.dot(line));
      const goal = to.clone().addScaledVector(line, -to.dot(line));
      sin += weight * new Vector3().crossVectors(moved, goal).dot(line);
      cos += weight * moved.dot(goal);
    }
    if (others.length > 0) {
      turn.premultiply(new Quaternion().setFromAxisAngle(line, Math.atan2(sin, cos)));
    }
    own.premultiply(parentTurn.clone().invert().multiply(turn).multiply(parentTurn));
    const angle = 2 * Math.acos(MathUtils.clamp(Math.abs(own.w), -1, 1));
    if (angle > HandGrip.THUMB_CONE) {
      own.slerp(new Quaternion(), 1 - HandGrip.THUMB_CONE / angle);
    }
  }

  /** The thumb's pad as the hand rests: the point of its glove, carried by its last bone, that
   * presses a thing, the furthest out towards the side the thumb closes to, two thirds of the
   * way from its last joint to its tip. The rig is resting. */
  private padAtRest(): Vector3 {
    const { rig } = this;
    const joint = rig.joint("thumb3");
    const way = rig.direction(rig.bone("thumb3"));
    const length = rig.joint("thumb4").distanceTo(joint);
    const towards = new Vector3().crossVectors(rig.bendAxis("thumb3"), way).normalize();
    const middle = joint.clone().addScaledVector(way, length * 0.62);
    const at = new Vector3();
    let best = middle.clone();
    let furthest = -Infinity;
    for (const vertex of rig.link("thumb3")) {
      rig.point(vertex, at);
      const off = at.clone().sub(middle);
      // Out towards the pad, near the middle of the bone's length.
      const score = off.dot(towards) - Math.abs(off.dot(way)) * 1.5;
      if (score > furthest) {
        furthest = score;
        best = at.clone();
      }
    }
    return best;
  }
}
