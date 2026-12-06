import {
  BufferAttribute,
  DoubleSide,
  Euler,
  Group,
  Matrix4,
  Mesh,
  Quaternion,
  Vector3,
} from "three";
import type { BufferGeometry, Material } from "three";

import { ClimberBody } from "./climber-body";
import { HandGrip } from "./hand-grip";
import type { Grip } from "./hand-grip";
import { FINGERS, HandRig } from "./hand-rig";
import type { HandBone } from "./hand-rig";
import { Solid } from "./solid";

/** The hand's model as it loaded (#342): its skin, its skeleton and its material. */
export interface HandModel {
  readonly geometry: BufferGeometry;
  readonly bones: readonly HandBone[];
  readonly material: Material;
}

/**
 * The climber's right hand in its liner glove (#326, #342), the mitt off and hanging on its
 * leash, holding a device up to read it: a scanned hand (`HandModel`), its palm on the device's
 * back, its fingers closed round its left side as a hand closes on a thing, each bone stopping
 * where it touches the case (`HandGrip`); the thumb up its right side, reaching to a cap as it's
 * pressed and back to rest; the wrist bent towards the elbow, the down suit's sleeve from it.
 * All in the device's own frame (its `Grip`), so it goes where the device goes.
 */
export class GloveHand {
  /** The cuff's binding, and the sleeve, the red of the player's own jacket
   * (`ClimberBody.PLAYER`), so it matches the arm seen looking down. */
  private static readonly COLOURS = { cuff: 0x16171b, suit: ClimberBody.PLAYER.suit };
  /** How fast the thumb goes to where it's going, a second. */
  private static readonly THUMB_PACE = 16;

  readonly group = new Group();
  private readonly rig: HandRig;
  private readonly mesh: Mesh;
  /** How the hand holds the device: where its frame is in the device's, its thumb's pad. */
  private readonly hold: HandGrip;
  private readonly thumbPoints: Int32Array;
  /** The thumb's poses, found once each: at rest beside the screen, and on each cap. */
  private readonly poses = new Map<string, Quaternion[]>();
  private readonly tip = new Vector3();

  constructor(
    model: HandModel,
    private readonly grip: Grip,
    cloth: Material,
  ) {
    this.rig = new HandRig(model.geometry, model.bones);
    // Both sides: where the scan's fingers touched, they were cut apart, and the glove's inside
    // shows there as a crease between them.
    model.material.side = DoubleSide;
    this.hold = new HandGrip(this.rig, grip);
    this.thumbPoints = this.rig.pointsOf(["thumb1"]);
    this.thumb(this.pose("", grip.thumbRest), 1);
    const geometry = model.geometry.clone();
    geometry.setAttribute(
      "position",
      (geometry.getAttribute("position") as BufferAttribute).clone(),
    );
    geometry.setAttribute("normal", (geometry.getAttribute("normal") as BufferAttribute).clone());
    this.rig.skin(geometry);
    geometry.computeBoundingSphere();
    this.mesh = new Mesh(geometry, model.material);
    this.mesh.matrixAutoUpdate = false;
    this.mesh.matrix.copy(this.hold.place);
    // Drawn whatever its bounds: its skin moves, and it's always in front of the eyes.
    this.mesh.frustumCulled = false;
    const sleeve = new Mesh(GloveHand.sleeve(this.rig), cloth);
    sleeve.matrixAutoUpdate = false;
    sleeve.matrix
      .copy(this.hold.place)
      .multiply(this.rig.matrices[this.rig.bone("arm")] ?? new Matrix4());
    sleeve.frustumCulled = false;
    this.group.add(this.mesh, sleeve);
  }

  /** The thumb this frame, `seconds` after the last: going to `to`, the face of a cap it
   * presses, or back to rest beside the screen; `name` is the cap's. */
  update(seconds: number, to: Vector3 | null, name = ""): void {
    const want = to === null ? this.pose("", this.grip.thumbRest) : this.pose(name, to);
    if (this.thumb(want, Math.min(seconds * GloveHand.THUMB_PACE, 1))) {
      this.rig.skin(this.mesh.geometry, this.thumbPoints);
    }
  }

  /** The thumb's bones turned `share` of the way to a pose; whether they moved. */
  private thumb(pose: readonly Quaternion[], share: number): boolean {
    let moved = false;
    for (const [joint, name] of HandGrip.THUMB.entries()) {
      const turn = this.rig.turns[this.rig.bone(name)];
      const want = pose[joint];
      if (turn === undefined || want === undefined || turn.angleTo(want) < 1e-5) {
        continue;
      }
      turn.slerp(want, share);
      if (turn.angleTo(want) < 1e-4) {
        turn.copy(want);
      }
      moved = true;
    }
    if (moved) {
      this.rig.update();
    }
    return moved;
  }

  /** Works out now the thumb's pose on a cap it presses, its face at `to`, so the first press
   * costs its frame nothing. */
  prepare(name: string, to: Vector3): void {
    this.pose(name, to);
  }

  /** Where the thumb's pad is, in the device's frame. */
  get thumbTip(): Vector3 {
    return this.hold.thumbPad(this.tip);
  }

  /** How many triangles the hand and its sleeve are drawn with. */
  get triangles(): number {
    let count = 0;
    this.group.traverse((part) => {
      if (part instanceof Mesh) {
        const geometry = part.geometry as BufferGeometry;
        count += (geometry.index?.count ?? geometry.getAttribute("position").count) / 3;
      }
    });
    return count;
  }

  /** The thumb's pose with its pad on a point in the device's frame (`HandGrip.thumbPose`):
   * found once a target, its rest or a cap. */
  private pose(name: string, to: Vector3): Quaternion[] {
    const key = name === "" ? "rest" : name;
    const known = this.poses.get(key);
    if (known !== undefined) {
      return known;
    }
    const pose = this.hold.thumbPose(to);
    this.poses.set(key, pose);
    return pose;
  }

  /** The suit's cuff and its sleeve round the forearm, from the glove's cuff towards the elbow,
   * `length` of it, in the hand's frame: along the forearm the way it rests, which the arm's bone
   * turns. */
  static sleeve(rig: HandRig, length = 0.34): BufferGeometry {
    const { COLOURS } = GloveHand;
    const down = rig.along.clone().negate();
    const turn = GloveHand.along(down);
    const at = (metres: number): [number, number, number] =>
      down
        .clone()
        .multiplyScalar(metres)
        .addScaledVector(rig.palmar, 0.004)
        .addScaledVector(rig.across, 0.003)
        .toArray();
    return new Solid()
      .tube(COLOURS.cuff, { at: at(0.042), size: [0.078, 0.036, 0.064], turn }, 1.04, 16)
      .limb(COLOURS.suit, length, 0.04, 0.056, 3, {
        at: at(0.056),
        turn: GloveHand.along(rig.along),
      })
      .build();
  }

  /** The turn that stands a thing's own axis, up it, along `way`. */
  private static along(way: Vector3): [number, number, number] {
    const turn = new Euler().setFromQuaternion(
      new Quaternion().setFromUnitVectors(new Vector3(0, 1, 0), way.clone().normalize()),
    );
    return [turn.x, turn.y, turn.z];
  }

  /**
   * The left forearm the watch is worn on (#326), raised across in front to read it, in the
   * watch's frame: the forearm along its x, from the elbow off the picture's left to the hand on
   * its right, past its 3 o'clock; the base layer's sleeve under the watch and the suit's cuff
   * pushed back up the arm; the hand in its liner glove, the scanned hand mirrored (#342), its
   * back up, loosely closed, its thumb towards the body.
   */
  static wrist(cloth: Material, depth: number, model: HandModel | null): Group {
    const { COLOURS } = GloveHand;
    const arm = -depth / 2 - 0.021;
    const sleeve = new Solid()
      // The wrist and the forearm in the base layer's sleeve, wider and deeper towards the elbow.
      .tube(
        0x5d6774,
        { at: [-0.04, 0, arm], size: [0.056, 0.11, 0.042], turn: [0, 0, Math.PI / 2] },
        1.2,
        16,
      )
      // The suit's cuff, pushed back up the arm, and its sleeve on to the elbow.
      .tube(
        COLOURS.cuff,
        { at: [-0.108, 0, arm - 0.002], size: [0.078, 0.022, 0.066], turn: [0, 0, Math.PI / 2] },
        1,
        16,
      )
      .limb(COLOURS.suit, 0.34, 0.044, 0.056, 3, {
        at: [-0.118, 0, arm - 0.002],
        turn: [0, 0, -Math.PI / 2],
      });
    const group = new Group();
    group.add(new Mesh(sleeve.build(), cloth));
    if (model !== null) {
      group.add(GloveHand.leftHand(model, new Vector3(0.036, 0, arm)));
    }
    return group;
  }

  /** The left hand, loosely closed, its wrist's joint at `wrist` in the watch's frame: its
   * fingers along the watch's x, its back up out of the watch's face, its thumb down it. */
  private static leftHand(model: HandModel, wrist: Vector3): Mesh {
    const geometry = GloveHand.mirrored(model.geometry);
    const bones = model.bones.map((bone) => ({
      ...bone,
      joint: bone.joint.clone().setX(-bone.joint.x),
    }));
    const rig = new HandRig(geometry, bones);
    const middle = rig.splay("middle");
    for (const finger of FINGERS) {
      const spread = -(rig.splay(finger) - middle) * 0.5;
      rig.bend(`${finger}1`, 0.55 - rig.restBend(`${finger}1`), spread);
      rig.bend(`${finger}2`, 0.85 - rig.restBend(`${finger}2`));
      rig.bend(`${finger}3`, 0.45 - rig.restBend(`${finger}3`));
    }
    rig.bend("thumb2", 0.25);
    rig.bend("thumb3", 0.2);
    rig.update();
    rig.skin(geometry);
    geometry.computeBoundingSphere();
    model.material.side = DoubleSide;
    const mesh = new Mesh(geometry, model.material);
    // The hand's frame in the watch's: its fingers (y) along x, its palm's face (z) down into
    // the watch (−z), so its thumb, towards −x of a left hand, goes towards −y.
    const turn = new Matrix4().makeBasis(
      new Vector3(0, 1, 0),
      new Vector3(1, 0, 0),
      new Vector3(0, 0, -1),
    );
    mesh.matrixAutoUpdate = false;
    mesh.matrix.copy(turn).setPosition(wrist);
    mesh.frustumCulled = false;
    return mesh;
  }

  /** A hand's skin mirrored across its own x, or across another of its axes, 0 to 2: a left hand
   * from a right one. */
  static mirrored(source: BufferGeometry, axis = 0): BufferGeometry {
    const geometry = source.clone();
    for (const name of ["position", "normal"]) {
      const attribute = (geometry.getAttribute(name) as BufferAttribute).clone();
      for (let point = 0; point < attribute.count; point += 1) {
        attribute.setComponent(point, axis, -attribute.getComponent(point, axis));
      }
      geometry.setAttribute(name, attribute);
    }
    const index = geometry.getIndex();
    if (index !== null) {
      const flipped = index.clone();
      for (let corner = 0; corner < flipped.count; corner += 3) {
        const second = flipped.getX(corner + 1);
        flipped.setX(corner + 1, flipped.getX(corner + 2));
        flipped.setX(corner + 2, second);
      }
      geometry.setIndex(flipped);
    }
    return geometry;
  }
}
