import { Euler, Group, MathUtils, Matrix4, Mesh, Quaternion, Vector3 } from "three";
import type { BufferGeometry, Camera, Material } from "three";

import { MessengerDrawing } from "../page/devices/messenger-drawing";
import { MeterDrawing } from "../page/devices/meter-drawing";
import { RadioDrawing } from "../page/devices/radio-drawing";
import { WatchDrawing } from "../page/devices/watch-drawing";
import { DeviceHold } from "../rendering/device-hold";
import type { HoldPace } from "../rendering/device-hold";
import type { DeviceKind, HandView } from "../simulation";
import { DeviceModel } from "./device-model";
import type { DeviceMaterials } from "./device-model";
import { GloveHand } from "./glove-hand";
import type { HandModel } from "./glove-hand";
import { MessengerModel } from "./messenger-model";
import { MeterModel } from "./meter-model";
import { RadioModel } from "./radio-model";
import { WatchModel } from "./watch-model";

/** Where a device is, from the eyes, in metres: `x` to the right, `y` up and `z` back, so ahead
 * is −z; and how it's turned there. */
interface Place {
  readonly at: Vector3;
  readonly turn: Quaternion;
}

/** Where a device is carried, in the frame of the head turned about the vertical but not tipped
 * (the chest doesn't tip with the eyes), and where it's held to be read, in the eyes' own frame;
 * the radio, also where it's held to talk into. */
interface Carried {
  readonly carried: Place;
  readonly held: Place;
  readonly talked?: Place;
}

/**
 * The device in the player's hand in the 3D picture (#326), as the `Devices` rule has it: taken
 * out from where it's carried, the radio from the chest harness, the weather meter from the
 * chest pocket, the messenger from the pack's left shoulder strap, the watch on the left wrist,
 * and held up in front of the eyes to be read, the radio brought to the mouth to be talked into;
 * put back the same way. Each device is its model (`DeviceModel`) to the millimetre, held in the
 * liner-gloved right hand (`GloveHand`), whose thumb goes to a button as it's pressed, or worn on
 * the raised left forearm. It keeps nothing of the game's: what's in the hand is the rule's,
 * how far it's out is `DeviceHold`'s at a pace of its own, slower than the 2D picture's, for a
 * mitt comes off first; the page says which caps its face holds down.
 */
export class HeldDevices {
  /** How long a device takes to come out and to go back, a mitt off and on included. */
  static readonly PACE: HoldPace = { out: 1.15, away: 0.9, talk: DeviceHold.TALK };
  /** How far out a device has to be for its face to be laid over it; how fast it goes to the
   * mouth and back, a second; how far it rises on its way, in metres. */
  private static readonly READY = 0.999;
  /** How far the face may have gone towards the mouth and still be laid over it: further, it's
   * talked into, not read. */
  private static readonly READ_WHILE_TALKING = 0.05;
  private static readonly TALK_PACE = 6;
  private static readonly ARC = 0.07;

  private static readonly PLACES: Readonly<Record<DeviceKind, Carried>> = {
    radio: {
      carried: HeldDevices.place([0, -0.36, -0.17], [0, Math.PI, 0]),
      held: HeldDevices.facing([0.048, -0.05, -0.31], [-0.14, 0, -0.05]),
      talked: HeldDevices.facing([0.035, -0.135, -0.16], [-0.25, 0.1, -0.1]),
    },
    gps: {
      carried: HeldDevices.place([-0.25, -0.64, -0.05], [0, -Math.PI / 2, -Math.PI / 2]),
      held: HeldDevices.facing([-0.02, -0.07, -0.25], [-0.2, 0.05, 0.3]),
    },
    wind: {
      carried: HeldDevices.place([0.09, -0.36, -0.1], [0, Math.PI, 0]),
      held: HeldDevices.facing([0.042, -0.045, -0.285], [-0.12, 0, -0.06]),
    },
    tracker: {
      carried: HeldDevices.place([-0.13, -0.25, -0.12], [0.2, Math.PI, 0]),
      held: HeldDevices.facing([0.04, -0.042, -0.255], [-0.12, 0, -0.06]),
    },
  };

  readonly group = new Group();
  private readonly models: ReadonlyMap<DeviceKind, DeviceModel>;
  private readonly hands = new Map<DeviceKind, GloveHand>();
  /** The weather meter, whose impeller turns. */
  private readonly meter: MeterModel;
  private shown: DeviceKind | null = null;
  private out = 0;
  private talking = 0;
  private spun = 0;
  private readonly scratch = {
    carried: new Vector3(),
    held: new Vector3(),
    turn: new Quaternion(),
    heldTurn: new Quaternion(),
    yaw: new Quaternion(),
    eyes: new Quaternion(),
    touch: new Vector3(),
  };

  /** `hand` is the glove hand's model (`Models.HAND`): without it, a device is held by no
   * hand. */
  constructor(materials: DeviceMaterials, cloth: Material, hand: HandModel | null) {
    const meter = new MeterModel(new MeterDrawing(), materials);
    this.meter = meter;
    const watch = new WatchModel(new WatchDrawing(), materials);
    watch.group.add(GloveHand.wrist(cloth, watch.depth / 1000, hand));
    this.models = new Map<DeviceKind, DeviceModel>([
      ["radio", new RadioModel(new RadioDrawing(), materials)],
      ["gps", watch],
      ["wind", meter],
      ["tracker", new MessengerModel(new MessengerDrawing(), materials)],
    ]);
    for (const [kind, model] of this.models) {
      if (model.grip !== null && hand !== null) {
        const held = new GloveHand(hand, model.grip, cloth);
        for (const name of model.grip.thumbed) {
          const face = model.touch(name, new Vector3(), DeviceModel.CAP_FACE);
          if (face !== null) {
            held.prepare(name, face);
          }
        }
        model.group.add(held.group);
        this.hands.set(kind, held);
      }
      model.group.visible = false;
      this.group.add(model.group);
    }
  }

  /** The device as the picture shows it this frame, `seconds` after the last: the player's
   * `hand` as the rule has it, the eyes at `eyes` looking `yaw` about the vertical and `pitch`
   * up from the level; the caps its face holds down, and how many turns a second the meter's
   * impeller makes; and how far up to hold it, in metres, above the panel along the bottom that
   * a tent's inside has. */
  update(
    seconds: number,
    hand: HandView | null,
    eyes: Vector3,
    yaw: number,
    pitch: number,
    pressed: readonly string[],
    turns: number,
    raised = 0,
  ): void {
    const shown = hand === null ? null : new DeviceHold(hand, HeldDevices.PACE).shown;
    for (const [kind, model] of this.models) {
      model.group.visible = shown !== null && shown.kind === kind && shown.out > 0;
    }
    this.shown = shown?.kind ?? null;
    this.out = shown?.out ?? 0;
    const talking = shown?.talking === true ? 1 : 0;
    this.talking += (talking - this.talking) * Math.min(seconds * HeldDevices.TALK_PACE, 1);
    if (shown === null || shown.out <= 0) {
      return;
    }
    const model = this.models.get(shown.kind);
    if (model === undefined) {
      return;
    }
    this.pose(model, shown.kind, eyes, yaw, pitch, MathUtils.smootherstep(shown.out, 0, 1), raised);
    const ready = shown.out >= HeldDevices.READY;
    model.held(ready ? pressed : []);
    if (shown.kind === "wind") {
      this.spun = (this.spun + turns * seconds * Math.PI * 2) % (Math.PI * 2);
      this.meter.spin(this.spun);
    }
    const grip = model.grip;
    const thumb = this.hands.get(shown.kind);
    if (grip !== null && thumb !== undefined) {
      const name = ready ? pressed.find((each) => grip.thumbed.includes(each)) : undefined;
      thumb.update(
        seconds,
        name === undefined ? null : model.touch(name, this.scratch.touch, DeviceModel.CAP_FACE),
        name ?? "",
      );
    }
  }

  /** How many triangles each device is drawn with, its hand or its forearm with it: one is
   * drawn at a time. */
  get triangles(): ReadonlyMap<DeviceKind, number> {
    const counts = new Map<DeviceKind, number>();
    for (const [kind, model] of this.models) {
      let count = 0;
      model.group.traverse((part) => {
        if (part instanceof Mesh) {
          const geometry = part.geometry as BufferGeometry;
          count += (geometry.index?.count ?? geometry.getAttribute("position").count) / 3;
        }
      });
      counts.set(kind, count);
    }
    return counts;
  }

  /** Where the face of the device in hand is on the screen: the matrix from its drawing's view,
   * millimetres across from its left and down from its top, to the page's pixels, `width` by
   * `height`, in the order CSS's `matrix3d` takes; none until `device` is in the hand and all
   * the way out. */
  onScreen(device: DeviceKind, camera: Camera, width: number, height: number): number[] | null {
    if (
      this.shown !== device ||
      this.out < HeldDevices.READY ||
      this.talking > HeldDevices.READ_WHILE_TALKING
    ) {
      return null;
    }
    const model = this.models.get(device);
    if (model === undefined) {
      return null;
    }
    model.group.updateMatrixWorld(true);
    const { corner, across, down } = model.plane;
    const out = new Vector3().crossVectors(down, across).normalize().multiplyScalar(0.001);
    const fromPlane = new Matrix4().set(
      across.x,
      down.x,
      out.x,
      corner.x,
      across.y,
      down.y,
      out.y,
      corner.y,
      across.z,
      down.z,
      out.z,
      corner.z,
      0,
      0,
      0,
      1,
    );
    const toPixels = new Matrix4().set(
      width / 2,
      0,
      0,
      width / 2,
      0,
      -height / 2,
      0,
      height / 2,
      0,
      0,
      1,
      0,
      0,
      0,
      0,
      1,
    );
    return toPixels
      .multiply(camera.projectionMatrix)
      .multiply(camera.matrixWorldInverse)
      .multiply(model.group.matrixWorld)
      .multiply(fromPlane).elements;
  }

  /** Where the device in hand is, in the world: on its way between where it's carried and where
   * it's held, `share` of the way, rising a little as it comes; at the mouth as it's talked
   * into. */
  private pose(
    model: DeviceModel,
    kind: DeviceKind,
    eyes: Vector3,
    yaw: number,
    pitch: number,
    share: number,
    raised: number,
  ): void {
    const places = HeldDevices.PLACES[kind];
    const { scratch } = this;
    scratch.yaw.setFromAxisAngle(new Vector3(0, 1, 0), yaw);
    scratch.eyes.setFromEuler(new Euler(pitch, yaw, 0, "YXZ"));
    const carried = scratch.carried.copy(places.carried.at).applyQuaternion(scratch.yaw).add(eyes);
    const heldAt = scratch.held.copy(places.held.at);
    heldAt.y += raised;
    const heldTurn = scratch.heldTurn.copy(places.held.turn);
    if (places.talked !== undefined && this.talking > 0) {
      heldAt.lerp(places.talked.at, this.talking);
      heldTurn.slerp(places.talked.turn, this.talking);
    }
    heldAt.applyQuaternion(scratch.eyes).add(eyes);
    heldTurn.premultiply(scratch.eyes);
    model.group.position
      .copy(carried)
      .lerp(heldAt, share)
      .addScaledVector(
        new Vector3(0, 1, 0).applyQuaternion(scratch.eyes),
        HeldDevices.ARC * Math.sin(Math.PI * share),
      );
    model.group.quaternion
      .copy(scratch.turn.copy(places.carried.turn).premultiply(scratch.yaw))
      .slerp(heldTurn, share);
  }

  /** A place turned by `turn`, in radians about x, y and z. */
  private static place(
    at: readonly [number, number, number],
    turn: readonly [number, number, number],
  ): Place {
    return { at: new Vector3(...at), turn: new Quaternion().setFromEuler(new Euler(...turn)) };
  }

  /** A place in the eyes' frame, the device's face turned to the eyes, its top up, then tipped
   * by `tilt`, in radians about its own x, y and z: its top away a little, as one holds a thing
   * to read it. */
  private static facing(
    at: readonly [number, number, number],
    tilt: readonly [number, number, number],
  ): Place {
    const point = new Vector3(...at);
    const look = new Matrix4().lookAt(new Vector3(), point, new Vector3(0, 1, 0));
    const turn = new Quaternion()
      .setFromRotationMatrix(look)
      .multiply(new Quaternion().setFromEuler(new Euler(...tilt)));
    return { at: point, turn };
  }
}
