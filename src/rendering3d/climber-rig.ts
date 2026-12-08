import { Euler, Matrix4, Quaternion, Vector3 } from "three";

import { ClimberGait } from "./climber-gait";
import type { Reach, Stance } from "./climber-gait";

/** What a body does beyond its stance: how far through a breath it is, −1 out to 1 in; where
 * its head looks, about the vertical from the way the chest faces and up from level, or ahead
 * at the trail, and how far it tips to its left, as a head flopping in a fall does (#375); how
 * far the pack has sagged behind the body's last bob; and how hard each hand holds something, 0
 * hanging free to 1 gripping the rope. */
export interface Bearing {
  readonly breath: number;
  readonly look: { readonly yaw: number; readonly pitch: number; readonly roll?: number } | null;
  readonly sag: number;
  readonly grips: readonly [number, number];
}

/**
 * A climber's skeleton: twenty bones, each a place and a turn in the climber's own frame (`x` to
 * their right, `y` up, `z` behind them), posed from a `Stance`. The hips carry the spine, the
 * chest, the neck and the head, the chest leaning and turning against the hips as a walking body
 * does; each leg and arm reaches its ankle or wrist with two bones, the knee bending forward
 * and the elbow back, and the collarbones lift as a hand goes up. A limb's two bones share one
 * hinge, so neither spins however the limb is turned. The figure's mesh is sculpted in the rest
 * pose (`REST`), and bent from there.
 */
export class ClimberRig {
  static readonly BONES = {
    pelvis: 0,
    spine: 1,
    chest: 2,
    neck: 3,
    head: 4,
    clavicleL: 5,
    clavicleR: 6,
    upperArmL: 7,
    upperArmR: 8,
    forearmL: 9,
    forearmR: 10,
    handL: 11,
    handR: 12,
    thighL: 13,
    thighR: 14,
    shinL: 15,
    shinR: 16,
    footL: 17,
    footR: 18,
    pack: 19,
  } as const;
  static readonly COUNT = 20;
  /** The bones, in metres: thigh and shin, upper arm and forearm. */
  static readonly THIGH = 0.43;
  static readonly SHIN = 0.43;
  static readonly UPPER_ARM = 0.3;
  static readonly FOREARM = 0.26;
  /** Where the eyes are from the base of the neck: up, and forward. */
  static readonly EYES = { up: 0.21, forward: 0.09 };
  /** How far a head nods down and up, from level, and tips to a side, in radians: a neck's
   * reach, a head flopping in a fall too (#375). */
  private static readonly NOD = { down: -1.25, up: 0.6, tip: 0.5 };
  /** How much of a head's tip down or up its neck bends at its base, the head nodding on top of
   * the neck for the rest (#375). */
  private static readonly NECK_BENDS = 0.5;
  /** How much of the way an elbow bends anyway is kept when a hold says which way it goes. */
  private static readonly ELBOW_KEPT = 0.25;
  /** A body doing nothing beyond its stance. */
  static readonly STILL: Bearing = { breath: 0, look: null, sag: 0, grips: [0, 0] };
  /** The pose the figure is sculpted in: standing, the legs straight and a little apart, the
   * arms hanging out from the sides. */
  static readonly REST: Stance = {
    hips: { x: 0, y: ClimberGait.HIPS, z: 0 },
    lean: 0,
    twist: 0,
    ankles: [
      { x: -0.12, y: ClimberGait.ANKLE, z: 0 },
      { x: 0.12, y: ClimberGait.ANKLE, z: 0 },
    ],
    toes: [0, 0],
    wrists: [
      { x: -0.44, y: 0.95, z: -0.03 },
      { x: 0.44, y: 0.95, z: -0.03 },
    ],
    phase: 0,
    pace: 0,
  };
  /** The trunk's bones, each from the one below: where it starts from that one's. */
  private static readonly SPINE: readonly [number, number, number] = [0, 0.12, 0];
  private static readonly CHEST: readonly [number, number, number] = [0, 0.18, 0.01];
  private static readonly NECK: readonly [number, number, number] = [0, 0.19, 0.01];
  private static readonly HEAD: readonly [number, number, number] = [0, 0.09, -0.01];
  private static readonly HIP = { out: ClimberGait.HIP_WIDTH, down: 0.04 };

  readonly places: Vector3[] = Array.from({ length: ClimberRig.COUNT }, () => new Vector3());
  readonly turns: Quaternion[] = Array.from({ length: ClimberRig.COUNT }, () => new Quaternion());
  private readonly euler = new Euler(0, 0, 0, "YXZ");
  private readonly local = new Quaternion();
  private readonly offset = new Vector3();
  private readonly start = new Vector3();
  private readonly end = new Vector3();
  private readonly way = new Vector3();
  private readonly pole = new Vector3();
  private readonly hinge = new Vector3();
  private readonly side = new Vector3();
  private readonly along = new Vector3();
  private readonly basis = new Matrix4();
  private readonly roll = new Quaternion();
  private static readonly UP = new Vector3(0, 1, 0);

  /** A skeleton in its rest pose. */
  static rest(): ClimberRig {
    const rig = new ClimberRig();
    rig.pose(ClimberRig.REST);
    return rig;
  }

  /** The skeleton in a stance, doing what the bearing says besides. */
  pose(stance: Stance, bearing: Bearing = ClimberRig.STILL): void {
    const { hips, lean, twist, ankles, toes, wrists, knees, phase, pace } = stance;
    const { BONES } = ClimberRig;
    const { breath } = bearing;
    // The pelvis rolls a little over the foot it stands on.
    const sway = 0.04 * pace * Math.sin(2 * Math.PI * phase);
    this.places[BONES.pelvis]?.set(hips.x, hips.y, hips.z);
    this.turn(BONES.pelvis, -lean * 0.3, twist, sway);
    this.child(BONES.spine, BONES.pelvis, ClimberRig.SPINE, -lean * 0.3, -twist * 0.6, -sway * 0.6);
    this.child(
      BONES.chest,
      BONES.spine,
      ClimberRig.CHEST,
      -lean * 0.4 - 0.025 * breath,
      -twist * 0.9,
      -sway * 0.3,
    );
    this.child(
      BONES.neck,
      BONES.chest,
      ClimberRig.NECK,
      lean * 0.3 + 0.025 * breath,
      0,
      sway * 0.3,
    );
    this.child(BONES.head, BONES.neck, ClimberRig.HEAD, 0, 0, 0);
    // The head looks where it's told, or ahead at the trail, steadied against the chest's turn.
    const chestYaw = twist * (1 - 0.6 - 0.9);
    const { NOD } = ClimberRig;
    this.euler.set(
      Math.min(Math.max(bearing.look?.pitch ?? -0.15 * pace, NOD.down), NOD.up),
      chestYaw * 0.4 + Math.min(Math.max(bearing.look?.yaw ?? 0, -1.1), 1.1),
      Math.min(Math.max(bearing.look?.roll ?? 0, -NOD.tip), NOD.tip),
    );
    this.turns[BONES.head]?.setFromEuler(this.euler);

    for (const left of [true, false]) {
      const out = left ? -1 : 1;
      const wrist = wrists[left ? 0 : 1];
      const clavicle = left ? BONES.clavicleL : BONES.clavicleR;
      const chest = this.places[BONES.chest] ?? this.start;
      // The collarbone lifts the shoulder as the hand goes above the chest.
      const raise = Math.min(Math.max((wrist.y - chest.y - 0.05) * 0.55, 0), 0.32) + 0.015 * breath;
      this.child(clavicle, BONES.chest, [out * 0.03, 0.14, 0], 0, 0, out * raise);
      const shoulder = this.from(clavicle, out * 0.16, -0.01, 0.02, this.start);
      // The elbow bends out and back, or the way the hold wants the forearm, as near as the arm
      // lets it, a little of the way it bends anyway kept so it never has to choose.
      this.pole.set(out * 0.3, -0.45, 0.85).applyQuaternion(this.turns[BONES.chest] ?? this.local);
      const { elbow } = wrist;
      if (elbow !== undefined) {
        this.pole
          .normalize()
          .multiplyScalar(ClimberRig.ELBOW_KEPT)
          .add(this.offset.set(elbow.x, elbow.y, elbow.z));
      }
      const upper = left ? BONES.upperArmL : BONES.upperArmR;
      const lower = left ? BONES.forearmL : BONES.forearmR;
      const hand = left ? BONES.handL : BONES.handR;
      this.limb(shoulder, wrist, ClimberRig.UPPER_ARM, ClimberRig.FOREARM, upper, lower);
      // The hand turns from palm-in, hanging, to palm-down round what it grips.
      const grip = bearing.grips[left ? 0 : 1];
      this.places[hand]?.copy(this.end);
      this.roll.setFromAxisAngle(ClimberRig.UP, out * (0.15 + 1.1 * grip));
      this.turns[hand]?.copy(this.turns[lower] ?? this.local).multiply(this.roll);

      const hip = this.from(
        BONES.pelvis,
        out * ClimberRig.HIP.out,
        -ClimberRig.HIP.down,
        0,
        this.start,
      );
      // A knee bends forward with the pelvis, unless the stance says which way, as sitting
      // cross-legged has them out (#314).
      const knee = knees?.[left ? 0 : 1];
      if (knee === undefined) {
        this.pole.set(out * 0.12, 0, -1).applyQuaternion(this.turns[BONES.pelvis] ?? this.local);
      } else {
        this.pole.set(knee.x, knee.y, knee.z);
      }
      const thigh = left ? BONES.thighL : BONES.thighR;
      const shin = left ? BONES.shinL : BONES.shinR;
      const foot = left ? BONES.footL : BONES.footR;
      this.limb(hip, ankles[left ? 0 : 1], ClimberRig.THIGH, ClimberRig.SHIN, thigh, shin);
      this.places[foot]?.copy(this.end);
      this.euler.set(-toes[left ? 0 : 1], out * 0.06, 0);
      this.turns[foot]?.setFromEuler(this.euler);
    }
    this.child(BONES.pack, BONES.chest, [0, -bearing.sag, 0], 0, 0, 0);
  }

  /** Where a shoulder is in the climber's own frame, the hips at `hips` and the trunk leaning
   * `lean` forward, not turned, as `pose` has it with the collarbone down: 0 the left, 1 the
   * right. */
  static shoulder(hips: Reach, lean: number, side: 0 | 1, into: Vector3): Vector3 {
    const { SPINE, CHEST } = ClimberRig;
    into.set(hips.x + (side === 0 ? -1 : 1) * 0.19, hips.y, hips.z);
    // Up the spine, the chest and the collarbone, each turned forward as `pose` turns it.
    for (const [angle, y, z] of [
      [-0.3 * lean, SPINE[1], SPINE[2]],
      [-0.6 * lean, CHEST[1], CHEST[2]],
      [-lean, 0.13, 0.02],
    ] as const) {
      into.y += y * Math.cos(angle) - z * Math.sin(angle);
      into.z += y * Math.sin(angle) + z * Math.cos(angle);
    }
    return into;
  }

  /** Where the eyes are, in the climber's own frame, the head turned `yaw` about the vertical
   * and tipped `pitch`: they swing forward over the chest as the head looks down. */
  eyes(yaw: number, pitch: number, into: Vector3): Vector3 {
    const { up, forward } = ClimberRig.EYES;
    this.euler.set(pitch, yaw, 0);
    return into
      .set(0, up, -forward)
      .applyEuler(this.euler)
      .add(this.places[ClimberRig.BONES.neck] ?? this.start);
  }

  /** Where the eyes are, in the climber's own frame, for a head turned `yaw` and tipped `pitch`
   * from the neck it's on, the neck carried as the chest carries it, however the body lies
   * (#375): the neck bends at its base for part of the tip, and the head turns and nods on top
   * of it for the rest, so the eyes never come down among the shoulders. */
  eyesOnNeck(yaw: number, pitch: number, into: Vector3): Vector3 {
    const { EYES, HEAD, BONES, NECK_BENDS } = ClimberRig;
    const bend = pitch * NECK_BENDS;
    this.euler.set(pitch - bend, yaw, 0);
    into
      .set(0, EYES.up - HEAD[1], -EYES.forward - HEAD[2])
      .applyEuler(this.euler)
      .add(this.offset.set(HEAD[0], HEAD[1], HEAD[2]));
    this.euler.set(bend, 0, 0);
    return into
      .applyEuler(this.euler)
      .applyQuaternion(this.turns[BONES.neck] ?? this.local)
      .add(this.places[BONES.neck] ?? this.start);
  }

  /** A point given in a bone's own frame, in the climber's. */
  from(bone: number, x: number, y: number, z: number, into: Vector3): Vector3 {
    return into
      .set(x, y, z)
      .applyQuaternion(this.turns[bone] ?? this.local)
      .add(this.places[bone] ?? this.start);
  }

  /** A bone turned by an Euler's pitch, yaw and roll, yaw first. */
  private turn(bone: number, pitch: number, yaw: number, roll: number): void {
    this.euler.set(pitch, yaw, roll);
    this.turns[bone]?.setFromEuler(this.euler);
  }

  /** A bone carried by another: `offset` from it in its frame, turned further by the Euler. */
  private child(
    bone: number,
    parent: number,
    offset: readonly [number, number, number],
    pitch: number,
    yaw: number,
    roll: number,
  ): void {
    const turn = this.turns[parent] ?? this.local;
    this.places[bone]
      ?.copy(this.offset.set(offset[0], offset[1], offset[2]).applyQuaternion(turn))
      .add(this.places[parent] ?? this.start);
    this.euler.set(pitch, yaw, roll);
    this.turns[bone]?.copy(turn).multiply(this.local.setFromEuler(this.euler));
  }

  /** A limb of two bones from `start` to where its end is wanted, the middle joint bending
   * towards the pole: a reach too long for the bones stops short. Its end is left in `end`. Each
   * bone's own `−y` runs down it, and both share the limb's hinge as their `x`. */
  private limb(
    start: Vector3,
    target: Reach,
    first: number,
    second: number,
    upper: number,
    lower: number,
  ): void {
    const { way, pole, hinge, side, along, end } = this;
    way.set(target.x, target.y, target.z).sub(start);
    const far = Math.min(Math.max(way.length(), 0.05), (first + second) * 0.995);
    way.normalize();
    end.copy(start).addScaledVector(way, far);
    const reach = (first * first - second * second + far * far) / (2 * far);
    const off = Math.sqrt(Math.max(first * first - reach * reach, 0));
    side.copy(pole).addScaledVector(way, -pole.dot(way));
    if (side.lengthSq() < 1e-8) {
      side.set(0, 0, -1).addScaledVector(way, way.z);
    }
    side.normalize();
    hinge.crossVectors(side, way).normalize();
    const joint = along.copy(start).addScaledVector(way, reach).addScaledVector(side, off);
    this.places[upper]?.copy(start);
    this.frame(upper, start, joint, hinge);
    this.places[lower]?.copy(joint);
    this.frame(lower, joint, end, hinge);
  }

  /** A bone's turn from its two ends and its hinge: `−y` from `top` to `bottom`, `x` the hinge. */
  private frame(bone: number, top: Vector3, bottom: Vector3, hinge: Vector3): void {
    const y = this.offset.copy(top).sub(bottom).normalize();
    const x = this.pole.copy(hinge).addScaledVector(y, -hinge.dot(y)).normalize();
    const z = this.side.crossVectors(x, y);
    this.basis.makeBasis(x, y, z);
    this.turns[bone]?.setFromRotationMatrix(this.basis);
  }
}
