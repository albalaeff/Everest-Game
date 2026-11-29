import { Vector3 } from "three";

import type { MessengerDrawing } from "../page/devices/messenger-drawing";
import { DeviceModel } from "./device-model";
import type { DeviceMaterials, Grip } from "./device-model";
import { Solid } from "./solid";

/**
 * The satellite messenger in 3D (#326), its 2D drawing's to the millimetre (`MessengerDrawing`):
 * the red case 52 mm wide and 89 high, 26.1 mm deep (gear.messenger-layout), its antenna's
 * housing raised at its top left and its power button on its top at the right; the black face
 * with the square screen in its frame; up and down on its left side, OK and back on its right,
 * and the SOS under its red cap low on the right, each going into the case as it's pressed; the
 * charging port's cap at its foot's left, and the clip's mount on its back.
 */
export class MessengerModel extends DeviceModel {
  private static readonly DEPTH = 26.1;
  private static readonly CASE = { x: 4, y: 13, width: 52, height: 89 };
  private static readonly ANTENNA = { x: 6, y: 3, width: 24, height: 14 };
  private static readonly FACE = { x: 8, y: 18, width: 44, height: 80 };
  private static readonly FRAME = { x: 15, y: 25, width: 30, height: 30 };
  private static readonly SIDE_KEYS: readonly (readonly [name: string, side: -1 | 1, y: number])[] =
    [
      ["up", -1, 30],
      ["down", -1, 43],
      ["ok", 1, 30],
      ["back", 1, 43],
    ];
  private static readonly KEY = { height: 10, out: 1.6 };
  private static readonly SOS = { x: 55, y: 68, width: 3.4, height: 15 };
  private static readonly COLOURS = {
    case: 0xe2462a,
    face: 0x1c1e23,
    frame: 0x0c0d0f,
    key: 0x34383f,
    mark: 0xc9ced5,
    cap: 0xff5a48,
    port: 0x7a1a0a,
    mount: 0x1b1d21,
  };

  /** Held under its screen, the fingers round its left side below up and down, the thumb on its
   * right side, where OK, back and the SOS are. */
  override readonly grip: Grip = {
    width: 0.052,
    height: 0.089,
    depth: 0.0261,
    round: 0.008,
    knuckle: new Vector3(0.004, -0.004, 0),
    knuckles: new Vector3(0.2, -1, 0),
    elbow: new Vector3(0.42, -0.62, 0.66),
    thumbRest: new Vector3(0.024, -0.004, 0.0165),
    thumbed: ["ok", "back", "sos"],
  };

  constructor(drawing: MessengerDrawing, materials: DeviceMaterials) {
    const { CASE } = MessengerModel;
    super(
      drawing,
      [CASE.x + CASE.width / 2, CASE.y + CASE.height / 2],
      MessengerModel.DEPTH,
      materials,
    );
    const { DEPTH, ANTENNA, FACE, FRAME, SIDE_KEYS, KEY, SOS, COLOURS } = MessengerModel;
    const front = DEPTH / 2;
    const fixed = new Solid()
      .piece(this.rounded(CASE, DEPTH, 8), COLOURS.case, { at: this.middleOf(CASE, 0).toArray() })
      // The antenna's housing, a hump on the top at the left, a little thinner than the case.
      .piece(this.rounded(ANTENNA, DEPTH - 6, 6), COLOURS.case, {
        at: this.middleOf(ANTENNA, -1).toArray(),
      })
      // The power button on the top at the right.
      .piece(this.rounded({ x: 0, y: 0, width: 8, height: 4 }, 6, 1.2), COLOURS.key, {
        at: this.at(45, CASE.y - 0.8, 0).toArray(),
      })
      // The black face, raised a little, and the screen's frame on it.
      .piece(this.rounded(FACE, 1.4, 5.5), COLOURS.face, {
        at: this.middleOf(FACE, front).toArray(),
      })
      .piece(this.rounded(FRAME, 0.8, 2.4), COLOURS.frame, {
        at: this.middleOf(FRAME, front + 0.6).toArray(),
      })
      // The charging port's cap at the foot's left, and the clip's mount on the back.
      .box(COLOURS.port, {
        at: this.at(CASE.x + 0.4, CASE.y + CASE.height - 10, 0).toArray(),
        size: [0.0012, 0.01, 0.008],
      })
      .piece(this.rounded({ x: 0, y: 0, width: 26, height: 30 }, 2.4, 3), COLOURS.mount, {
        at: this.at(CASE.x + CASE.width / 2, CASE.y + 36, -front - 0.9).toArray(),
      });
    // The keys' marks beside the screen: ▲ ▼ on the left, OK and back on the right.
    for (const [x, y, way] of [
      [12.8, 34.4, 1],
      [12.8, 47.6, -1],
    ] as const) {
      fixed.tube(
        COLOURS.mark,
        {
          at: this.at(x, y, front + 0.8).toArray(),
          size: [0.0034, 0.0002, 0.0034],
          turn: [Math.PI / 2, way === 1 ? Math.PI : 0, 0],
        },
        1,
        3,
      );
    }
    fixed
      .ring(
        COLOURS.mark,
        {
          at: this.at(47.4, 35, front + 0.8).toArray(),
          size: [0.0032, 0.0032, 0.0032],
          turn: [Math.PI / 2, 0, 0],
        },
        0.16,
      )
      .box(COLOURS.mark, {
        at: this.at(47.4, 47.8, front + 0.8).toArray(),
        size: [0.0034, 0.0006, 0.0002],
      });
    this.build(fixed);
    for (const [name, side, y] of SIDE_KEYS) {
      const out =
        side === -1 ? CASE.x - KEY.out / 2 + 0.2 : CASE.x + CASE.width + KEY.out / 2 - 0.2;
      this.cap(
        name,
        new Solid().piece(
          this.rounded({ x: 0, y: 0, width: KEY.out + 1.4, height: KEY.height }, 9, 1.2),
          COLOURS.key,
        ),
        this.at(out, y + KEY.height / 2, 0),
        new Vector3(-side, 0, 0),
      );
    }
    this.cap(
      "sos",
      new Solid().piece(
        this.rounded({ x: 0, y: 0, width: SOS.width, height: SOS.height }, 10, 1.6),
        COLOURS.cap,
      ),
      this.at(SOS.x + SOS.width / 2 - 1.2, SOS.y + SOS.height / 2, -0.5),
      new Vector3(-1, 0, 0),
    );
  }
}
