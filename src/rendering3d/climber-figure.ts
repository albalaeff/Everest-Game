import { Bone, Group, Matrix4, Quaternion, Skeleton, SkinnedMesh, Vector3 } from "three";
import type { BufferGeometry, Material } from "three";

import { ClimberBody } from "./climber-body";
import type { Outfit } from "./climber-body";
import type { Stance } from "./climber-gait";
import { ClimberRig } from "./climber-rig";
import type { Bearing } from "./climber-rig";
import type { GarmentModels } from "./garment-models";
import type { GearModels } from "./gear-models";
import type { HeadModel } from "./head-model";
import { SunShadows } from "./sun-shadows";

export type { Outfit } from "./climber-body";

/** A real head for a figure, and how its skin is drawn. */
export interface Face {
  readonly model: HeadModel;
  readonly material: Material;
}

/** How far a head turns from the neck it's on, either way, and tips down and up from straight
 * ahead, in radians (#375). */
export interface HeadReach {
  readonly around: number;
  readonly down: number;
  readonly up: number;
}

/** A look as a body lets its head have it (#375): the world's way, about the vertical and up,
 * and the head's from its neck, turned and tipped. */
export interface HeadLook {
  readonly yaw: number;
  readonly pitch: number;
  readonly turn: number;
  readonly tip: number;
}

/** Real garments for a figure, and how they're drawn in its outfit's colours. */
export interface Wear {
  readonly model: GarmentModels;
  readonly material: Material;
}

/**
 * A climber in 3D: one sculpted mesh (`ClimberBody`) bent by its skeleton (`ClimberRig`), posed
 * each frame from a `Stance`: the hips, the ankles and the wrists, the knees and the elbows worked
 * out from those as a body's are. Beyond the stance a body breathes, faster as it walks; shifts
 * its weight from foot to foot standing still; its pack lags each bob of the hips and settles; a
 * head turns to look at someone near; a hand turns to what it grips. Near, the figure is the fine
 * mesh, in a real jacket and trousers if it has them (`GarmentModels`), bent by the same bones;
 * far off, a coarse one. The same figure is the player's own body: seen from its own
 * eyes, its head and neck are drawn only into the shadow.
 */
export class ClimberFigure {
  static readonly PLAYER: Outfit = ClimberBody.PLAYER;
  static readonly SHERPA: Outfit = ClimberBody.SHERPA;
  static readonly OTHER: Outfit = ClimberBody.OTHER;
  /** How small a hand of the figure's own is drawn while another is drawn in its place. */
  private static readonly HIDDEN = 1e-3;
  /** How long a breath takes standing and walking at altitude, in seconds. */
  private static readonly BREATH = { still: 3.4, walking: 1.7 };
  /** The pack's spring on the back: how stiff, how damped, and how far it sags at the most. */
  private static readonly PACK = { stiff: 150, damped: 12, most: 0.025 };
  /** How far a standing body shifts its weight, in metres, and how slowly, in seconds. */
  private static readonly SHIFT = { far: 0.014, seconds: 6.5 };
  /** How far round a head turns to look at someone, at the most, in radians. */
  private static readonly GLANCE = 1.5;
  /** Where a rung goes through a closed hand, in metres in the hand's frame: out from its middle
   * to the palm's side, as far as the glove's palm and the rung's half-thickness, and down from
   * the wrist to the fingers' first joints (`ClimberBody`'s glove). */
  static readonly FIST = { palm: 0.038, down: 0.104 };

  readonly root = new Group();
  /** How many triangles the figure draws, near. */
  readonly triangles: number;
  private readonly rig = new ClimberRig();
  private readonly bones: readonly Bone[];
  private readonly near: SkinnedMesh;
  private readonly far: SkinnedMesh | null;
  /** The real jacket and trousers, worn near. */
  private readonly worn: SkinnedMesh | null;
  /** The axe on the pack, which goes from it when it's in the hand (#344). */
  private readonly packAxe: SkinnedMesh | null;
  private readonly scratch = new Vector3();
  private readonly turned = new Quaternion();
  private readonly undone = new Quaternion();
  /** Which of its own hands are hidden, the left and the right: for a glove on a tool or a
   * device, and for the player's own glove (`OwnHands`). */
  private readonly hidden: [boolean, boolean] = [false, false];
  private readonly swapped: [boolean, boolean] = [false, false];
  private breathing = 0;
  private clock = 0;
  private packAt = Number.NaN;
  private packSpeed = 0;

  /** `own`: the player's own body, seen from its own eyes. `face`: a real head and face to
   * wear, the helmet and the glasses fitted to it; without one, the head is sculpted. `gear`:
   * real gear to wear, the helmet, goggles, crampons and axe; without it, the sculpt's. `wear`:
   * a real jacket and trousers to wear near, and how they're drawn; without them, the sculpt's
   * suit. */
  constructor(
    outfit: Outfit,
    material: Material,
    own = false,
    face: Face | null = null,
    gear: GearModels | null = null,
    wear: Wear | null = null,
  ) {
    const rest = ClimberRig.rest();
    this.bones = rest.places.map((place, index) => {
      const bone = new Bone();
      bone.position.copy(place);
      bone.quaternion.copy(rest.turns[index] ?? bone.quaternion);
      this.root.add(bone);
      return bone;
    });
    this.root.updateMatrixWorld(true);
    const skeleton = new Skeleton([...this.bones]);
    const body = new ClimberBody(outfit, face?.model.fit ?? null, gear, wear !== null);
    const made = body.build("near", own);
    this.triangles =
      made.triangles +
      (face === null ? 0 : (face.model.geometry.index?.count ?? 0) / 3) +
      (wear === null ? 0 : wear.model.triangles);
    if (face !== null) {
      this.skinned(face.model.geometry, face.material, skeleton, SunShadows.CLIMBERS);
    }
    this.worn =
      wear === null
        ? null
        : this.skinned(wear.model.geometry, wear.material, skeleton, SunShadows.CLIMBERS);
    this.near = this.skinned(made.body, material, skeleton, SunShadows.CLIMBERS);
    this.packAxe =
      made.axe === null ? null : this.skinned(made.axe, material, skeleton, SunShadows.CLIMBERS);
    if (made.head !== null) {
      this.skinned(made.head, material, skeleton, SunShadows.SHADOW_ONLY);
    }
    this.far = own
      ? null
      : this.skinned(body.build("far").body, material, skeleton, SunShadows.CLIMBERS);
    this.detail(true);
  }

  /** Whether the axe is on the pack, or out of it, in the hand (#344). */
  set axeOnPack(on: boolean) {
    if (this.packAxe !== null) {
      this.packAxe.visible = on;
    }
  }

  /** Draws the fine figure, near, or the coarse one, far. */
  detail(near: boolean): void {
    if (this.far !== null) {
      this.near.visible = near;
      this.far.visible = !near;
      if (this.worn !== null) {
        this.worn.visible = near;
      }
    }
  }

  /** Where the eyes are in the world, for a head turned `yaw` from the body and tipped `pitch`:
   * they swing forward over the chest as the head looks down. Call after `pose`. */
  eyes(yaw: number, pitch: number, into: Vector3): Vector3 {
    return this.root.localToWorld(this.rig.eyes(yaw, pitch, into));
  }

  /** Where a hand grips, in the world: 0 the left, 1 the right. Call after `pose`. */
  hand(side: 0 | 1, into: Vector3): Vector3 {
    const { BONES } = ClimberRig;
    return this.root.localToWorld(
      this.rig.from(side === 0 ? BONES.handL : BONES.handR, 0, -0.085, 0, into),
    );
  }

  /** Where a rung a hand holds goes through it, in the figure's own frame: against the glove's
   * palm, under the fingers' first joints, which close over it. 0 the left, 1 the right. Call
   * after `pose`. */
  fist(side: 0 | 1, into: Vector3): Vector3 {
    const { BONES } = ClimberRig;
    const { palm, down } = ClimberFigure.FIST;
    return side === 0
      ? this.rig.from(BONES.handL, palm, -down, 0, into)
      : this.rig.from(BONES.handR, -palm, -down, 0, into);
  }

  /** A point given in a bone's own frame, in the world (`ClimberRig.BONES`): where a falling
   * body starts from (#375). Call after `pose`. */
  onBone(bone: number, x: number, y: number, z: number, into: Vector3): Vector3 {
    return this.root.localToWorld(this.rig.from(bone, x, y, z, into));
  }

  /**
   * A look the world's way, `yaw` about the vertical and `pitch` up, as the head of this body,
   * however it lies now, can have it (#375): turned from its neck no further round, down or up
   * than `reach`. A look past that comes back to the nearest the neck lets, along its turn, and
   * its tip, so a body that tumbles carries a look round with it. Call after `pose`.
   */
  headLook(yaw: number, pitch: number, reach: HeadReach): HeadLook {
    const neck = this.neckTurn();
    const way = ClimberFigure.ahead(yaw, pitch, this.scratch).applyQuaternion(
      this.undone.copy(neck).invert(),
    );
    const turn = Math.atan2(-way.x, -way.z);
    const tip = Math.asin(Math.min(Math.max(way.y, -1), 1));
    const keptTurn = Math.min(Math.max(turn, -reach.around), reach.around);
    const keptTip = Math.min(Math.max(tip, reach.down), reach.up);
    if (keptTurn === turn && keptTip === tip) {
      return { yaw, pitch, turn, tip };
    }
    const kept = ClimberFigure.ahead(keptTurn, keptTip, this.scratch).applyQuaternion(neck);
    const keptYaw = Math.atan2(-kept.x, -kept.z);
    return {
      // The short way round from the look's turn, so it keeps its count of whole turns.
      yaw: yaw + Math.atan2(Math.sin(keptYaw - yaw), Math.cos(keptYaw - yaw)),
      pitch: Math.asin(Math.min(Math.max(kept.y, -1), 1)),
      turn: keptTurn,
      tip: keptTip,
    };
  }

  /** Where the eyes are in the world for a head turned from its neck as `look` has it, however
   * the body lies (#375). Call after `pose`. */
  eyesOnNeck(look: HeadLook, into: Vector3): Vector3 {
    return this.root.localToWorld(this.rig.eyesOnNeck(look.turn, look.tip, into));
  }

  /** The neck's turn in the world, as the figure is posed. */
  private neckTurn(): Quaternion {
    return this.root
      .getWorldQuaternion(this.turned)
      .multiply(this.rig.turns[ClimberRig.BONES.neck] ?? this.undone.identity());
  }

  /** The way ahead of a head turned `yaw` about its vertical and tipped `pitch` up, as a camera
   * turned so looks (`YXZ`). */
  private static ahead(yaw: number, pitch: number, into: Vector3): Vector3 {
    return into.set(
      -Math.sin(yaw) * Math.cos(pitch),
      Math.sin(pitch),
      -Math.cos(yaw) * Math.cos(pitch),
    );
  }

  /** Where the harness's belay loop is in the world: the cowstails start there. */
  belayLoop(into: Vector3): Vector3 {
    return this.root.localToWorld(this.rig.from(ClimberRig.BONES.pelvis, 0, -0.085, -0.17, into));
  }

  /** Where a gear loop of the harness is in the world, at the side of the hips: 0 the left, 1 the
   * right. A device not in use hangs from it (#329). */
  gearLoop(side: 0 | 1, into: Vector3): Vector3 {
    return this.root.localToWorld(
      this.rig.from(ClimberRig.BONES.pelvis, (side * 2 - 1) * 0.165, -0.095, -0.05, into),
    );
  }

  /** Where a forearm is, in the figure's own frame: its elbow and its wrist, 0 the left, 1 the
   * right. Call after `pose`. */
  forearm(side: 0 | 1, elbow: Vector3, wrist: Vector3): void {
    const { BONES } = ClimberRig;
    elbow.copy(this.rig.places[side === 0 ? BONES.forearmL : BONES.forearmR] ?? elbow);
    wrist.copy(this.rig.places[side === 0 ? BONES.handL : BONES.handR] ?? wrist);
  }

  /** Where a shoulder is, in the figure's own frame: the arm reaches from it. 0 the left, 1 the
   * right. Call after `pose`. */
  shoulder(side: 0 | 1, into: Vector3): Vector3 {
    const { BONES } = ClimberRig;
    return into.copy(this.rig.places[side === 0 ? BONES.upperArmL : BONES.upperArmR] ?? into);
  }

  /** A hand of the figure's own hidden, shrunk into its wrist, while another is drawn in its
   * place, the scanned glove closed round a tool's shaft; or shown again. 0 the left, 1 the
   * right. */
  hideHand(side: 0 | 1, hidden: boolean): void {
    this.hidden[side] = hidden;
    this.shrink(side);
  }

  /** Whether a hand of the figure's own is hidden for a glove on a tool or a device. */
  handHidden(side: 0 | 1): boolean {
    return this.hidden[side];
  }

  /** A hand of the figure's own hidden for the player's own glove drawn in its place
   * (`OwnHands`), or shown again; apart from `hideHand`'s. */
  swapHand(side: 0 | 1, swapped: boolean): void {
    this.swapped[side] = swapped;
    this.shrink(side);
  }

  /** A hand's frame in the figure's own: its wrist, and the way it's turned, the fingers down its
   * `-y` and the palm towards the body's middle along `x` as it hangs (the left's `+x`, the
   * right's `-x`). 0 the left, 1 the right. Call after `pose`. */
  handFrame(side: 0 | 1, into: Matrix4): Matrix4 {
    const bone = side === 0 ? ClimberRig.BONES.handL : ClimberRig.BONES.handR;
    const turn = this.rig.turns[bone];
    const place = this.rig.places[bone];
    if (turn === undefined || place === undefined) {
      return into.identity();
    }
    return into.makeRotationFromQuaternion(turn).setPosition(place);
  }

  /** A hand of the figure's own shrunk into its wrist while another is drawn in its place. */
  private shrink(side: 0 | 1): void {
    const { BONES } = ClimberRig;
    this.bones[side === 0 ? BONES.handL : BONES.handR]?.scale.setScalar(
      this.hidden[side] || this.swapped[side] ? ClimberFigure.HIDDEN : 1,
    );
  }

  /** Stands the figure at a point of the world, facing `heading` about the vertical, lying
   * down by `lying`, from 0 on its feet to 1 flat on its back. */
  place(x: number, y: number, z: number, heading: number, lying = 0): void {
    this.root.position.set(x, y + 0.22 * lying, z);
    this.root.rotation.set(-lying * 1.45, heading, 0, "YXZ");
  }

  /** Stands the figure as a falling body has it (#375): its root at `at`, turned `turn`. */
  placeTurned(at: Vector3, turn: Quaternion): void {
    this.root.position.copy(at);
    this.root.quaternion.copy(turn);
  }

  /** The body in a stance, `seconds` after the last: looking at `lookAt` in the world if it's
   * given and in sight, each hand gripping as hard as `grips` says, 0 to 1; or, with no point to
   * look at, the head turned as `look` says, if it does, as a falling body's flops (#375). Call
   * after `place`. */
  pose(
    stance: Stance,
    seconds = 0,
    lookAt: Vector3 | null = null,
    grips: readonly [number, number] = [0, 0],
    look: Bearing["look"] = null,
  ): void {
    const time = Math.min(Math.max(seconds, 0), 0.1);
    this.clock += time;
    const { pace } = stance;
    const { BREATH, PACK, SHIFT } = ClimberFigure;
    this.breathing =
      (this.breathing + time / (BREATH.still + (BREATH.walking - BREATH.still) * pace)) % 1;
    const breath = Math.sin(2 * Math.PI * this.breathing);
    const still = Math.max(1 - pace / 0.3, 0);
    const hips =
      still > 0
        ? {
            ...stance.hips,
            x:
              stance.hips.x +
              SHIFT.far * still * Math.sin((2 * Math.PI * this.clock) / SHIFT.seconds),
          }
        : stance.hips;
    // The pack follows the hips up and down on a spring: it lags and settles.
    if (!Number.isFinite(this.packAt) || Math.abs(hips.y - this.packAt) > 0.3) {
      this.packAt = hips.y;
      this.packSpeed = 0;
    } else {
      this.packSpeed += (PACK.stiff * (hips.y - this.packAt) - PACK.damped * this.packSpeed) * time;
      this.packAt += this.packSpeed * time;
    }
    const sag = Math.min(Math.max(hips.y - this.packAt, -PACK.most), PACK.most);
    this.rig.pose(
      { ...stance, hips },
      { breath, look: lookAt === null ? look : this.look(lookAt), sag, grips },
    );
    for (const [index, bone] of this.bones.entries()) {
      const place = this.rig.places[index];
      const turn = this.rig.turns[index];
      if (place !== undefined && turn !== undefined) {
        bone.position.copy(place);
        bone.quaternion.copy(turn);
      }
    }
  }

  /** Where the head turns to look at a point of the world, about the vertical and up, or
   * nowhere if it's behind. */
  private look(at: Vector3 | null): { readonly yaw: number; readonly pitch: number } | null {
    if (at === null) {
      return null;
    }
    const local = this.root.worldToLocal(this.scratch.copy(at));
    const head = this.rig.places[ClimberRig.BONES.head];
    const dx = local.x - (head?.x ?? 0);
    const dy = local.y - (head?.y ?? 1.6) - 0.1;
    const dz = local.z - (head?.z ?? 0);
    const yaw = Math.atan2(-dx, -dz);
    return Math.abs(yaw) > ClimberFigure.GLANCE
      ? null
      : { yaw, pitch: Math.atan2(dy, Math.hypot(dx, dz)) };
  }

  private skinned(
    geometry: BufferGeometry,
    material: Material,
    skeleton: Skeleton,
    layer: number,
  ): SkinnedMesh {
    const mesh = new SkinnedMesh(geometry, material);
    mesh.layers.set(layer);
    // Bent by its bones, its bounds aren't its rest pose's; a figure or two is cheap to draw.
    mesh.frustumCulled = false;
    mesh.bind(skeleton, new Matrix4());
    this.root.add(mesh);
    return mesh;
  }
}
