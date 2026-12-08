import {
  CatmullRomCurve3,
  CylinderGeometry,
  ExtrudeGeometry,
  LatheGeometry,
  Matrix4,
  Path,
  Shape,
  TubeGeometry,
  Vector2,
  Vector3,
} from "three";
import type { BufferGeometry } from "three";
import { mergeVertices } from "three/examples/jsm/utils/BufferGeometryUtils.js";

import { Palette } from "../rendering/palette";
import { Solid } from "./solid";
import type { StrandPoint } from "./rope-strand";

/** A point of a piece of hardware, in its own frame, in metres. */
export interface HardPoint {
  readonly x: number;
  readonly y: number;
  readonly z: number;
}

/**
 * The metal of the fixed ropes and of a climber's rope work, built in code to the millimetre (#329),
 * each in its own frame: a handled ascender (the jumar), a screwgate carabiner, a figure-8
 * descender, a snow picket, an ice screw, a sling and the line of a figure-8 knot. Each is a
 * `Solid` for `KitMaterial`'s metal, its cast parts cut from their outlines and bevelled as
 * they're cast; the knot is a line for a `RopeStrand`. None is any maker's: each is as such a
 * thing is made.
 */
export class RopeHardware {
  /** The jumar, the rope running along its +y through its channel at the origin and its grip out
   * to +x: where a fist closes on its grip, and where its cowstail is tied, at the foot of the
   * carabiner through its bottom hole. */
  static readonly JUMAR_GRIP: HardPoint = { x: 0.058, y: -0.098, z: 0 };
  static readonly JUMAR_TIE: HardPoint = { x: 0.03, y: -0.252, z: 0 };
  /** A carabiner hanging from its top bend at the origin, its long way down −y: where what hangs
   * on it sits, its cowstail tied there. */
  static readonly CARABINER_TIE: HardPoint = { x: 0.001, y: -0.071, z: 0 };
  /** A figure-8 hanging from its small ring at the origin, its big one up +y: the middle of the
   * big ring, where the rope runs through it. */
  static readonly EIGHT_BIG: HardPoint = { x: 0, y: 0.075, z: 0 };
  /** What they weigh, in kilograms: a jumar with its carabiner, and a carabiner. */
  static readonly JUMAR_KILOS = 0.27;
  static readonly CARABINER_KILOS = 0.08;
  /** Where the carabiner's gate is hinged, at the foot of its gate side, in its frame: it swings
   * in about its z, the nose into the loop, to open; and how far it opens, in radians. */
  static readonly GATE_HINGE: HardPoint = { x: 0.0135, y: -0.0695, z: 0 };
  static readonly GATE_OPEN = 0.38;
  /** The anodised frame of the jumar, its rubber grip and the grip's top, its steel cam and the
   * red catch on it. */
  private static readonly FRAME = 0xb9c2cf;
  private static readonly RUBBER = 0x202327;
  private static readonly GRIP_TOP = 0x1f4f9c;
  private static readonly STEEL = 0x8d96a3;
  private static readonly CATCH = 0xc8362d;

  /** The climbers' devices, built once for all of them. */
  readonly jumar: BufferGeometry;
  /** The climber's carabiner, its body and its gate apart, so the gate opens as it's clipped. */
  readonly carabiner: BufferGeometry;
  readonly gate: BufferGeometry;
  readonly eight: BufferGeometry;

  constructor() {
    this.jumar = RopeHardware.jumar().build();
    const { body, gate } = RopeHardware.carabinerParts();
    this.carabiner = body.build();
    this.gate = gate.build();
    this.eight = RopeHardware.figureEight().build();
  }

  /**
   * A handled ascender for the right hand: a frame cast in one piece, its head round the hole at
   * its top, its channel curled round the rope, which runs along +y through it at the origin, and
   * below it the handle, out to +x, a window for the fingers inside it; the steel cam on its axle
   * beside the rope, its teeth to it and its red catch on top; the grip moulded round the
   * handle's outer bar, a ridge between each finger; and in the hole at its foot the carabiner its
   * cowstail hangs from.
   */
  static jumar(): Solid {
    const { FRAME, RUBBER, GRIP_TOP, STEEL, CATCH } = RopeHardware;
    const frame = new Shape();
    frame.moveTo(0.0085, 0.074);
    frame.absarc(0.004, 0.081, 0.016, -0.55, Math.PI + 0.75, false);
    frame.lineTo(-0.0085, 0.06);
    frame.lineTo(-0.0085, -0.034);
    frame.quadraticCurveTo(-0.008, -0.052, 0.004, -0.066);
    frame.lineTo(0.018, -0.152);
    frame.absarc(0.03, -0.172, 0.0155, Math.PI * 0.85, Math.PI * 2.1, false);
    frame.quadraticCurveTo(0.07, -0.13, 0.069, -0.06);
    frame.quadraticCurveTo(0.068, -0.03, 0.05, -0.022);
    frame.quadraticCurveTo(0.03, -0.016, 0.022, 0.0);
    frame.lineTo(0.0215, 0.05);
    frame.quadraticCurveTo(0.021, 0.07, 0.0085, 0.074);
    frame.holes.push(
      RopeHardware.round(0.004, 0.083, 0.0066),
      RopeHardware.round(0.03, -0.172, 0.0068),
      RopeHardware.window(),
    );
    const solid = new Solid()
      .piece(RopeHardware.extruded(frame, 0.0042, 0.0011), FRAME)
      // The channel, curled round the rope on the side away from the handle.
      .piece(
        new CylinderGeometry(0.0078, 0.0078, 0.094, 14, 1, true, Math.PI * 0.45, Math.PI * 1.25),
        FRAME,
        { at: [0, 0.013, 0] },
      )
      .piece(
        new CylinderGeometry(0.0062, 0.0062, 0.094, 14, 1, true, Math.PI * 0.45, Math.PI * 1.25),
        FRAME,
        { at: [0, 0.013, 0], turn: [0, 0, 0] },
      );
    // The cam: a toothed wedge on its axle, beside the rope, its catch on top.
    const cam = new Shape();
    cam.moveTo(0.0055, 0.052);
    for (let tooth = 0; tooth < 7; tooth += 1) {
      const y = 0.052 - tooth * 0.0045;
      cam.lineTo(0.0042, y - 0.0015);
      cam.lineTo(0.0058, y - 0.0045);
    }
    cam.lineTo(0.0075, 0.016);
    cam.quadraticCurveTo(0.017, 0.012, 0.0245, 0.026);
    cam.quadraticCurveTo(0.031, 0.044, 0.026, 0.058);
    cam.quadraticCurveTo(0.016, 0.066, 0.0055, 0.052);
    solid
      .piece(RopeHardware.extruded(cam, 0.011, 0.0009), STEEL)
      .tube(STEEL, {
        at: [0.017, 0.04, 0],
        size: [0.0062, 0.017, 0.0062],
        turn: [Math.PI / 2, 0, 0],
      })
      .box(CATCH, { at: [0.028, 0.057, 0], size: [0.017, 0.0065, 0.009], turn: [0, 0, 0.55] })
      .box(CATCH, { at: [0.0335, 0.0625, 0], size: [0.007, 0.0035, 0.012], turn: [0, 0, 0.55] });
    // The grip: moulded rubber round the outer bar, a ridge between each finger, its top blue.
    const profile: Vector2[] = [new Vector2(0, 0)];
    for (let step = 0; step <= 28; step += 1) {
      const share = step / 28;
      const ridge = 1 - 0.13 * Math.pow(Math.abs(Math.cos(Math.PI * 4 * share)), 6);
      const ends = Math.sin(Math.PI * Math.min(share * 6, 1) * 0.5) * Math.min((1 - share) * 9, 1);
      profile.push(new Vector2(0.0118 * ridge * (0.45 + 0.55 * ends), -0.108 * share));
    }
    profile.push(new Vector2(0, -0.108));
    solid
      .piece(new LatheGeometry(profile.reverse(), 10), RUBBER, {
        at: [0.0605, -0.034, 0],
        size: [1, 1, 1.15],
        turn: [0, 0, 0.09],
      })
      .ball(GRIP_TOP, { at: [0.057, -0.031, 0], size: [0.0105, 0.009, 0.0125] }, 8);
    // The carabiner its cowstail hangs from, through the hole at its foot, square to the frame.
    const hanging = RopeHardware.carabiner(true, 0.6, STEEL, 0x9aa3ae);
    solid.merged(
      hanging,
      RopeHardware.placed(new Vector3(0.03, -0.172 - 0.0068, 0), new Vector3(0, 0, 1)),
    );
    return solid;
  }

  /**
   * A screwgate carabiner, pear-shaped, hanging from the inside of its top bend at the origin,
   * its long way down −y, its spine to −x and its gate to +x, the sleeve screwed down over the
   * gate's nose: `fine` in a climber's hand, coarser on an anchor seen from a step or two away;
   * `scale` its size, an ordinary one at 1.
   */
  static carabiner(
    fine = true,
    scale = 1,
    alloy: number = Palette.JUMAR,
    sleeve = 0xc9a43a,
  ): Solid {
    const solid = new Solid().piece(
      new TubeGeometry(
        RopeHardware.carabinerLoop(scale),
        fine ? 32 : 12,
        0.0052 * Math.sqrt(scale),
        fine ? 6 : 4,
        true,
      ),
      alloy,
    );
    return RopeHardware.sleeve(solid, sleeve, scale, fine ? 12 : 5);
  }

  /**
   * The climber's screwgate carabiner of `carabiner`, in two: its body, the spine and its two
   * bends, from the nose round to the hinge (`GATE_HINGE`); and its gate, from the hinge up to the
   * nose, the sleeve on it, which swings in about the hinge to open.
   */
  static carabinerParts(): { readonly body: Solid; readonly gate: Solid } {
    const loop = RopeHardware.carabinerLoop(1);
    // The loop's points are a tenth of the way round it each: the hinge the seventh, the nose
    // the tenth.
    const part = (from: number, to: number, segments: number): BufferGeometry => {
      const points = Array.from({ length: segments + 1 }, (_, index) =>
        loop.getPoint((from + ((to - from) * index) / segments) % 1),
      );
      return new TubeGeometry(
        new CatmullRomCurve3(points, false, "centripetal"),
        segments,
        0.0052,
        6,
        false,
      );
    };
    const end = (solid: Solid, at: number): Solid => {
      const { x, y, z } = loop.getPoint(at % 1);
      return solid.ball(Palette.JUMAR, { at: [x, y, z], size: [0.0052, 0.0052, 0.0052] }, 6);
    };
    const body = end(end(new Solid().piece(part(0.9, 1.6, 22), Palette.JUMAR), 0.9), 0.6);
    const gate = end(new Solid().piece(part(0.6, 0.9, 10), Palette.JUMAR), 0.9);
    return { body, gate: RopeHardware.sleeve(gate, 0xc9a43a, 1, 12) };
  }

  /** The carabiner's loop, `scale` its size: pear-shaped, its top bend round the origin. */
  private static carabinerLoop(scale: number): CatmullRomCurve3 {
    const loop = [
      [0.0, 0.0062],
      [-0.0175, 0.001],
      [-0.0245, -0.016],
      [-0.0215, -0.05],
      [-0.0135, -0.0705],
      [0.001, -0.0772],
      [0.0135, -0.0695],
      [0.0205, -0.042],
      [0.0265, -0.0125],
      [0.0205, 0.003],
    ].map(([x = 0, y = 0]) => new Vector3(x * scale, y * scale, 0));
    return new CatmullRomCurve3(loop, true, "centripetal");
  }

  /** The sleeve on a carabiner's gate, screwed down over its nose, knurled. */
  private static sleeve(solid: Solid, colour: number, scale: number, sides: number): Solid {
    return solid.tube(
      colour,
      {
        at: [0.0235 * scale, -0.024 * scale, 0],
        size: [0.0148 * scale, 0.022 * scale, 0.0148 * scale],
        turn: [0, 0, -0.16],
      },
      1,
      sides,
    );
  }

  /** A figure-8 descender, cast flat in its own xy plane, bevelled: its big ring up +y, the rope
   * runs through it, and its small ring, clipped to the harness, at the origin. */
  static figureEight(): Solid {
    const eight = new Shape();
    eight.absarc(0, RopeHardware.EIGHT_BIG.y, 0.037, -Math.PI * 0.32, Math.PI * 1.32, false);
    eight.absarc(0, 0.004, 0.0215, Math.PI * 0.72, Math.PI * 2.28, false);
    eight.holes.push(
      RopeHardware.round(0, RopeHardware.EIGHT_BIG.y, 0.0215),
      RopeHardware.round(0, 0.004, 0.0105),
    );
    return new Solid().piece(RopeHardware.extruded(eight, 0.0085, 0.0018), 0xd7dce3);
  }

  /** A snow picket: an aluminium angle 60 cm long, its top at the origin and down −y, the hole
   * near its top that its sling goes through. */
  static picket(): Solid {
    return new Solid()
      .box(Palette.PICKET, { at: [0.0, -0.3, 0.0], size: [0.042, 0.6, 0.004] })
      .box(Palette.PICKET, { at: [-0.019, -0.3, 0.019], size: [0.004, 0.6, 0.042] })
      .box(0x6f7783, { at: [0.0, -0.035, -0.004], size: [0.014, 0.014, 0.006] });
  }

  /** An ice screw: its tube 18 cm long down −y into the ice, its red hanger and its crank at the
   * origin, where it comes out of the ice. */
  static iceScrew(): Solid {
    return new Solid()
      .tube(Palette.SCREW, { at: [0, -0.09, 0], size: [0.017, 0.18, 0.017] }, 0.9, 9)
      .box(Palette.SCREW_HANGER, { at: [0.018, 0.004, 0], size: [0.045, 0.006, 0.026] })
      .ring(Palette.SCREW_HANGER, { at: [0.03, 0.004, 0], size: [0.018, 1, 0.018] }, 0.006, 10)
      .box(Palette.SCREW, { at: [-0.014, 0.012, 0], size: [0.006, 0.02, 0.006] });
  }

  /** A sling from `from` to `to`, a loop of tape round both, as a flat tube, to be coloured. */
  static sling(from: Vector3, to: Vector3): BufferGeometry {
    const along = to.clone().sub(from);
    const across = new Vector3(-along.z, 0, along.x);
    if (across.lengthSq() < 1e-10) {
      across.set(1, 0, 0);
    }
    across.normalize().multiplyScalar(0.008);
    const points = [
      from.clone().add(across),
      to.clone().add(across),
      to.clone().sub(across),
      from.clone().sub(across),
    ];
    return new TubeGeometry(new CatmullRomCurve3(points, true, "centripetal"), 10, 0.0045, 4, true);
  }

  /** The line of a figure-8 knot on a bight, `size` metres across, centred on the origin, its
   * loop up +y: the figure-eight knot's own curve, the doubled rope round it, closed. */
  static eightKnot(size: number, points = 72): StrandPoint[] {
    const scale = size / 6;
    return Array.from({ length: points + 1 }, (_, index) => {
      const turn = (index / points) * 2 * Math.PI;
      const round = 2 + Math.cos(2 * turn);
      return {
        x: round * Math.cos(3 * turn) * scale,
        y: round * Math.sin(3 * turn) * scale * 1.35,
        z: Math.sin(4 * turn) * scale,
      };
    });
  }

  /** Where a piece of hardware made upright in its own frame goes, for `Solid.merged`: at `at`,
   * its +y along `up`, and its +x as near `toward` as that lets it. */
  static placed(at: Vector3, toward: Vector3, up = new Vector3(0, -1, 0)): Matrix4 {
    return RopeHardware.frame(at, up, toward, new Matrix4());
  }

  /** A frame at `at` with its +y along `up` and its +x as near `toward` as that lets it, into
   * `into`. */
  static frame(at: Vector3, up: Vector3, toward: Vector3, into: Matrix4): Matrix4 {
    const y = new Vector3().copy(up).normalize();
    const x = new Vector3().copy(toward).addScaledVector(y, -toward.dot(y));
    if (x.lengthSq() < 1e-8) {
      x.set(1, 0, 0).addScaledVector(y, -y.x);
      if (x.lengthSq() < 1e-8) {
        x.set(0, 0, 1);
      }
    }
    x.normalize();
    const z = new Vector3().crossVectors(x, y);
    return into.makeBasis(x, y, z).setPosition(at);
  }

  /** An outline cast `depth` thick, centred on its plane, its edges bevelled `bevel` round. */
  private static extruded(shape: Shape, depth: number, bevel: number): BufferGeometry {
    const geometry = new ExtrudeGeometry(shape, {
      depth: depth - 2 * bevel,
      bevelEnabled: true,
      bevelThickness: bevel,
      bevelSize: bevel,
      bevelOffset: -bevel,
      bevelSegments: 1,
      curveSegments: 10,
    });
    geometry.translate(0, 0, -(depth / 2 - bevel));
    geometry.deleteAttribute("uv");
    return mergeVertices(geometry);
  }

  /** A round hole in an outline. */
  private static round(x: number, y: number, radius: number): Path {
    const hole = new Path();
    hole.absarc(x, y, radius, 0, Math.PI * 2, true);
    return hole;
  }

  /** The window in the jumar's handle the fingers go through. */
  private static window(): Path {
    const window = new Path();
    window.moveTo(0.022, -0.04);
    window.quadraticCurveTo(0.03, -0.031, 0.045, -0.034);
    window.quadraticCurveTo(0.055, -0.04, 0.0555, -0.07);
    window.lineTo(0.054, -0.128);
    window.quadraticCurveTo(0.05, -0.146, 0.038, -0.142);
    window.lineTo(0.017, -0.068);
    window.quadraticCurveTo(0.014, -0.05, 0.022, -0.04);
    return window;
  }
}
