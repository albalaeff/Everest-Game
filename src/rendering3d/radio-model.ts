import { Vector3 } from "three";

import type { RadioDrawing } from "../page/devices/radio-drawing";
import { DeviceModel } from "./device-model";
import type { DeviceMaterials, Grip } from "./device-model";
import { Solid } from "./solid";

/**
 * The handheld radio in 3D (#326), its 2D drawing's to the millimetre (`RadioDrawing`), 36 mm deep
 * (gear.radio-handheld): a black case with a raised face, the speaker's grille, the screen in its
 * frame, the four-way pad and its keys, the keypad; on its top the volume knob at the front, the
 * tall channel knob, the light and the orange emergency button, and the stubby antenna; the
 * push-to-talk down its left side, which goes in as a phrase is said; a clip on its back.
 */
export class RadioModel extends DeviceModel {
  /** How deep the case is (gear.radio-handheld). */
  private static readonly DEPTH = 36;
  private static readonly CASE = { x: 10, y: 72, width: 55, height: 130 };
  private static readonly FACE = { x: 13, y: 76, width: 49, height: 122 };
  private static readonly GRILLE = { x: 16, y: 79, width: 43, height: 33 };
  private static readonly FRAME = { x: 16, y: 115, width: 43, height: 25 };
  private static readonly PAD = { x: 37.5, y: 151, across: 14 };
  private static readonly KEYPAD = { x: 16, y: 163, width: 43, height: 33 };
  private static readonly ANTENNA = { x: 56, top: 7, foot: 72 };
  private static readonly COLOURS = {
    case: 0x22262c,
    face: 0x15181c,
    rubber: 0x2c3036,
    key: 0x393d44,
    grille: 0x0b0c0e,
    slot: 0x2f333a,
    frame: 0x050607,
    orange: 0xe8801c,
    light: 0x9aa0a8,
  };

  /** Held below its screen, the index finger round its left side on the push-to-talk, the
   * thumb across the speaker's grille above the screen, where a relaxed thumb lies: it has no
   * button the thumb presses. */
  override readonly grip: Grip = {
    width: 0.055,
    height: 0.13,
    depth: 0.036,
    round: 0.005,
    knuckle: new Vector3(0.002, 0.024, 0),
    knuckles: new Vector3(0.12, -1, 0),
    elbow: new Vector3(0.42, -0.62, 0.66),
    thumbRest: new Vector3(0.012, 0.045, 0.021),
    thumbed: [],
  };

  constructor(drawing: RadioDrawing, materials: DeviceMaterials) {
    const { CASE } = RadioModel;
    super(
      drawing,
      [CASE.x + CASE.width / 2, CASE.y + CASE.height / 2],
      RadioModel.DEPTH,
      materials,
    );
    const { DEPTH, FACE, GRILLE, FRAME, PAD, KEYPAD, ANTENNA, COLOURS } = RadioModel;
    const front = DEPTH / 2;
    const fixed = new Solid()
      .piece(this.rounded(CASE, DEPTH, 5), COLOURS.case, {
        at: this.middleOf(CASE, 0).toArray(),
      })
      .piece(this.rounded(FACE, 1.2, 3), COLOURS.face, {
        at: this.middleOf(FACE, front).toArray(),
      })
      // The grille: a dark panel and its slots.
      .box(COLOURS.grille, {
        at: this.middleOf(GRILLE, front + 0.5).toArray(),
        size: [GRILLE.width * 0.001, GRILLE.height * 0.001, 0.0006],
      });
    for (let slot = 0; slot < 9; slot += 1) {
      const y = GRILLE.y + 3 + slot * 3.4;
      fixed.box(COLOURS.slot, {
        at: this.at(GRILLE.x + GRILLE.width / 2, y, front + 0.85).toArray(),
        size: [(GRILLE.width - 6) * 0.001, 0.0012, 0.0002],
      });
    }
    // The screen's frame, the four-way pad between it and the keypad, and the two soft keys.
    fixed
      .box(COLOURS.frame, {
        at: this.middleOf(FRAME, front + 0.6).toArray(),
        size: [FRAME.width * 0.001, FRAME.height * 0.001, 0.0008],
      })
      .tube(
        COLOURS.key,
        {
          at: this.at(PAD.x, PAD.y, front + 1.4).toArray(),
          size: [PAD.across * 0.001, 0.0018, PAD.across * 0.001],
          turn: [Math.PI / 2, 0, 0],
        },
        0.92,
        20,
      )
      .tube(
        COLOURS.case,
        {
          at: this.at(PAD.x, PAD.y, front + 2.1).toArray(),
          size: [0.0055, 0.0008, 0.0055],
          turn: [Math.PI / 2, 0, 0],
        },
        1,
        16,
      );
    for (const side of [-1, 1]) {
      fixed.piece(this.rounded({ x: 0, y: 0, width: 9, height: 5 }, 1.6, 0.8), COLOURS.key, {
        at: this.at(PAD.x + side * 15.5, PAD.y - 4, front + 1.1).toArray(),
      });
    }
    // The keypad: three keys across and four down.
    const keyWidth = (KEYPAD.width - 4) / 3;
    const keyHeight = (KEYPAD.height - 6) / 4;
    for (let row = 0; row < 4; row += 1) {
      for (let column = 0; column < 3; column += 1) {
        fixed.piece(
          this.rounded({ x: 0, y: 0, width: keyWidth - 1.6, height: keyHeight - 1.6 }, 1.8, 1),
          COLOURS.key,
          {
            at: this.at(
              KEYPAD.x + 2 + keyWidth * (column + 0.5),
              KEYPAD.y + 3 + keyHeight * (row + 0.5),
              front + 1.2,
            ).toArray(),
          },
        );
      }
    }
    // On its top: the volume knob at the front, the channel knob, the light, the emergency button.
    const top = CASE.y;
    fixed
      .tube(
        COLOURS.rubber,
        { at: this.at(19, top - 4, 9).toArray(), size: [0.012, 0.008, 0.012] },
        1,
        18,
      )
      .tube(
        COLOURS.rubber,
        { at: this.at(31.5, top - 6.5, -2).toArray(), size: [0.01, 0.013, 0.01] },
        0.94,
        18,
      )
      .ball(COLOURS.light, { at: this.at(38.6, top - 1, 4).toArray(), size: [0.003, 0.002, 0.003] })
      .box(COLOURS.orange, {
        at: this.at(45, top - 2.5, 2).toArray(),
        size: [0.007, 0.005, 0.009],
      })
      // The antenna: its collar, then the rubber whip, thinning to its top.
      .tube(
        COLOURS.rubber,
        { at: this.at(ANTENNA.x, top - 4, -5).toArray(), size: [0.012, 0.008, 0.012] },
        0.9,
        14,
      )
      .tube(
        COLOURS.face,
        {
          at: this.at(ANTENNA.x, (ANTENNA.top + top - 8) / 2, -5).toArray(),
          size: [0.008, (top - 8 - ANTENNA.top) * 0.001, 0.008],
        },
        0.7,
        12,
      )
      .ball(COLOURS.face, {
        at: this.at(ANTENNA.x, ANTENNA.top, -5).toArray(),
        size: [0.0056, 0.004, 0.0056],
      })
      // The clip on its back.
      .box(COLOURS.face, {
        at: this.at(CASE.x + CASE.width / 2, CASE.y + 40, -RadioModel.DEPTH / 2 - 2.5).toArray(),
        size: [0.034, 0.06, 0.004],
      });
    // The push-to-talk down its left side, and the small buttons over and under it.
    for (const [y, height] of [
      [97, 6],
      [140, 6],
    ] as const) {
      fixed.box(COLOURS.rubber, {
        at: this.at(CASE.x - 0.8, y + height / 2, 2).toArray(),
        size: [0.0022, height * 0.001, 0.009],
      });
    }
    this.build(fixed);
    this.cap(
      "ptt",
      new Solid()
        .box(COLOURS.rubber, { size: [0.0034, 0.032, 0.014] })
        .box(COLOURS.key, { at: [-0.0012, 0, 0], size: [0.0012, 0.028, 0.011] }),
      this.at(CASE.x - 1.2, 120, 2),
      new Vector3(1, 0, 0),
    );
  }
}
