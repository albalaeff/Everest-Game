import { Box3, Matrix4, MeshBasicMaterial, PerspectiveCamera, Vector3, Vector4 } from "three";
import { describe, expect, it } from "vitest";

import type { DeviceDrawing } from "../page/devices/device-drawing";
import { MessengerDrawing } from "../page/devices/messenger-drawing";
import { MeterDrawing } from "../page/devices/meter-drawing";
import { RadioDrawing } from "../page/devices/radio-drawing";
import { WatchDrawing } from "../page/devices/watch-drawing";
import type { DeviceKind, HandView } from "../simulation";
import { DeviceModel } from "./device-model";
import { GloveHand } from "./glove-hand";
import { HandGrip } from "./hand-grip";
import { HeldDevices } from "./held-devices";
import { MessengerModel } from "./messenger-model";
import { MeterModel } from "./meter-model";
import { RadioModel } from "./radio-model";
import { handModel } from "./testing/hand-model";
import { WatchModel } from "./watch-model";

const material = new MeshBasicMaterial();
const materials = { plastic: material, metal: material, glass: material };
/** The glove hand's model, its textures aside. */
const HAND = { ...handModel(), material };

/** Each device's model, its drawing, and its case's width and height in the drawing's
 * millimetres, and its depth (gear.radio-handheld, gear.watch-buttons, gear.wind-meter-layout,
 * gear.messenger-layout). */
const DEVICES: readonly {
  readonly kind: DeviceKind;
  readonly model: () => DeviceModel;
  readonly drawing: DeviceDrawing;
  readonly size: readonly [number, number, number];
}[] = [
  {
    kind: "radio",
    model: () => new RadioModel(new RadioDrawing(), materials),
    drawing: new RadioDrawing(),
    size: [55, 130, 36],
  },
  {
    kind: "gps",
    model: () => new WatchModel(new WatchDrawing(), materials),
    drawing: new WatchDrawing(),
    size: [47, 47, 14.5],
  },
  {
    kind: "wind",
    model: () => new MeterModel(new MeterDrawing(), materials),
    drawing: new MeterDrawing(),
    size: [42, 122, 18],
  },
  {
    kind: "tracker",
    model: () => new MessengerModel(new MessengerDrawing(), materials),
    drawing: new MessengerDrawing(),
    size: [52, 89, 26.1],
  },
];

/** The eyes looking up the valley and a little down, as a climber reading a device does. */
const EYES = new Vector3(2, 5.4, -30);
const YAW = 0.3;
const PITCH = -0.15;

function camera(): PerspectiveCamera {
  const eyes = new PerspectiveCamera(68, 16 / 9, 0.08, 100);
  eyes.position.copy(EYES);
  eyes.rotation.order = "YXZ";
  eyes.rotation.set(PITCH, YAW, 0);
  eyes.updateMatrixWorld();
  return eyes;
}

function hand(device: DeviceKind | null, seconds: number, spoke: number | null = null): HandView {
  return { device, was: null, seconds, spoke };
}

/** Where a point of the model's own frame is on a screen 1600 by 900, in its pixels. */
function seen(model: DeviceModel, point: Vector3, eyes: PerspectiveCamera): readonly number[] {
  const at = point.clone().applyMatrix4(model.group.matrixWorld).project(eyes);
  return [((at.x + 1) / 2) * 1600, ((1 - at.y) / 2) * 900];
}

describe("the devices' models in 3D (#326)", () => {
  it.each(DEVICES)(
    "are the $kind's drawing to the millimetre, and as deep as the real one",
    ({ model, size }) => {
      const built = model();
      const [width, height, depth] = size;
      expect(built.depth).toBe(depth);
      const box = new Box3().setFromObject(built.group);
      const across = (box.max.x - box.min.x) * 1000;
      const deep = (box.max.z - box.min.z) * 1000;
      // Its buttons and its strap or antenna stand out of the case; nothing else does.
      expect(across).toBeGreaterThanOrEqual(width - 0.5);
      expect(across).toBeLessThan(width + 10);
      expect(deep).toBeGreaterThanOrEqual(depth - 0.5);
      expect(deep).toBeLessThan(depth + 16);
      expect((box.max.y - box.min.y) * 1000).toBeGreaterThanOrEqual(height - 0.5);
    },
  );

  it.each(DEVICES)(
    "has a cap for each of the $kind's buttons, which goes in as it's held",
    ({ model, drawing }) => {
      const built = model();
      const buttons = drawing.controls.filter(({ kind }) => kind === "button");
      for (const { name, push } of buttons) {
        expect(built.capNames).toContain(name);
        const rest = built.capAt(name, new Vector3()) ?? new Vector3();
        const mesh = built.group.children.find((child) => child.position.equals(rest));
        expect(mesh).toBeDefined();
        built.held([name]);
        const moved = mesh?.position.distanceTo(rest) ?? 0;
        expect(moved * 1000).toBeCloseTo(Math.hypot(...push), 6);
        // In, towards the case: a finger presses it from outside.
        const touch = built.touch(name, new Vector3()) ?? new Vector3();
        expect(touch.distanceTo(new Vector3())).toBeGreaterThan(
          rest.distanceTo(new Vector3()) - 1e-9,
        );
        built.held([]);
        expect(mesh?.position.distanceTo(rest)).toBeCloseTo(0, 9);
      }
    },
  );

  it.each(DEVICES)(
    "lays the $kind's screen over its glass: the plane is the drawing's view, in front of the case",
    ({ model, drawing }) => {
      const built = model();
      const { corner, across, down, width, height } = built.plane;
      expect(width).toBe(drawing.view.width);
      expect(height).toBe(drawing.view.height);
      expect(across.length() * 1000).toBeCloseTo(1, 9);
      expect(down.length() * 1000).toBeCloseTo(1, 9);
      expect(across.dot(down)).toBeCloseTo(0, 12);
      // The plane's face is the case's front, a little out from the glass.
      expect(corner.z * 1000).toBeGreaterThan(built.depth / 2 - 1);
      expect(corner.z * 1000).toBeLessThan(built.depth / 2 + 1);
    },
  );

  it("puts the thumb on each of its buttons as it's pressed, and back to rest beside the screen", () => {
    for (const { model } of DEVICES) {
      const built = model();
      const grip = built.grip;
      if (grip === null) {
        continue;
      }
      const glove = new GloveHand(HAND, grip, material);
      const rest = glove.thumbTip.clone();
      expect(HandGrip.distance(grip, rest)).toBeGreaterThan(0);
      expect(rest.distanceTo(grip.thumbRest)).toBeLessThan(0.008);
      for (const name of grip.thumbed) {
        const touch = built.touch(name, new Vector3(), DeviceModel.CAP_FACE);
        expect(touch, name).not.toBeNull();
        for (let frame = 0; frame < 40; frame += 1) {
          glove.update(0.016, touch, name);
        }
        // Its pad on the cap's face.
        expect(glove.thumbTip.distanceTo(touch ?? new Vector3()), name).toBeLessThan(0.005);
      }
      for (let frame = 0; frame < 40; frame += 1) {
        glove.update(0.016, null);
      }
      expect(glove.thumbTip.distanceTo(rest)).toBeLessThan(0.002);
    }
  });
});

describe("a device held in the climber's hand in 3D (#326)", () => {
  it("costs the frame little: each device, with its hand, is some tens of thousands of triangles", () => {
    const counts = new HeldDevices(materials, material, HAND).triangles;
    expect([...counts.keys()].sort()).toEqual(["gps", "radio", "tracker", "wind"]);
    for (const count of counts.values()) {
      expect(count).toBeGreaterThan(1000);
      expect(count).toBeLessThan(30_000);
    }
  });

  it("is nowhere while the hand is empty, and has no face on the screen", () => {
    const held = new HeldDevices(materials, material, HAND);
    held.update(0.016, hand(null, 3), EYES, YAW, PITCH, [], 0);
    expect(held.group.children.every((child) => !child.visible)).toBe(true);
    expect(held.onScreen("radio", camera(), 1600, 900)).toBeNull();
  });

  it.each(DEVICES)(
    "takes the $kind out to in front of the eyes, its face to them, and lays its face over it once it's all the way out",
    ({ kind, drawing }) => {
      const held = new HeldDevices(materials, material, HAND);
      const eyes = camera();
      held.update(0.016, hand(kind, HeldDevices.PACE.out / 2), EYES, YAW, PITCH, [], 0);
      expect(held.onScreen(kind, eyes, 1600, 900)).toBeNull();
      held.update(0.016, hand(kind, HeldDevices.PACE.out + 0.5), EYES, YAW, PITCH, [], 0);
      const shown = held.group.children.filter((child) => child.visible);
      expect(shown).toHaveLength(1);
      const [group] = shown;
      group?.updateMatrixWorld(true);
      const at = group?.getWorldPosition(new Vector3()) ?? new Vector3();
      // Within a forearm's reach, in front of the eyes, a little below where they look.
      const away = at.distanceTo(EYES);
      expect(away).toBeGreaterThan(0.2);
      expect(away).toBeLessThan(0.36);
      const ahead = new Vector3();
      eyes.getWorldDirection(ahead);
      expect(at.clone().sub(EYES).normalize().dot(ahead)).toBeGreaterThan(0.9);
      // Its face turned to the eyes.
      const facing = new Vector3(0, 0, 1).applyQuaternion(group?.quaternion ?? eyes.quaternion);
      expect(facing.dot(EYES.clone().sub(at).normalize())).toBeGreaterThan(0.9);
      // The face's matrix takes the drawing's view where the model's glass is on the screen.
      const matrix = held.onScreen(kind, eyes, 1600, 900);
      expect(matrix).not.toBeNull();
      const model = DEVICES.find((each) => each.kind === kind)?.model();
      expect(model).toBeDefined();
      if (matrix === null || model === undefined) {
        return;
      }
      model.group.position.copy(group?.position ?? at);
      model.group.quaternion.copy(group?.quaternion ?? eyes.quaternion);
      model.group.updateMatrixWorld(true);
      const { view, screen } = drawing;
      const { corner, across, down } = model.plane;
      for (const [u, v] of [
        [screen.x - view.x, screen.y - view.y],
        [screen.x + screen.width - view.x, screen.y + screen.height - view.y],
      ] as const) {
        const pixel = new Vector4(u, v, 0, 1).applyMatrix4(new Matrix4().fromArray(matrix));
        const point = corner.clone().addScaledVector(across, u).addScaledVector(down, v);
        const [x = 0, y = 0] = seen(model, point, eyes);
        expect(pixel.x / pixel.w).toBeCloseTo(x, 3);
        expect(pixel.y / pixel.w).toBeCloseTo(y, 3);
        expect(x).toBeGreaterThan(0);
        expect(x).toBeLessThan(1600);
        expect(y).toBeGreaterThan(0);
        expect(y).toBeLessThan(900);
      }
    },
  );

  it("brings the radio down to the mouth while it's talked into, its face no longer laid over it", () => {
    const held = new HeldDevices(materials, material, HAND);
    const eyes = camera();
    const out = HeldDevices.PACE.out + 0.5;
    held.update(0.016, hand("radio", out), EYES, YAW, PITCH, [], 0);
    const read = held.group.children.find((child) => child.visible)?.position.clone();
    for (let frame = 0; frame < 60; frame += 1) {
      held.update(0.016, hand("radio", out, 0.2), EYES, YAW, PITCH, [], 0);
    }
    const talked = held.group.children.find((child) => child.visible)?.position.clone();
    expect(read).toBeDefined();
    expect(talked).toBeDefined();
    // Lower, and nearer the face.
    expect(talked?.y ?? 0).toBeLessThan((read?.y ?? 0) - 0.05);
    expect(talked?.distanceTo(EYES) ?? 1).toBeLessThan(read?.distanceTo(EYES) ?? 0);
    expect(held.onScreen("radio", eyes, 1600, 900)).toBeNull();
  });

  it("holds it higher sat in a tent, clear of the tent's panel", () => {
    const low = new HeldDevices(materials, material, HAND);
    const high = new HeldDevices(materials, material, HAND);
    const out = HeldDevices.PACE.out + 0.5;
    low.update(0.016, hand("wind", out), EYES, YAW, 0, [], 0);
    high.update(0.016, hand("wind", out), EYES, YAW, 0, [], 0, 0.05);
    const [lowAt, highAt] = [low, high].map(
      (held) => held.group.children.find((child) => child.visible)?.position.y ?? 0,
    );
    expect((highAt ?? 0) - (lowAt ?? 0)).toBeCloseTo(0.05, 6);
  });
});
