import { Vector3 } from "three";

import type { WatchDrawing } from "../page/devices/watch-drawing";
import { DeviceModel } from "./device-model";
import type { DeviceMaterials } from "./device-model";
import { Solid } from "./solid";

/**
 * The GPS watch in 3D (#326), its 2D drawing's to the millimetre (`WatchDrawing`): a round case 47 mm
 * across and 14.5 mm deep, its screen 33 mm (gear.watch-buttons), under a steel bezel; its five
 * buttons round the case where the drawing has them, LIGHT, UP and DOWN on its left, START and
 * BACK on its right, each going in toward the case's middle as it's pressed; the lugs and the
 * strap's first stretch, 22 mm wide, curving down round the wrist.
 */
export class WatchModel extends DeviceModel {
  /** The case's middle on the drawing, its radius, the bezel's inner edge and the glass's, in
   * millimetres; how deep the case is; where the buttons stand out, and their angles from twelve
   * o'clock, clockwise. */
  private static readonly CENTRE: readonly [number, number] = [32, 46];
  private static readonly RADIUS = { case: 23.5, bezel: 18.7, glass: 17.6 };
  private static readonly DEPTH = 14.5;
  private static readonly BUTTON_OUT = 24.6;
  private static readonly ANGLES: readonly (readonly [name: string, degrees: number])[] = [
    ["light", -58],
    ["up", -90],
    ["down", -122],
    ["start", 58],
    ["back", 122],
  ];
  private static readonly STRAP = 22;
  private static readonly COLOURS = {
    case: 0x262a31,
    bezel: 0xa9b0b8,
    button: 0x8d949c,
    strap: 0x24272d,
    lug: 0x1a1d21,
  };

  constructor(drawing: WatchDrawing, materials: DeviceMaterials) {
    super(drawing, WatchModel.CENTRE, WatchModel.DEPTH, materials);
    const { CENTRE, RADIUS, DEPTH, BUTTON_OUT, ANGLES, STRAP, COLOURS } = WatchModel;
    const [cx, cy] = CENTRE;
    const face = [Math.PI / 2, 0, 0] as const;
    const fixed = new Solid()
      .tube(
        COLOURS.case,
        {
          at: this.at(cx, cy, -0.8).toArray(),
          size: [RADIUS.case * 0.002, (DEPTH - 1.6) * 0.001, RADIUS.case * 0.002],
          turn: [...face],
        },
        0.96,
        40,
      )
      // The steel bezel, a little proud of the case, falling to the glass.
      .tube(
        COLOURS.bezel,
        {
          at: this.at(cx, cy, DEPTH / 2 - 0.6).toArray(),
          size: [RADIUS.case * 0.002, 0.0016, RADIUS.case * 0.002],
          turn: [...face],
        },
        RADIUS.bezel / RADIUS.case,
        48,
      );
    // The lugs and the strap's first stretch above and below, curving down round the wrist.
    for (const way of [-1, 1]) {
      for (const side of [-1, 1]) {
        fixed.box(COLOURS.lug, {
          at: this.at(cx + side * 12, cy + way * 22, -1.5).toArray(),
          size: [0.004, 0.009, 0.008],
        });
      }
      for (let piece = 0; piece < 4; piece += 1) {
        const bend = (piece + 0.5) * 0.32;
        const reach = 23 + 7 * Math.sin(bend);
        const drop = -2.5 - 7 * (1 - Math.cos(bend));
        fixed.box(COLOURS.strap, {
          at: this.at(cx, cy + way * reach, drop).toArray(),
          size: [STRAP * 0.001, 0.0075, 0.0028],
          turn: [way * bend, 0, 0],
        });
      }
    }
    this.build(fixed);
    for (const [name, degrees] of ANGLES) {
      const turn = (degrees * Math.PI) / 180;
      const out = new Vector3(Math.sin(turn), Math.cos(turn), 0);
      const at = this.at(cx + Math.sin(turn) * BUTTON_OUT, cy - Math.cos(turn) * BUTTON_OUT, -1);
      this.cap(
        name,
        new Solid().tube(
          COLOURS.button,
          {
            size: [0.0045, 0.0042, 0.0045],
            // Its axis out from the case's middle.
            turn: [0, 0, -turn],
          },
          1,
          14,
        ),
        at,
        out.clone().negate(),
        this.materials.metal,
      );
    }
  }

  protected override get glass(): number {
    return WatchModel.DEPTH / 2 - 0.3;
  }
}
