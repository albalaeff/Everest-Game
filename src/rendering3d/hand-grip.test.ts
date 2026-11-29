import { MeshBasicMaterial, Vector3 } from "three";
import { describe, expect, it } from "vitest";

import { MessengerDrawing } from "../page/devices/messenger-drawing";
import { MeterDrawing } from "../page/devices/meter-drawing";
import { RadioDrawing } from "../page/devices/radio-drawing";
import { HandGrip } from "./hand-grip";
import type { Grip } from "./hand-grip";
import { FINGERS, HandRig } from "./hand-rig";
import { MessengerModel } from "./messenger-model";
import { MeterModel } from "./meter-model";
import { RadioModel } from "./radio-model";
import { handModel } from "./testing/hand-model";

const { geometry, bones } = handModel();
const material = new MeshBasicMaterial();
const materials = { plastic: material, metal: material, glass: material };

/** The devices held in the right hand, and how each is held. */
const GRIPS: readonly { readonly kind: string; readonly grip: Grip }[] = [
  { kind: "radio", grip: new RadioModel(new RadioDrawing(), materials).grip },
  { kind: "wind", grip: new MeterModel(new MeterDrawing(), materials).grip },
  { kind: "tracker", grip: new MessengerModel(new MessengerDrawing(), materials).grip },
];

describe("the hand's skeleton (#342)", () => {
  it("rests as the scan does: its skin where the file has it", () => {
    const rig = new HandRig(geometry, bones);
    const position = geometry.getAttribute("position");
    const at = new Vector3();
    for (let vertex = 0; vertex < rig.count; vertex += 97) {
      rig.point(vertex, at);
      expect(at.distanceTo(new Vector3().fromBufferAttribute(position, vertex))).toBeLessThan(1e-6);
    }
  });

  it("knows its palm: the fingers up it, the thumb to one side, its face the way they curl", () => {
    const rig = new HandRig(geometry, bones);
    expect(rig.along.y).toBeGreaterThan(0.9);
    expect(rig.palmar.z).toBeGreaterThan(0.9);
    expect(rig.across.x).toBeGreaterThan(0.9);
  });

  it("bends a finger towards the palm, within a hand's range", () => {
    const rig = new HandRig(geometry, bones);
    const reach = rig.posed("index4").distanceTo(rig.posed("index1"));
    rig.bend("index2", 3);
    rig.bend("index3", 3);
    rig.update();
    expect(rig.bent("index2")).toBeCloseTo(rig.range("index2")[1], 5);
    // Its tip comes back towards its knuckle, and towards the palm's face.
    expect(rig.posed("index4").distanceTo(rig.posed("index1"))).toBeLessThan(reach - 0.02);
    expect(rig.posed("index4").sub(rig.posed("index1")).dot(rig.palmar)).toBeGreaterThan(0.015);
  });

  it("lays its skin over its bones: a bent finger's skin goes with it", () => {
    const rig = new HandRig(geometry, bones);
    const tip = rig.link("index3");
    const at = new Vector3();
    const before = rig.point(tip[0] ?? 0, new Vector3());
    rig.bend("index2", 1);
    rig.update();
    expect(rig.point(tip[0] ?? 0, at).distanceTo(before)).toBeGreaterThan(0.01);
  });
});

describe.each(GRIPS)("a hand holding the $kind (#342)", ({ grip }) => {
  const rig = new HandRig(geometry, bones);
  const hold = new HandGrip(rig, grip);
  const all = Int32Array.from({ length: rig.count }, (_, vertex) => vertex);

  it("goes nowhere into its case but where the thumb's root meets it", () => {
    const thumb = new Set(rig.pointsOf(["thumb1"]));
    const rest = all.filter((vertex) => !thumb.has(vertex));
    expect(hold.nearest(rest)).toBeGreaterThan(-0.0012);
    expect(hold.nearest(all)).toBeGreaterThan(-0.006);
  });

  it("has its palm on the case's back, and closes its fingers on it", () => {
    expect(hold.nearest(rig.link("hand"))).toBeLessThan(0.002);
    let touching = 0;
    for (const finger of FINGERS) {
      const near = Math.min(
        ...[1, 2, 3].map((joint) => hold.nearest(rig.link(`${finger}${joint}`))),
      );
      if (near < 0.003) {
        touching += 1;
      }
      // Each finger closed on it, or curled under it.
      expect(rig.bent(`${finger}2`) + rig.restBend(`${finger}2`), finger).toBeGreaterThan(0.2);
    }
    // Two at least: a device held by its foot has the last fingers curled under it.
    expect(touching).toBeGreaterThanOrEqual(2);
  });

  it("puts the thumb's pad where it rests, out of the case", () => {
    const pad = hold.thumbPad();
    expect(pad.distanceTo(grip.thumbRest)).toBeLessThan(0.008);
    expect(hold.nearest(rig.link("thumb3"))).toBeGreaterThan(-0.002);
  });
});
