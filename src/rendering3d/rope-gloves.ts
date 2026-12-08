import { Matrix4, Vector3 } from "three";
import type { Group, Material } from "three";

import type { HandModel } from "./glove-hand";
import { SunShadows } from "./sun-shadows";
import { ToolHands } from "./tool-hand";
import type { ToolGlove } from "./tool-hand";

/** What a gloved hand closes on in the rope work: the jumar's grip or the carabiner's spine. */
export type RopeGrip = "jumar" | "carabiner";

/**
 * The player's hands on their rope work (#365): the scanned hand in its liner glove
 * (`HandModel`), closed round what it holds as round an ice tool's shaft (`ToolHands`), each bone
 * stopping where it touches: the jumar's moulded grip in the right hand, the fingers through its
 * window towards the rope, the index finger under its blue top; the carabiner's spine low in the
 * left, the fingers round it into its loop and the gate free above them. Each worked out once in
 * a shaft's frame (up `y`, the fingers closing round its `+x` side, the grip's middle at the
 * origin), which `SHAFTS` sets in the device's own frame (`RopeHardware`'s).
 */
export class RopeGloves {
  /** Each device's shaft in its own frame: where the middle of the grip is, which way the shaft
   * goes up, and which way the fingers close round it. */
  static readonly SHAFTS: Readonly<Record<RopeGrip, Matrix4>> = {
    // The rubber grip, as it's moulded on the handle's outer bar, tilted a little.
    jumar: RopeGloves.shaft(
      new Vector3(0.0654, -0.0878, 0),
      new Vector3(-0.0899, 0.996, 0),
      new Vector3(-1, 0, 0),
    ),
    // The spine below its middle, the bottom bend and the cowstail's knot in the little fingers.
    carabiner: RopeGloves.shaft(
      new Vector3(-0.0205, -0.052, 0),
      new Vector3(-0.088, 0.996, 0),
      new Vector3(1, 0, 0),
    ),
  };
  /** How thick each is where the hand closes on it, in metres: across in the fingers' way, and
   * the other way; the jumar's grip, and the carabiner's 10 mm spine with the cowstail's knot
   * against it, which the fingers close round together. */
  private static readonly SIZES: Readonly<Record<RopeGrip, readonly [number, number]>> = {
    jumar: [0.023, 0.027],
    carabiner: [0.02, 0.012],
  };

  /** The hands on each, the left and the right, in its shaft's frame. */
  readonly hands: Readonly<Record<RopeGrip, ToolHands>>;

  constructor(model: HandModel, cloth: Material) {
    const made = ([width, depth]: readonly [number, number]): ToolHands =>
      new ToolHands(model, 0, { middle: 0, width, depth }, cloth);
    this.hands = {
      jumar: made(RopeGloves.SIZES.jumar),
      carabiner: made(RopeGloves.SIZES.carabiner),
    };
  }

  /** A hand to draw on a device, 0 the left, 1 the right, hidden until it holds it; its matrix
   * the shaft's frame in the world. */
  hand(grip: RopeGrip, side: 0 | 1): Group {
    const group = this.hands[grip].hand(side);
    group.matrixAutoUpdate = false;
    group.visible = false;
    group.traverse((part) => part.layers.set(SunShadows.CLIMBERS));
    return group;
  }

  /** The glove on a device, 0 the left hand, 1 the right, in its shaft's frame. */
  glove(grip: RopeGrip, side: 0 | 1): ToolGlove {
    return this.hands[grip].gloves[side];
  }

  /** A shaft's frame in a device's: at `at`, going `up`, the fingers closing round towards
   * `fingers`. */
  private static shaft(at: Vector3, up: Vector3, fingers: Vector3): Matrix4 {
    const y = up.clone().normalize();
    const x = fingers.clone().addScaledVector(y, -fingers.dot(y)).normalize();
    const z = new Vector3().crossVectors(x, y);
    return new Matrix4().makeBasis(x, y, z).setPosition(at);
  }
}
