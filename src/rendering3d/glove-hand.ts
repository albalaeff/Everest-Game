import { CylinderGeometry, Euler, Group, Mesh, Quaternion, Vector3 } from "three";
import type { Material } from "three";

import { ClimberBody } from "./climber-body";
import { DeviceModel } from "./device-model";
import type { Grip } from "./device-model";
import { Solid } from "./solid";

/**
 * The climber's right hand in its liner glove (#326), its mitt off and hanging on its leash,
 * holding a device up to read it: the palm against the device's back, the four fingers round its
 * left side, their tips on the edge of its face, the thumb up its right side; the down suit's
 * sleeve from the wrist. All in the device's own frame (its `Grip`), so it goes where the device
 * goes. The thumb is two bones of its own, bent out of the face, whose tip goes to a cap as it's
 * pressed and comes back to rest beside the screen.
 */
export class GloveHand {
  /** A liner glove's fleece, the cuff's binding, and the sleeve, the red of the player's own
   * jacket (`ClimberBody.PLAYER`), so it matches the arm seen looking down. */
  private static readonly COLOURS = {
    glove: 0x2a2d33,
    cuff: 0x16171b,
    suit: ClimberBody.PLAYER.suit,
  };
  /** How thick each finger is in its glove, the index first, and the thumb's two bones' lengths
   * and thickness, in metres; how fast the thumb goes to where it's going, a second. */
  private static readonly FINGERS = [0.0092, 0.0096, 0.009, 0.0079];
  private static readonly THUMB = { root: 0.04, tip: 0.031, thick: 0.0104 };
  private static readonly THUMB_PACE = 16;
  /** Which way the thumb's middle joint bends: out of the face and to the right. */
  private static readonly BEND = new Vector3(0.35, 0, 1).normalize();

  readonly group = new Group();
  private readonly bones: readonly [Mesh, Mesh];
  /** The thumb's middle joint and its tip, a ball each. */
  private readonly knuckle: Mesh;
  private readonly tipBall: Mesh;
  private readonly tip = new Vector3();
  private readonly joint = new Vector3();

  constructor(
    private readonly grip: Grip,
    cloth: Material,
  ) {
    const { COLOURS, FINGERS, THUMB } = GloveHand;
    const { width, depth, fingers, thumbRoot } = grip;
    const left = -width / 2;
    const back = -depth / 2;
    const front = depth / 2;
    const hand = new Solid();
    fingers.forEach((y, finger) => {
      const thick = FINGERS[finger] ?? 0.0085;
      const knuckle = new Vector3(left + 0.03, y + 0.004, back - 0.016);
      const middle = new Vector3(left - 0.002 - thick * 0.3, y, back - 0.002);
      const end = new Vector3(left - 0.004 - thick * 0.3, y - 0.002, front - 0.005);
      const tip = new Vector3(left + 0.0055, y - 0.003, front + 0.0015);
      GloveHand.bone(hand, knuckle, middle, thick * 1.05, thick, COLOURS.glove);
      GloveHand.bone(hand, middle, end, thick, thick * 0.94, COLOURS.glove);
      GloveHand.bone(hand, end, tip, thick * 0.94, thick * 0.84, COLOURS.glove);
    });
    // The palm behind the device, from the fingers' knuckles to its heel under the device's
    // right corner; the ball of the thumb beside the case, where the thumb's root is; the wrist.
    const top = fingers[0] ?? 0;
    const bottom = fingers.at(-1) ?? 0;
    const middle = (top + bottom) / 2;
    const palm = DeviceModel.roundedBox(0.072, top - bottom + 0.036, 0.03, 0.012);
    hand.piece(palm, COLOURS.glove, {
      at: [width / 2 - 0.018, middle - 0.012, back - 0.019],
      turn: [0, 0, -0.35],
    });
    hand.ball(COLOURS.glove, {
      at: [thumbRoot.x - 0.004, thumbRoot.y - 0.012, (thumbRoot.z + back - 0.012) / 2],
      size: [0.016, 0.023, 0.017],
    });
    const wrist = new Vector3(width / 2 + 0.004, bottom - 0.032, back - 0.022);
    // The glove's cuff, then the suit's sleeve, out of the picture towards the elbow.
    const elbow = new Vector3(0.42, -0.62, 0.66).normalize();
    hand.tube(
      COLOURS.cuff,
      {
        at: wrist.clone().addScaledVector(elbow, 0.012).toArray(),
        size: [0.058, 0.03, 0.05],
        turn: GloveHand.along(elbow),
      },
      1,
      14,
    );
    hand.limb(COLOURS.suit, 0.34, 0.036, 0.052, 3, {
      at: wrist.clone().addScaledVector(elbow, 0.024).toArray(),
      turn: GloveHand.along(elbow.clone().negate()),
    });
    this.group.add(new Mesh(hand.build(), cloth));
    // The thumb's two bones, a tube a unit long each, stretched between its joints each frame.
    const geometry = new Solid().tube(COLOURS.glove, { at: [0, 0.5, 0] }, 0.9, 10).build();
    this.bones = [new Mesh(geometry, cloth), new Mesh(geometry, cloth)];
    const ball = new Solid().ball(COLOURS.glove, { size: [0.5, 0.5, 0.5] }, 10).build();
    this.knuckle = new Mesh(ball, cloth);
    this.knuckle.scale.setScalar(THUMB.thick * 1.05);
    this.tipBall = new Mesh(ball, cloth);
    this.tipBall.scale.setScalar(THUMB.thick * 0.92);
    this.group.add(...this.bones, this.knuckle, this.tipBall);
    this.tip.copy(grip.thumbRest);
    this.place();
  }

  /** The thumb this frame, `seconds` after the last: going to `to`, a cap's face it presses,
   * or back to rest beside the screen. */
  update(seconds: number, to: Vector3 | null): void {
    const share = Math.min(seconds * GloveHand.THUMB_PACE, 1);
    this.tip.lerp(to ?? this.grip.thumbRest, share);
    this.place();
  }

  /** Where the thumb's tip is, in the device's frame. */
  get thumbTip(): Vector3 {
    return this.tip;
  }

  /** The thumb's bones from its root to its tip, its middle joint bent out of the face: as far
   * as it reaches, if the tip is farther. */
  private place(): void {
    const { root, tip, thick } = GloveHand.THUMB;
    const from = this.grip.thumbRoot;
    const toward = this.tip.clone().sub(from);
    const reach = Math.min(Math.max(toward.length(), 1e-4), root + tip - 1e-4);
    toward.normalize();
    this.tip.copy(from).addScaledVector(toward, reach);
    const along = (root * root - tip * tip + reach * reach) / (2 * reach);
    const out = Math.sqrt(Math.max(root * root - along * along, 0));
    const bend = GloveHand.BEND.clone().addScaledVector(toward, -GloveHand.BEND.dot(toward));
    if (bend.lengthSq() < 1e-8) {
      bend.set(1, 0, 0);
    }
    bend.normalize();
    this.joint.copy(from).addScaledVector(toward, along).addScaledVector(bend, out);
    GloveHand.stretch(this.bones[0], from, this.joint, thick * 1.1);
    GloveHand.stretch(this.bones[1], this.joint, this.tip, thick);
    this.knuckle.position.copy(this.joint);
    this.tipBall.position.copy(this.tip);
  }

  /** A mesh a unit long up its own axis, stretched from one point to the other. */
  private static stretch(mesh: Mesh, from: Vector3, to: Vector3, thick: number): void {
    const way = to.clone().sub(from);
    const length = way.length();
    mesh.position.copy(from);
    mesh.quaternion.setFromUnitVectors(new Vector3(0, 1, 0), way.normalize());
    mesh.scale.set(thick, length, thick);
  }

  /** A bone of a finger, a tube from one joint to the next, thinning to `to`, and the joint's
   * knuckle at its end. */
  private static bone(
    solid: Solid,
    from: Vector3,
    to: Vector3,
    thick: number,
    end: number,
    colour: number,
  ): void {
    const way = to.clone().sub(from);
    solid
      .piece(new CylinderGeometry(end / 2, thick / 2, way.length(), 9), colour, {
        at: from.clone().lerp(to, 0.5).toArray(),
        turn: GloveHand.along(way),
      })
      .ball(colour, { at: to.toArray(), size: [end / 2, end / 2, end / 2] }, 8);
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
   * pushed back up the arm; the hand in its liner glove, loosely closed.
   */
  static wrist(cloth: Material, depth: number): Mesh {
    const { COLOURS } = GloveHand;
    const arm = -depth / 2 - 0.021;
    const sleeve = new Solid()
      // The wrist and the forearm in the base layer's sleeve, wider and deeper towards the elbow.
      .tube(
        0x5d6774,
        { at: [-0.05, 0, arm], size: [0.054, 0.13, 0.04], turn: [0, 0, Math.PI / 2] },
        1.2,
        16,
      )
      // The suit's cuff, pushed back up the arm, and its sleeve on to the elbow.
      .tube(
        COLOURS.cuff,
        { at: [-0.118, 0, arm - 0.002], size: [0.078, 0.022, 0.066], turn: [0, 0, Math.PI / 2] },
        1,
        16,
      )
      .limb(COLOURS.suit, 0.34, 0.044, 0.056, 3, {
        at: [-0.128, 0, arm - 0.002],
        turn: [0, 0, -Math.PI / 2],
      })
      // The hand in its liner glove, loosely closed: the back of it, a knuckle a finger, the
      // fingers curled under, and the thumb along the top.
      .piece(DeviceModel.roundedBox(0.066, 0.07, 0.026, 0.011), COLOURS.glove, {
        at: [0.05, -0.003, arm + 0.002],
        turn: [0, -0.12, 0],
      })
      .tube(
        COLOURS.glove,
        { at: [0.086, -0.004, arm - 0.008], size: [0.028, 0.07, 0.03] },
        0.94,
        12,
      );
    for (let finger = 0; finger < 4; finger += 1) {
      sleeve.ball(
        COLOURS.glove,
        { at: [0.083, 0.024 - finger * 0.0175, arm + 0.004], size: [0.0105, 0.009, 0.009] },
        8,
      );
    }
    sleeve.ball(COLOURS.glove, {
      at: [0.06, 0.034, arm + 0.002],
      size: [0.028, 0.0105, 0.0105],
      turn: [0, 0, -0.3],
    });
    return new Mesh(sleeve.build(), cloth);
  }
}
