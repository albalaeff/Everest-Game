import { CatmullRomCurve3, TubeGeometry, Vector3 } from "three";
import type { BufferGeometry } from "three";

import { Palette } from "../rendering/palette";
import { Solid } from "./solid";
import type { StrandPoint } from "./rope-strand";

/**
 * The metal of the fixed ropes and of a climber's rope work, built in code (#329), each in its
 * own frame, life size: a screwgate carabiner, a handled ascender (the jumar), a figure-8
 * descender, a snow picket, an ice screw, and the line of a figure-8 knot on a bight. Each is a
 * `Solid` for `KitMaterial`'s metal; the knot is a line for a `RopeStrand`.
 */
export class RopeHardware {
  /** A carabiner's inside length, from where it hangs to where what hangs on it sits, in metres. */
  static readonly CARABINER_INSIDE = 0.068;
  /** How far below the rope a jumar's grip is, and down it to the hole its cowstail is clipped
   * to, in metres, in its own frame. */
  static readonly JUMAR_GRIP = { out: 0.05, down: -0.07 };
  static readonly JUMAR_HOLE = { out: 0.035, down: -0.16 };

  /** The climbers' devices, built once for all of them: the jumar, the carabiner, the figure-8. */
  readonly jumar: BufferGeometry;
  readonly carabiner: BufferGeometry;
  readonly eight: BufferGeometry;

  constructor() {
    this.jumar = RopeHardware.jumar().build();
    this.carabiner = RopeHardware.carabiner().build();
    this.eight = RopeHardware.figureEight().build();
  }

  /** A screwgate carabiner, pear-shaped, hanging from its origin (the inside of its top bend),
   * its long way down −y, its spine to −x and its gate to +x, the locking sleeve on the gate:
   * `fine` in a climber's hand, coarser on an anchor seen from a step or two away. */
  static carabiner(fine = true, alloy: number = Palette.JUMAR, sleeve = 0xc9a43a): Solid {
    const loop = [
      [0.0, 0.006],
      [-0.019, -0.002],
      [-0.024, -0.02],
      [-0.019, -0.055],
      [-0.012, -0.071],
      [0.001, -0.077],
      [0.012, -0.068],
      [0.02, -0.04],
      [0.027, -0.012],
      [0.02, 0.003],
    ].map(([x = 0, y = 0]) => new Vector3(x, y, 0));
    const solid = new Solid().piece(
      new TubeGeometry(
        new CatmullRomCurve3(loop, true, "centripetal"),
        fine ? 40 : 10,
        0.0052,
        fine ? 7 : 4,
        true,
      ),
      alloy,
    );
    // The sleeve, screwed down over the gate's nose.
    solid.tube(
      sleeve,
      { at: [0.024, -0.03, 0], size: [0.015, 0.024, 0.015], turn: [0, 0, -0.2] },
      1,
      fine ? 9 : 5,
    );
    return solid;
  }

  /** A handled ascender for the right hand, as a Petzl Ascension: the rope runs along +y
   * through its channel at the origin, its cam bites from +x, and the moulded grip runs down
   * from it, out to +x, to the hole its cowstail clips into at the bottom. */
  static jumar(grip = 0x1f4f9c): Solid {
    const alloy = Palette.JUMAR;
    const { JUMAR_HOLE } = RopeHardware;
    const solid = new Solid()
      // The channel round the rope, open on one side, and the frame down from it.
      .box(alloy, { at: [-0.012, 0.005, 0], size: [0.006, 0.085, 0.028] })
      .box(alloy, { at: [0.004, 0.005, 0.013], size: [0.032, 0.085, 0.004] })
      .box(alloy, { at: [0.022, -0.06, 0.013], size: [0.018, 0.14, 0.004], turn: [0, 0, 0.12] })
      // The cam with its teeth, and the safety catch's yellow lever.
      .box(0x8a929e, { at: [0.008, 0.02, 0.003], size: [0.012, 0.03, 0.02] })
      .box(0xe0b21c, { at: [0.02, 0.028, -0.006], size: [0.016, 0.01, 0.006], turn: [0, 0, 0.5] })
      // The grip, moulded for four fingers, and the hole at its foot.
      .tube(
        grip,
        { at: [JUMAR_HOLE.out + 0.01, -0.075, 0.006], size: [0.022, 0.1, 0.026] },
        0.92,
        10,
      )
      .ring(
        alloy,
        {
          at: [JUMAR_HOLE.out, JUMAR_HOLE.down, 0.008],
          size: [0.022, 1, 0.022],
          turn: [Math.PI / 2, 0, 0],
        },
        0.006,
        12,
      )
      .ring(
        alloy,
        { at: [-0.002, -0.03, 0.008], size: [0.018, 1, 0.018], turn: [Math.PI / 2, 0, 0] },
        0.005,
        10,
      );
    return solid;
  }

  /** A figure-8 descender, flat in its own xy plane: the big ring the rope runs through above,
   * the small one clipped to the harness at the origin. */
  static figureEight(): Solid {
    const alloy = 0xd7dce3;
    return new Solid()
      .ring(
        alloy,
        { at: [0, 0.052, 0], size: [0.07, 1, 0.07], turn: [Math.PI / 2, 0, 0] },
        0.014,
        20,
      )
      .ring(alloy, { at: [0, 0, 0], size: [0.032, 1, 0.032], turn: [Math.PI / 2, 0, 0] }, 0.011, 14)
      .box(alloy, { at: [0, 0.02, 0], size: [0.022, 0.018, 0.009] });
  }

  /** A snow picket: an aluminium angle 60 cm long, its top at the origin and down −y, its sling's
   * hole near the top. */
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

  /** A sling from `from` to `to`, a loop of tape round both, as a thin tube, to be coloured. */
  static sling(from: Vector3, to: Vector3): BufferGeometry {
    const along = to.clone().sub(from);
    const across = new Vector3(-along.z, 0, along.x).normalize().multiplyScalar(0.008);
    const points = [
      from.clone().add(across),
      to.clone().add(across),
      to.clone().sub(across),
      from.clone().sub(across),
    ];
    return new TubeGeometry(new CatmullRomCurve3(points, true, "centripetal"), 8, 0.0045, 3, true);
  }

  /** The line of a figure-8 knot on a bight, `size` metres across, centred on the origin, its
   * loop up +y: the figure-eight knot's own curve, doubled rope round it, closed. */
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
}
