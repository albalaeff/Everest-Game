import { Group, Mesh, Vector3 } from "three";
import type { Material } from "three";

import type { Point, SlopePhysics } from "../physics";
import { Palette } from "../rendering/palette";
import type { FixedLines } from "./fixed-lines";
import { Solid } from "./solid";
import type { Trail } from "./trail";

/**
 * What the route is made of, where the physics has it: the fixed ropes (`FixedLines`), anchor to
 * anchor beside the trail, a hand's reach to the right, as a fixed line does, moving as the
 * climbers' gear holds them near the player; and the aluminium ladders, across the crevasses and
 * up the walls, lashed end to end where one isn't long enough.
 */
export class RouteKit {
  /** How far apart a ladder's rungs are, how wide it is, and how long each section is. */
  private static readonly RUNGS = 0.28;
  private static readonly WIDTH = 0.36;
  private static readonly SECTION = 2.4;

  readonly group = new Group();
  /** The ladders alone: they stand still, and throw the ground's shadows. */
  readonly ladders = new Group();

  constructor(
    physics: SlopePhysics,
    private readonly trail: Trail,
    metal: Material,
    readonly lines: FixedLines,
  ) {
    for (const id of physics.ladders) {
      const [from, to] = physics.ladder(id);
      if (from !== undefined && to !== undefined) {
        this.ladders.add(this.ladder(from, to, metal));
      }
    }
    // The anchors stand still too, and throw their shadows with the ladders'.
    this.group.add(this.ladders, lines.group);
  }

  /** A frame, before the ropes' steps: the ropes near `player` move. */
  update(player: Vector3): void {
    this.lines.live(player);
  }

  /** A ladder from one point of the physics' plane to another: two rails and a rung every
   * 28 cm, in sections lashed end to end with cord, its ends tied back to stakes. */
  private ladder(from: Point, to: Point, metal: Material): Mesh {
    const { RUNGS, WIDTH, SECTION } = RouteKit;
    const a = this.trail.place(from);
    const b = this.trail.place(to);
    const start = new Vector3(a.x, a.y, a.z);
    const along = new Vector3(b.x - a.x, b.y - a.y, b.z - a.z);
    const length = along.length();
    along.normalize();
    const right = new Vector3(1, 0, 0);
    const out = new Vector3().crossVectors(right, along).normalize();
    right.crossVectors(out, along).normalize();
    const solid = new Solid();
    const alloy = Palette.LADDER;
    for (const side of [-1, 1]) {
      solid.box(alloy, {
        at: [(side * WIDTH) / 2, 0.035, length / 2],
        size: [0.028, 0.07, length + 0.5],
      });
    }
    for (let rung = RUNGS / 2; rung < length; rung += RUNGS) {
      solid.tube(
        alloy,
        { at: [0, 0.035, rung], size: [0.028, WIDTH, 0.028], turn: [0, 0, Math.PI / 2] },
        1,
        6,
      );
    }
    for (let joint = SECTION; joint < length - 0.6; joint += SECTION) {
      for (const side of [-1, 1]) {
        solid.box(Palette.LASHING, {
          at: [(side * WIDTH) / 2, 0.035, joint],
          size: [0.05, 0.09, 0.22],
        });
      }
    }
    const mesh = new Mesh(solid.build(), metal);
    mesh.matrix.makeBasis(right, out, along).setPosition(start.addScaledVector(out, 0.02));
    mesh.matrixAutoUpdate = false;
    return mesh;
  }
}
