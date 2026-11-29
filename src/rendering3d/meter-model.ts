import { ExtrudeGeometry, Matrix4, Mesh, Path, Shape, Vector3 } from "three";
import type { BufferGeometry } from "three";
import { mergeVertices } from "three/examples/jsm/utils/BufferGeometryUtils.js";

import type { MeterDrawing } from "../page/devices/meter-drawing";
import { DeviceModel } from "./device-model";
import type { DeviceMaterials, Grip } from "./device-model";
import { Solid } from "./solid";

/**
 * The pocket weather meter in 3D (#326), its 2D drawing's to the millimetre (`MeterDrawing`): the
 * gold case 42 mm wide and 122 long, round at its top round the hole the impeller turns in,
 * 18 mm deep; the impeller's eight white vanes on their hub, turned by the wind (`spin`); the
 * thermometer's bead in its window at the case's left; the black frame round the screen; the
 * three buttons under it, ◄ ◐ ►, each going into the case as it's pressed; the lanyard's hole.
 * The Kestrel 2500's depth has no source that could be read (its maker's page is gone, its data
 * sheet's PDF has no text): it's the picture's own 18 mm, a pocket meter's.
 */
export class MeterModel extends DeviceModel {
  private static readonly DEPTH = 18;
  private static readonly CASE = { x: 3, y: 3, width: 42, height: 122 };
  private static readonly IMPELLER = { x: 24, y: 24, hole: 15, rim: 1.4, vanes: 12.5 };
  private static readonly FRAME = { x: 5, y: 46, width: 38, height: 28 };
  private static readonly BUTTONS: readonly (readonly [name: string, x: number])[] = [
    ["left", 8],
    ["power", 19],
    ["right", 30],
  ];
  private static readonly BUTTON = { y: 80, width: 10, height: 9 };
  private static readonly COLOURS = {
    case: 0xdcab2e,
    rim: 0xc8971f,
    hole: 0x0b0c0e,
    frame: 0x121417,
    key: 0x2b2e34,
    mark: 0xdfe3e8,
    vane: 0xe9edf1,
    hub: 0x2c3037,
    window: 0x14161a,
    bead: 0x3b2a14,
  };

  /** Held by its foot, the fingers round it under the buttons, the thumb over them. */
  override readonly grip: Grip = {
    width: 0.042,
    height: 0.122,
    depth: 0.018,
    round: 0.006,
    knuckle: new Vector3(-0.01, -0.034, 0),
    knuckles: new Vector3(0.25, -1, 0),
    elbow: new Vector3(0.42, -0.62, 0.66),
    thumbRest: new Vector3(0.0185, -0.035, 0.0145),
    thumbed: ["left", "power", "right"],
  };

  /** The impeller's vanes, turned about the hole's axis as the wind blows. */
  private readonly vanes: Mesh;

  constructor(drawing: MeterDrawing, materials: DeviceMaterials) {
    const { CASE } = MeterModel;
    super(
      drawing,
      [CASE.x + CASE.width / 2, CASE.y + CASE.height / 2],
      MeterModel.DEPTH,
      materials,
    );
    const { DEPTH, IMPELLER, FRAME, BUTTONS, BUTTON, COLOURS } = MeterModel;
    const front = DEPTH / 2;
    const face = [Math.PI / 2, 0, 0] as const;
    const hub = this.at(IMPELLER.x, IMPELLER.y, 0);
    const fixed = new Solid()
      .piece(this.caseShape(), COLOURS.case)
      // The rim round the hole on both faces: the hole itself goes through the case.
      .ring(
        COLOURS.rim,
        {
          at: this.at(IMPELLER.x, IMPELLER.y, front).toArray(),
          size: Array(3).fill((IMPELLER.hole + IMPELLER.rim / 2) * 0.002) as [
            number,
            number,
            number,
          ],
          turn: [...face],
        },
        0.06,
      )
      .ring(
        COLOURS.rim,
        {
          at: this.at(IMPELLER.x, IMPELLER.y, -front).toArray(),
          size: Array(3).fill((IMPELLER.hole + IMPELLER.rim / 2) * 0.002) as [
            number,
            number,
            number,
          ],
          turn: [...face],
        },
        0.06,
      )
      // The bar across the hole the impeller's axle rides in.
      .box(COLOURS.rim, {
        at: this.at(IMPELLER.x, IMPELLER.y, front - 1).toArray(),
        size: [IMPELLER.hole * 0.002, 0.0012, 0.0012],
      })
      // The thermometer's window at the left, open to the air, and its bead.
      .box(COLOURS.window, {
        at: this.at(5.6, 42, 0).toArray(),
        size: [0.0058, 0.007, (DEPTH - 6) * 0.001],
      })
      .ball(COLOURS.bead, { at: this.at(6.4, 42, 2).toArray(), size: [0.0009, 0.0009, 0.0009] })
      // The screen's black frame, a little proud of the case.
      .piece(this.rounded(FRAME, 1.2, 2.6), COLOURS.frame, {
        at: this.middleOf(FRAME, front + 0.2).toArray(),
      })
      // The lanyard's hole at the foot.
      .tube(
        COLOURS.hole,
        {
          at: this.at(24, CASE.y + CASE.height - 8, 0).toArray(),
          size: [0.0052, (DEPTH + 0.6) * 0.001, 0.0052],
          turn: [...face],
        },
        1,
        16,
      );
    this.build(fixed);
    // The vanes: eight blades pitched round a hub, inside the hole, on an axle across the case.
    const blades = new Solid().tube(
      COLOURS.hub,
      { size: [0.0052, (DEPTH - 3) * 0.001, 0.0052], turn: [...face] },
      1,
      14,
    );
    for (let blade = 0; blade < 8; blade += 1) {
      const turn = (blade * Math.PI) / 4;
      const out = (IMPELLER.vanes / 2 + 1.3) * 0.001;
      // Pitched about its own length to the wind along the axle, then turned to its place.
      const vane = new Solid().box(COLOURS.vane, {
        size: [0.0042, (IMPELLER.vanes - 2.6) * 0.001, 0.0006],
        turn: [0, 0.55, 0],
      });
      blades.merged(
        vane,
        new Matrix4()
          .makeRotationZ(-turn)
          .setPosition(Math.sin(turn) * out, Math.cos(turn) * out, 0),
      );
    }
    this.vanes = new Mesh(blades.build(), materials.plastic);
    this.vanes.position.copy(hub);
    this.group.add(this.vanes);
    for (const [name, x] of BUTTONS) {
      const box = { x, y: BUTTON.y, width: BUTTON.width, height: BUTTON.height };
      const parts = new Solid().piece(this.rounded({ ...box, x: 0, y: 0 }, 2.4, 2.6), COLOURS.key);
      if (name === "power") {
        parts.ring(
          COLOURS.mark,
          { at: [0, 0, 0.0012], size: [0.0042, 0.0042, 0.0042], turn: [Math.PI / 2, 0, 0] },
          0.14,
        );
      } else {
        // A triangle, pointing the way the button steps.
        parts.tube(
          COLOURS.mark,
          {
            at: [0, 0, 0.0012],
            size: [0.0042, 0.0002, 0.0042],
            turn: [Math.PI / 2, name === "left" ? -Math.PI / 2 : Math.PI / 2, 0],
          },
          1,
          3,
        );
      }
      this.cap(name, parts, this.middleOf(box, front + 1.2), new Vector3(0, 0, -1));
    }
  }

  /** The impeller turned to `radians` about its axle, as the wind turns it. */
  spin(radians: number): void {
    this.vanes.rotation.z = radians;
  }

  /** The case: round at its top, its foot's corners rounded, the hole through it, its edges
   * eased; in the model's metres, its middle plane at z = 0. */
  private caseShape(): BufferGeometry {
    const { CASE, IMPELLER, DEPTH } = MeterModel;
    const { MM } = DeviceModel;
    const point = (x: number, y: number): readonly [number, number] => {
      const at = this.at(x, y, 0);
      return [at.x, at.y];
    };
    const half = CASE.width / 2;
    const foot = CASE.y + CASE.height;
    const shape = new Shape();
    shape.moveTo(...point(CASE.x, CASE.y + half));
    shape.lineTo(...point(CASE.x, foot - 7));
    shape.quadraticCurveTo(...point(CASE.x, foot), ...point(CASE.x + 7, foot));
    shape.lineTo(...point(CASE.x + CASE.width - 7, foot));
    shape.quadraticCurveTo(
      ...point(CASE.x + CASE.width, foot),
      ...point(CASE.x + CASE.width, foot - 7),
    );
    shape.lineTo(...point(CASE.x + CASE.width, CASE.y + half));
    const [cx, cy] = point(CASE.x + half, CASE.y + half);
    shape.absarc(cx, cy, half * MM, 0, Math.PI, false);
    const hole = new Path();
    const [hx, hy] = point(IMPELLER.x, IMPELLER.y);
    hole.absarc(hx, hy, (IMPELLER.hole + IMPELLER.rim - 0.2) * MM, 0, Math.PI * 2, true);
    shape.holes.push(hole);
    const bevel = 1.6;
    const geometry = new ExtrudeGeometry(shape, {
      depth: (DEPTH - 2 * bevel) * MM,
      bevelEnabled: true,
      bevelThickness: bevel * MM,
      bevelSize: bevel * MM,
      // The bevel eases the outline's edge in, so the case keeps the drawing's size.
      bevelOffset: -bevel * MM,
      bevelSegments: 3,
      curveSegments: 24,
    });
    geometry.translate(0, 0, -(DEPTH / 2 - bevel) * MM);
    geometry.deleteAttribute("uv");
    return mergeVertices(geometry);
  }
}
