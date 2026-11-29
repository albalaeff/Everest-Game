import { Palette } from "../rendering/palette";
import { Solid } from "./solid";

/**
 * An ice axe as a climber carries one (#314), upright in its own frame: the spike on the ground
 * at the origin, the shaft up `y`, the head across its top with the pick out along `x`, its teeth
 * curving down, and the adze the other way, flat; the rubber grip at the shaft's foot. A walking
 * axe's straight shaft, or a technical tool's, bent back under its head. In metal and in rubber,
 * for a picture to draw each in its own material.
 */
export class IceAxe {
  /** How long a walking axe is, the 2D picture's, and a technical tool. */
  static readonly LONG = { axe: 0.62, tool: 0.5 };
  /** How wide its shaft is across the head's line, and how deep. */
  private static readonly SHAFT = { width: 0.03, depth: 0.021 };

  constructor(
    /** From the spike to the head, in metres. */
    private readonly long: number,
    /** The shaft's colour. */
    private readonly shaft: number,
    /** Whether the shaft is bent back under the head, as a technical tool's is. */
    private readonly bent = false,
  ) {}

  /** Its metal: the shaft, the spike and the head. */
  metal(): Solid {
    const { long, shaft } = this;
    const { width, depth } = IceAxe.SHAFT;
    const solid = new Solid();
    if (this.bent) {
      // The shaft's upper part leans back from its foot, the head over the foot.
      const foot = long * 0.62;
      solid.tube(shaft, { at: [0, foot / 2, 0], size: [width, foot, depth] }, 1, 10).tube(
        shaft,
        {
          at: [-0.025, foot + (long - foot) / 2, 0],
          size: [width, long - foot + 0.01, depth],
          turn: [0, 0, 0.16],
        },
        1,
        10,
      );
    } else {
      solid.tube(shaft, { at: [0, long / 2, 0], size: [width, long, depth] }, 1, 10);
    }
    // The spike, a short point under the shaft.
    solid.tube(
      Palette.TOOL_STEEL,
      { at: [0, -0.015, 0], size: [width * 0.9, 0.04, depth * 0.9] },
      0.25,
      8,
    );
    // The head: its middle on the shaft, the pick curving down along +x, the adze out along −x.
    solid
      .box(Palette.TOOL_STEEL, { at: [0, long, 0], size: [0.05, 0.055, 0.026] })
      .box(Palette.TOOL_STEEL, {
        at: [0.075, long - 0.008, 0],
        size: [0.1, 0.024, 0.008],
        turn: [0, 0, -0.12],
      })
      .box(Palette.TOOL_STEEL, {
        at: [0.15, long - 0.03, 0],
        size: [0.065, 0.02, 0.007],
        turn: [0, 0, -0.42],
      })
      .box(Palette.TOOL_STEEL, {
        at: [-0.065, long + 0.004, 0],
        size: [0.075, 0.007, 0.034],
        turn: [0, 0, 0.14],
      });
    return solid;
  }

  /** The rubber grip at the shaft's foot. */
  grip(): Solid {
    const { width, depth } = IceAxe.SHAFT;
    return new Solid().tube(
      Palette.TOOL_GRIP,
      { at: [0, 0.1, 0], size: [width + 0.004, 0.13, depth + 0.004] },
      1,
      10,
    );
  }
}
